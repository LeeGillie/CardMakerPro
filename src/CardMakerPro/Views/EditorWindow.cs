using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CardMakerPro.Imaging;
using CardMakerPro.Lettering;
using SkiaSharp;

namespace CardMakerPro.Views;

/// <summary>One card: its picture, lettering and QR code, with a live preview of the finished card.
/// Things are dragged on the preview; the tab that is open says what a drag moves.</summary>
public sealed class EditorWindow : Window
{
    private const double ViewW = 756, ViewH = ViewW / CardSpec.Aspect, Px = ViewW / CardSpec.ArtWidth;

    public CardDesign Design { get; }
    /// <summary>How many slots a new card should fill.</summary>
    public int Count { get; private set; }
    /// <summary>For a card with copies in the tray: change them all.</summary>
    public bool ChangeAll { get; private set; } = true;
    public int StartTab { get; init; }

    private readonly SKBitmap? _picture;
    private readonly Image _view = new() { Width = ViewW, Height = ViewH, Stretch = Stretch.Fill };
    private readonly Canvas _marks = new() { Width = ViewW, Height = ViewH, Background = Brushes.Transparent, ClipToBounds = true };
    private readonly TextBlock _warnings = Ui.Text("", 12.5, Ui.Amber);
    private readonly TabControl _tabs = new() { Padding = new Thickness(0) };
    private readonly ComboBox _kind = new() { ItemsSource = new[] { "Finished card", "Original picture", "Without the tone curve", "As MakeIt shows it (reversed)" }, SelectedIndex = 0, Width = 240 };
    private readonly List<Action> _refresh = [];
    private readonly StackPanel _rows = new() { Spacing = 4 };
    private readonly ContentControl _itemBox = new();
    private readonly TextBlock _qrInfo = Ui.Hint("");
    private int _item = -1;
    private bool _drawing, _again, _drag, _closed;
    private Point _from;
    private (double X, double Y) _start;

    /// <param name="design">The card to edit (changed in place; pass a copy).</param>
    /// <param name="free">Free slots a new card may fill.</param>
    /// <param name="same">For an existing card: how many like it the tray holds.</param>
    /// <param name="isNew">Offer "how many" instead of "change them all".</param>
    public EditorWindow(CardDesign design, int free, int same, bool isNew)
    {
        Design = design; Count = 1;
        Title = $"{design.Name} – card editor – Card Maker Pro";
        Icon = Ui.Icon;
        Width = 1230; Height = 800; MinWidth = 1000; MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        if (design.Picture is { } p) try { _picture = PictureTuner.Decode(p); } catch (InvalidDataException) { }

        // ---- preview
        _marks.PointerPressed += OnPress; _marks.PointerMoved += OnMove;
        _marks.PointerReleased += (_, e) => { _drag = false; e.Pointer.Capture(null); };
        _marks.PointerWheelChanged += (_, e) =>
        {
            if (_tabs.SelectedIndex != 0 || _picture is null) return;
            Design.Image.Zoom = Math.Clamp(Design.Image.Zoom * Math.Pow(1.08, e.Delta.Y), 1, 8); Changed(); e.Handled = true;
        };
        _marks.Tip("Drag to move: the picture on the Picture tab, a line of lettering on the Lettering tab, the code on the QR tab. The mouse wheel zooms the picture.");
        _kind.Tip("Finished card is what to expect on the metal. The others show the picture before tuning, what the tone curve prevents, and how the same card looks in MakeIt, which draws the burned parts dark.");
        var says = Ui.Hint("");
        void Say() => says.Text = _kind.SelectedIndex switch
        {
            1 => "The picture before any tuning.",
            2 => "Washed out: what would come off the laser without the tone curve.",
            3 => "MakeIt draws burned parts dark, so a correct card looks like a negative there. This is normal.",
            _ => "What you will hold in your hand: light parts are engraved, black is bare card.",
        };
        _kind.SelectionChanged += (_, _) => { Say(); Draw(); };
        Say();
        var guides = new CheckBox { Content = "Show the 5% margin", IsChecked = true }.Tip("Keep faces and other important detail inside the dashed line.");
        guides.IsCheckedChanged += (_, _) => { _guides = guides.IsChecked == true; Marks(); };

        // The card's own edge shows round the art, as it will in the hand.
        double rim = (CardSpec.CardWidth - CardSpec.ArtWidth) / 2 * Px;
        var card = new Border { Background = Ui.Black, CornerRadius = new CornerRadius(3 * Px), Padding = new Thickness(rim), Child = new Panel { Children = { _view, _marks } }, HorizontalAlignment = HorizontalAlignment.Center };
        var left = new DockPanel { Margin = new Thickness(18, 14, 8, 14) };
        left.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 10), Children = { guides.DockTo(Dock.Right), Ui.Row(Ui.Text("Show"), _kind) } }.DockTo(Dock.Top));
        left.Children.Add(says.Space(0, 0, 0, 8).DockTo(Dock.Top));
        left.Children.Add(new ScrollViewer { MaxHeight = 90, Content = _warnings, Margin = new Thickness(0, 10, 0, 0) }.DockTo(Dock.Bottom));
        left.Children.Add(new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, VerticalAlignment = VerticalAlignment.Top, Child = card });

        // ---- tabs
        ScrollViewer Page(Control c) => new() { Content = c.Space(2, 10, 16, 10), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        _tabs.Items.Add(new TabItem { Header = "Picture", Content = Page(PictureTab()) });
        _tabs.Items.Add(new TabItem { Header = "Lettering", Content = Page(LetteringTab()) });
        _tabs.Items.Add(new TabItem { Header = "QR code", Content = Page(QrTab()) });
        _tabs.SelectionChanged += (_, e) => { if (ReferenceEquals(e.Source, _tabs)) Marks(); };

        // ---- name and buttons
        var name = new TextBox { Text = design.Name, Width = 230 }.Tip("What to call this card in the tray and in MakeIt's layer list. It is not engraved.");
        name.TextChanged += (_, _) => Design.Name = string.IsNullOrWhiteSpace(name.Text) ? "Card" : name.Text.Trim();
        var bottom = new DockPanel { Margin = new Thickness(18, 10) };
        var right = Ui.Row();
        if (isNew)
        {
            var n = new NumericUpDown { Minimum = 1, Maximum = Math.Max(1, free), Value = 1, Increment = 1, FormatString = "0", Width = 104 }.Tip($"How many slots to fill with this card. {free} free. You can add more later.");
            n.ValueChanged += (_, _) => Count = (int)(n.Value ?? 1);
            right.Children.Add(Ui.Text("Slots to fill")); right.Children.Add(n);
        }
        else if (same > 1)
            right.Children.Add(Ui.Check($"Change all {same} cards like this", "Off: only the slot you opened changes.", () => ChangeAll, v => ChangeAll = v).Box);
        right.Children.Add(Ui.Button("Cancel", "Close without changing anything.", () => Close(false)));
        right.Children.Add(Ui.Button(isNew ? "Add to tray" : "Save changes", isNew ? "Put the card in the tray." : "Keep these changes.", () => Close(true), accent: true));
        foreach (Control c in right.Children) c.VerticalAlignment = VerticalAlignment.Center;
        bottom.Children.Add(right.DockTo(Dock.Right));
        bottom.Children.Add(Ui.Row(Ui.Text("Card name"), name));

        var root = new DockPanel();
        root.Children.Add(new Border { BorderBrush = Ui.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = bottom }.DockTo(Dock.Bottom));
        root.Children.Add(new Border { Width = 408, Margin = new Thickness(8, 6, 10, 0), Child = _tabs }.DockTo(Dock.Right));
        root.Children.Add(left);
        Content = root;

        Closed += (_, _) => { _closed = true; if (!_drawing) _picture?.Dispose(); };
        KeyDown += OnKey;
        Opened += (_, _) => { _tabs.SelectedIndex = StartTab; if (StartTab == 1 && Design.Items.Count > 0) Pick(0); };
        if (Design.Items.Count > 0) _item = 0;
        Rows(); Changed();
    }

    private bool _guides = true;

    // ---- tabs ----------------------------------------------------------------------------------

    private Control Bind((Control Box, Action Refresh) x) { _refresh.Add(x.Refresh); return x.Box; }
    private Control Bind((CheckBox Box, Action Refresh) x) { _refresh.Add(x.Refresh); return x.Box; }

    private Control PictureTab()
    {
        if (_picture is null)
            return Ui.Text(Design.Picture is null ? "This card has no picture, only lettering." : "This card's picture could not be read.", 13, Ui.Dim);
        var i = Design.Image;
        var reset = Ui.Button("Reset the picture settings", "Go back to the usual settings and the whole picture.", () => { var n = new ImageSettings(); i.Zoom = n.Zoom; i.PanX = i.PanY = 0; i.AutoLevels = n.AutoLevels; i.Brightness = n.Brightness; i.Contrast = n.Contrast; i.Clarity = n.Clarity; i.Sharpen = n.Sharpen; i.CleanBlacks = n.CleanBlacks; i.Negative = n.Negative; i.ToneCurve = n.ToneCurve; Changed(); });
        return Ui.Column(12,
            Ui.Hint($"{Design.PictureName ?? "Picture"}: {_picture.Width} × {_picture.Height} pixels. Cards use an 8:5 crop. Drag the picture to choose which part, and use the wheel to zoom."),
            Bind(Ui.Slider("Zoom", "Crop closer in.", 1, 4, 1, () => i.Zoom, v => { i.Zoom = v; Changed(); }, v => $"{v:0.00}×")),
            Bind(Ui.Check("Auto levels", "Stretches the picture so its darkest parts are black and its brightest are white. Best left on.", () => i.AutoLevels, v => { i.AutoLevels = v; Changed(); })),
            Bind(Ui.Slider("Brightness", "Lightens or darkens the middle tones; black and white stay put.", -1, 1, 0, () => i.Brightness, v => { i.Brightness = v; Changed(); })),
            Bind(Ui.Slider("Contrast", "Pushes light and dark further apart, or closer together.", -1, 1, 0, () => i.Contrast, v => { i.Contrast = v; Changed(); })),
            Bind(Ui.Slider("Clarity", "Brings out texture such as feathers, rock and cloth.", 0, 1, .15, () => i.Clarity, v => { i.Clarity = v; Changed(); })),
            Bind(Ui.Slider("Sharpness", "Crisper edges. Too much looks gritty.", 0, 1, .3, () => i.Sharpen, v => { i.Sharpen = v; Changed(); })),
            Bind(Ui.Slider("Clean blacks", "Leaves everything darker than this as untouched black card, so backgrounds stay deep.", 0, .2, .03, () => i.CleanBlacks, v => { i.CleanBlacks = v; Changed(); }, v => $"{v * 100:0} %")),
            Bind(Ui.Check("Tone curve for UV on black anodized aluminum", "The measured correction that stops pictures washing out. Turn it off only to compare.", () => i.ToneCurve, v => { i.ToneCurve = v; Changed(); })),
            Ui.Column(2,
                Bind(Ui.Check("My picture is black on white (swap light and dark)", "Only for line art, logos or scans drawn dark on a white background. Photos and art made with our prompt never need it.", () => i.Negative, v => { i.Negative = v; Changed(); })),
                Ui.Hint("Leave this off for photos. Do not use it because the picture looks reversed in MakeIt: MakeIt always shows it that way, and the card comes out like the preview here.").Space(28)),
            reset);
    }

    private Control LetteringTab()
    {
        var own = AppState.LoadLayouts();
        var layouts = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, PlaceholderText = "Choose a layout" }.Tip("Ready-made arrangements of lettering. Wording you have already typed is kept where the fields match.");
        void Fill() => layouts.ItemsSource = CardTemplate.BuiltIn.Concat(own).Select(t => t.Name).ToList();
        Fill();
        var use = Ui.Button("Use", "Replace this card's lettering with the chosen layout.", () =>
        {
            if (layouts.SelectedIndex < 0) return;
            CardTemplate.BuiltIn.Concat(own).ElementAt(layouts.SelectedIndex).ApplyTo(Design);
            _item = Design.Items.Count > 0 ? 0 : -1; Rows(); Changed();
        });
        var saveName = new TextBox { Watermark = "Name for this layout" }.Tip("Save this card's arrangement, wording included, to use on other cards.");
        var save = Ui.Button("Save layout", "Keep this arrangement in the list above.", () =>
        {
            if (string.IsNullOrWhiteSpace(saveName.Text)) return;
            try { AppState.SaveLayout(CardTemplate.From(saveName.Text.Trim(), Design)); own = AppState.LoadLayouts(); Fill(); saveName.Text = ""; saveName.Watermark = "Saved"; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { saveName.Watermark = "Could not save: " + e.Message; saveName.Text = ""; }
        });

        var p = Design.Panel;
        var panelNumbers = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        foreach (var c in new[]
                 {
                     Bind(Ui.Number("Left", "Left edge of the clear area, mm from the art's left edge.", 0, 84, .5, "0.0", () => p.X, v => { p.X = v; Changed(); })),
                     Bind(Ui.Number("Top", "Top edge of the clear area, mm.", 0, 52, .5, "0.0", () => p.Y, v => { p.Y = v; Changed(); })),
                     Bind(Ui.Number("Fade", "How softly the picture fades out around the area, mm.", 0, 15, .5, "0.0", () => p.Feather, v => { p.Feather = v; Changed(); })),
                     Bind(Ui.Number("Width", "Width of the clear area, mm.", 1, 84, .5, "0.0", () => p.Width, v => { p.Width = v; Changed(); })),
                     Bind(Ui.Number("Height", "Height of the clear area, mm.", 1, 52.5, .5, "0.0", () => p.Height, v => { p.Height = v; Changed(); })),
                 }) panelNumbers.Children.Add(c);

        return Ui.Column(10,
            new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Children = { layouts, use.At(0, 1) } },
            Ui.Heading("Lines on this card"), _rows,
            Ui.Row(Ui.Button("＋ Text", "Add a line of lettering under the selected one.", () => AddItem(false)), Ui.Button("＋ Rule", "Add a thin line.", () => AddItem(true)),
                   Ui.Button("Remove all", "Take all the lettering off this card.", () => { Design.Items.Clear(); Design.Panel.Enabled = false; _item = -1; Rows(); Changed(); })),
            _itemBox,
            Bind(Ui.Check("Clear area behind the lettering", "Fades the picture to black behind the lettering so it reads clearly.", () => p.Enabled, v => { p.Enabled = v; Changed(); })),
            panelNumbers,
            new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Children = { saveName, save.At(0, 1) } });
    }

    private Control QrTab()
    {
        var q = Design.Qr;
        var content = new TextBox { Text = q.Content, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 74, Watermark = "https://example.com" }.Tip("What a phone shows or opens when it scans the code. A short web address makes the easiest code to scan.");
        content.TextChanged += (_, _) => { q.Content = content.Text ?? ""; if (!q.Enabled && q.Content.Trim().Length > 0) q.Enabled = true; Changed(); };
        _refresh.Add(() => { if (content.Text != q.Content) content.Text = q.Content; });
        return Ui.Column(12,
            Bind(Ui.Check("Put a QR code on this card", "Burns the bright parts and leaves the dark squares as black card.", () => q.Enabled, v => { q.Enabled = v; Changed(); })),
            Ui.Text("What it holds"), content,
            Ui.Row(Bind(Ui.Number("Left", "Left edge, mm.", 0, 80, .5, "0.0", () => q.X, v => { q.X = v; Changed(); })),
                   Bind(Ui.Number("Top", "Top edge, mm.", 0, 50, .5, "0.0", () => q.Y, v => { q.Y = v; Changed(); })),
                   Bind(Ui.Number("Size", "Width and height with its bright border, mm. The code is trimmed to whole laser dots, so it may come out slightly smaller.", 6, 52, .5, "0.0", () => q.Size, v => { q.Size = v; Changed(); }))),
            _qrInfo,
            Ui.Hint("Scan the first finished card with your phone before making more."));
    }

    // ---- lettering rows ------------------------------------------------------------------------

    private void Rows()
    {
        _rows.Children.Clear();
        if (Design.Items.Count == 0) _rows.Children.Add(Ui.Hint("No lettering. Choose a layout above, or add a line."));
        for (int n = 0; n < Design.Items.Count; n++)
        {
            int k = n; var it = Design.Items[n];
            Control middle;
            if (it.Kind == ItemKind.Line) { middle = new Border { Height = 30, Background = Brushes.Transparent, Child = new Border { Height = 2, Background = Ui.Dim, Margin = new Thickness(4, 0) } }; middle.PointerPressed += (_, _) => Pick(k); }
            else
            {
                var t = new TextBox { Text = it.Text, Watermark = it.Label }.Tip($"{it.Label}. Leave it empty to leave it off the card.");
                t.TextChanged += (_, _) => { it.Text = t.Text ?? ""; Changed(); };
                t.GotFocus += (_, _) => Pick(k);
                middle = t;
            }
            var up = Ui.Button("▲", "Swap places with the line above.", () => Swap(k, -1), link: true); up.IsEnabled = k > 0;
            var x = Ui.Button("✕", "Remove this line.", () => { Design.Items.RemoveAt(k); _item = Math.Min(_item, Design.Items.Count - 1); Rows(); Changed(); }, link: true);
            var mark = new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = k == _item ? Ui.Amber : Brushes.Transparent };
            _rows.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 5, Children = { mark, middle.At(0, 1), up.At(0, 2), x.At(0, 3) } });
        }
        ItemBox();
    }

    private void Swap(int k, int by)
    {
        int j = k + by; if (j < 0 || j >= Design.Items.Count) return;
        var (a, b) = (Design.Items[k], Design.Items[j]);
        (a.Y, b.Y) = (b.Y, a.Y);                                                       // they trade places on the card too
        (Design.Items[k], Design.Items[j]) = (b, a);
        _item = j; Rows(); Changed();
    }

    private void Pick(int k)
    {
        if (_item == k && _itemBox.Content is not null) return;
        _item = k;
        for (int i = 0; i < _rows.Children.Count; i++) if (_rows.Children[i] is Grid g && g.Children[0] is Border b) b.Background = i == k ? Ui.Amber : Brushes.Transparent;
        ItemBox(); Marks();
    }

    private Action? _itemRefresh;

    private void ItemBox()
    {
        _itemRefresh = null; _itemBox.Content = null;
        if (_item < 0 || _item >= Design.Items.Count) return;
        var it = Design.Items[_item];
        var acts = new List<Action>();
        Control N((Control Box, Action Refresh) x) { acts.Add(x.Refresh); return x.Box; }
        var wrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        if (it.Kind == ItemKind.Line)
        {
            wrap.Children.Add(N(Ui.Number("Left", "Left end, mm.", 0, 84, .5, "0.0", () => it.X, v => { it.X = v; Changed(); })));
            wrap.Children.Add(N(Ui.Number("Top", "Height on the card, mm.", 0, 52, .5, "0.0", () => it.Y, v => { it.Y = v; Changed(); })));
            wrap.Children.Add(N(Ui.Number("Length", "Length, mm.", 1, 84, 1, "0.0", () => it.Length, v => { it.Length = v; Changed(); })));
            wrap.Children.Add(N(Ui.Number("Thickness", "Thickness, mm.", .05, 3, .05, "0.00", () => it.Thickness, v => { it.Thickness = v; Changed(); })));
            _itemBox.Content = Ui.Card(wrap);
        }
        else
        {
            var font = new ComboBox { ItemsSource = Fonts.Families, HorizontalAlignment = HorizontalAlignment.Stretch }.Tip("Montserrat and Cabin are built in. The rest are the fonts on this computer; the card does not need them afterwards.");
            if (!Fonts.Families.Contains(it.Font)) font.PlaceholderText = it.Font + " (not installed)";
            font.SelectedItem = it.Font;
            font.SelectionChanged += (_, _) => { if (font.SelectedItem is string f) { it.Font = f; Changed(); } };
            var align = new ComboBox { ItemsSource = new[] { "Left", "Center", "Right" }, SelectedIndex = (int)it.Align, Width = 100 }.Tip("Which part of the line stays at the X position.");
            align.SelectionChanged += (_, _) =>
            {
                using var o = TextOutliner.Build(it);                                  // keep the words where they are
                var to = (TextAlign)align.SelectedIndex;
                if (o is not null) it.X = Math.Round(to switch { TextAlign.Centre => o.Bounds.MidX, TextAlign.Right => o.Bounds.Right, _ => o.Bounds.Left }, 2);
                it.Align = to; Changed();
            };
            wrap.Children.Add(N(Ui.Number("Size", "Height of a capital letter, mm. 2 mm is comfortable for small print.", .8, 30, .1, "0.0", () => it.CapHeight, v => { it.CapHeight = v; Changed(); })));
            wrap.Children.Add(N(Ui.Number("X", "Position from the art's left edge, mm.", 0, 84, .5, "0.0", () => it.X, v => { it.X = v; Changed(); })));
            wrap.Children.Add(N(Ui.Number("Y", "The line the letters stand on, mm from the top.", 0, 52.5, .5, "0.0", () => it.Y, v => { it.Y = v; Changed(); })));
            wrap.Children.Add(N(Ui.Number("Widest", "Longer lines are made smaller to fit this width, mm. 0 means no limit.", 0, 84, 1, "0", () => it.MaxWidth, v => { it.MaxWidth = v; Changed(); })));
            wrap.Children.Add(Ui.Column(2, Ui.Text("Align", 11.5, Ui.Dim), align));
            _itemBox.Content = Ui.Card(Ui.Column(8, new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Children = { font, Ui.Check("Bold", "Use the bold weight.", () => it.Bold, v => { it.Bold = v; Changed(); }).Box.At(0, 1) } }, wrap));
        }
        _itemRefresh = () => { foreach (var a in acts) a(); };
    }

    private void AddItem(bool line)
    {
        var last = _item >= 0 && _item < Design.Items.Count ? Design.Items[_item] : null;
        CardItem n = last?.Clone() ?? new CardItem { X = 8, Y = 8, CapHeight = 2.4 };
        n.Kind = line ? ItemKind.Line : ItemKind.Text; n.Label = line ? "Line" : "Text"; n.Text = line ? "" : "New line";
        if (last is not null) n.Y = Math.Round(Math.Min(last.Y + (line ? 1.5 : Math.Max(2.4, last.Kind == ItemKind.Text ? last.CapHeight * 1.62 : 3.5)), 51.5), 2);
        if (line && last is { Align: not TextAlign.Left }) n.X = 8;
        Design.Items.Insert(_item + 1, n); _item++; Rows(); Changed();
    }

    // ---- drawing -------------------------------------------------------------------------------

    private void Changed()
    {
        foreach (var r in _refresh) r();
        _itemRefresh?.Invoke();
        if (Design.Qr.Enabled && Design.Qr.Content.Trim().Length > 0)
            try { var c = QrCode.Create(Design.Qr.Content); _qrInfo.Text = $"{c.Size} × {c.Size} squares, {CardRenderer.DotsPerModule(c, Design.Qr.Size) / (double)CardSpec.PixelsPerMm:0.00} mm each; {CardRenderer.ActualQrSize(c, Design.Qr.Size):0.0} mm across on the card."; }
            catch (ArgumentException e) { _qrInfo.Text = e.Message; }
        else _qrInfo.Text = "";
        _warnings.Text = string.Join("\n", CardCheck.Warnings(Design, _picture));
        Marks(); Draw();
    }

    /// <summary>Redraw in the background. While one is under way, only the latest change is drawn next.</summary>
    private async void Draw()
    {
        if (_drawing) { _again = true; return; }
        _drawing = true;
        try
        {
            do
            {
                _again = false;
                var d = Design.Clone(); var kind = (PreviewKind)Math.Max(0, _kind.SelectedIndex);
                byte[] png = await Task.Run(() => CardRenderer.Preview(d, (int)(ViewW * 1.5), kind, _picture));
                if (!_closed) _view.Source = Ui.Picture(png);
            } while (_again && !_closed);
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException) { _warnings.Text = "The preview could not be drawn: " + e.Message; }
        finally { _drawing = false; if (_closed) _picture?.Dispose(); }
    }

    private void Marks()
    {
        _marks.Children.Clear();
        void Box(double x, double y, double w, double h, IBrush b, bool dash)
        {
            var r = new Avalonia.Controls.Shapes.Rectangle { Width = Math.Max(1, w * Px), Height = Math.Max(1, h * Px), Stroke = b, StrokeThickness = 1.3, IsHitTestVisible = false };
            if (dash) r.StrokeDashArray = [5, 4];
            Canvas.SetLeft(r, x * Px); Canvas.SetTop(r, y * Px); _marks.Children.Add(r);
        }
        if (_guides) Box(CardSpec.ArtWidth * .05, CardSpec.ArtHeight * .05, CardSpec.ArtWidth * .9, CardSpec.ArtHeight * .9, Ui.Brush("#8060A0FF"), true);
        if (_tabs.SelectedIndex == 1 && _item >= 0 && _item < Design.Items.Count)
        {
            using var o = TextOutliner.Build(Design.Items[_item]);
            if (o is not null) Box(o.Bounds.Left - .6, o.Bounds.Top - .6, o.Bounds.Width + 1.2, o.Bounds.Height + 1.2, Ui.Amber, false);
        }
        if (_tabs.SelectedIndex == 2 && Design.Qr.Enabled) Box(Design.Qr.X - .4, Design.Qr.Y - .4, QrSide() + .8, QrSide() + .8, Ui.Amber, false);
    }

    private double QrSide() { try { return CardRenderer.ActualQrSize(QrCode.Create(Design.Qr.Content), Design.Qr.Size); } catch (ArgumentException) { return Design.Qr.Size; } }

    // ---- dragging ------------------------------------------------------------------------------

    private void OnPress(object? s, PointerPressedEventArgs e)
    {
        _from = e.GetPosition(_marks);
        double x = _from.X / Px, y = _from.Y / Px;
        if (_tabs.SelectedIndex == 1)
        {
            int hit = -1;
            for (int i = Design.Items.Count - 1; i >= 0 && hit < 0; i--)
            {
                using var o = TextOutliner.Build(Design.Items[i]);
                if (o is not null && x > o.Bounds.Left - 1 && x < o.Bounds.Right + 1 && y > o.Bounds.Top - 1 && y < o.Bounds.Bottom + 1) hit = i;
            }
            if (hit < 0) return;
            Pick(hit); _start = (Design.Items[hit].X, Design.Items[hit].Y);
        }
        else if (_tabs.SelectedIndex == 2) { if (!Design.Qr.Enabled) return; _start = (Design.Qr.X, Design.Qr.Y); }
        else { if (_picture is null) return; _start = (Design.Image.PanX, Design.Image.PanY); }
        _drag = true; e.Pointer.Capture(_marks); Focus();
    }

    private void OnMove(object? s, PointerEventArgs e)
    {
        if (!_drag) return;
        var p = e.GetPosition(_marks);
        double dx = (p.X - _from.X) / Px, dy = (p.Y - _from.Y) / Px;
        static double Snap(double v) => Math.Round(v * 10) / 10;
        switch (_tabs.SelectedIndex)
        {
            case 1 when _item >= 0:
                var it = Design.Items[_item]; it.X = Math.Clamp(Snap(_start.X + dx), 0, 84); it.Y = Math.Clamp(Snap(_start.Y + dy), 0, 52.5); break;
            case 2:
                double side = QrSide(); Design.Qr.X = Math.Clamp(Snap(_start.X + dx), 0, Math.Max(0, 84 - side)); Design.Qr.Y = Math.Clamp(Snap(_start.Y + dy), 0, Math.Max(0, 52.5 - side)); break;
            case 0 when _picture is not null:
                // The picture follows the pointer: the crop moves the other way, over the room it has.
                var c = PictureTuner.Crop(_picture.Width, _picture.Height, Design.Image);
                double roomX = (_picture.Width - c.Width) / 2, roomY = (_picture.Height - c.Height) / 2, k = c.Width / CardSpec.ArtWidth;
                if (roomX > .5) Design.Image.PanX = Math.Clamp(_start.X - dx * k / roomX, -1, 1);
                if (roomY > .5) Design.Image.PanY = Math.Clamp(_start.Y - dy * k / roomY, -1, 1);
                break;
        }
        Changed();
    }

    /// <summary>Arrow keys nudge what is selected by 0.1 mm (1 mm with Shift).</summary>
    private void OnKey(object? s, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(false); return; }
        if (e.Source is TextBox or Slider or ComboBox or NumericUpDown or TabItem) return;
        double d = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 1 : .1;
        var (dx, dy) = e.Key switch { Key.Left => (-d, 0d), Key.Right => (d, 0d), Key.Up => (0d, -d), Key.Down => (0d, d), _ => (0d, 0d) };
        if (dx == 0 && dy == 0) return;
        if (_tabs.SelectedIndex == 1 && _item >= 0 && _item < Design.Items.Count) { var it = Design.Items[_item]; it.X = Math.Round(Math.Clamp(it.X + dx, 0, 84), 2); it.Y = Math.Round(Math.Clamp(it.Y + dy, 0, 52.5), 2); }
        else if (_tabs.SelectedIndex == 2) { Design.Qr.X = Math.Round(Math.Clamp(Design.Qr.X + dx, 0, 80), 2); Design.Qr.Y = Math.Round(Math.Clamp(Design.Qr.Y + dy, 0, 50), 2); }
        else return;
        e.Handled = true; Changed();
    }
}
