using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;

namespace CardMakerPro.Views;

/// <summary>Small builders, so windows read as a list of what is in them. Every control that does
/// something takes a tooltip: the program explains itself on hover.</summary>
internal static class Ui
{
    public static readonly Color Accent = Color.Parse("#7C4DFF"), Back = Color.Parse("#12131B");
    public static readonly IBrush Amber = Brush("#F2A33A"), Dim = Brush("#9296AB"), Head = Brush("#B9A6FF"), Panel = Brush("#1A1C27"), Line = Brush("#2C2F3F"),
                                  Good = Brush("#8BD6A0"), Bad = Brush("#F2A096"), White = Brush("#F1F2F7"), Black = Brush("#050507");

    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));

    public static IEnumerable<Style> Styles()
    {
        Style S(Func<Selector?, Selector> sel, params (AvaloniaProperty P, object? V)[] set)
        {
            var s = new Style(sel);
            foreach (var (p, v) in set) s.Setters.Add(new Setter(p, v));
            return s;
        }
        yield return S(x => x.OfType<Button>().Class("link"), (Avalonia.Controls.Button.BackgroundProperty, Brushes.Transparent), (Avalonia.Controls.Button.BorderThicknessProperty, new Thickness(0)),
            (Avalonia.Controls.Button.PaddingProperty, new Thickness(6, 2)), (Avalonia.Controls.Button.FontSizeProperty, 12.0), (Avalonia.Controls.Button.ForegroundProperty, Head), (InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)));
        yield return S(x => x.OfType<Button>().Class("link").Class(":pointerover").Template().OfType<ContentPresenter>(),
            (ContentPresenter.BackgroundProperty, Brush("#262A3B")), (ContentPresenter.ForegroundProperty, White));
        yield return S(x => x.OfType<TabItem>(), (Avalonia.Controls.TabItem.FontSizeProperty, 15.0), (Avalonia.Controls.TabItem.MinHeightProperty, 36.0));
        yield return S(x => x.OfType<NumericUpDown>(), (Avalonia.Controls.NumericUpDown.MinHeightProperty, 30.0), (Avalonia.Controls.NumericUpDown.FontSizeProperty, 13.0), (Avalonia.Controls.NumericUpDown.PaddingProperty, new Thickness(7, 5, 0, 4)));
        yield return S(x => x.OfType<ButtonSpinner>().Template().OfType<RepeatButton>(), (Layoutable.MinWidthProperty, 25.0), (Layoutable.WidthProperty, 25.0), (Avalonia.Controls.Primitives.TemplatedControl.PaddingProperty, new Thickness(5, 0)));
        yield return S(x => x.OfType<TextBox>(), (Avalonia.Controls.TextBox.MinHeightProperty, 30.0), (Avalonia.Controls.TextBox.FontSizeProperty, 13.0));
        yield return S(x => x.OfType<ComboBox>(), (Avalonia.Controls.ComboBox.MinHeightProperty, 30.0), (Avalonia.Controls.ComboBox.FontSizeProperty, 13.0));
        yield return S(x => x.OfType<CheckBox>(), (Avalonia.Controls.CheckBox.FontSizeProperty, 13.0));
        yield return S(x => x.OfType<Button>(), (Avalonia.Controls.Button.FontSizeProperty, 13.0));
    }

    public static T Tip<T>(this T c, string tip) where T : Control { ToolTip.SetTip(c, new TextBlock { Text = tip, TextWrapping = TextWrapping.Wrap, MaxWidth = 340, FontSize = 12.5 }); return c; }
    public static T At<T>(this T c, int row, int col, int rowSpan = 1, int colSpan = 1) where T : Control { Grid.SetRow(c, row); Grid.SetColumn(c, col); Grid.SetRowSpan(c, rowSpan); Grid.SetColumnSpan(c, colSpan); return c; }
    public static T DockTo<T>(this T c, Dock d) where T : Control { DockPanel.SetDock(c, d); return c; }
    public static T Space<T>(this T c, double l, double t = 0, double r = 0, double b = 0) where T : Control { c.Margin = new Thickness(l, t, r, b); return c; }

    public static Button Button(string text, string tip, Action click, bool accent = false, bool link = false)
    {
        var b = new Button { Content = text }.Tip(tip);
        if (accent) b.Classes.Add("accent");
        if (link) b.Classes.Add("link");
        b.Click += (_, _) => click();
        return b;
    }

    public static TextBlock Text(string s, double size = 13, IBrush? color = null, bool bold = false) => new()
    { Text = s, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, Foreground = color ?? White, LineHeight = size * 1.4 };

    public static TextBlock Heading(string s) => Text(s, 14, Head, bold: true);
    public static TextBlock Hint(string s) => Text(s, 12, Dim);

    public static StackPanel Row(params Control[] c) => Fill(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }, c);
    public static StackPanel Column(double spacing, params Control[] c) => Fill(new StackPanel { Spacing = spacing }, c);
    private static StackPanel Fill(StackPanel p, Control[] c) { foreach (var x in c) { if (p.Orientation == Orientation.Horizontal) x.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(x); } return p; }

    public static Border Card(Control content) => new() { Background = Panel, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 12), Child = content };

    public static Bitmap Picture(byte[] file) => new(new MemoryStream(file));

    /// <summary>A labelled number box bound to a value.</summary>
    public static (Control Box, Action Refresh) Number(string label, string tip, double min, double max, double step, string format, Func<double> get, Action<double> set, double width = 112)
    {
        bool quiet = false;
        var n = new NumericUpDown { Minimum = (decimal)min, Maximum = (decimal)max, Increment = (decimal)step, FormatString = format, Width = width, ClipValueToMinMax = true, HorizontalAlignment = HorizontalAlignment.Left }.Tip(tip);
        void Refresh() { quiet = true; n.Value = Math.Round((decimal)get(), 3); quiet = false; }
        Refresh();
        n.ValueChanged += (_, _) => { if (!quiet && n.Value is { } v) set((double)v); };
        return (Column(2, Text(label, 11.5, Dim), n), Refresh);
    }

    /// <summary>A labelled slider with its value shown; double-click the label to go back to the default.</summary>
    public static (Control Box, Action Refresh) Slider(string label, string tip, double min, double max, double normal, Func<double> get, Action<double> set, Func<double, string>? show = null)
    {
        show ??= v => $"{v * 100:0}";
        bool quiet = false;
        var value = Text("", 12, Dim); value.HorizontalAlignment = HorizontalAlignment.Right;
        var name = Text(label, 12.5);
        var s = new Slider { Minimum = min, Maximum = max, SmallChange = (max - min) / 100, LargeChange = (max - min) / 10, Margin = new Thickness(0, -8, 0, -10) }.Tip(tip + " Double-click the name to go back to the usual setting.");
        void Refresh() { quiet = true; s.Value = get(); value.Text = show(get()); quiet = false; }
        Refresh();
        s.ValueChanged += (_, _) => { value.Text = show(s.Value); if (!quiet) set(s.Value); };
        name.DoubleTapped += (_, _) => s.Value = normal;
        name.Tip("Double-click to go back to the usual setting.");
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { name, value.At(0, 1) } };
        return (Column(0, head, s), Refresh);
    }

    public static (CheckBox Box, Action Refresh) Check(string label, string tip, Func<bool> get, Action<bool> set)
    {
        bool quiet = false;
        var c = new CheckBox { Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap }, MinHeight = 26 }.Tip(tip);
        void Refresh() { quiet = true; c.IsChecked = get(); quiet = false; }
        Refresh();
        c.IsCheckedChanged += (_, _) => { if (!quiet) set(c.IsChecked == true); };
        return (c, Refresh);
    }

    // ---- files ---------------------------------------------------------------------------------

    public static readonly FilePickerFileType Pictures = new("Pictures") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp", "*.gif"], AppleUniformTypeIdentifiers = ["public.image"], MimeTypes = ["image/*"] };
    public static readonly FilePickerFileType Trays = new("Card Maker Pro trays") { Patterns = ["*" + Tray.Extension], AppleUniformTypeIdentifiers = ["public.data"] };
    public static readonly FilePickerFileType MakeItFiles = new("MakeIt projects") { Patterns = ["*.wws"], AppleUniformTypeIdentifiers = ["public.data"] };
    public static readonly FilePickerFileType JsonFiles = new("MakeIt materials") { Patterns = ["*.json"], AppleUniformTypeIdentifiers = ["public.json"] };

    private static async Task<IStorageFolder?> Folder(TopLevel w, string? path)
    {
        try { return path is not null && Directory.Exists(path) ? await w.StorageProvider.TryGetFolderFromPathAsync(path) : null; } catch (Exception) { return null; }
    }

    public static async Task<string?> OpenFile(TopLevel w, string title, FilePickerFileType type, string? folder)
    {
        var f = await w.StorageProvider.OpenFilePickerAsync(new() { Title = title, AllowMultiple = false, FileTypeFilter = [type], SuggestedStartLocation = await Folder(w, folder) });
        return f.Count > 0 ? f[0].TryGetLocalPath() : null;
    }

    public static async Task<string?> SaveFile(TopLevel w, string title, FilePickerFileType type, string name, string? folder)
    {
        string ext = type.Patterns![0][1..];
        var f = await w.StorageProvider.SaveFilePickerAsync(new() { Title = title, SuggestedFileName = Clean(name) + ext, DefaultExtension = ext[1..], FileTypeChoices = [type], ShowOverwritePrompt = true, SuggestedStartLocation = await Folder(w, folder) });
        string? p = f?.TryGetLocalPath();
        return p is null ? null : p.EndsWith(ext, StringComparison.OrdinalIgnoreCase) ? p : p + ext;
    }

    public static async Task<string?> PickFolder(TopLevel w, string title, string? folder)
    {
        var f = await w.StorageProvider.OpenFolderPickerAsync(new() { Title = title, SuggestedStartLocation = await Folder(w, folder) });
        return f.Count > 0 ? f[0].TryGetLocalPath() : null;
    }

    public static string Clean(string name)
    {
        var bad = "\\/:*?\"<>|".ToCharArray();
        name = new string(name.Select(c => bad.Contains(c) || char.IsControl(c) ? ' ' : c).ToArray()).Trim(' ', '.');
        return name.Length == 0 ? "Untitled" : name;
    }

    public static WindowIcon Icon => new(new MemoryStream(AppState.Asset("Assets.icon-256.png")));
}
