using System.Text.Json;
using System.IO;
using ClipFlow.Models;

namespace ClipFlow.Services;

public sealed class ClipboardHistoryStore
{
    private const int MaximumHistoryCount = 5_000;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _filePath;
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = false };

    public ClipboardHistoryStore()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClipFlow");
        Directory.CreateDirectory(directory);
        _filePath = Path.Combine(directory, "history.json");
    }

    public async Task<IReadOnlyList<ClipboardItem>> LoadAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (!File.Exists(_filePath)) return Array.Empty<ClipboardItem>();
            await using var stream = File.OpenRead(_filePath);
            return await JsonSerializer.DeserializeAsync<List<ClipboardItem>>(stream, _jsonOptions)
                   ?? new List<ClipboardItem>();
        }
        catch (JsonException)
        {
            var backupPath = _filePath + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss");
            File.Move(_filePath, backupPath, true);
            return Array.Empty<ClipboardItem>();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(IEnumerable<ClipboardItem> items)
    {
        await _gate.WaitAsync();
        try
        {
            var snapshot = items
                .OrderByDescending(item => item.IsPinned)
                .ThenByDescending(item => item.LastCopiedAt)
                .Take(MaximumHistoryCount)
                .ToList();
            var temporaryPath = _filePath + ".tmp";
            await using (var stream = File.Create(temporaryPath))
            {
                await JsonSerializer.SerializeAsync(stream, snapshot, _jsonOptions);
                await stream.FlushAsync();
            }

            File.Move(temporaryPath, _filePath, true);
        }
        finally
        {
            _gate.Release();
        }
    }
}
