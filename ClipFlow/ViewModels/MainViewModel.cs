using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.IO;
using System.Windows.Data;
using ClipFlow.Models;
using ClipFlow.Services;

namespace ClipFlow.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly ClipboardHistoryStore _store;
    private string _searchText = string.Empty;
    private string _statusText = "Alt+V 随时呼出";
    private ClipboardItem? _selectedItem;
    private string _hotkeyDisplay = "Alt + V";

    public MainViewModel(ClipboardHistoryStore store)
    {
        _store = store;
        ItemsView = CollectionViewSource.GetDefaultView(Items);
        ItemsView.Filter = FilterItem;
        ItemsView.SortDescriptions.Add(new SortDescription(nameof(ClipboardItem.IsPinned), ListSortDirection.Descending));
        ItemsView.SortDescriptions.Add(new SortDescription(nameof(ClipboardItem.LastCopiedAt), ListSortDirection.Descending));
    }

    public ObservableCollection<ClipboardItem> Items { get; } = new();
    public ICollectionView ItemsView { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetField(ref _searchText, value)) return;
            ItemsView.Refresh();
            SelectedItem = ItemsView.Cast<ClipboardItem>().FirstOrDefault();
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    public ClipboardItem? SelectedItem
    {
        get => _selectedItem;
        set => SetField(ref _selectedItem, value);
    }

    public async Task LoadAsync()
    {
        try
        {
            foreach (var item in await _store.LoadAsync()) Items.Add(item);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = "读取历史失败，将使用临时空历史";
        }
        ItemsView.Refresh();
        SelectedItem = ItemsView.Cast<ClipboardItem>().FirstOrDefault();
        if (!StatusText.StartsWith("读取历史失败", StringComparison.Ordinal))
            StatusText = $"已保存 {Items.Count} 条记录 · {_hotkeyDisplay} 随时呼出";
    }

    public void SetHotkeyDisplay(string displayText)
    {
        _hotkeyDisplay = displayText;
        StatusText = $"已保存 {Items.Count} 条记录 · {_hotkeyDisplay} 随时呼出";
    }

    public void SetStatus(string message) => StatusText = message;

    public async Task AddClipboardTextAsync(string text, string sourceApplication)
    {
        if (SensitiveContentDetector.ShouldIgnore(text, sourceApplication))
        {
            StatusText = "已忽略一条可能包含敏感信息的内容";
            return;
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        var existing = Items.FirstOrDefault(item => item.ContentHash == hash);
        if (existing is not null)
        {
            existing.LastCopiedAt = DateTimeOffset.Now;
            existing.CopyCount++;
            existing.SourceApplication = sourceApplication;
            Items.Remove(existing);
            Items.Insert(0, existing);
        }
        else
        {
            Items.Insert(0, new ClipboardItem
            {
                ContentHash = hash,
                PlainText = text,
                SourceApplication = sourceApplication
            });
        }

        TrimHistory();
        ItemsView.Refresh();
        StatusText = $"已保存 {Items.Count} 条记录";
        await PersistAsync();
    }

    public async Task TogglePinnedAsync(ClipboardItem item)
    {
        item.IsPinned = !item.IsPinned;
        ItemsView.Refresh();
        await PersistAsync();
    }

    public async Task DeleteAsync(ClipboardItem item)
    {
        Items.Remove(item);
        SelectedItem = ItemsView.Cast<ClipboardItem>().FirstOrDefault();
        StatusText = $"已保存 {Items.Count} 条记录";
        await PersistAsync();
    }

    private async Task PersistAsync()
    {
        try
        {
            await _store.SaveAsync(Items);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText = "无法写入本地历史，请检查磁盘和目录权限";
        }
    }

    private bool FilterItem(object value)
    {
        if (value is not ClipboardItem item) return false;
        var query = SearchText.Trim();
        if (query.Length == 0) return true;

        return item.PlainText.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               item.SourceApplication.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               item.ContentType.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void TrimHistory()
    {
        while (Items.Count > 5_000)
        {
            var removable = Items.LastOrDefault(item => !item.IsPinned);
            if (removable is null) break;
            Items.Remove(removable);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
