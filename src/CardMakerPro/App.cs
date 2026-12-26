using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using CardMakerPro.Views;

namespace CardMakerPro;

public sealed class App : Application
{
    public override void Initialize()
    {
        Name = "Card Maker Pro";
        RequestedThemeVariant = ThemeVariant.Dark;
        var theme = new FluentTheme();
        theme.Palettes[ThemeVariant.Dark] = new ColorPaletteResources { Accent = Ui.Accent, RegionColor = Ui.Back };
        Styles.Add(theme);
        foreach (var s in Ui.Styles()) Styles.Add(s);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var o = Program.Options;
            if (o.ScreenshotPath is { } shot) Screenshot(desktop, o, shot);
            else
            {
                // Splash first, then the main window.
                var splash = new SplashWindow();
                desktop.MainWindow = splash;
                // A Mac hands over a double-clicked file as an event, not on the command line.
                string? handed = null; MainWindow? open = null;
                if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime act)
                    act.Activated += (_, e) =>
                    {
                        if (e is not FileActivatedEventArgs f || f.Files.Select(x => x.TryGetLocalPath()).FirstOrDefault(x => x is not null) is not { } path) return;
                        if (open is null) handed = path; else _ = open.OpenFromSystemAsync(path);
                    };
                DispatcherTimer.RunOnce(() =>
                {
                    var main = new MainWindow();
                    desktop.MainWindow = main;
                    main.Show();
                    open = main;
                    if (handed is not null) _ = main.OpenFromSystemAsync(handed);
                    splash.Close();
                }, TimeSpan.FromMilliseconds(1900));
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static void Screenshot(IClassicDesktopStyleApplicationLifetime desktop, StartupOptions o, string path)
    {
        Window w = o.Window switch
        {
            "splash" => new SplashWindow(),
            "editor" when o.TrayPath is { } t && Tray.Load(t).Slots.First(s => s is not null) is { } card => new EditorWindow(card, 0, 6, isNew: false),
            "editor" => new EditorWindow(AppState.SampleCard(), 6, 1, isNew: true),
            "lettering" => new EditorWindow(AppState.SampleCard(), 6, 1, isNew: true) { StartTab = 1 },
            "qr" => new EditorWindow(AppState.SampleCard(), 6, 1, isNew: true) { StartTab = 2 },
            "prompt" => new PromptWindow(),
            "written" => new WrittenWindow("Officers.wws", 6, 131, AppState.Jigs.Active),
            "safety" => new SafetyWindow(mustAccept: true),
            _ when o.Window.StartsWith("calibrate") => new CalibrationWindow { StartStep = o.Window[^1] - '1' },
            _ => new MainWindow(),
        };
        desktop.MainWindow = w;
        w.Opened += (_, _) => DispatcherTimer.RunOnce(() =>
        {
            using var bmp = new RenderTargetBitmap(new PixelSize((int)w.Bounds.Width, (int)w.Bounds.Height));
            bmp.Render(w);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            bmp.Save(path);
            desktop.Shutdown();
        }, TimeSpan.FromMilliseconds(2500));
    }
}
