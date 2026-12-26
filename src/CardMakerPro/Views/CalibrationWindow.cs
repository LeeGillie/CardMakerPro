using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using CardMakerPro.MakeIt;

namespace CardMakerPro.Views;

/// <summary>Measuring where the six cards really are, one step at a time: mount, focus, burn, measure, save.</summary>
public sealed class CalibrationWindow : Window
{
    public int StartStep { get; init; }

    private static readonly string[] Names = ["Mount the jig", "Set the focus height", "Burn the test cards", "Measure the gaps", "Save"];
    private readonly JigProfile _jig = AppState.Jigs.Active;
    private readonly ContentControl _page = new();
    private readonly StackPanel _steps = new() { Orientation = Orientation.Horizontal, Spacing = 6 };
    private readonly Button _back, _next;
    private readonly TextBlock _note = Ui.Text("", 13, Ui.Good);
    private readonly bool[] _use = [true, true, true, true, true, true];
    private readonly decimal?[,] _read = new decimal?[6, 5];
    private int _step;

    public CalibrationWindow()
    {
        Title = $"Calibrate – {_jig.Name} – Card Maker Pro";
        Icon = Ui.Icon;
        Width = 980; Height = 760; MinWidth = 820; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _back = Ui.Button("Back", "Go back a step.", () => Go(_step - 1));
        _next = Ui.Button("Next", "Go on to the next step.", Next, accent: true);
        var reset = Ui.Button("Back to the built-in positions", "Forget this machine's calibration for this jig and start from the positions the program came with.", async () =>
        {
            if (!await ConfirmWindow.AskAsync(this, "Forget the calibration?", $"This removes the positions measured for “{_jig.Name}” on this computer and goes back to the built-in ones.", "Forget it")) return;
            AppState.Jigs.Reset(_jig.Id); Save(); Close();
        }, link: true);
        reset.IsVisible = _jig.Calibrated is not null;

        var root = new DockPanel();
        root.Children.Add(new Border { Padding = new Thickness(20, 14, 20, 10), Child = _steps }.DockTo(Dock.Top));
        root.Children.Add(new Border
        {
            BorderBrush = Ui.Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(20, 10),
            Child = new DockPanel { Children = { Ui.Row(Ui.Button("Close", "Close without saving.", Close), _back, _next).DockTo(Dock.Right), Ui.Row(reset, _note) } },
        }.DockTo(Dock.Bottom));
        _page.Margin = new Thickness(20, 6, 24, 16);
        root.Children.Add(new ScrollViewer { Content = _page, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        Content = root;
        Opened += (_, _) => Go(StartStep);
        Go(0);
    }

    private void Go(int s)
    {
        _step = Math.Clamp(s, 0, 4); _note.Text = "";
        _steps.Children.Clear();
        for (int i = 0; i < Names.Length; i++)
            _steps.Children.Add(new Border { Background = i == _step ? Ui.Brush("#4A35A0") : Ui.Panel, CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 5), Child = Ui.Text($"{i + 1}  {Names[i]}", 12.5, i <= _step ? Ui.White : Ui.Dim, bold: i == _step) });
        _page.Content = _step switch { 0 => Mount(), 1 => Focus_(), 2 => Burn(), 3 => Measure(), _ => Finish() };
        _back.IsEnabled = _step > 0;
        _next.Content = _step == 4 ? "Save the calibration" : "Next";
        _next.IsEnabled = _step != 4 || Results().Any(r => r.New is not null);
    }

    private void Next()
    {
        if (_step < 4) { Go(_step + 1); return; }
        foreach (var (i, now, _) in Results()) if (now is not null) _jig.Slots[i] = now;
        if (_jig.Problems() is { Count: > 0 } p) { _note.Foreground = Ui.Bad; _note.Text = p[0]; return; }
        _jig.Calibrated = DateTimeOffset.Now;
        AppState.Jigs.Put(_jig); AppState.Jigs.Current = _jig.Id;
        AppPreferences.Current.CalibrationHintSeen = true; AppPreferences.Current.Save();
        if (Save()) Close();
    }

    private bool Save()
    {
        try { AppState.SaveJigs(); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _note.Foreground = Ui.Bad; _note.Text = "Could not save: " + e.Message; return false; }
    }

    private static Control Steps(params string[] s)
    {
        var p = new StackPanel { Spacing = 10 };
        for (int i = 0; i < s.Length; i++) p.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("30,*"), Children = { Ui.Text($"{i + 1}", 15, Ui.Amber, bold: true), Ui.Text(s[i], 14).At(0, 1) } });
        return p;
    }

    private static Control Beside(Control text, Control picture) => new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 26, Children = { text, picture.At(0, 1) } };

    // ---- pages ---------------------------------------------------------------------------------

    private Control Mount() => Beside(Ui.Column(16,
        Ui.Text("This finds where your machine really puts each card. You need six cards you can spare (both sides can be used), and something that reads tenths of a millimeter: calipers, a loupe with a scale, or a USB microscope.", 14),
        Steps(
            "Bolt the jig to the bed through its holes. Tighten the screws evenly so it lies flat.",
            "Turn it so slot 1 is the top left on MakeIt's screen. That is not always the corner nearest you: check with the camera view.",
            "Wipe out any dust, then lay a spare card in each slot.",
            "Push every card up and to the left as the screen shows it, until it touches both edges. Do it the same way every time: that is what makes the positions repeat.")), BedPicture());

    private Control Focus_()
    {
        double card = Math.Round(_jig.SurfaceHeight - 4.70, 2);
        var total = Ui.Text("", 17, Ui.Amber, bold: true);
        void Show() => total.Text = $"Thickness to type into MakeIt: {_jig.SurfaceHeight:0.00} mm";
        Show();
        var (box, _) = Ui.Number("Card thickness, mm", "Measure your card with calipers. Ours are 0.18 mm.", 0.05, 5, .01, "0.00", () => card, v => { card = v; _jig.SurfaceHeight = Math.Round(4.70 + v, 3); Show(); }, 130);
        return Ui.Column(16,
            Ui.Text("MakeIt's Thickness is the height of the card's face above the bed: 4.70 mm of jig, plus the card.", 14),
            Ui.Card(Ui.Column(10, box, total)),
            Steps(
                "In MakeIt, pick the UV laser and type that number as the Thickness. Press Refresh, and the head moves to focus.",
                "To check it by eye, lay a small flat scrap of card in the focus window (the gap in the divider between slots 3 and 4) and see that the two focus dots meet on it. Take the scrap out again afterwards.",
                "If the dots meet at another height, use that height: change the card thickness above until the total matches."),
            Ui.Text("To save typing it each time, import this material into MakeIt once (Material preview, then Import) and pick it from the list.", 13, Ui.Dim),
            Ui.Row(Ui.Button("Save the MakeIt material…", "A small file holding the card material, its thickness and the engraving settings.", async () => await WrittenWindow.SaveMaterialAsync(this, _jig, Good))));
    }

    private void Good(string s) { _note.Foreground = Ui.Good; _note.Text = s; }

    private Control Burn()
    {
        var picks = new WrapPanel { ItemSpacing = 14 };
        for (int i = 0; i < 6; i++) { int n = i; picks.Children.Add(Ui.Check($"Slot {n + 1}", "Untick a slot you do not need to measure again.", () => _use[n], v => _use[n] = v).Box); }
        var write = Ui.Button("Write the test file…", "A MakeIt project with a rectangle and a number for each ticked slot.", async () =>
        {
            var slots = Enumerable.Range(0, 6).Where(i => _use[i]).ToList();
            if (slots.Count == 0) { _note.Foreground = Ui.Bad; _note.Text = "Tick at least one slot."; return; }
            if (await Ui.SaveFile(this, "Write the calibration file", Ui.MakeItFiles, "Card Maker Pro calibration", AppPreferences.Current.ExportFolder) is not { } f) return;
            try { File.WriteAllText(f, MakeItProject.WriteCalibration(_jig, slots, DateTimeOffset.Now).Json); Good($"Wrote {System.IO.Path.GetFileName(f)}."); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _note.Foreground = Ui.Bad; _note.Text = e.Message; }
        }, accent: true);
        return Ui.Column(16,
            Ui.Text("Each card gets a rectangle, 76 × 44 mm, and its slot number. On a perfectly placed card the black margin is the same left and right, and the same top and bottom.", 14),
            Ui.Card(Ui.Column(10, picks, Ui.Row(write))),
            Steps(
                $"Open the file in MakeIt. Check the UV laser is selected and Thickness reads {_jig.SurfaceHeight:0.00}.",
                "Do not move anything on the canvas.",
                "Check all the cards are still pushed up and to the left, close the door, and press Start. It takes a minute or two.",
                "Take the cards out one at a time. The number and the words TOP LEFT show which way up each one was."));
    }

    private Control Measure()
    {
        var grid = new WrapPanel { ItemSpacing = 12, LineSpacing = 12 };
        for (int i = 0; i < 6; i++) if (_use[i]) grid.Children.Add(Reading(i));
        return Ui.Column(12,
            Beside(Ui.Column(10,
                Ui.Text("On each card, measure the black gap from the card's edge to the outside of the rectangle, in millimeters.", 14),
                Ui.Text("Left and right: halfway up. Bottom: in the middle. Top: near the left end, and again near the right end. The two top readings show whether the card sits at an angle. Leave the second one empty if you only want position.", 13, Ui.Dim)), GapPicture()),
            grid);
    }

    private static readonly string[] Labels = ["Left", "Right", "Top, left end", "Top, right end", "Bottom"];

    private Control Reading(int slot)
    {
        var say = Ui.Hint("");
        var boxes = new WrapPanel { ItemSpacing = 6, LineSpacing = 4, Width = 268 };
        void Show()
        {
            var r = Read(slot);
            string? bad = r is null ? null : Calibration.Check(r);
            say.Foreground = bad is not null ? Ui.Bad : r is null ? Ui.Dim : Ui.Good;
            if (r is null) say.Text = "Waiting for the readings.";
            else if (bad is not null) say.Text = bad;
            else { var n = Calibration.Correct(_jig.Slots[slot], r); say.Text = $"Moves {Way(n.X - _jig.Slots[slot].X, "right", "left")}, {Way(n.Y - _jig.Slots[slot].Y, "down", "up")}{(Math.Abs(n.Angle - _jig.Slots[slot].Angle) > .02 ? $", turns {n.Angle - _jig.Slots[slot].Angle:+0.00;-0.00}°" : "")}."; }
        }
        for (int k = 0; k < 5; k++)
        {
            int q = k;
            var n = new NumericUpDown { Minimum = 0, Maximum = 20, Increment = .05m, FormatString = "0.00", Value = _read[slot, q], Width = 130 }.Tip($"Card {slot + 1}: {Labels[q].ToLowerInvariant()} gap, mm.{(q == 3 ? " Optional." : "")}");
            n.ValueChanged += (_, _) => { _read[slot, q] = n.Value; Show(); };
            boxes.Children.Add(Ui.Column(1, Ui.Text(Labels[q], 11.5, Ui.Dim), n));
        }
        Show();
        return new Border { Width = 298, Child = Ui.Card(Ui.Column(6, Ui.Text($"Card {slot + 1}", 14, Ui.Amber, bold: true), boxes, say)) };
    }

    private static string Way(double v, string plus, string minus) => Math.Abs(v) < .005 ? "0.00 mm" : $"{Math.Abs(v):0.00} mm {(v > 0 ? plus : minus)}";

    private SlotReading? Read(int i) => _read[i, 0] is { } l && _read[i, 1] is { } r && _read[i, 2] is { } t && _read[i, 4] is { } b ? new((double)l, (double)r, (double)t, (double?)_read[i, 3], (double)b) : null;

    private List<(int Slot, SlotPosition? New, string Text)> Results()
    {
        var list = new List<(int, SlotPosition?, string)>();
        for (int i = 0; i < 6; i++)
        {
            var r = _use[i] ? Read(i) : null;
            if (r is null) { list.Add((i, null, "not measured, stays where it is")); continue; }
            if (Calibration.Check(r) is { } bad) { list.Add((i, null, "left out: " + bad)); continue; }
            var n = Calibration.Correct(_jig.Slots[i], r);
            list.Add((i, n, $"moves {Way(n.X - _jig.Slots[i].X, "right", "left")}, {Way(n.Y - _jig.Slots[i].Y, "down", "up")}, angle {n.Angle:0.00}°"));
        }
        return list;
    }

    private Control Finish()
    {
        var all = Results();
        var p = new StackPanel { Spacing = 8 };
        foreach (var (i, n, t) in all) p.Children.Add(Ui.Row(Ui.Text(n is null ? "–" : "✓", 15, n is null ? Ui.Dim : Ui.Good, bold: true), Ui.Text($"Slot {i + 1}: {t}", 14, n is null ? Ui.Dim : Ui.White)));
        return Ui.Column(16, Ui.Card(p),
            Ui.Text(all.Any(r => r.New is not null) ? "Save, then burn the test once more on the backs of the cards. If every gap is within about 0.2 mm of its opposite, you are done. If not, enter the new readings: each round gets closer." : "Nothing has been measured yet. Go back and enter the readings.", 14),
            Ui.Text($"Thickness for MakeIt: {_jig.SurfaceHeight:0.00} mm. It is saved with the positions.", 13, Ui.Dim));
    }

    // ---- pictures ------------------------------------------------------------------------------

    private static Control At(Canvas c, Control x, double l, double t) { Canvas.SetLeft(x, l); Canvas.SetTop(x, t); c.Children.Add(x); return x; }

    private static Control BedPicture()
    {
        const double k = 1.62;
        var c = new Canvas { Width = 207 * k, Height = 207 * k };
        At(c, new Border { Width = 207 * k, Height = 207 * k, Background = Ui.Brush("#2A3042"), CornerRadius = new CornerRadius(7) }, 0, 0);
        double[] u = [-88.98, 2.47], v = [-93.25, -27.25, 38.75];
        for (int i = 0; i < 6; i++)
        {
            double x = (103.5 + u[i % 2]) * k, y = (103.5 + v[i / 2]) * k;
            At(c, new Border { Width = 86.3 * k, Height = 54.7 * k, Background = Ui.Brush("#1A1D29") }, x, y);
            At(c, new Border { Width = 85.5 * k, Height = 54 * k, Background = Ui.Black, CornerRadius = new CornerRadius(4), BorderBrush = Ui.Brush("#444"), BorderThickness = new Thickness(1), Child = new TextBlock { Text = $"{i + 1}", FontSize = 30, Foreground = Ui.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }, x, y);
            At(c, new TextBlock { Text = "↖", FontSize = 20, Foreground = Ui.Amber }, x + 5, y + 1);
        }
        At(c, new Border { Width = 7 * k, Height = 16 * k, Background = Ui.Brush("#6E4DE0") }, (103.5 - 3.5) * k, 95.5 * k);
        foreach (int a in new[] { -99, 99 }) for (int b = -99; b <= 99; b += 33) At(c, new Ellipse { Width = 6, Height = 6, Fill = Ui.Brush("#0B0C12") }, (103.5 + a) * k - 3, (103.5 + b) * k - 3);
        return Ui.Column(6, c, Ui.Hint("As MakeIt's screen shows it. Purple: the focus window."));
    }

    private static Control GapPicture()
    {
        const double k = 3.1;
        var c = new Canvas { Width = 85.5 * k + 20, Height = 54 * k + 6 };
        At(c, new Border { Width = 85.5 * k, Height = 54 * k, Background = Ui.Black, CornerRadius = new CornerRadius(8), BorderBrush = Ui.Brush("#555"), BorderThickness = new Thickness(1) }, 0, 0);
        At(c, new Rectangle { Width = 76 * k, Height = 44 * k, Stroke = Ui.White, StrokeThickness = 2 }, 4.75 * k, 5 * k);
        void Gap(double x, double y, double w, double h, string s, double tx, double ty) { At(c, new Border { Width = w, Height = h, Background = Ui.Amber }, x, y); At(c, new TextBlock { Text = s, FontSize = 12, Foreground = Ui.Amber }, tx, ty); }
        double m = 27 * k;
        Gap(0, m, 4.75 * k, 3, "Left", 6 * k, m - 7); Gap(80.75 * k, m, 4.75 * k, 3, "Right", 69 * k, m - 7);
        Gap(8 * k, 0, 3, 5 * k, "Top, left end", 7 * k, 7 * k); Gap(77 * k, 0, 3, 5 * k, "Top, right end", 54 * k, 7 * k);
        Gap(42.75 * k, 49 * k, 3, 5 * k, "Bottom", 37 * k, 42 * k);
        return c;
    }
}
