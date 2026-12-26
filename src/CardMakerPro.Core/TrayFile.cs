using System.Buffers.Binary;
using System.IO.Compression;
using CardMakerPro.Imaging;
using SkiaSharp;

namespace CardMakerPro;

/// <summary>
/// A .cardtray file is a PNG picture of the tray with the tray itself in a private chunk
/// ("cdTr", zlib-compressed JSON) before the end. Any program that reads PNG sees the picture,
/// so Windows Explorer can show trays as thumbnails with its own picture reader and no add-in.
/// The first builds of 0.1.0 wrote the JSON alone; those files still open.
/// </summary>
internal static class TrayFile
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static ReadOnlySpan<byte> Type => "cdTr"u8;

    public static byte[] Wrap(byte[] picture, byte[] json)
    {
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true)) z.Write(json);
        byte[] data = packed.ToArray();
        // The last 12 bytes of a PNG are its empty IEND chunk; ours goes in front of it.
        int end = picture.Length - 12;
        var r = new byte[picture.Length + 12 + data.Length];
        picture.AsSpan(0, end).CopyTo(r);
        BinaryPrimitives.WriteUInt32BigEndian(r.AsSpan(end), (uint)data.Length);
        Type.CopyTo(r.AsSpan(end + 4));
        data.CopyTo(r, end + 8);
        BinaryPrimitives.WriteUInt32BigEndian(r.AsSpan(end + 8 + data.Length), Crc(r.AsSpan(end + 4, 4 + data.Length)));
        picture.AsSpan(end).CopyTo(r.AsSpan(end + 12 + data.Length));
        return r;
    }

    /// <summary>The tray's JSON, from either form of the file.</summary>
    public static byte[] Unwrap(byte[] file)
    {
        if (file.Length > 0 && file[0] == '{') return file;
        if (!file.AsSpan().StartsWith(Signature)) throw new InvalidDataException("This is not a card tray file.");
        for (int p = 8; p + 12 <= file.Length;)
        {
            uint n = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(p));
            if (n > file.Length - p - 12) break;
            if (file.AsSpan(p + 4, 4).SequenceEqual(Type))
            {
                if (Crc(file.AsSpan(p + 4, 4 + (int)n)) != BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(p + 8 + (int)n))) throw new InvalidDataException("This card tray file is damaged.");
                using var z = new ZLibStream(new MemoryStream(file, p + 8, (int)n), CompressionMode.Decompress);
                using var o = new MemoryStream();
                z.CopyTo(o);
                return o.ToArray();
            }
            p += 12 + (int)n;
        }
        throw new InvalidDataException("This is a picture, not a card tray, or the tray inside it is missing.");
    }

    /// <summary>The six slots as they look in the program.</summary>
    public static byte[] Picture(Tray tray)
    {
        const int w = 336, h = 210, gap = 14, edge = 20;
        using var b = new SKBitmap(new SKImageInfo(2 * w + gap + 2 * edge, 3 * h + 2 * gap + 2 * edge, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var c = new SKCanvas(b);
        c.Clear(new SKColor(0x1F, 0x23, 0x30));
        using var empty = new SKPaint { Color = new SKColor(0x4A, 0x50, 0x6A), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 3 };
        using var smooth = new SKPaint { FilterQuality = SKFilterQuality.Medium };
        var made = new Dictionary<string, SKBitmap>();
        for (int i = 0; i < Tray.SlotCount; i++)
        {
            float x = edge + i % 2 * (w + gap), y = edge + i / 2 * (h + gap);
            if (tray.Slots[i] is not { } card) { c.DrawRoundRect(x + 2, y + 2, w - 4, h - 4, 10, 10, empty); continue; }
            string key = CardRenderer.Key(card);
            if (!made.TryGetValue(key, out var pic))
            {
                try { pic = SKBitmap.Decode(CardRenderer.Preview(card, w)); }
                catch (InvalidDataException) { pic = new SKBitmap(w, h); }
                made[key] = pic;
            }
            c.DrawBitmap(pic, new SKRect(x, y, x + w, y + h), smooth);
        }
        foreach (var m in made.Values) m.Dispose();
        c.Flush();
        using var img = SKImage.FromBitmap(b);
        using var d = img.Encode(SKEncodedImageFormat.Png, 100);
        return d.ToArray();
    }

    private static readonly uint[] Table = Enumerable.Range(0, 256).Select(i => { uint c = (uint)i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; return c; }).ToArray();
    private static uint Crc(ReadOnlySpan<byte> d) { uint c = 0xFFFFFFFF; foreach (byte b in d) c = Table[(c ^ b) & 255] ^ (c >> 8); return c ^ 0xFFFFFFFF; }
}
