using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using HarfBuzzSharp;
using SkiaSharp;

namespace CardMakerPro.Lettering;

/// <summary>One loaded font: the outlines (Skia) and the spacing rules (HarfBuzz) of the same file.</summary>
public sealed class LoadedFont
{
    public required SKTypeface Typeface { get; init; }
    public required HarfBuzzSharp.Font Shaper { get; init; }
    /// <summary>Font at one unit per em-unit, for exact outlines.</summary>
    public required SKFont Outlines { get; init; }
    public required int UnitsPerEm { get; init; }
    /// <summary>Height of "H" in font units.</summary>
    public required double CapHeight { get; init; }
    /// <summary>False when the name asked for is not installed and another font stands in.</summary>
    public required bool Exact { get; init; }
}

/// <summary>The two built-in font families (SIL Open Font License) and whatever the computer has installed.</summary>
public static class Fonts
{
    public static readonly string[] BuiltIn = ["Montserrat", "Cabin"];
    private static readonly ConcurrentDictionary<(string, bool), LoadedFont> Cache = new();
    private static string[]? _families;

    /// <summary>Built-in fonts first, then the installed ones in alphabetical order.</summary>
    public static IReadOnlyList<string> Families => _families ??=
        [.. BuiltIn, .. SKFontManager.Default.FontFamilies.Where(f => !string.IsNullOrWhiteSpace(f) && !f.StartsWith('.') && !f.StartsWith('@') && !BuiltIn.Contains(f))
                                     .Distinct().OrderBy(f => f, StringComparer.OrdinalIgnoreCase)];

    public static LoadedFont Get(string family, bool bold) => Cache.GetOrAdd((family, bold), k => Load(k.Item1, k.Item2));

    private static LoadedFont Load(string family, bool bold)
    {
        byte[] bytes;
        int index = 0;
        SKTypeface face;
        bool exact = true;
        if (BuiltIn.Contains(family))
        {
            bytes = Resource($"{family}-{(bold ? "Bold" : "Regular")}.ttf");
            face = SKTypeface.FromData(SKData.CreateCopy(bytes)) ?? throw new InvalidOperationException($"The built-in font {family} did not load.");
        }
        else
        {
            var found = SKFontManager.Default.MatchFamily(family, bold ? SKFontStyle.Bold : SKFontStyle.Normal);
            exact = found is not null && string.Equals(found.FamilyName, family, StringComparison.OrdinalIgnoreCase);
            if (!exact) { var stand = Get("Montserrat", bold); return new() { Typeface = stand.Typeface, Shaper = stand.Shaper, Outlines = stand.Outlines, UnitsPerEm = stand.UnitsPerEm, CapHeight = stand.CapHeight, Exact = false }; }
            face = found!;
            using var s = face.OpenStream(out index);
            bytes = new byte[s.Length];
            _ = s.Read(bytes, bytes.Length);
        }

        // HarfBuzz reads the font file from memory that must stay put for the life of the program.
        nint mem = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, mem, bytes.Length);
        var hbFace = new Face(new Blob(mem, bytes.Length, MemoryMode.ReadOnly), index);
        int upem = face.UnitsPerEm > 0 ? face.UnitsPerEm : 1000;
        hbFace.UnitsPerEm = upem;
        var shaper = new HarfBuzzSharp.Font(hbFace);
        shaper.SetFunctionsOpenType();
        shaper.SetScale(upem, upem);

        var font = new SKFont(face, upem) { Hinting = SKFontHinting.None, Subpixel = true, LinearMetrics = true, Edging = SKFontEdging.Antialias };
        double cap = 0;
        using (var h = font.GetGlyphPath(font.GetGlyph('H'))) if (h is not null) cap = h.TightBounds.Height;
        if (cap < upem * 0.2) cap = upem * 0.7;                                        // a symbol font without an H
        return new() { Typeface = face, Shaper = shaper, Outlines = font, UnitsPerEm = upem, CapHeight = cap, Exact = exact };
    }

    public static byte[] Resource(string name)
    {
        using var s = typeof(Fonts).Assembly.GetManifestResourceStream("CardMakerPro." + name) ?? throw new FileNotFoundException(name);
        var b = new byte[s.Length];
        s.ReadExactly(b);
        return b;
    }
}
