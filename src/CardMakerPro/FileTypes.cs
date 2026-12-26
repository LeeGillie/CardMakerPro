using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace CardMakerPro;

/// <summary>
/// Windows: double-clicking a .cardtray opens it here, and Explorer shows its picture. For this
/// user only (HKEY_CURRENT_USER), so no administrator rights. Checked at every start, so moving
/// the program's folder puts itself right the next time it runs. "--unregister" takes it out.
/// (Linux: packaging/install-menu-entry.sh. Mac: the Info.plist packaging/make_bundle.py writes.)
/// </summary>
internal static class FileTypes
{
    private const string ProgId = "CardMakerPro.Tray", Classes = @"Software\Classes\";
    /// <summary>Explorer's "thumbnail handler" slot, and Windows' own picture reader, which goes by content, not by name.</summary>
    private const string ThumbnailSlot = @"\ShellEx\{E357FCCD-A995-4576-B01F-234630154E96}", PictureReader = "{C7657C4A-9F68-40fa-A4DF-96BC08EB3551}";

    public static void Register()
    {
        if (!OperatingSystem.IsWindows()) return;
        try { RegisterWindows(); } catch (Exception) { /* opening by double-click is a convenience */ }
    }

    public static void Unregister()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(Classes + Tray.Extension, throwOnMissingSubKey: false);
            Registry.CurrentUser.DeleteSubKeyTree(Classes + ProgId, throwOnMissingSubKey: false);
            SHChangeNotify(0x08000000, 0, 0, 0);
        }
        catch (Exception) { }
    }

    /// <summary>What Windows should run: the program itself, or dotnet with the program's DLL in a build without an .exe.</summary>
    internal static string? Command(string? process, string? dll)
    {
        if (string.IsNullOrEmpty(process)) return null;
        bool host = Path.GetFileNameWithoutExtension(process).Equals("dotnet", StringComparison.OrdinalIgnoreCase);
        return host ? string.IsNullOrEmpty(dll) ? null : $"\"{process}\" \"{dll}\" \"%1\"" : $"\"{process}\" \"%1\"";
    }

    [SupportedOSPlatform("windows")]
    private static void RegisterWindows()
    {
#pragma warning disable IL3000 // Empty in a single-file release, where it is not needed.
        if (Command(Environment.ProcessPath, typeof(FileTypes).Assembly.Location) is not { } command) return;
#pragma warning restore IL3000
        string icon = Path.Combine(AppPreferences.Folder, "cardtray.ico");
        if (!File.Exists(icon)) { Directory.CreateDirectory(AppPreferences.Folder); File.WriteAllBytes(icon, AppState.Asset("Assets.cardmakerpro.ico")); }
        bool changed = false;
        void Set(string key, string? name, string value)
        {
            using var k = Registry.CurrentUser.CreateSubKey(Classes + key);
            if (k.GetValue(name) as string == value) return;
            k.SetValue(name, value); changed = true;
        }
        Set(ProgId, null, "Card Maker Pro tray");
        Set(ProgId + @"\DefaultIcon", null, $"\"{icon}\"");
        Set(ProgId + @"\shell\open", "FriendlyAppName", "Card Maker Pro");
        Set(ProgId + @"\shell\open\command", null, command);
        Set(ProgId + ThumbnailSlot, null, PictureReader);
        Set(Tray.Extension, null, ProgId);
        Set(Tray.Extension + @"\OpenWithProgids", ProgId, "");
        Set(Tray.Extension + ThumbnailSlot, null, PictureReader);
        if (changed) SHChangeNotify(0x08000000, 0, 0, 0);                              // SHCNE_ASSOCCHANGED: Explorer looks again
    }

    [DllImport("shell32.dll")] private static extern void SHChangeNotify(int what, uint flags, nint a, nint b);
}
