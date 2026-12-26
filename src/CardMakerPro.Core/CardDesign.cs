using System.Text.Json;
using System.Text.Json.Serialization;

namespace CardMakerPro;

/// <summary>Sizes every card in the program shares. Positions on a card are millimetres from the
/// top left corner of the ART (not of the card), x right and y down.</summary>
public static class CardSpec
{
    public const double CardWidth = 85.5, CardHeight = 54.0;
    public const double ArtWidth = 84.0, ArtHeight = 52.5;
    public const int Dpi = 1016;
    /// <summary>One pixel per laser dot: 1016 DPI is 40 dots per millimetre.</summary>
    public const int PixelsPerMm = 40;
    public const int PixelWidth = 3360, PixelHeight = 2100;
    /// <summary>8:5.</summary>
    public const double Aspect = ArtWidth / ArtHeight;
}

/// <summary>How the picture is cropped and tuned before it is burned.</summary>
public sealed class ImageSettings
{
    /// <summary>1 = the largest 8:5 crop that fits; larger zooms in.</summary>
    public double Zoom { get; set; } = 1;
    /// <summary>-1..1: where the crop sits between the two ends of the room it has.</summary>
    public double PanX { get; set; }
    public double PanY { get; set; }
    /// <summary>Stretch the picture so its darkest parts are black and its brightest are white.</summary>
    public bool AutoLevels { get; set; } = true;
    /// <summary>-1..1</summary>
    public double Brightness { get; set; }
    /// <summary>-1..1</summary>
    public double Contrast { get; set; }
    /// <summary>0..1: local contrast over a few millimetres.</summary>
    public double Clarity { get; set; } = 0.15;
    /// <summary>0..1: edge sharpening at the scale of the laser dots.</summary>
    public double Sharpen { get; set; } = 0.3;
    /// <summary>0..0.2: anything darker than this is left as untouched black card.</summary>
    public double CleanBlacks { get; set; } = 0.03;
    /// <summary>Swap light and dark: only for a picture that is black on white. Nothing to do with MakeIt's reversed look.</summary>
    public bool Negative { get; set; }
    /// <summary>The measured correction for UV on black anodized cards. Off only for comparison.</summary>
    public bool ToneCurve { get; set; } = true;

    public ImageSettings Clone() => (ImageSettings)MemberwiseClone();
}

public enum ItemKind { Text, Line }
public enum TextAlign { Left, Centre, Right }

/// <summary>One line of lettering, or a thin rule. A card has as many as it needs.</summary>
public sealed class CardItem
{
    public ItemKind Kind { get; set; } = ItemKind.Text;
    /// <summary>What the field is for ("Name", "Phone"), shown in the editor only.</summary>
    public string Label { get; set; } = "Text";
    public string Text { get; set; } = "";
    /// <summary>A built-in font ("Montserrat", "Cabin") or an installed font family.</summary>
    public string Font { get; set; } = "Montserrat";
    public bool Bold { get; set; }
    /// <summary>Height of a capital letter, mm.</summary>
    public double CapHeight { get; set; } = 2.1;
    /// <summary>Text: the anchor on the baseline (left, centre or right, by <see cref="Align"/>). Line: its left end.</summary>
    public double X { get; set; }
    /// <summary>Text: the baseline. Line: its top.</summary>
    public double Y { get; set; }
    public TextAlign Align { get; set; }
    /// <summary>Text wider than this is made smaller to fit. 0 = no limit.</summary>
    public double MaxWidth { get; set; } = 43;
    /// <summary>Line only.</summary>
    public double Length { get; set; } = 43;
    public double Thickness { get; set; } = 0.17;

    public CardItem Clone() => (CardItem)MemberwiseClone();
}

/// <summary>A soft-edged area kept black behind the lettering so it reads clearly.</summary>
public sealed class ClearPanel
{
    public bool Enabled { get; set; }
    public double X { get; set; } = 31.5;
    public double Y { get; set; } = 8.5;
    public double Width { get; set; } = 46;
    public double Height { get; set; } = 35;
    public double Radius { get; set; } = 3;
    /// <summary>Width of the fade around the panel, mm.</summary>
    public double Feather { get; set; } = 2;

    public ClearPanel Clone() => (ClearPanel)MemberwiseClone();
}

public sealed class QrSettings
{
    public bool Enabled { get; set; }
    public string Content { get; set; } = "";
    public double X { get; set; } = 3;
    public double Y { get; set; } = 37;
    /// <summary>Side of the bright square, quiet border included, mm.</summary>
    public double Size { get; set; } = 13;

    public QrSettings Clone() => (QrSettings)MemberwiseClone();
}

/// <summary>Everything on one side of one card.</summary>
public sealed class CardDesign
{
    public string Name { get; set; } = "Card";
    /// <summary>The original picture file's bytes (PNG, JPEG, WebP ...), or null for lettering only.</summary>
    public byte[]? Picture { get; set; }
    public string? PictureName { get; set; }
    public ImageSettings Image { get; set; } = new();
    public ClearPanel Panel { get; set; } = new();
    public List<CardItem> Items { get; set; } = [];
    public QrSettings Qr { get; set; } = new();

    /// <summary>A separate copy (the picture's bytes, which are never changed, are shared).</summary>
    public CardDesign Clone() => new()
    {
        Name = Name, Picture = Picture, PictureName = PictureName, Image = Image.Clone(),
        Panel = Panel.Clone(), Items = Items.Select(i => i.Clone()).ToList(), Qr = Qr.Clone(),
    };
}

/// <summary>The lettering, panel and QR code of a card without its picture or its wording's owner:
/// saved by name and applied to another card.</summary>
public sealed class CardTemplate
{
    public string Name { get; set; } = "";
    public ClearPanel Panel { get; set; } = new();
    public List<CardItem> Items { get; set; } = [];
    public QrSettings Qr { get; set; } = new();

    public static CardTemplate From(string name, CardDesign d)
    {
        var c = d.Clone();
        return new() { Name = name, Panel = c.Panel, Items = c.Items, Qr = c.Qr };
    }

    /// <summary>Put this layout on a card. Wording already typed is kept where the labels match.</summary>
    public void ApplyTo(CardDesign d)
    {
        var typed = d.Items.Where(i => i.Kind == ItemKind.Text && i.Text.Length > 0)
                           .GroupBy(i => i.Label).ToDictionary(g => g.Key, g => g.First().Text);
        d.Panel = Panel.Clone();
        d.Items = Items.Select(i => i.Clone()).ToList();
        foreach (var i in d.Items)
            if (i.Kind == ItemKind.Text && typed.TryGetValue(i.Label, out var t)) i.Text = t;
        string content = d.Qr.Content;
        d.Qr = Qr.Clone();
        if (content.Length > 0) d.Qr.Content = content;
    }

    /// <summary>Lettering on the right, picture's subject on the left.</summary>
    public static CardTemplate BusinessRight() => Business("Business card, lettering right", 33);

    /// <summary>Lettering on the left, picture's subject on the right.</summary>
    public static CardTemplate BusinessLeft() => Business("Business card, lettering left", 8);

    private static CardTemplate Business(string name, double x)
    {
        CardItem T(string label, string text, string font, bool bold, double cap, double y) =>
            new() { Label = label, Text = text, Font = font, Bold = bold, CapHeight = cap, X = x, Y = y };
        return new()
        {
            Name = name,
            Panel = new() { Enabled = true, X = x - 1.8, Y = 8.2, Width = 46.6, Height = 35.4 },
            Items =
            [
                T("Name", "Your Name", "Montserrat", true, 3.7, 13.9),
                new() { Kind = ItemKind.Line, Label = "Line", X = x, Y = 15.4 },
                T("Title", "Title", "Montserrat", false, 2.1, 18.9),
                T("Organization", "Organization", "Cabin", false, 1.95, 24.2),
                T("Address 1", "Street address", "Cabin", false, 1.95, 27.35),
                T("Address 2", "City, State ZIP", "Cabin", false, 1.95, 30.5),
                T("Phone", "(555) 555-0100", "Cabin", false, 1.95, 34.95),
                T("Email", "name@example.com", "Cabin", false, 1.95, 38.1),
                T("Website", "example.com", "Cabin", false, 1.95, 41.25),
            ],
        };
    }

    public static CardTemplate BigTitle() => new()
    {
        Name = "One big line, centred",
        Panel = new() { Enabled = true, X = 6, Y = 38, Width = 72, Height = 11 },
        Items = [new() { Label = "Name", Text = "Your Text", Bold = true, CapHeight = 5, X = 42, Y = 46, Align = TextAlign.Centre, MaxWidth = 68 }],
    };

    public static IReadOnlyList<CardTemplate> BuiltIn => [BusinessRight(), BusinessLeft(), BigTitle()];
}

/// <summary>Six slots and what is in them. Saved as one .cardtray file with the pictures inside.</summary>
public sealed class Tray
{
    public const int SlotCount = 6;
    public const string Extension = ".cardtray";

    public string Name { get; set; } = "Untitled";
    /// <summary>Slot 1 is the top left as MakeIt shows the bed; numbering runs left to right, top to bottom.</summary>
    public CardDesign?[] Slots { get; set; } = new CardDesign?[SlotCount];

    [JsonIgnore] public int Free => Slots.Count(s => s is null);
    [JsonIgnore] public int Used => SlotCount - Free;

    /// <summary>Put <paramref name="count"/> copies of a card in the first free slots. Returns the slots used
    /// (fewer than asked for when the tray fills up).</summary>
    public IReadOnlyList<int> Fill(CardDesign card, int count)
    {
        var used = new List<int>();
        for (int i = 0; i < SlotCount && used.Count < count; i++)
            if (Slots[i] is null) { Slots[i] = card.Clone(); used.Add(i); }
        return used;
    }

    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    private sealed class FileModel
    {
        public int Format { get; set; } = 1;
        public string Name { get; set; } = "";
        /// <summary>Pictures by content hash, so six copies of a card store one picture.</summary>
        public Dictionary<string, byte[]> Pictures { get; set; } = [];
        public List<SlotModel> Slots { get; set; } = [];
    }

    private sealed class SlotModel { public int Slot { get; set; } public string? Picture { get; set; } public CardDesign Card { get; set; } = new(); }

    public void Save(string path)
    {
        var f = new FileModel { Name = Name };
        for (int i = 0; i < SlotCount; i++)
        {
            if (Slots[i] is not { } c) continue;
            string? key = null;
            if (c.Picture is { } p) { key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(p))[..16]; f.Pictures[key] = p; }
            var copy = c.Clone();
            copy.Picture = null;
            f.Slots.Add(new() { Slot = i + 1, Picture = key, Card = copy });
        }
        string tmp = path + ".tmp";
        File.WriteAllBytes(tmp, TrayFile.Wrap(TrayFile.Picture(this), JsonSerializer.SerializeToUtf8Bytes(f, Json)));
        File.Move(tmp, path, overwrite: true);
    }

    public static Tray Load(string path)
    {
        var f = JsonSerializer.Deserialize<FileModel>(TrayFile.Unwrap(File.ReadAllBytes(path)), Json) ?? throw new InvalidDataException("This is not a card tray file.");
        if (f.Format > 1) throw new InvalidDataException("This tray was saved by a newer version of Card Maker Pro.");
        var t = new Tray { Name = f.Name };
        foreach (var m in f.Slots)
        {
            if (m.Slot is < 1 or > SlotCount) continue;
            if (m.Picture is not null && f.Pictures.TryGetValue(m.Picture, out var p)) m.Card.Picture = p;
            t.Slots[m.Slot - 1] = m.Card;
        }
        return t;
    }
}
