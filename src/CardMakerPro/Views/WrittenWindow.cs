using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using CardMakerPro.MakeIt;

namespace CardMakerPro.Views;

/// <summary>After writing a MakeIt file: what to check in MakeIt before pressing Start.</summary>
public sealed class WrittenWindow : Window
{
    public WrittenWindow(string file, int cards, double minutes, JigProfile jig)
    {
        Title = "Ready to engrave – Card Maker Pro";
        Icon = Ui.Icon;
        Width = 600; SizeToContent = SizeToContent.Height; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var note = Ui.Text("", 13, Ui.Good);

        string[] steps =
        [
            "Open the file in MakeIt with the Lumos Ultra and its UV laser selected.",
            "The pictures look like negatives in MakeIt. That is right: MakeIt burns the dark parts, so the cards come out like the preview in this program.",
            $"Thickness must read {jig.SurfaceHeight:0.00}. If it shows 0 or anything else, type {jig.SurfaceHeight:0.00} and press Refresh so the head moves to focus.",
            $"Load the {(cards == 1 ? "card" : $"{cards} cards")} in the numbered slot{(cards == 1 ? "" : "s")}, clean and flat, pushed up and to the left as the screen shows it.",
            "Do not move anything on MakeIt's canvas. Everything is already in its place.",
            "Close the door, turn on extraction, and press Start. Stay with the machine.",
        ];
        var list = new StackPanel { Spacing = 8 };
        for (int i = 0; i < steps.Length; i++)
            list.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("28,*"), Children = { Ui.Text($"{i + 1}", 14, Ui.Amber, bold: true), Ui.Text(steps[i], 13.5).At(0, 1) } });

        var material = Ui.Button("Save the MakeIt material…", "Saves the card material with this thickness. In MakeIt: Material preview, Import. You do this once; after that MakeIt sets the focus by itself.", async () => await SaveMaterialAsync(this, jig, s => note.Text = s));
        var open = Ui.Button("Open in MakeIt", "Open the file with whatever program your computer uses for .wws files.", async () => { if (!await Launcher.LaunchFileInfoAsync(new FileInfo(file))) note.Text = "Open it from MakeIt instead: no program is set for .wws files."; });
        var folder = Ui.Button("Show the folder", "Open the folder the file is in.", async () => await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(file))!)));
        var ok = Ui.Button("Done", "Close this window.", Close, accent: true);

        Content = Ui.Column(12,
            Ui.Text($"{Path.GetFileName(file)} is written: {cards} card{(cards == 1 ? "" : "s")}, roughly {Duration(minutes)}.", 15, bold: true),
            list, note,
            new DockPanel { Children = { Ui.Row(folder, open, ok).DockTo(Dock.Right), material } }).Space(20, 18, 20, 18);
    }

    private static string Duration(double m) => m < 1 ? "under a minute" : m < 100 ? $"{m:0} minutes" : $"{(int)(m / 60)} h {m % 60:00} min";

    internal static async Task SaveMaterialAsync(Window w, JigProfile jig, Action<string> say)
    {
        if (await Ui.SaveFile(w, "Save the MakeIt material", Ui.JsonFiles, "Black Anodized Cards - MakeIt material", AppPreferences.Current.ExportFolder) is not { } f) return;
        try { File.WriteAllText(f, MakeItProject.WriteMaterial(jig)); say("Saved. In MakeIt: Material preview → Import → choose this file."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { say("Could not save it: " + e.Message); }
    }
}
