using System.IO;
using System.Text.Json;
using ClipFlow.Models;

namespace ClipFlow.Services;

public sealed class SettingsStore
{
    private readonly string _filePath;
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    public SettingsStore()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClipFlow");
        Directory.CreateDirectory(directory);
        _filePath = Path.Combine(directory, "settings.json");
    }

    public async Task<AppSettings> LoadAsync()
    {
        try
        {
            if (!File.Exists(_filePath)) return new AppSettings();
            await using var stream = File.OpenRead(_filePath);
            var settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, _jsonOptions);
            if (settings?.Hotkey?.IsValid == true) return settings;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            // Invalid settings are replaced by safe defaults.
        }

        return new AppSettings();
    }

    public async Task SaveAsync(AppSettings settings)
    {
        var temporaryPath = _filePath + ".tmp";
        await using (var stream = File.Create(temporaryPath))
        {
            await JsonSerializer.SerializeAsync(stream, settings, _jsonOptions);
            await stream.FlushAsync();
        }
        File.Move(temporaryPath, _filePath, true);
    }
}
