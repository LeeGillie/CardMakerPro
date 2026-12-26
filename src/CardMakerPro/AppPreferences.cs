using System.Text.Json;

namespace CardMakerPro;

/// <summary>
/// Program-wide preferences that are not about cards or jigs: update checking and
/// which version last ran. Kept in the user's profile
/// (%APPDATA%\CardMakerPro on Windows, ~/.config/CardMakerPro on Linux and macOS),
/// never in the program folder, so an update cannot touch them. Reading or writing it never
/// throws: a missing or broken file means the defaults.
/// </summary>
public sealed class AppPreferences
{
    /// <summary>Ask GitHub (at most once a day) whether a newer release exists.</summary>
    public bool CheckForUpdates { get; set; } = true;
    /// <summary>A release the user chose to skip; its bar is not shown again.</summary>
    public string? SkipVersion { get; set; }
    /// <summary>The version that last ran here, so a newer one can offer its release notes once.</summary>
    public string? LastRunVersion { get; set; }
    /// <summary>The version of the safety notice (SafetyWindow.NoticeVersion) this user accepted; 0 = not yet.</summary>
    public int SafetyAccepted { get; set; }
    /// <summary>Folders last used, so the next Open or Save box starts there.</summary>
    public string? PictureFolder { get; set; }
    public string? TrayFolder { get; set; }
    public string? ExportFolder { get; set; }
    /// <summary>The first-run hint about calibrating has been dealt with.</summary>
    public bool CalibrationHintSeen { get; set; }

    public static string Folder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CardMakerPro");

    public static string DefaultPath => Path.Combine(Folder, "preferences.json");

    private static AppPreferences? _current;
    public static AppPreferences Current => _current ??= Load();

    public static AppPreferences Load()
    {
        try { return JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(DefaultPath)) ?? new(); }
        catch (Exception) { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(DefaultPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception) { /* preferences are a convenience */ }
    }
}
