using System.Security.Cryptography;
using System.Text.Json;

namespace MonitorX.Core.Settings;

/// <summary>Loads and saves <see cref="StreamSettings"/> as JSON in %APPDATA%\MonitorX.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string Path { get; }

    public SettingsStore(string? path = null)
    {
        Path = path ?? System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorX", "settings.json");
    }

    public StreamSettings Load()
    {
        StreamSettings settings;
        try
        {
            settings = File.Exists(Path)
                ? JsonSerializer.Deserialize<StreamSettings>(File.ReadAllText(Path), Options) ?? new StreamSettings()
                : new StreamSettings();
        }
        catch (Exception)
        {
            settings = new StreamSettings(); // corrupt file: start fresh
        }

        if (string.IsNullOrWhiteSpace(settings.PairingPin)) settings.PairingPin = NewPin();
        return settings;
    }

    public void Save(StreamSettings settings)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        File.WriteAllText(Path, JsonSerializer.Serialize(settings, Options));
    }

    public static string NewPin() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
}
