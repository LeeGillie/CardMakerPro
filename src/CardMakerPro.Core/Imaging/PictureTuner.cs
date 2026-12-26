using SkiaSharp;

namespace CardMakerPro.Imaging;

/// <summary>
/// Turns any picture into a grey card picture: crop to 8:5, scale to one pixel per laser dot,
/// grey, then the tuning in <see cref="ImageSettings"/>. Radii are in millimetres, so a small
/// preview looks like the full-size result. The tone curve is NOT applied here: the result is
/// what the finished card should look like.
/// </summary>
public static class PictureTuner
{
    /// <summary>Which part of a w x h picture the settings keep.</summary>
    public static SKRect Crop(int w, int h, ImageSettings s)
    {
        double cw = Math.Min(w, h * CardSpec.Aspect), ch = cw / CardSpec.Aspect;
        double z = Math.Clamp(s.Zoom, 1, 8);
        cw /= z; ch /= z;
        double x = (w - cw) / 2 * (1 + Math.Clamp(s.PanX, -1, 1)), y = (h - ch) / 2 * (1 + Math.Clamp(s.PanY, -1, 1));
        return new SKRect((float)x, (float)y, (float)(x + cw), (float)(y + ch));
    }

    /// <summary>Decode a picture, turned the right way up. Throws <see cref="InvalidDataException"/> if it is not one.</summary>
    public static SKBitmap Decode(byte[] file)
    {
        using var stream = new SKMemoryStream(file);
        using var codec = SKCodec.Create(stream) ?? throw new InvalidDataException("This file is not a picture Card Maker Pro can read (PNG, JPEG, WebP, BMP or GIF).");
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        if ((long)info.Width * info.Height > 200_000_000) throw new InvalidDataException("This picture is too large (over 200 megapixels).");
        var bmp = new SKBitmap(info);
        var result = codec.GetPixels(info, bmp.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput)) { bmp.Dispose(); throw new InvalidDataException("This picture could not be read. It may be damaged."); }
        return Upright(bmp, codec.EncodedOrigin);
    }

    private static SKBitmap Upright(SKBitmap b, SKEncodedOrigin o)
    {
        if (o is SKEncodedOrigin.TopLeft) return b;
        int w = b.Width, h = b.Height;
        bool swap = o is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var r = new SKBitmap(new SKImageInfo(swap ? h : w, swap ? w : h, b.ColorType, b.AlphaType));
        using (var c = new SKCanvas(r))
        {
            SKMatrix m = o switch
            {
                SKEncodedOrigin.TopRight => new(-1, 0, w, 0, 1, 0, 0, 0, 1),
                SKEncodedOrigin.BottomRight => new(-1, 0, w, 0, -1, h, 0, 0, 1),
                SKEncodedOrigin.BottomLeft => new(1, 0, 0, 0, -1, h, 0, 0, 1),
                SKEncodedOrigin.LeftTop => new(0, 1, 0, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightTop => new(0, -1, h, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightBottom => new(0, -1, h, -1, 0, w, 0, 0, 1),
                SKEncodedOrigin.LeftBottom => new(0, 1, 0, -1, 0, w, 0, 0, 1),
                _ => SKMatrix.Identity,
            };
            c.SetMatrix(m);
            c.DrawBitmap(b, 0, 0);
        }
        b.Dispose();
        return r;
    }

    /// <param name="picture">The decoded original.</param>
    /// <param name="s">Crop and tuning.</param>
    /// <param name="width">Output width in pixels; the height follows from 8:5.</param>
    /// <param name="tune">False gives the plain cropped grey picture ("before").</param>
    public static GrayImage Render(SKBitmap picture, ImageSettings s, int width, bool tune = true)
    {
        int height = (int)Math.Round(width / CardSpec.Aspect);
        var g = Resample(picture, Crop(picture.Width, picture.Height, s), width, height);
        if (s.Negative) Each(g, v => 1 - v);
        if (!tune) return g;

        double pxPerMm = width / CardSpec.ArtWidth;
        if (s.AutoLevels)
        {
            var (lo, hi) = Range(g, 0.003, 0.997);
            if (hi - lo > 0.05) { double k = 1 / (hi - lo); Each(g, v => (float)Math.Clamp((v - lo) * k, 0, 1)); }
        }
        if (s.Clarity > 0) Unsharp(g, 1.6 * pxPerMm, 0.9 * s.Clarity, midtonesOnly: true);
        if (Math.Abs(s.Brightness) > 1e-3) { double p = Math.Pow(2, -1.3 * s.Brightness); Each(g, v => (float)Math.Pow(v, p)); }
        if (Math.Abs(s.Contrast) > 1e-3)
        {
            double k = s.Contrast;
            Each(g, v =>
            {
                double curve = v * v * (3 - 2 * v);                                   // an S through the middle
                return (float)Math.Clamp(k > 0 ? v + (curve - v) * 1.6 * k : 0.5 + (v - 0.5) * (1 + 0.7 * k), 0, 1);
            });
        }
        if (s.Sharpen > 0) Unsharp(g, Math.Max(0.45, 0.045 * pxPerMm), 1.6 * s.Sharpen, midtonesOnly: false);
        if (s.CleanBlacks > 0)
        {
            // Below the threshold is black; it eases back in over the same distance again, so no hard contour shows.
            float t = (float)s.CleanBlacks;
            Each(g, v => v <= t ? 0 : v < 2 * t ? (v - t) * 2 : v);
        }
        return g;
    }

    /// <summary>Area-averaged when shrinking, cubic when enlarging; perceptual (gamma) grey, as the tone curve expects.</summary>
    private static GrayImage Resample(SKBitmap src, SKRect crop, int w, int h)
    {
        var info = new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var dst = new SKBitmap(info);
        using (var c = new SKCanvas(dst))
        using (var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = false })
        {
            c.Clear(SKColors.Black);                                                  // transparent parts stay unburned
            using var img = SKImage.FromBitmap(src);
            c.DrawImage(img, crop, new SKRect(0, 0, w, h), paint);
        }
        var g = new GrayImage(w, h);
        unsafe
        {
            nint addr = dst.GetPixels();
            int stride = dst.RowBytes;
            Parallel.For(0, h, y =>
            {
                byte* row = (byte*)addr + (long)y * stride;
                for (int x = 0; x < w; x++)
                    g.Data[y * w + x] = (0.299f * row[x * 4] + 0.587f * row[x * 4 + 1] + 0.114f * row[x * 4 + 2]) / 255f;
            });
        }
        return g;
    }

    private static void Each(GrayImage g, Func<float, float> f)
    {
        // The input has at most a few thousand distinct levels that matter: a table is exact enough and quick.
        const int n = 4096;
        var t = new float[n + 2];
        for (int i = 0; i <= n; i++) t[i] = f(i / (float)n);
        t[n + 1] = t[n];
        Parallel.For(0, g.Height, y =>
        {
            var row = g.Data.AsSpan(y * g.Width, g.Width);
            for (int x = 0; x < row.Length; x++)
            {
                float v = Math.Clamp(row[x], 0, 1) * n;
                int i = (int)v;
                row[x] = t[i] + (t[i + 1] - t[i]) * (v - i);
            }
        });
    }

    private static (double Lo, double Hi) Range(GrayImage g, double low, double high)
    {
        var hist = new long[1024];
        foreach (float v in g.Data) hist[Math.Clamp((int)(v * 1023), 0, 1023)]++;
        long total = g.Data.Length, sum = 0;
        double lo = 0, hi = 1;
        bool haveLo = false;
        for (int i = 0; i < 1024; i++)
        {
            sum += hist[i];
            if (!haveLo && sum > total * low) { lo = i / 1023.0; haveLo = true; }
            if (sum >= total * high) { hi = i / 1023.0; break; }
        }
        return (lo, hi);
    }

    private static void Unsharp(GrayImage g, double sigma, double amount, bool midtonesOnly)
    {
        var soft = g.Blurred(sigma);
        Parallel.For(0, g.Data.Length / g.Width, y =>
        {
            for (int i = y * g.Width, e = i + g.Width; i < e; i++)
            {
                float v = g.Data[i], d = v - soft.Data[i];
                // Keep local contrast from lighting up black background or burning out highlights.
                float w = midtonesOnly ? 4 * v * (1 - v) : Math.Min(1, v * 8);
                g.Data[i] = Math.Clamp(v + (float)amount * d * w, 0, 1);
            }
        });
    }
}
