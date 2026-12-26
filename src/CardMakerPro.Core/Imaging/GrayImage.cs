using SkiaSharp;

namespace CardMakerPro.Imaging;

/// <summary>A grey picture, 0 = black card, 1 = brightest mark.</summary>
public sealed class GrayImage(int width, int height)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public float[] Data { get; } = new float[width * height];

    /// <summary>Encode as PNG through <paramref name="map"/> (called with the pixel index and value).</summary>
    public byte[] ToPng(Func<int, float, byte> map)
    {
        var info = new SKImageInfo(Width, Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var bmp = new SKBitmap(info);
        unsafe
        {
            byte* p = (byte*)bmp.GetPixels();
            nint addr = (nint)p;
            int stride = bmp.RowBytes;
            Parallel.For(0, Height, y =>
            {
                byte* row = (byte*)addr + (long)y * stride;
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    byte v = map(i, Data[i]);
                    row[x * 4] = row[x * 4 + 1] = row[x * 4 + 2] = v;
                    row[x * 4 + 3] = 255;
                }
            });
        }
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>Three passes of a box blur: close to a Gaussian of the given sigma, at any size.</summary>
    public GrayImage Blurred(double sigma)
    {
        var a = new GrayImage(Width, Height);
        Array.Copy(Data, a.Data, Data.Length);
        if (sigma < 0.3) return a;
        var b = new float[Data.Length];
        // Box half-widths whose three passes add up to the wanted variance.
        double ideal = Math.Sqrt(12 * sigma * sigma / 3 + 1);
        int lo = (int)Math.Floor(ideal); if (lo % 2 == 0) lo--;
        lo = Math.Max(1, lo);
        int m = (int)Math.Round((12 * sigma * sigma - 3 * lo * lo - 12 * lo - 9) / (-4.0 * lo - 4));
        for (int pass = 0; pass < 3; pass++)
        {
            int r = ((pass < m ? lo : lo + 2) - 1) / 2;
            BoxRows(a.Data, b, Width, Height, r);
            BoxColumns(b, a.Data, Width, Height, r);
        }
        return a;
    }

    private static void BoxRows(float[] s, float[] d, int w, int h, int r) => Parallel.For(0, h, y =>
    {
        int o = y * w;
        double sum = s[o] * (r + 1.0);
        for (int i = 1; i <= r; i++) sum += s[o + Math.Min(i, w - 1)];
        double k = 1.0 / (2 * r + 1);
        for (int x = 0; x < w; x++)
        {
            d[o + x] = (float)(sum * k);
            sum += s[o + Math.Min(x + r + 1, w - 1)] - s[o + Math.Max(x - r, 0)];
        }
    });

    private static void BoxColumns(float[] s, float[] d, int w, int h, int r)
    {
        const int block = 64;
        Parallel.For(0, (w + block - 1) / block, b =>
        {
            int x0 = b * block, n = Math.Min(block, w - x0);
            var sum = new double[n];
            double k = 1.0 / (2 * r + 1);
            for (int x = 0; x < n; x++) sum[x] = s[x0 + x] * (r + 1.0);
            for (int i = 1; i <= r; i++) { int o = Math.Min(i, h - 1) * w + x0; for (int x = 0; x < n; x++) sum[x] += s[o + x]; }
            for (int y = 0; y < h; y++)
            {
                int o = y * w + x0, add = Math.Min(y + r + 1, h - 1) * w + x0, sub = Math.Max(y - r, 0) * w + x0;
                for (int x = 0; x < n; x++) { d[o + x] = (float)(sum[x] * k); sum[x] += s[add + x] - s[sub + x]; }
            }
        });
    }
}
