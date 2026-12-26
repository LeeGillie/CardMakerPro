using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using CardMakerPro.Lettering;
using SkiaSharp;

namespace CardMakerPro.Imaging;

public enum PreviewKind
{
    /// <summary>What the finished card should look like.</summary>
    Card,
    /// <summary>The cropped picture in grey, before any tuning.</summary>
    Original,
    /// <summary>What would come out without the tone curve.</summary>
    Uncorrected,
    /// <summary>As it appears on MakeIt's canvas, where dark means burn: like a negative.</summary>
    MakeIt,
}

/// <summary>Puts a card together: tuned picture, clear panel, room around the lettering, QR code.</summary>
public static class CardRenderer
{
    /// <summary>Black kept clear around every letter, so lettering reads on top of a bright picture. mm.</summary>
    public const double Halo = 0.35;
    /// <summary>Quiet border of a QR code, modules.</summary>
    public const int Quiet = 4;

    /// <summary>The picture part of the card (no lettering: that is engraved separately), as it should look.</summary>
    public static GrayImage Compose(CardDesign d, int width, SKBitmap? decoded = null, bool tune = true)
    {
        int height = (int)Math.Round(width / CardSpec.Aspect);
        GrayImage g;
        if (d.Picture is { } file)
        {
            var bmp = decoded ?? PictureTuner.Decode(file);
            try { g = PictureTuner.Render(bmp, d.Image, width, tune); }
            finally { if (decoded is null) bmp.Dispose(); }
        }
        else g = new GrayImage(width, height);

        float k = width / (float)CardSpec.ArtWidth;
        if (d.Panel.Enabled) KnockOutPanel(g, d.Panel, k);
        KnockOutLettering(g, d, k);
        if (d.Qr.Enabled && d.Qr.Content.Trim().Length > 0) DrawQr(g, d.Qr, k);
        return g;
    }

    /// <summary>The picture MakeIt engraves: 3360 x 2100, one pixel per dot, dark = burn.</summary>
    public static byte[] LaserPng(CardDesign d, out double dots)
    {
        var g = Compose(d, CardSpec.PixelWidth);
        bool curve = d.Image.ToneCurve;
        // The curve has a few hundred steps between 0 and 1; a table keeps this quick.
        var table = new float[4097];
        for (int i = 0; i <= 4096; i++) table[i] = (float)(curve ? ToneCurve.Dots(i / 4096.0) : i / 4096.0);
        var sums = new ConcurrentBag<double>();
        var noise = Noise(CardSpec.PixelWidth * 7 + 13);
        byte[] png = g.ToPng((i, v) =>
        {
            if (v <= 2 / 255f) return 255;
            if (v >= 253 / 255f) return 0;
            // Rounding to 256 steps would band the darkest tones, where the whole range is a few
            // steps wide. A little noise before rounding keeps the average right instead.
            float t = table[(int)(v * 4096 + 0.5f)] * 255;
            int whole = (int)(t + noise[(int)((uint)(i * 2654435761L >> 7) % (uint)noise.Length)]);
            return (byte)(255 - Math.Min(whole, 255));
        });
        double sum = 0;
        foreach (float v in g.Data) sum += v <= 2 / 255f ? 0 : v >= 253 / 255f ? 1 : table[(int)(v * 4096 + 0.5f)];
        dots = sum;
        return png;
    }

    private static float[] Noise(int n)
    {
        var r = new Random(20261226);
        var a = new float[n];
        for (int i = 0; i < n; i++) a[i] = (float)(r.NextDouble() * (1 - 1e-6));
        return a;
    }

    /// <summary>A picture of the finished card (art and lettering on black, no card edge) as PNG.</summary>
    public static byte[] Preview(CardDesign d, int width, PreviewKind kind = PreviewKind.Card, SKBitmap? decoded = null)
    {
        GrayImage g;
        if (kind == PreviewKind.Original)
        {
            var plain = d.Clone(); plain.Panel.Enabled = false; plain.Items.Clear(); plain.Qr.Enabled = false;
            g = Compose(plain, width, decoded, tune: false);
            return g.ToPng((_, v) => (byte)Math.Clamp(v * 255 + 0.5f, 0, 255));
        }
        g = Compose(d, width, decoded);
        DrawLettering(g, d, width / (float)CardSpec.ArtWidth);
        if (kind == PreviewKind.MakeIt) return g.ToPng((_, v) => (byte)Math.Clamp(255.5 - (d.Image.ToneCurve ? ToneCurve.Dots(v) : v) * 255, 0, 255));
        bool washed = kind == PreviewKind.Uncorrected || !d.Image.ToneCurve;
        return g.ToPng((_, v) => (byte)Math.Clamp((washed ? ToneCurve.Brightness(v) : ToneCurve.Brightness(ToneCurve.Dots(v))) * 255 + 0.5, 0, 255));
    }

    // ---- pieces ------------------------------------------------------------------------------

    private static void KnockOutPanel(GrayImage g, ClearPanel p, float k)
    {
        double f = Math.Max(0.02, p.Feather);
        int x0 = Math.Max(0, (int)((p.X - f) * k)), x1 = Math.Min(g.Width, (int)Math.Ceiling((p.X + p.Width + f) * k) + 1);
        int y0 = Math.Max(0, (int)((p.Y - f) * k)), y1 = Math.Min(g.Height, (int)Math.Ceiling((p.Y + p.Height + f) * k) + 1);
        double r = Math.Clamp(p.Radius, 0, Math.Min(p.Width, p.Height) / 2);
        double cx = p.X + p.Width / 2, cy = p.Y + p.Height / 2, hx = p.Width / 2 - r, hy = p.Height / 2 - r;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                double dx = Math.Abs((x + 0.5) / k - cx) - hx, dy = Math.Abs((y + 0.5) / k - cy) - hy;
                double dist = Math.Sqrt(Math.Max(dx, 0) * Math.Max(dx, 0) + Math.Max(dy, 0) * Math.Max(dy, 0)) + Math.Min(Math.Max(dx, dy), 0) - r;
                double t = Math.Clamp(dist / f, 0, 1);
                g.Data[y * g.Width + x] *= (float)(t * t * (3 - 2 * t));
            }
    }

    private static void KnockOutLettering(GrayImage g, CardDesign d, float k)
    {
        if (!d.Items.Any(i => i.Kind == ItemKind.Line || i.Text.Trim().Length > 0)) return;
        using var mask = Mask(g, d, k, (canvas, path) =>
        {
            using var fill = new SKPaint { Color = SKColors.White, IsAntialias = true };
            using var edge = new SKPaint { Color = SKColors.White, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = (float)(Halo * 2), StrokeJoin = SKStrokeJoin.Round };
            canvas.DrawPath(path, fill);
            canvas.DrawPath(path, edge);
        });
        Blend(g, mask, (v, m) => v * (1 - m));
    }

    private static void DrawLettering(GrayImage g, CardDesign d, float k)
    {
        if (d.Items.Count == 0) return;
        using var mask = Mask(g, d, k, (canvas, path) => { using var fill = new SKPaint { Color = SKColors.White, IsAntialias = true }; canvas.DrawPath(path, fill); });
        Blend(g, mask, (v, m) => Math.Max(v, 0.92f * m));
    }

    private static SKBitmap Mask(GrayImage g, CardDesign d, float k, Action<SKCanvas, SKPath> draw)
    {
        var bmp = new SKBitmap(new SKImageInfo(g.Width, g.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Black);
        canvas.Scale(k);
        foreach (var i in d.Items) { using var o = TextOutliner.Build(i); if (o is not null) draw(canvas, o.Path); }
        return bmp;
    }

    private static unsafe void Blend(GrayImage g, SKBitmap mask, Func<float, float, float> f)
    {
        nint addr = mask.GetPixels(); int stride = mask.RowBytes;
        Parallel.For(0, g.Height, y =>
        {
            byte* row = (byte*)addr + (long)y * stride;
            for (int x = 0; x < g.Width; x++) { byte m = row[x * 4]; if (m != 0) { int i = y * g.Width + x; g.Data[i] = f(g.Data[i], m / 255f); } }
        });
    }

    /// <summary>Laser dots along one QR module: whole dots, so every module comes out the same size.</summary>
    public static int DotsPerModule(QrCode code, double sizeMm) => Math.Max(1, (int)Math.Floor(sizeMm * CardSpec.PixelsPerMm / (code.Size + 2 * Quiet) + 1e-6));

    /// <summary>Side of the bright square as it will really be burned, mm.</summary>
    public static double ActualQrSize(QrCode code, double sizeMm) => DotsPerModule(code, sizeMm) * (code.Size + 2 * Quiet) / (double)CardSpec.PixelsPerMm;

    private static void DrawQr(GrayImage g, QrSettings q, float k)
    {
        QrCode code;
        try { code = QrCode.Create(q.Content); } catch (ArgumentException) { return; }
        double module = DotsPerModule(code, q.Size) / (double)CardSpec.PixelsPerMm;
        int n = code.Size + 2 * Quiet;
        double side = module * n, x0 = Math.Round(q.X * CardSpec.PixelsPerMm) / CardSpec.PixelsPerMm, y0 = Math.Round(q.Y * CardSpec.PixelsPerMm) / CardSpec.PixelsPerMm;
        // A preview is coarser than the modules may be: average a few samples per pixel there.
        int ss = k >= CardSpec.PixelsPerMm - 0.01 ? 1 : 3;
        const double edge = 0.35;                                                     // black line round the square, mm
        int px0 = Math.Max(0, (int)((x0 - edge) * k)), px1 = Math.Min(g.Width, (int)Math.Ceiling((x0 + side + edge) * k));
        int py0 = Math.Max(0, (int)((y0 - edge) * k)), py1 = Math.Min(g.Height, (int)Math.Ceiling((y0 + side + edge) * k));
        for (int y = py0; y < py1; y++)
            for (int x = px0; x < px1; x++)
            {
                double sum = 0;
                for (int sy = 0; sy < ss; sy++)
                    for (int sx = 0; sx < ss; sx++)
                    {
                        double mx = (x + (sx + 0.5) / ss) / k - x0, my = (y + (sy + 0.5) / ss) / k - y0;
                        if (mx < 0 || my < 0 || mx >= side || my >= side) continue;
                        int c = (int)(mx / module) - Quiet, r = (int)(my / module) - Quiet;
                        // Bright marks are the paper of a printed code; dark modules stay black card.
                        if (c < 0 || r < 0 || c >= code.Size || r >= code.Size || !code[r, c]) sum++;
                    }
                g.Data[y * g.Width + x] = (float)(sum / (ss * ss));
            }
    }

    /// <summary>Two cards with the same key burn the same picture (so it is made once and reused).</summary>
    public static string Key(CardDesign d)
    {
        var c = d.Clone();
        string pic = c.Picture is { } p ? Convert.ToHexString(SHA256.HashData(p)) : "";
        c.Picture = null; c.Name = ""; c.PictureName = null;
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(pic + JsonSerializer.Serialize(c))));
    }
}

/// <summary>Things worth telling the user before a card is burned.</summary>
public static class CardCheck
{
    /// <summary>How bright the finished picture is on average, 0..1. Good art for black cards is mostly black.</summary>
    public static double Brightness(CardDesign d, SKBitmap? decoded = null)
    {
        if (d.Picture is null) return 0;
        var plain = d.Clone(); plain.Qr.Enabled = false; plain.Items.Clear(); plain.Panel.Enabled = false;
        try { return CardRenderer.Compose(plain, 168, decoded).Data.Average(); } catch (InvalidDataException) { return 0; }
    }

    public static IReadOnlyList<string> Warnings(CardDesign d, SKBitmap? decoded = null)
    {
        var w = new List<string>();
        var area = new SKRect(0, 0, (float)CardSpec.ArtWidth, (float)CardSpec.ArtHeight);
        if (decoded is not null)
        {
            var c = PictureTuner.Crop(decoded.Width, decoded.Height, d.Image);
            double ppi = c.Width / (CardSpec.ArtWidth / 25.4);
            if (ppi < 300) w.Add($"The picture is only {ppi:0} pixels per inch at card size, so fine detail will be soft. 1500 pixels wide or more is better.");
        }
        if (Brightness(d, decoded) > 0.5)
            w.Add(d.Image.Negative
                ? "The picture is reversed, so most of the card will be burned white. Untick “My picture is black on white” unless that is what you want."
                : "Most of this card will be burned white, which takes much longer. If your picture is black drawing on white paper, tick “My picture is black on white” on the Picture tab.");
        if (d.Picture is null && d.Items.All(i => i.Kind == ItemKind.Text && i.Text.Trim().Length == 0) && !d.Qr.Enabled) w.Add("This card is empty.");
        foreach (var i in d.Items)
        {
            if (i.Kind == ItemKind.Text && i.Text.Trim().Length == 0) continue;
            using var o = TextOutliner.Build(i);
            string name = i.Kind == ItemKind.Line ? "The line" : $"“{i.Text.Trim()}”";
            if (o is null) continue;
            if (!area.Contains(o.Bounds)) w.Add($"{name} runs off the art area and would burn onto the card's edge or the jig.");
            if (o.FontMissing) w.Add($"{name}: the font {i.Font} is not on this computer, so Montserrat is used.");
            if (o.GlyphMissing) w.Add($"{name}: this font has no shape for one of the characters. Try another font.");
            if (i.Kind == ItemKind.Text && o.CapHeight < 1.4) w.Add($"{name} is only {o.CapHeight:0.0} mm tall. Below about 1.4 mm it gets hard to read.");
        }
        if (d.Qr.Enabled)
        {
            if (d.Qr.Content.Trim().Length == 0) w.Add("The QR code has nothing in it yet.");
            else
                try
                {
                    var code = QrCode.Create(d.Qr.Content);
                    double m = CardRenderer.DotsPerModule(code, d.Qr.Size) / (double)CardSpec.PixelsPerMm, side = CardRenderer.ActualQrSize(code, d.Qr.Size);
                    if (m < 0.3) w.Add($"The QR code's squares are only {m:0.00} mm. Make it larger or shorten the text: below 0.3 mm phones struggle.");
                    var r = new SKRect((float)d.Qr.X, (float)d.Qr.Y, (float)(d.Qr.X + side), (float)(d.Qr.Y + side));
                    if (!area.Contains(r)) w.Add("The QR code runs off the art area.");
                    foreach (var i in d.Items) { using var o = TextOutliner.Build(i); if (o is not null && o.Bounds.IntersectsWith(r)) { w.Add("Lettering overlaps the QR code, which will stop it scanning."); break; } }
                }
                catch (ArgumentException e) { w.Add(e.Message); }
        }
        if (!d.Image.ToneCurve && d.Picture is not null) w.Add("The tone curve is off: the picture will come out washed out.");
        return w;
    }
}
