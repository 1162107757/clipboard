using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Navigation;
using ClipFlow.Models;
using ClipFlow.Services;
using ClipFlow.ViewModels;

namespace ClipFlow;

public partial class MainWindow : Window
{
    private readonly WindowsIntegrationService _windowsIntegration = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly MainViewModel _viewModel;
    private AppSettings _settings = new();
    private IntPtr _pasteTargetWindow;
    private bool _allowClose;
    private bool _isSettingsOpen;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel(new ClipboardHistoryStore());
        DataContext = _viewModel;
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _settings = await _settingsStore.LoadAsync();
        _viewModel.SetHotkeyDisplay(_settings.Hotkey.DisplayText);

        _windowsIntegration.ClipboardTextChanged += WindowsIntegration_ClipboardTextChanged;
        _windowsIntegration.HotkeyPressed += (_, _) => ShowPanel();

        try
        {
            _windowsIntegration.Attach(this, _settings.Hotkey);
        }
        catch (Win32Exception exception)
        {
            var defaultHotkey = HotkeyGesture.Default;
            if (_windowsIntegration.TryUpdateHotkey(defaultHotkey, out _))
            {
                _settings.Hotkey = defaultHotkey;
                _viewModel.SetHotkeyDisplay(defaultHotkey.DisplayText);
                await _settingsStore.SaveAsync(_settings);
                System.Windows.MessageBox.Show(
                    $"原快捷键无法注册，已恢复为 {defaultHotkey.DisplayText}。\n\n{exception.Message}",
                    "ClipFlow 快捷键冲突", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else
            {
                System.Windows.MessageBox.Show(exception.Message, "ClipFlow 启动失败",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        try
        {
            StartupService.Apply(_settings.StartWithWindows);
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show($"无法更新开机自启设置：{exception.Message}", "ClipFlow",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        await _viewModel.LoadAsync();
        _viewModel.SetHotkeyDisplay(_settings.Hotkey.DisplayText);
        SearchBox.Focus();
    }

    private async void WindowsIntegration_ClipboardTextChanged(object? sender, ClipboardTextEventArgs e)
    {
        await _viewModel.AddClipboardTextAsync(e.Text, e.SourceApplication);
    }

    public void ShowPanel()
    {
        var activeWindow = WindowsIntegrationService.GetActiveWindow();
        if (activeWindow != new System.Windows.Interop.WindowInteropHelper(this).Handle)
            _pasteTargetWindow = activeWindow;

        if (!IsVisible) Show();
        WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        SearchBox.Focus();
        SearchBox.SelectAll();
        _viewModel.SelectedItem ??= _viewModel.ItemsView.Cast<ClipboardItem>().FirstOrDefault();
    }

    public void RequestExit()
    {
        _allowClose = true;
        System.Windows.Application.Current.Shutdown();
    }

    private async Task PasteSelectedAsync(bool paste)
    {
        if (_viewModel.SelectedItem is not { } item) return;

        if (!paste)
        {
            await _windowsIntegration.SetClipboardTextAsync(item.PlainText);
            Hide();
            return;
        }

        Hide();
        await _windowsIntegration.SetClipboardAndPasteAsync(item.PlainText, _pasteTargetWindow);
    }

    private async Task CopyItemAsync(ClipboardItem item)
    {
        await _windowsIntegration.SetClipboardTextAsync(item.PlainText);
        _viewModel.SelectedItem = item;
        _viewModel.SetStatus("已复制到剪贴板，现在可以在任意窗口按 Ctrl+V 粘贴");
    }

    private async void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            await PasteSelectedAsync(Keyboard.Modifiers.HasFlag(ModifierKeys.Control) is false);
            e.Handled = true;
        }
        else if (e.Key == Key.Delete && _viewModel.SelectedItem is { } item)
        {
            await _viewModel.DeleteAsync(item);
            e.Handled = true;
        }
        else if (e.Key == Key.C && Keyboard.Modifiers.HasFlag(ModifierKeys.Control) &&
                 HistoryList.IsKeyboardFocusWithin && _viewModel.SelectedItem is { } selectedItem)
        {
            await CopyItemAsync(selectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Down && SearchBox.IsKeyboardFocused)
        {
            HistoryList.Focus();
            if (HistoryList.SelectedIndex < 0 && HistoryList.Items.Count > 0)
                HistoryList.SelectedIndex = 0;
            e.Handled = true;
        }
    }

    private async void HistoryList_MouseDoubleClick(object sender, MouseButtonEventArgs e) =>
        await PasteSelectedAsync(true);

    private async void PinButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is ClipboardItem item)
            await _viewModel.TogglePinnedAsync(item);
    }

    private async void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is ClipboardItem item)
            await _viewModel.DeleteAsync(item);
    }

    private async void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is ClipboardItem item)
            await CopyItemAsync(item);
        e.Handled = true;
    }

    private async void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _isSettingsOpen = true;
        try
        {
            var dialog = new SettingsWindow(_settings) { Owner = this };
            if (dialog.ShowDialog() != true) return;

            var proposed = dialog.ResultSettings;
            if (!_windowsIntegration.TryUpdateHotkey(proposed.Hotkey, out var hotkeyError))
            {
                System.Windows.MessageBox.Show(hotkeyError, "快捷键不可用",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var previous = _settings.Clone();
            try
            {
                StartupService.Apply(proposed.StartWithWindows);
                await _settingsStore.SaveAsync(proposed);
                _settings = proposed;
                _viewModel.SetHotkeyDisplay(_settings.Hotkey.DisplayText);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                _windowsIntegration.TryUpdateHotkey(previous.Hotkey, out _);
                try { StartupService.Apply(previous.StartWithWindows); } catch { }
                System.Windows.MessageBox.Show($"保存设置失败：{exception.Message}", "ClipFlow",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        finally
        {
            _isSettingsOpen = false;
            Activate();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Hide();

    private void AuthorLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (IsVisible && !_isSettingsOpen) Hide();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _windowsIntegration.Dispose();
        base.OnClosed(e);
    }
}
