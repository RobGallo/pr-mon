using System.IO;
using System.Text.Json;
using PRMon.Models;

namespace PRMon.Services;

/// <summary>
/// Persists and loads monitor state and app settings to/from %APPDATA%/PRMon/.
/// Uses atomic writes (temp file + rename) to prevent corruption.
/// </summary>
public class StateService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private readonly string _appDataDir;
    private readonly string _statePath;
    private readonly string _settingsPath;

    public StateService()
    {
        _appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PRMon");
        Directory.CreateDirectory(_appDataDir);

        _statePath = Path.Combine(_appDataDir, "pr-monitor-state.json");
        _settingsPath = Path.Combine(_appDataDir, "settings.json");
    }

    // ── Monitor State ──────────────────────────────────────────

    public async Task<MonitorState> LoadStateAsync()
    {
        if (!File.Exists(_statePath))
            return new MonitorState();

        try
        {
            var json = await File.ReadAllTextAsync(_statePath);
            return JsonSerializer.Deserialize<MonitorState>(json, JsonOptions) ?? new MonitorState();
        }
        catch
        {
            return new MonitorState();
        }
    }

    public async Task SaveStateAsync(MonitorState state)
    {
        var json = JsonSerializer.Serialize(state, JsonOptions);
        await AtomicWriteAsync(_statePath, json);
    }

    // ── App Settings ──────────────────────────────────────────

    public async Task<AppSettings> LoadSettingsAsync()
    {
        if (!File.Exists(_settingsPath))
            return new AppSettings();

        try
        {
            var json = await File.ReadAllTextAsync(_settingsPath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public async Task SaveSettingsAsync(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        await AtomicWriteAsync(_settingsPath, json);
    }

    // ── Atomic Write ──────────────────────────────────────────

    private static async Task AtomicWriteAsync(string targetPath, string content)
    {
        var tempPath = targetPath + ".tmp";
        await File.WriteAllTextAsync(tempPath, content);
        File.Move(tempPath, targetPath, overwrite: true);
    }
}
