using HarfBuzzSharp;
using SkiaSharp;

namespace CardMakerPro.Lettering;

/// <summary>An item's outline in millimetres on the art, ready to fill, and what happened on the way.</summary>
public sealed record Outline(SKPath Path, SKRect Bounds, double CapHeight, bool Shrunk, bool FontMissing, bool GlyphMissing) : IDisposable
{
    public void Dispose() => Path.Dispose();
}

/// <summary>
/// Lettering as plain filled shapes. The laser file then does not depend on any font being
/// installed on the laser's computer, and MakeIt fills each letter as one solid shape.
/// </summary>
public static class TextOutliner
{
    /// <summary>Path arithmetic is done at this many units per millimetre to keep single-precision outlines exact.</summary>
    private const double Fine = 1000;

    public static Outline? Build(CardItem item)
    {
        if (item.Kind == ItemKind.Line)
        {
            if (item.Length <= 0 || item.Thickness <= 0) return null;
            var r = new SKRect((float)item.X, (float)item.Y, (float)(item.X + item.Length), (float)(item.Y + item.Thickness));
            var p = new SKPath { FillType = SKPathFillType.Winding };
            p.AddRect(r);
            return new(p, r, 0, false, false, false);
        }
        return Text(item.Text, item.Font, item.Bold, item.CapHeight, item.X, item.Y, item.Align, item.MaxWidth);
    }

    public static Outline? Text(string text, string family, bool bold, double cap, double x, double baseline, TextAlign align, double maxWidth)
    {
        text = text.Trim();
        if (text.Length == 0 || cap <= 0) return null;
        var f = Fonts.Get(family, bold);

        using var buffer = new HarfBuzzSharp.Buffer();
        buffer.AddUtf16(text);
        buffer.GuessSegmentProperties();
        f.Shaper.Shape(buffer, new Feature(new Tag('k', 'e', 'r', 'n'), 1), new Feature(new Tag('l', 'i', 'g', 'a'), 0));
        var glyphs = buffer.GlyphInfos;
        var places = buffer.GlyphPositions;
        double width = places.Sum(p => (double)p.XAdvance);
        if (width <= 0) return null;

        double wanted = cap;
        if (maxWidth > 0) cap = Math.Min(cap, maxWidth * f.CapHeight / width);
        double z = cap / f.CapHeight;                                                 // mm per font unit
        double pen = align switch { TextAlign.Centre => x - width * z / 2, TextAlign.Right => x - width * z, _ => x };

        using var all = new SKPath();
        bool missing = false;
        for (int i = 0; i < glyphs.Length; i++)
        {
            if (glyphs[i].Codepoint == 0) missing = true;
            using var g = f.Outlines.GetGlyphPath((ushort)glyphs[i].Codepoint);
            if (g is not null)
            {
                float s = (float)(z * Fine);
                var m = new SKMatrix(s, 0, (float)((pen + places[i].XOffset * z) * Fine), 0, s, (float)((baseline - places[i].YOffset * z) * Fine), 0, 0, 1);
                all.AddPath(g, ref m);
            }
            pen += places[i].XAdvance * z;
        }

        // Letters whose parts or neighbours overlap would be burned twice there, or left empty,
        // depending on how a program fills them. Merge everything into outlines that never overlap,
        // wound so both fill rules agree.
        SKPath merged = all.Simplify() ?? new SKPath(all);
        merged.FillType = SKPathFillType.EvenOdd;
        var wound = Wind(merged);
        merged.Dispose();
        merged = wound;
        merged.Transform(SKMatrix.CreateScale((float)(1 / Fine), (float)(1 / Fine)));
        merged.FillType = SKPathFillType.Winding;
        if (merged.IsEmpty) { merged.Dispose(); return null; }
        return new(merged, merged.TightBounds, cap, cap < wanted - 1e-6, !f.Exact, missing);
    }

    /// <summary>
    /// Turn an even-odd path whose contours never cross into one that fills the same with the
    /// nonzero rule: outer contours one way round, holes the other. (Skia's own conversion gets
    /// some letters wrong, "&amp;" among them.)
    /// </summary>
    private static SKPath Wind(SKPath evenOdd)
    {
        var parts = new List<SKPath>();
        using (var it = evenOdd.CreateRawIterator())
        {
            var p = new SKPoint[4];
            SKPathVerb v;
            while ((v = it.Next(p)) != SKPathVerb.Done)
            {
                if (v == SKPathVerb.Move) { parts.Add(new SKPath()); parts[^1].MoveTo(p[0]); continue; }
                if (parts.Count == 0) continue;
                switch (v)
                {
                    case SKPathVerb.Line: parts[^1].LineTo(p[1]); break;
                    case SKPathVerb.Quad: parts[^1].QuadTo(p[1], p[2]); break;
                    case SKPathVerb.Conic: parts[^1].ConicTo(p[1], p[2], it.ConicWeight()); break;
                    case SKPathVerb.Cubic: parts[^1].CubicTo(p[1], p[2], p[3]); break;
                    case SKPathVerb.Close: parts[^1].Close(); break;
                }
            }
        }
        var flat = parts.Select(Flatten).ToList();
        var result = new SKPath { FillType = SKPathFillType.Winding };
        for (int i = 0; i < parts.Count; i++)
        {
            double area = 0;
            var f = flat[i];
            for (int k = 0; k < f.Count; k++) { var a = f[k]; var b = f[(k + 1) % f.Count]; area += (double)a.X * b.Y - (double)b.X * a.Y; }
            if (Math.Abs(area) < 1) continue;                                         // a sliver of no size (units are micrometres)
            // Contours may touch at a corner, so ask several points and go with the majority.
            int depth = 0;
            for (int j = 0; j < parts.Count; j++)
            {
                if (j == i) continue;
                int inside = 0, asked = 0;
                for (int k = 0; k < f.Count; k += Math.Max(1, f.Count / 9)) { var a = f[k]; var b = f[(k + 1) % f.Count]; asked++; if (Inside(flat[j], (a.X + b.X) / 2.0, (a.Y + b.Y) / 2.0)) inside++; }
                if (inside * 2 > asked) depth++;
            }
            if (area > 0 == (depth % 2 == 0)) result.AddPath(parts[i]); else result.AddPathReverse(parts[i]);
        }
        foreach (var p in parts) p.Dispose();
        return result;
    }

    private static List<SKPoint> Flatten(SKPath contour)
    {
        var r = new List<SKPoint>();
        using var it = contour.CreateRawIterator();
        var p = new SKPoint[4];
        SKPathVerb v;
        while ((v = it.Next(p)) != SKPathVerb.Done)
            switch (v)
            {
                case SKPathVerb.Move: r.Add(p[0]); break;
                case SKPathVerb.Line: r.Add(p[1]); break;
                case SKPathVerb.Quad: case SKPathVerb.Conic:
                    for (int i = 1; i <= 8; i++) { float t = i / 8f, u = 1 - t; r.Add(new(u * u * p[0].X + 2 * u * t * p[1].X + t * t * p[2].X, u * u * p[0].Y + 2 * u * t * p[1].Y + t * t * p[2].Y)); }
                    break;
                case SKPathVerb.Cubic:
                    for (int i = 1; i <= 10; i++)
                    {
                        float t = i / 10f, u = 1 - t, a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
                        r.Add(new(a * p[0].X + b * p[1].X + c * p[2].X + d * p[3].X, a * p[0].Y + b * p[1].Y + c * p[2].Y + d * p[3].Y));
                    }
                    break;
            }
        return r;
    }

    private static bool Inside(List<SKPoint> f, double x, double y)
    {
        bool r = false;
        for (int i = 0, j = f.Count - 1; i < f.Count; j = i++)
            if (f[i].Y > y != f[j].Y > y && x < (double)(f[j].X - f[i].X) * (y - f[i].Y) / (f[j].Y - f[i].Y) + f[i].X) r = !r;
        return r;
    }

    /// <summary>The outline as MakeIt (Fabric.js) path commands, passed through <paramref name="map"/> to canvas millimetres.</summary>
    public static List<object[]> Commands(SKPath path, Func<double, double, (double X, double Y)> map)
    {
        var r = new List<object[]>();
        object[] C(string op, params SKPoint[] pts)
        {
            var a = new object[1 + pts.Length * 2];
            a[0] = op;
            for (int i = 0; i < pts.Length; i++) { var (x, y) = map(pts[i].X, pts[i].Y); a[1 + i * 2] = Math.Round(x, 4); a[2 + i * 2] = Math.Round(y, 4); }
            return a;
        }
        using var it = path.CreateRawIterator();
        var p = new SKPoint[4];
        SKPathVerb v;
        bool open = false;
        while ((v = it.Next(p)) != SKPathVerb.Done)
            switch (v)
            {
                case SKPathVerb.Move: if (open) r.Add(["Z"]); r.Add(C("M", p[0])); open = true; break;
                case SKPathVerb.Line: r.Add(C("L", p[1])); break;
                case SKPathVerb.Quad: r.Add(C("Q", p[1], p[2])); break;
                case SKPathVerb.Cubic: r.Add(C("C", p[1], p[2], p[3])); break;
                case SKPathVerb.Conic:
                    var q = SKPath.ConvertConicToQuads(p[0], p[1], p[2], it.ConicWeight(), 2);
                    for (int i = 1; i + 1 < q.Length; i += 2) r.Add(C("Q", q[i], q[i + 1]));
                    break;
                case SKPathVerb.Close: r.Add(["Z"]); open = false; break;
            }
        if (open) r.Add(["Z"]);
        return r;
    }
}
