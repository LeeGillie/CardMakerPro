using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CardMakerPro.Imaging;
using CardMakerPro.MakeIt;

namespace CardMakerPro.Views;

/// <summary>The six-card tray: what is in each slot, and everything that can be done with it.</summary>
public sealed partial class MainWindow : Window
{
    private const int PreviewWidth = 504;

    private Tray _tray = new();
    private string? _path;
    private bool _dirty;
    private int _selected;
    private bool _busy, _closing;

    private readonly Border[] _slots = new Border[Tray.SlotCount];
    private readonly Dictionary<string, Bitmap> _previews = [];
    private readonly TextBlock _status = Ui.Hint(""), _selTitle = Ui.Text("", 15, bold: true), _selInfo = Ui.Hint(""), _jigInfo = Ui.Hint(""), _trayInfo = Ui.Text("", 13);
    private readonly Button _add, _edit, _copyMore, _remove, _write;
    private readonly NumericUpDown _more = new() { Minimum = 1, Maximum = 5, Increment = 1, Value = 1, FormatString = "0", Width = 104 };
    private readonly ComboBox _jig = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Border _hint;
    private bool _quietJig;

    public MainWindow()
    {
        Icon = Ui.Icon;
        Width = 1240; Height = 860; MinWidth = 980; MinHeight = 660;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        // ---- the jig
        var jig = new Grid { RowDefinitions = new RowDefinitions("*,*,*"), ColumnDefinitions = new ColumnDefinitions("*,*"), RowSpacing = 14, ColumnSpacing = 14 };
        for (int i = 0; i < Tray.SlotCount; i++)
        {
            int n = i;
            var b = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(2.5), ClipToBounds = true, Cursor = new Cursor(StandardCursorType.Hand) }
                .Tip($"Slot {n + 1}. Click to select it, double-click to {"edit its card or add a picture"}. You can also drop a picture file here.");
            b.PointerPressed += (_, e) => { Select(n); if (e.ClickCount == 2) _ = _tray.Slots[n] is null ? AddPictureAsync(null) : EditAsync(); };
            DragDrop.SetAllowDrop(b, true);
            b.AddHandler(DragDrop.DropEvent, async (_, e) =>
            {
#pragma warning disable CS0618 // The replacement arrives in Avalonia 12.
                string? f = e.Data.GetFiles()?.Select(x => x.TryGetLocalPath()).FirstOrDefault(x => x is not null);
#pragma warning restore CS0618
                if (f is null) return;
                Select(n);
                if (f.EndsWith(Tray.Extension, StringComparison.OrdinalIgnoreCase)) { if (await MayDiscardAsync()) Open(f); }
                else await AddPictureAsync(f);
            });
            _slots[i] = b;
            jig.Children.Add(b.At(i / 2, i % 2));
        }
        var bed = new Border { Background = Ui.Brush("#1F2330"), BorderBrush = Ui.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(18), Child = jig };
        // Cards keep their shape: the bed is as wide as its height allows.
        var bedArea = new Viewbox { Stretch = Stretch.Uniform, Child = new Border { Width = 2 * 420 + 50, Height = 3 * 262.5 + 64, Child = bed } };

        // ---- the side panel
        _add = Ui.Button("Add a picture…", "Choose a picture file (PNG or JPEG from ChatGPT, a photo, a scan). It opens in the card editor, and you choose how many slots it fills.", () => _ = AddPictureAsync(null), accent: true);
        var blank = Ui.Button("Lettering only…", "Start a card without a picture: just lettering, a QR code, or both.", () => _ = AddCardAsync(new CardDesign { Name = "Lettering", Items = [new() { Label = "Name", Text = "Your Text", Bold = true, CapHeight = 5, X = 42, Y = 28, Align = TextAlign.Centre, MaxWidth = 76 }] }));
        var prompt = Ui.Button("Art prompt for ChatGPT…", "Wording that asks for a picture with the right shape, contrast and margins. Copy it and paste it into ChatGPT.", () => new PromptWindow().Show(this));

        _edit = Ui.Button("Edit…", "Open this card in the editor: crop, tuning, lettering and QR code.", () => _ = EditAsync());
        _remove = Ui.Button("Remove", "Take this card out and free its slot. (Delete key)", Remove);
        _copyMore = Ui.Button("Add copies", "Put that many more cards exactly like this one in free slots.", AddCopies);
        _more.Tip("How many more cards like this one to add. Limited to the free slots.");

        _write = Ui.Button("Write MakeIt file…", "Save a MakeIt project with every filled slot in its place, ready to engrave. You can do this at any time, with any number of slots filled.", () => _ = WriteAsync(), accent: true);
        _write.HorizontalAlignment = HorizontalAlignment.Stretch; _write.HorizontalContentAlignment = HorizontalAlignment.Center; _write.FontSize = 15; _write.Padding = new Thickness(12, 9);
        _jig.Tip("Which jig is bolted to the machine. Each keeps its own calibration.");
        _jig.SelectionChanged += (_, _) =>
        {
            if (_quietJig || _jig.SelectedIndex < 0) return;
            AppState.Jigs.Current = JigProfile.BuiltIn[_jig.SelectedIndex].Id; TrySaveJigs(); RefreshJig();
        };
        var calibrate = Ui.Button("Calibrate…", "A step-by-step guide to measuring where the six cards really are on your machine.", () => _ = CalibrateAsync());
        var jigFiles = Ui.Button("Get the jig files…", "Save the printable jig (3MF and STL, with printing notes) to a folder.", () => _ = SaveJigFilesAsync());

        var side = new StackPanel
        {
            Spacing = 12, Width = 330,
            Children =
            {
                Ui.Card(Ui.Column(9, Ui.Heading("Add cards"), Ui.Row(_add, blank), prompt)),
                Ui.Card(Ui.Column(9, _selTitle, _selInfo, Ui.Row(_edit, _remove), Ui.Row(_more, _copyMore))),
                Ui.Card(Ui.Column(9, Ui.Heading("Jig"), _jig, _jigInfo, Ui.Row(calibrate, jigFiles))),
                Ui.Card(Ui.Column(9, Ui.Heading("Engrave"), _trayInfo, _write)),
            },
        };

        // ---- header
        var logo = new Image { Source = Ui.Picture(AppState.Asset("Assets.isotopenw-white.png")), Height = 46, Opacity = .92 }.Tip("Card Maker Pro is an Isotope NW production.");
        var header = new DockPanel
        {
            Margin = new Thickness(18, 12, 18, 8),
            Children =
            {
                logo.DockTo(Dock.Right),
                new Image { Source = Ui.Picture(AppState.Asset("Assets.icon-256.png")), Width = 46, Height = 46, Margin = new Thickness(0, 0, 12, 0) }.DockTo(Dock.Left),
                Ui.Column(1, Ui.Text("Card Maker Pro", 20, bold: true), BuildVersionLine()),
            },
        };

        var toolbar = Ui.Row(
            Ui.Button("New tray", "Empty all six slots and start again. (Ctrl+N)", () => _ = NewAsync()),
            Ui.Button("Open tray…", "Open a tray saved earlier, pictures and lettering included. (Ctrl+O)", () => _ = OpenAsync()),
            Ui.Button("Save tray", "Save the six slots so you can come back and change them. A MakeIt file cannot be opened here again; a tray can. (Ctrl+S)", () => _ = SaveAsync(false)),
            Ui.Button("Save tray as…", "Save under another name.", () => _ = SaveAsync(true)));
        if (AppState.ExamplesFolder() is { } examples)
            toolbar.Children.Add(Ui.Button("Examples…", "Open a finished example to look at, burn, or change. Use “Save tray as” to keep your own version.", () => _ = OpenAsync(examples)));
        toolbar.Margin = new Thickness(18, 0, 18, 10);

        _hint = new Border { Background = Ui.Brush("#2B2440"), BorderBrush = Ui.Brush("#5A47A0"), BorderThickness = new Thickness(0, 1), Padding = new Thickness(18, 8), IsVisible = false };
        _hint.Child = new DockPanel
        {
            Children =
            {
                Ui.Row(Ui.Button("Calibrate now…", "Open the calibration guide.", () => _ = CalibrateAsync()),
                       Ui.Button("Not now", "Hide this. Calibrate is always there under Jig.", () => { AppPreferences.Current.CalibrationHintSeen = true; AppPreferences.Current.Save(); _hint.IsVisible = false; })).DockTo(Dock.Right),
                Ui.Text("The built-in slot positions were measured on another Lumos Ultra. Run the calibration once on yours before burning good cards.", 13),
            },
        };

        var status = new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(18, 7), Child = _status };
        var body = new DockPanel { Margin = new Thickness(18, 0, 18, 14) };
        body.Children.Add(new ScrollViewer { Content = side, Margin = new Thickness(16, 0, 0, 0), HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled }.DockTo(Dock.Right));
        body.Children.Add(bedArea);

        var root = new DockPanel();
        foreach (var c in new Control[] { BuildUpdateBar(), _hint, header, toolbar }) root.Children.Add(c.DockTo(Dock.Top));
        root.Children.Add(status.DockTo(Dock.Bottom));
        root.Children.Add(body);
        Content = root;

        KeyDown += OnKey;
        Closing += async (_, e) =>
        {
            if (_closing || !_dirty || _updating) return;
            e.Cancel = true;
            if (await MayDiscardAsync()) { _closing = true; Close(); }
        };

        WireUpdates();
        var o = Program.Options;
        if (o.Demo) _tray = AppState.SampleTray();
        else if (o.TrayPath is { } p) Open(p);
        RefreshJig(); Refresh();
        Status(_tray.Used == 0 ? "Add a picture to begin. Slots are numbered as MakeIt shows the bed: 1 is the top left." : "Double-click a card to edit it.");
    }

    // ---- showing -------------------------------------------------------------------------------

    private void Status(string s) => _status.Text = s;

    private void Refresh()
    {
        Title = $"{_tray.Name}{(_dirty ? " *" : "")} – Card Maker Pro {BuildInfo.Version} – An Isotope NW production";
        for (int i = 0; i < Tray.SlotCount; i++)
        {
            var card = _tray.Slots[i];
            var b = _slots[i];
            bool on = i == _selected;
            b.BorderBrush = on ? Ui.Amber : card is null ? Ui.Brush("#3A3F55") : Ui.Brush("#000000");
            b.Background = card is null ? Ui.Brush("#171924") : Ui.Black;
            var number = new Border { Background = on ? Ui.Amber : Ui.Brush("#C0101118"), CornerRadius = new CornerRadius(0, 0, 8, 0), Padding = new Thickness(9, 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = Ui.Text($"{i + 1}", 15, on ? Ui.Black : Ui.White, bold: true) };
            var g = new Grid { Background = Brushes.Transparent };
            if (card is null)
                g.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Children = { new TextBlock { Text = "＋", FontSize = 34, Foreground = Ui.Dim, HorizontalAlignment = HorizontalAlignment.Center }, new TextBlock { Text = "Empty", FontSize = 14, Foreground = Ui.Dim } } });
            else g.Children.Add(new Image { Source = PreviewOf(card), Stretch = Stretch.Uniform, Margin = new Thickness(4) });
            g.Children.Add(number);
            b.Child = g;
        }

        var c = _tray.Slots[_selected];
        _selTitle.Text = c is null ? $"Slot {_selected + 1}: empty" : $"Slot {_selected + 1}: {c.Name}";
        int same = c is null ? 0 : Same(c).Count - 1;
        _selInfo.Text = c is null ? "Add a picture or a lettering card to fill it." : same == 0 ? "The only card like this in the tray." : $"{same} more card{(same == 1 ? "" : "s")} like this in the tray.";
        _edit.IsEnabled = _remove.IsEnabled = c is not null;
        _more.Maximum = Math.Max(1, _tray.Free);
        if (_more.Value > _more.Maximum) _more.Value = _more.Maximum;
        _more.IsEnabled = _copyMore.IsEnabled = c is not null && _tray.Free > 0;
        _add.IsEnabled = _tray.Free > 0;
        _trayInfo.Text = _tray.Used == 0 ? "No cards yet." : $"{_tray.Used} card{(_tray.Used == 1 ? "" : "s")} ready, {_tray.Free} slot{(_tray.Free == 1 ? "" : "s")} free.";
        _write.IsEnabled = _tray.Used > 0 && !_busy;
    }

    private Bitmap PreviewOf(CardDesign card)
    {
        string key = CardRenderer.Key(card);
        if (_previews.TryGetValue(key, out var b)) return b;
        if (_previews.Count > 24) _previews.Clear();
        byte[] png;
        try { png = CardRenderer.Preview(card, PreviewWidth); }
        catch (InvalidDataException) { var e = card.Clone(); e.Picture = null; png = CardRenderer.Preview(e, PreviewWidth); }
        return _previews[key] = Ui.Picture(png);
    }

    private void RefreshJig()
    {
        _quietJig = true;
        _jig.ItemsSource = JigProfile.BuiltIn.Select(p => p.Name).ToList();
        _jig.SelectedIndex = Math.Max(0, JigProfile.BuiltIn.ToList().FindIndex(p => p.Id == AppState.Jigs.Current));
        _quietJig = false;
        var j = AppState.Jigs.Active;
        _jigInfo.Text = (j.Calibrated is { } when ? $"Calibrated on this machine {when.LocalDateTime:d MMM yyyy}." : "Using the built-in positions (not calibrated here).") + $" Thickness in MakeIt: {j.SurfaceHeight:0.00} mm.";
        _hint.IsVisible = j.Calibrated is null && !AppPreferences.Current.CalibrationHintSeen;
    }

    private void Select(int i) { _selected = i; Refresh(); }

    private void Changed(string status) { _dirty = true; Refresh(); Status(status); }

    private List<int> Same(CardDesign c)
    {
        string k = CardRenderer.Key(c);
        return Enumerable.Range(0, Tray.SlotCount).Where(i => _tray.Slots[i] is { } x && (ReferenceEquals(x, c) || CardRenderer.Key(x) == k)).ToList();
    }

    // ---- cards ---------------------------------------------------------------------------------

    private async Task AddPictureAsync(string? file)
    {
        if (_tray.Free == 0) { Status("All six slots are full. Remove a card first."); return; }
        file ??= await Ui.OpenFile(this, "Choose a picture for the card", Ui.Pictures, AppPreferences.Current.PictureFolder);
        if (file is null) return;
        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(file);
            using var test = PictureTuner.Decode(bytes);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { await ConfirmWindow.TellAsync(this, "Could not open the picture", e.Message); return; }
        AppPreferences.Current.PictureFolder = Path.GetDirectoryName(file); AppPreferences.Current.Save();
        await AddCardAsync(new CardDesign { Name = Path.GetFileNameWithoutExtension(file), Picture = bytes, PictureName = Path.GetFileName(file) });
    }

    private async Task AddCardAsync(CardDesign card)
    {
        if (_tray.Free == 0) { Status("All six slots are full. Remove a card first."); return; }
        var w = new EditorWindow(card, _tray.Free, 1, isNew: true);
        if (!await w.ShowDialog<bool>(this)) return;
        var used = new List<int>();
        // The selected slot first when it is free, then the other free ones in order.
        if (_tray.Slots[_selected] is null) { _tray.Slots[_selected] = w.Design.Clone(); used.Add(_selected); }
        used.AddRange(_tray.Fill(w.Design, w.Count - used.Count));
        _selected = used[0];
        Changed($"Added to slot{(used.Count == 1 ? "" : "s")} {string.Join(", ", used.Select(i => i + 1))}.");
    }

    private async Task EditAsync()
    {
        if (_tray.Slots[_selected] is not { } card) return;
        var same = Same(card);
        var w = new EditorWindow(card.Clone(), 0, same.Count, isNew: false);
        if (!await w.ShowDialog<bool>(this)) return;
        foreach (int i in w.ChangeAll ? same : [_selected]) _tray.Slots[i] = w.Design.Clone();
        Changed(w.ChangeAll && same.Count > 1 ? $"Changed {same.Count} cards." : $"Changed slot {_selected + 1}.");
    }

    private void AddCopies()
    {
        if (_tray.Slots[_selected] is not { } card || _tray.Free == 0) return;
        var used = _tray.Fill(card, (int)(_more.Value ?? 1));
        Changed($"Added {used.Count} more in slot{(used.Count == 1 ? "" : "s")} {string.Join(", ", used.Select(i => i + 1))}.");
    }

    private void Remove()
    {
        if (_tray.Slots[_selected] is null) return;
        _tray.Slots[_selected] = null;
        Changed($"Slot {_selected + 1} is free.");
    }

    private void OnKey(object? s, KeyEventArgs e)
    {
        if (e.Source is TextBox) return;
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);
        switch (e.Key)
        {
            case Key.Delete or Key.Back: Remove(); break;
            case Key.S when ctrl: _ = SaveAsync(false); break;
            case Key.O when ctrl: _ = OpenAsync(); break;
            case Key.N when ctrl: _ = NewAsync(); break;
            default: return;
        }
        e.Handled = true;
    }

    // ---- files ---------------------------------------------------------------------------------

    private async Task<bool> MayDiscardAsync() => !_dirty || _tray.Used == 0 ||
        await ConfirmWindow.AskAsync(this, "Unsaved tray", $"“{_tray.Name}” has changes that are not saved as a tray. Carry on and lose them?", "Lose the changes");

    private async Task NewAsync()
    {
        if (!await MayDiscardAsync()) return;
        _tray = new(); _path = null; _dirty = false; _selected = 0;
        Refresh(); Status("New tray.");
    }

    /// <summary>A tray the operating system asks this running copy to open.</summary>
    internal async Task OpenFromSystemAsync(string file) { if (await MayDiscardAsync()) Open(file); }

    private async Task OpenAsync(string? folder = null)
    {
        if (!await MayDiscardAsync()) return;
        if (await Ui.OpenFile(this, "Open a tray", Ui.Trays, folder ?? AppPreferences.Current.TrayFolder) is { } f) Open(f);
    }

    private void Open(string file)
    {
        try
        {
            _tray = Tray.Load(file); _tray.Name = Path.GetFileNameWithoutExtension(file);
            _path = file; _dirty = false; _selected = 0;
            // An example is somewhere to start, not where the user's own trays go.
            if (AppState.ExamplesFolder() is not { } ex || !Path.GetFullPath(file).StartsWith(ex + Path.DirectorySeparatorChar)) { AppPreferences.Current.TrayFolder = Path.GetDirectoryName(file); AppPreferences.Current.Save(); }
            Refresh(); Status($"Opened {Path.GetFileName(file)}.");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
        { Status($"Could not open {Path.GetFileName(file)}: {(e is System.Text.Json.JsonException ? "it is not a card tray, or it is damaged." : e.Message)}"); }
    }

    private async Task SaveAsync(bool ask)
    {
        string? f = ask ? null : _path;
        f ??= await Ui.SaveFile(this, "Save the tray", Ui.Trays, _tray.Name, AppPreferences.Current.TrayFolder);
        if (f is null) return;
        try
        {
            _tray.Name = Path.GetFileNameWithoutExtension(f);
            await Task.Run(() => _tray.Save(f));
            _path = f; _dirty = false;
            AppPreferences.Current.TrayFolder = Path.GetDirectoryName(f); AppPreferences.Current.Save();
            Refresh(); Status($"Saved {Path.GetFileName(f)}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await ConfirmWindow.TellAsync(this, "Could not save", e.Message); }
    }

    private async Task WriteAsync()
    {
        if (_busy || _tray.Used == 0) return;
        var warnings = Enumerable.Range(0, Tray.SlotCount).Where(i => _tray.Slots[i] is not null)
            .GroupBy(i => CardRenderer.Key(_tray.Slots[i]!))
            .SelectMany(g => CardCheck.Warnings(_tray.Slots[g.First()]!).Select(w => $"Slot{(g.Count() == 1 ? "" : "s")} {string.Join(", ", g.Select(i => i + 1))}: {w}")).ToList();
        if (warnings.Count > 0 && !await ConfirmWindow.AskAsync(this, "Before you engrave", string.Join("\n\n", warnings.Take(8)), "Write it anyway")) return;
        string name = _tray.Name == "Untitled" ? _tray.Slots.First(s => s is not null)!.Name + $" - {_tray.Used} up" : _tray.Name;
        string? f = await Ui.SaveFile(this, "Write the MakeIt file", Ui.MakeItFiles, name, AppPreferences.Current.ExportFolder);
        if (f is null) return;
        _busy = true; Refresh();
        try
        {
            // Work on a copy, so the tray can be edited while the file is being made.
            var copy = new Tray { Name = Path.GetFileNameWithoutExtension(f), Slots = _tray.Slots.Select(s => s?.Clone()).ToArray() };
            var jig = AppState.Jigs.Active;
            var progress = new Progress<string>(Status);
            var r = await Task.Run(() =>
            {
                var made = MakeItProject.WriteTray(copy, jig, DateTimeOffset.Now, progress);
                File.WriteAllText(f + ".tmp", made.Json);
                File.Move(f + ".tmp", f, overwrite: true);
                return made;
            });
            AppPreferences.Current.ExportFolder = Path.GetDirectoryName(f); AppPreferences.Current.Save();
            Status($"Wrote {Path.GetFileName(f)}: {r.Cards} card{(r.Cards == 1 ? "" : "s")}.");
            await new WrittenWindow(f, r.Cards, r.Minutes, jig).ShowDialog(this);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { await ConfirmWindow.TellAsync(this, "Could not write the file", e.Message); }
        finally { _busy = false; Refresh(); }
    }

    // ---- jig -----------------------------------------------------------------------------------

    private void TrySaveJigs() { try { AppState.SaveJigs(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Status("Could not save the jig settings: " + e.Message); } }

    private async Task CalibrateAsync()
    {
        await new CalibrationWindow().ShowDialog(this);
        RefreshJig();
    }

    private async Task SaveJigFilesAsync()
    {
        if (await Ui.PickFolder(this, "Where should the jig files go?", AppPreferences.Current.ExportFolder) is not { } folder) return;
        try
        {
            string to = Path.Combine(folder, "Card Maker Pro Jig");
            Directory.CreateDirectory(to);
            foreach (var (name, bytes) in AppState.Assets("Jig.")) await File.WriteAllBytesAsync(Path.Combine(to, name), bytes);
            Status($"Saved the jig files in {to}.");
            await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(to));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await ConfirmWindow.TellAsync(this, "Could not save the jig files", e.Message); }
    }
}
