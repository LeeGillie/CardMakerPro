using Avalonia;
using CardMakerPro.MakeIt;

namespace CardMakerPro;

internal static class Program
{
    /// <summary>
    /// Command line, for documentation and testing rather than everyday use:
    ///   &lt;file.cardtray&gt;      open this tray
    ///   --demo               open a tray with the sample card in it
    ///   --screenshot &lt;png&gt;  skip the splash, save the window as a PNG, and exit
    ///   --window &lt;name&gt;     with --screenshot: main, editor, lettering, qr, prompt, calibrate1..5, written, splash, safety
    ///   --write &lt;tray&gt; &lt;wws&gt;  write a tray's MakeIt file without opening a window
    ///                        (an output name ending in .cardtray saves the tray again in the current format;
    ///                        "demo" as the tray means the sample card)
    ///   --profile &lt;folder&gt;  keep preferences and calibration in this folder instead of the user profile
    ///   --unregister         Windows: stop opening .cardtray files with this program, and exit
    ///   --version            print "CardMakerPro x.y.z" and exit (the updater runs a new copy with this)
    ///   --whats-new          print this version's release notes and exit; exit code 1 if the built-in
    ///                        notes are not this version's (the release build checks this)
    ///   --update-feed &lt;json&gt; check for updates against a local release JSON instead of GitHub (testing)
    ///   --no-update-check    do not ask GitHub this run
    ///   --update             check for a newer release and install it now, without opening a window
    /// </summary>
    public static StartupOptions Options { get; private set; } = new();

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--version")) { Console.WriteLine($"{Updates.UpdateService.ProgramName} {BuildInfo.Version}"); return; }
        if (args.Contains("--whats-new"))
        {
            var md = Updates.ReleaseNotes.Markdown;
            var notes = Updates.ReleaseNotes.For(md, BuildInfo.Version);
            Console.Write(notes is null ? $"No release notes for {BuildInfo.Version} are built in.{Environment.NewLine}" : Updates.ReleaseNotes.PlainText(notes));
            Environment.ExitCode = Updates.ReleaseNotes.DescribesThisBuild(md) ? 0 : 1;
            return;
        }
        if (args.Contains("--unregister")) { FileTypes.Unregister(); return; }
        try { Options = StartupOptions.Parse(args); }
        catch (ArgumentException e) { Console.Error.WriteLine(e.Message); Environment.ExitCode = 2; return; }
        if (Options.Profile is { } folder) AppPreferences.Folder = folder;
        Updates.UpdateService.FeedOverride = Options.UpdateFeed;
        Updates.UpdateService.CleanupLeftovers();
        if (Options.Write is { } w)
        {
            try
            {
                if (w.Out.EndsWith(Tray.Extension, StringComparison.OrdinalIgnoreCase)) { var t = Path.GetFileName(w.Tray) == "demo" ? AppState.SampleTray() : Tray.Load(w.Tray); t.Save(w.Out); return; }
                var r = MakeItProject.WriteTray(Tray.Load(w.Tray), JigStore.Load(AppState.JigFile).Active, DateTimeOffset.Now);
                File.WriteAllText(w.Out, r.Json);
                Console.WriteLine($"{r.Cards} card{(r.Cards == 1 ? "" : "s")}, about {r.Minutes:0} minutes: {w.Out}");
            }
            catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException) { Console.Error.WriteLine(e.Message); Environment.ExitCode = 1; }
            return;
        }
        if (args.Contains("--update")) { Environment.ExitCode = UpdateFromCommandLine(); return; }
        Updates.ReleaseNotes.Probe();
        if (Options.ScreenshotPath is null && Options.Profile is null) FileTypes.Register();
        HideHostConsole();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// A build made over the network share has no CardMakerPro.exe (Directory.Build.props), so
    /// Visual Studio starts it as "dotnet CardMakerPro.dll", and Windows gives dotnet.exe a console
    /// window. When that window belongs to this program alone, let it go.
    /// </summary>
    private static void HideHostConsole()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            if (GetConsoleWindow() == IntPtr.Zero) return;
            var ids = new uint[4];
            if (GetConsoleProcessList(ids, (uint)ids.Length) == 1) FreeConsole();
        }
        catch (Exception) { /* a visible console is harmless */ }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern IntPtr GetConsoleWindow();
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern uint GetConsoleProcessList(uint[] processList, uint processCount);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool FreeConsole();

    /// <summary>--update: the in-place update without a window. 0 updated or already current, 1 not updated.</summary>
    private static int UpdateFromCommandLine()
    {
        var info = Updates.UpdateService.CheckAsync(force: true).GetAwaiter().GetResult();
        if (info.Error is not null) { Console.WriteLine(info.Error); return 1; }
        if (!info.Newer) { Console.WriteLine($"Card Maker Pro {BuildInfo.Version} is the latest version."); return 0; }
        if (!info.CanInstall || Updates.UpdateService.CurrentLayout() is not { } layout)
        {
            Console.WriteLine($"Card Maker Pro {info.Latest} is available, but this copy cannot update itself: {info.InstallBlocker}");
            return 1;
        }
        try
        {
            var progress = new Progress<(string Stage, double? Fraction)>(p => { if (p.Fraction is null) Console.WriteLine(p.Stage + "..."); });
            Updates.UpdateService.InstallAsync(info, layout, progress).GetAwaiter().GetResult();
            Console.WriteLine($"Updated to Card Maker Pro {info.Latest}.");
            return 0;
        }
        catch (Updates.UpdateException ex) { Console.WriteLine($"Not updated: {ex.Message} Nothing was changed."); return 1; }
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}

internal sealed record StartupOptions
{
    public string? TrayPath { get; init; }
    public bool Demo { get; init; }
    public string? UpdateFeed { get; init; }
    public bool NoUpdateCheck { get; init; }
    public string? ScreenshotPath { get; init; }
    public string Window { get; init; } = "main";
    public string? Profile { get; init; }
    public (string Tray, string Out)? Write { get; init; }

    public static StartupOptions Parse(string[] args)
    {
        var o = new StartupOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value.");
            o = args[i] switch
            {
                "--demo" => o with { Demo = true },
                "--update-feed" => o with { UpdateFeed = Path.GetFullPath(Next()) },
                "--no-update-check" => o with { NoUpdateCheck = true },
                "--screenshot" => o with { ScreenshotPath = Path.GetFullPath(Next()) },
                "--window" => o with { Window = Next() },
                "--profile" => o with { Profile = Path.GetFullPath(Next()) },
                "--write" => o with { Write = (Path.GetFullPath(Next()), Path.GetFullPath(Next())) },
                var a when a.EndsWith(Tray.Extension, StringComparison.OrdinalIgnoreCase) => o with { TrayPath = Path.GetFullPath(a) },
                _ => o,
            };
        }
        return o;
    }
}
