using System.Text.Json;
using CardMakerPro.Imaging;
using CardMakerPro.Lettering;
using CardMakerPro.MakeIt;
using SkiaSharp;

namespace CardMakerPro.Tests;

public class CoreTests
{
    private static readonly string Scratch = Directory.CreateTempSubdirectory("cardmaker-tests-").FullName;

    /// <summary>A left-to-right ramp with a bright disc, as PNG.</summary>
    internal static byte[] Picture(int w = 1600, int h = 1000)
    {
        using var b = new SKBitmap(w, h);
        using (var c = new SKCanvas(b))
        {
            using var p = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new(0, 0), new(w, 0), [SKColors.Black, SKColors.White], SKShaderTileMode.Clamp) };
            c.DrawRect(0, 0, w, h, p);
            using var q = new SKPaint { IsAntialias = true, Color = new SKColor(255, 220, 40) };
            c.DrawCircle(w * .25f, h * .5f, h * .2f, q);
        }
        using var i = SKImage.FromBitmap(b);
        using var d = i.Encode(SKEncodedImageFormat.Png, 100);
        return d.ToArray();
    }

    [Fact] public void ToneCurveMatchesTheMeasuredPoints()
    {
        double[] x = [0, .025, .04, .1, .2, .3, .4, .5, .6, .7, .8, .9, 1], y = [0, 0, .03, .045, .07, .098, .13, .17, .24, .32, .46, .67, 1];
        for (int i = 0; i < x.Length; i++) Assert.Near(y[i], ToneCurve.Dots(x[i]), 1e-9);
        for (double b = .03; b <= 1; b += .01) Assert.Near(b, ToneCurve.Brightness(ToneCurve.Dots(b)), 1e-6);
    }

    [Fact] public void TheArtIsOnePixelPerLaserDot()
    {
        Assert.Near(CardSpec.PixelWidth, CardSpec.ArtWidth * CardSpec.Dpi / 25.4, 0.01);
        Assert.Near(CardSpec.PixelHeight, CardSpec.ArtHeight * CardSpec.Dpi / 25.4, 0.01);
        Assert.Near(1.6, CardSpec.Aspect, 1e-9);
    }

    [Fact] public void CropIsAlways8To5AndInsideThePicture()
    {
        foreach (var (w, h) in new[] { (1600, 1000), (1000, 1600), (1024, 1024), (3000, 900) })
            foreach (double z in new[] { 1, 1.7, 8 })
                foreach (double p in new[] { -1, 0.3, 1 })
                {
                    var c = PictureTuner.Crop(w, h, new() { Zoom = z, PanX = p, PanY = -p });
                    Assert.Near(1.6, c.Width / c.Height, 1e-3);
                    Assert.True(c.Left >= -.01 && c.Top >= -.01 && c.Right <= w + .01 && c.Bottom <= h + .01);
                }
    }

    [Fact] public void LaserPictureIsInvertedAndCurved()
    {
        var d = new CardDesign { Picture = Picture(), Image = new() { AutoLevels = false, Clarity = 0, Sharpen = 0, CleanBlacks = 0 } };
        using var b = SKBitmap.Decode(CardRenderer.LaserPng(d, out double dots));
        Assert.Equal(3360, b.Width); Assert.Equal(2100, b.Height);
        // Average a patch near the top, away from the disc: 50 % brightness should be 17 % dots, burned dark.
        double Mean(int cx) { double s = 0; for (int y = 40; y < 140; y++) for (int x = cx - 10; x < cx + 10; x++) s += 255 - b.GetPixel(x, y).Red; return s / 2000 / 255; }
        foreach (double v in new[] { .1, .3, .5, .7, .9 }) Assert.Near(ToneCurve.Dots(v), Mean((int)(v * 3360)), .006);
        Assert.Equal((byte)255, b.GetPixel(3, 5).Red);
        Assert.Equal((byte)0, b.GetPixel(3356, 5).Red);
        double sum = 0;
        foreach (var p in b.Pixels) sum += (255 - p.Red) / 255.0;
        Assert.Near(1, dots / sum, .01);
    }

    [Fact] public void LetteringHasTheAskedHeightAndPlace()
    {
        using var o = TextOutliner.Text("H", "Montserrat", true, 3.7, 33, 13.9, TextAlign.Left, 43)!;
        Assert.Near(3.7, o.Bounds.Height, .01); Assert.Near(13.9, o.Bounds.Bottom, .01);
        Assert.True(o.Bounds.Left > 33 && o.Bounds.Left < 33.6);
        using var wide = TextOutliner.Text("A very long organization name that cannot fit", "Cabin", false, 3, 10, 20, TextAlign.Left, 30)!;
        Assert.True(wide.Shrunk && wide.Bounds.Width <= 30.01 && wide.Bounds.Width > 28);
        using var c = TextOutliner.Text("HOH", "Cabin", false, 3, 42, 20, TextAlign.Centre, 0)!;
        Assert.Near(42, c.Bounds.MidX, .15);
        using var r = TextOutliner.Text("HH", "Cabin", false, 3, 42, 20, TextAlign.Right, 0)!;
        Assert.True(r.Bounds.Right <= 42 && r.Bounds.Right > 41);
        Assert.Null(TextOutliner.Text("   ", "Cabin", false, 3, 0, 0, TextAlign.Left, 0));
    }

    [Fact] public void BothFillRulesGiveTheSameLetters()
    {
        // MakeIt's file says nonzero; a laser's hatching is often even-odd. The outlines must not care.
        foreach (string font in Fonts.BuiltIn)
            foreach (bool bold in new[] { false, true })
            {
                using var o = TextOutliner.Text("Åé&@#% AVA W&B ffi 0123456789 Öß\"g", font, bold, 4, 1, 6, TextAlign.Left, 0)!;
                Assert.False(o.GlyphMissing);
                long[] ink = new long[2];
                for (int k = 0; k < 2; k++)
                {
                    using var b = new SKBitmap(3000, 260);
                    b.Erase(SKColors.Black);
                    using var cv = new SKCanvas(b); using var p = new SKPaint { Color = SKColors.White, IsAntialias = true };
                    cv.Scale(30); o.Path.FillType = k == 0 ? SKPathFillType.Winding : SKPathFillType.EvenOdd; cv.DrawPath(o.Path, p);
                    foreach (var q in b.Pixels) ink[k] += q.Red;
                }
                Assert.Near(1, ink[0] / (double)ink[1], 1e-4, $"{font} bold={bold}");
                
            }
    }

    [Fact] public void ArtIsClearedUnderLetteringAndQr()
    {
        var d = new CardDesign { Picture = Picture(), Items = [new() { Text = "HELLO", Bold = true, CapHeight = 6, X = 50, Y = 30 }], Qr = new() { Enabled = true, Content = "https://isotopenw.com", X = 3, Y = 3, Size = 15 } };
        var g = CardRenderer.Compose(d, 3360);
        using var o = TextOutliner.Build(d.Items[0])!;
        int burned = 0, inside = 0;
        for (int y = 24 * 40; y < 30 * 40; y++) for (int x = 50 * 40; x < 84 * 40; x++) if (o.Path.Contains((x + .5f) / 40, (y + .5f) / 40)) { inside++; if (g.Data[y * 3360 + x] > .02) burned++; }
        Assert.True(inside > 10000); Assert.Equal(0, burned);
        var code = QrCode.Create(d.Qr.Content);
        int m = CardRenderer.DotsPerModule(code, 15);
        for (int r = -4; r < code.Size + 4; r++)
            for (int c = -4; c < code.Size + 4; c++)
            {
                bool dark = r >= 0 && c >= 0 && r < code.Size && c < code.Size && code[r, c];
                float v = g.Data[(120 + (r + 4) * m + m / 2) * 3360 + 120 + (c + 4) * m + m / 2];
                Assert.Equal(dark ? 0f : 1f, v);
            }
    }

    [Fact] public void QrFollowsTheShapeRules()
    {
        // Reading real codes back needs a decoder: --samples writes codes that were checked with ZXing.
        var q = QrCode.Create("https://www.facebook.com/groups/lumosultra");
        Assert.Equal(q.Version * 4 + 17, q.Size);
        foreach (var (y, x) in new[] { (0, 0), (0, q.Size - 7), (q.Size - 7, 0) })
            for (int i = 0; i < 7; i++) for (int j = 0; j < 7; j++) Assert.Equal(Math.Max(Math.Abs(i - 3), Math.Abs(j - 3)) != 2, q[y + i, x + j]);
        for (int i = 8; i < q.Size - 8; i++) { Assert.Equal(i % 2 == 0, q[6, i]); Assert.Equal(i % 2 == 0, q[i, 6]); }
        Assert.Equal(40, QrCode.Create(new string('x', 2300)).Version);
        try { QrCode.Create(new string('x', 3000)); throw new Failed("too long should be refused"); } catch (ArgumentException) { }
    }

    [Fact] public void TrayFillsOnlyFreeSlotsAndSurvivesSaving()
    {
        var t = new Tray { Name = "Officers" };
        var a = new CardDesign { Name = "A", Picture = Picture(400, 250), Items = [new() { Text = "Ann" }] };
        Assert.Equal(new[] { 0, 1, 2 }, t.Fill(a, 3));
        t.Slots[1] = null;
        Assert.Equal(new[] { 1, 3, 4, 5 }, t.Fill(new() { Name = "B" }, 9));
        Assert.Equal(0, t.Free);
        t.Slots[0]!.Items[0].Text = "changed";
        Assert.Equal("Ann", t.Slots[2]!.Items[0].Text);
        t.Slots[4] = null;
        string f = Path.Combine(Scratch, "t.cardtray");
        t.Save(f);
        var u = Tray.Load(f);
        Assert.Equal("Officers", u.Name); Assert.Null(u.Slots[4]); Assert.Equal("changed", u.Slots[0]!.Items[0].Text);
        Assert.Equal(a.Picture!, u.Slots[2]!.Picture!);
        // The file is also a picture any PNG reader can show, with the tray's empty slots in it.
        using (var seen = SKBitmap.Decode(f)) { Assert.Equal(726, seen.Width); Assert.Equal(698, seen.Height); Assert.True(seen.GetPixel(530, 570).Red < 60); }
        long two = new FileInfo(f).Length;
        for (int i = 2; i < 6; i++) t.Slots[i] = null;
        t.Slots[1] = null; t.Save(f);
        Assert.True(two - new FileInfo(f).Length < a.Picture!.Length + 120_000, "the picture should be stored once");
        // The first version's files were the JSON alone.
        File.WriteAllText(f, "{\"Format\":1,\"Name\":\"Old\",\"Pictures\":{},\"Slots\":[{\"Slot\":2,\"Picture\":null,\"Card\":{\"Name\":\"X\"}}]}");
        Assert.Equal("X", Tray.Load(f).Slots[1]!.Name);
        File.WriteAllBytes(f, a.Picture!);
        try { Tray.Load(f); throw new Failed("an ordinary picture is not a tray"); } catch (InvalidDataException) { }
    }

    [Fact] public void CalibrationPutsACardBackInTheMiddle()
    {
        // Pretend the card really sits here, and work out what someone would then measure.
        foreach (var (dx, dy, turn) in new[] { (0.56, -0.41, 0.0), (-0.58, 0.05, 0.3), (1.1, 0.9, -0.8) })
        {
            var burned = new SlotPosition(57.4, 106.6, 0.15);
            double a = -turn * Math.PI / 180;                                         // rectangle relative to the card
            double ox = -dx, oy = -dy;                                                // rectangle centre relative to card centre
            double Top(double along) => 27 + oy - 22 * Math.Cos(a) + along * Math.Sin(a);
            var r = new SlotReading(42.75 + ox - 38 * Math.Cos(a), 42.75 - ox - 38 * Math.Cos(a), Top(-35), Top(35), 27 - oy - 22 * Math.Cos(a));
            Assert.Null(Calibration.Check(r));
            var c = Calibration.Correct(burned, r);
            Assert.Near(burned.X + dx, c.X, .01); Assert.Near(burned.Y + dy, c.Y, .01); Assert.Near(burned.Angle + turn, c.Angle, .02);
        }
        Assert.NotNull(Calibration.Check(new(5, 3, 5, null, 5)));
        Assert.NotNull(Calibration.Check(new(4.75, 4.75, 5, null, 8)));
        Assert.Null(Calibration.Check(new(4.19, 5.31, 5.44, null, 4.62)));
    }

    [Fact] public void BuiltInJigsAreSane()
    {
        foreach (var j in JigProfile.BuiltIn) { Assert.Equal(0, j.Problems().Count); Assert.Near(4.88, j.SurfaceHeight, 1e-9); }
        string f = Path.Combine(Scratch, "jigs.json");
        var s = new JigStore(); var p = s.Active; p.Slots[2] = new(50, 100, 0); p.Calibrated = DateTimeOffset.Now; s.Put(p); s.Save(f);
        var t = JigStore.Load(f);
        Assert.Equal(50.0, t.Active.Slots[2].X); t.Reset(p.Id); Assert.Near(57.40, t.Active.Slots[2].X, 1e-9);
        File.WriteAllText(f, "{ broken"); Assert.Equal(6, JigStore.Load(f).Active.Slots.Length);
    }

    [Fact] public void MakeItFileIsCompleteAndPlaced()
    {
        var t = new Tray { Name = "Test" };
        t.Slots[1] = new() { Name = "Photo", Picture = Picture(), Items = [new() { Text = "Lee" }, new() { Kind = ItemKind.Line, X = 10, Y = 40 }] };
        t.Slots[4] = new() { Name = "Words", Items = [new() { Text = "Only words", X = 20, Y = 20 }] };
        var jig = JigProfile.MakerWorld();
        var r = MakeItProject.WriteTray(t, jig, DateTimeOffset.Now);
        Assert.Equal(2, r.Cards); Assert.True(r.Json.StartsWith('{'));              // plain JSON, never MakeIt's own format
        Assert.False(r.Json.Contains("\\u002B"), "base64 must stay readable");
        using var doc = JsonDocument.Parse(r.Json); var root = doc.RootElement;
        var canvas = root.GetProperty("canvasList")[0]; var objects = canvas.GetProperty("objects").EnumerateArray().ToList();
        Assert.Equal(4, objects.Count);
        var ids = objects.Select(o => o.GetProperty("id").GetString()!).ToHashSet();
        Assert.True(ids.SetEquals(root.GetProperty("processList").EnumerateObject().Select(p => p.Name)));
        var rows = root.GetProperty("layerDataList")[0].GetProperty("data").EnumerateArray().ToList();
        Assert.True(ids.SetEquals(rows.Where(x => x.GetProperty("type").GetString() == "shape").Select(x => x.GetProperty("id").GetString()!)));
        Assert.Equal(new[] { "color", "shape", "color", "shape", "shape", "shape" }, rows.Select(x => x.GetProperty("type").GetString()!).ToArray());
        Assert.Equal("LAYER", canvas.GetProperty("workModeData").GetProperty("pathPlanning").GetString());
        Assert.Near(4.88, canvas.GetProperty("workModeData").GetProperty("material").GetProperty("materialThickness").GetDouble(), 1e-9);

        var im = objects.Single(o => o.GetProperty("type").GetString() == "image");
        double a = im.GetProperty("angle").GetDouble() * Math.PI / 180, l = im.GetProperty("left").GetDouble(), tp = im.GetProperty("top").GetDouble();
        Assert.Near(jig.Slots[1].X, l + 42 * Math.Cos(a) - 26.25 * Math.Sin(a), .001);
        Assert.Near(jig.Slots[1].Y, tp + 42 * Math.Sin(a) + 26.25 * Math.Cos(a), .001);
        Assert.Near(84, im.GetProperty("width").GetDouble() * im.GetProperty("scaleX").GetDouble(), 1e-6);
        var m = root.GetProperty("processList").GetProperty(im.GetProperty("id").GetString()!).GetProperty("mode").GetProperty("bitmapEngrave");
        foreach (var (k, v) in new[] { ("power", 20), ("frequency", 50), ("dpi", 1016), ("dotDuration", 100), ("lineDesity", 400), ("pulseWidth", 200), ("repeat", 1) }) Assert.Equal(v, m.GetProperty(k).GetInt32());
        Assert.Equal("jarvis", m.GetProperty("imgRevertMode").GetString());
        foreach (var o in objects.Where(o => o.GetProperty("type").GetString() == "path"))
        {
            var f = root.GetProperty("processList").GetProperty(o.GetProperty("id").GetString()!).GetProperty("mode").GetProperty("fillEngrave");
            Assert.Equal(20, f.GetProperty("power").GetInt32()); Assert.Equal(250, f.GetProperty("speed").GetInt32()); Assert.Equal(400, f.GetProperty("lineDesity").GetInt32());
            Assert.Equal("Z", o.GetProperty("path").EnumerateArray().Last()[0].GetString());
        }
    }

    [Fact] public void CalibrationFileHasAFrameOnEachChosenSlot()
    {
        using var d = JsonDocument.Parse(MakeItProject.WriteCalibration(JigProfile.Standard(), [0, 3], DateTimeOffset.Now).Json);
        var o = d.RootElement.GetProperty("canvasList")[0].GetProperty("objects").EnumerateArray().ToList();
        Assert.Equal(6, o.Count);
        var j = JigProfile.Standard().Slots[3]; var f = o[3];
        Assert.Near(j.X, f.GetProperty("left").GetDouble() + f.GetProperty("width").GetDouble() / 2, .01);
        Assert.Near(j.Y, f.GetProperty("top").GetDouble() + f.GetProperty("height").GetDouble() / 2, .01);
        Assert.Near(76, f.GetProperty("width").GetDouble(), .2);
        using var m = JsonDocument.Parse(MakeItProject.WriteMaterial(JigProfile.Standard()));
        Assert.Near(4.88, m.RootElement[0].GetProperty("thickness").GetDouble(), 1e-9);
    }

    [Fact] public void TemplatesKeepTypedWording()
    {
        var d = new CardDesign();
        CardTemplate.BusinessRight().ApplyTo(d);
        d.Items.Single(i => i.Label == "Name").Text = "Lee Gillie";
        CardTemplate.BusinessLeft().ApplyTo(d);
        var n = d.Items.Single(i => i.Label == "Name");
        Assert.Equal("Lee Gillie", n.Text); Assert.Equal(8.0, n.X);
        Assert.Equal(0, CardCheck.Warnings(d).Count);
        n.X = 70; Assert.Contains(CardCheck.Warnings(d), w => w.Contains("runs off"));
    }

    [Fact] public void ABadPictureIsRefusedPolitely()
    {
        try { PictureTuner.Decode([1, 2, 3, 4]); throw new Failed("should be refused"); } catch (InvalidDataException e) { Assert.Contains("not a picture", e.Message); }
    }

    [Fact] public void MostlyWhiteCardsAreQuestioned()
    {
        byte[] Flat(SKColor back, SKColor dot) { using var b = new SKBitmap(1600, 1000); b.Erase(back); using (var c = new SKCanvas(b)) using (var p = new SKPaint { Color = dot }) c.DrawCircle(800, 500, 250, p); using var i = SKImage.FromBitmap(b); using var d = i.Encode(SKEncodedImageFormat.Png, 100); return d.ToArray(); }
        var good = new CardDesign { Picture = Flat(SKColors.Black, SKColors.White) };
        Assert.Equal(0, CardCheck.Warnings(good).Count);
        good.Image.Negative = true;
        Assert.Contains(CardCheck.Warnings(good), w => w.Contains("Untick"));
        var ink = new CardDesign { Picture = Flat(SKColors.White, SKColors.Black) };
        Assert.Contains(CardCheck.Warnings(ink), w => w.Contains(", tick"));
        ink.Image.Negative = true;
        Assert.Equal(0, CardCheck.Warnings(ink).Count);
    }

    [Fact] public void EveryExampleOpensAndIsReadyToBurn()
    {
        string? root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, "Examples"))) root = Path.GetDirectoryName(root);
        if (root is null) return;                                                     // the tests are running away from the project
        var trays = Directory.GetFiles(Path.Combine(root, "Examples"), "*" + Tray.Extension, SearchOption.AllDirectories);
        Assert.NotEmpty(trays);
        foreach (string f in trays)
        {
            Assert.True(File.ReadAllBytes(f)[0] == 0x89, Path.GetFileName(f) + " has no preview picture: open it and save it again");
            var t = Tray.Load(f);
            Assert.True(t.Used > 0);
            foreach (var c in t.Slots.Where(c => c is not null).DistinctBy(c => CardRenderer.Key(c!)))
                Assert.True(CardCheck.Warnings(c!).Count == 0, Path.GetFileName(f) + ": " + string.Join(" ", CardCheck.Warnings(c!)));
        }
    }

    [Fact] public void PromptCarriesTheRules()
    {
        string p = ArtPrompt.Build("an eagle over mountains.", "right half", true);
        foreach (string s in new[] { "an eagle over mountains.", "8:5", "grayscale", "5% in", "No border", "right half" }) Assert.Contains(s, p);
        Assert.Contains("[describe", ArtPrompt.Build(null));
    }
}

/// <summary>dotnet run ... --samples folder: files for looking at and for checking with other tools.</summary>
internal static class Samples
{
    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        string[] texts = ["A", "https://isotopenw.com", "https://www.facebook.com/groups/lumosultraownersandmakers", "BEGIN:VCARD\nVERSION:3.0\nFN:Lee Gillie\nORG:Isotope NW\nEND:VCARD", "Größe ✓ 漢字", new string('q', 700), new string('z', 1500), new string('9', 2300)];
        for (int i = 0; i < texts.Length; i++)
        {
            var q = QrCode.Create(texts[i]);
            File.WriteAllText(Path.Combine(folder, $"qr{i}.txt"), texts[i]);
            File.WriteAllLines(Path.Combine(folder, $"qr{i}.pbm"), [$"P1", $"{q.Size} {q.Size}", .. Enumerable.Range(0, q.Size).Select(y => string.Concat(Enumerable.Range(0, q.Size).Select(x => q[y, x] ? "1 " : "0 ")))]);
        }
        string art = Path.Combine("Examples", "Moonlit Mountains", "Moonlit Mountains.jpg");
        var d = new CardDesign { Name = "Sample", Picture = File.Exists(art) ? File.ReadAllBytes(art) : CoreTests.Picture(), Qr = new() { Enabled = true, Content = "https://isotopenw.com" } };
        CardTemplate.BusinessRight().ApplyTo(d);
        string[] words = ["Alex Morgan", "Backcountry Guide", "Moonlit Mountain Tours", "100 Summit Road", "Anytown, USA", "(555) 555-0100", "alex@example.com", "example.com"];
        int n = 0;
        foreach (var i in d.Items) if (i.Kind == ItemKind.Text) i.Text = words[n++];
        d.Panel.Enabled = true;
        d.Qr.Enabled = true;
        File.WriteAllBytes(Path.Combine(folder, "laser.png"), CardRenderer.LaserPng(d, out _));
        File.WriteAllBytes(Path.Combine(folder, "card.png"), CardRenderer.Preview(d, 1680));
    }
}
