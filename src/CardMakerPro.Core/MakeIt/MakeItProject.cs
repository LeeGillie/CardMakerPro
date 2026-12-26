using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CardMakerPro.Imaging;
using CardMakerPro.Lettering;
using SkiaSharp;

namespace CardMakerPro.MakeIt;

/// <summary>
/// Writes WeCreat MakeIt project files (.wws) for the Lumos Ultra.
/// <para>
/// The files are plain JSON, the form MakeIt itself wrote up to version 3.0.5 and still opens;
/// newer versions save in a format of their own, which this program does not read or write.
/// Fields follow projects saved by MakeIt 3.0.8: Fabric.js 5.3 objects in canvas millimetres,
/// one entry per object in processList, and one row per object in layerDataList, grouped under
/// a row per colour. pathPlanning LAYER makes MakeIt work through them in that order.
/// </para>
/// <para>
/// Units: power %, speed mm/s, frequency kHz, pulseWidth ns, dotDuration µs, lineDesity (MakeIt's
/// spelling) lines per cm, dpi lines per inch.
/// </para>
/// </summary>
public static class MakeItProject
{
    public const string MaterialName = "Black Anodized Cards 0.18mm in 6-Card Jig";
    private const string PictureColour = "#000000", LetterColour = "#FFA500";

    /// <param name="Cards">Cards in the file.</param>
    /// <param name="Minutes">Rough engraving time.</param>
    public sealed record Result(string Json, int Cards, double Minutes);

    /// <summary>Every filled slot of the tray, placed for the jig.</summary>
    public static Result WriteTray(Tray tray, JigProfile jig, DateTimeOffset when, IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        var w = new Writer(tray.Name, jig);
        var made = new Dictionary<string, (byte[] Png, byte[] Thumb, double Dots)>();
        double minutes = 0;
        for (int i = 0; i < Tray.SlotCount; i++)
        {
            cancel.ThrowIfCancellationRequested();
            if (tray.Slots[i] is not { } card) continue;
            progress?.Report($"Preparing card {i + 1} …");
            var at = jig.Slots[i];
            if (card.Picture is not null || card.Qr.Enabled)
            {
                string key = CardRenderer.Key(card);
                if (!made.TryGetValue(key, out var p))
                    made[key] = p = (CardRenderer.LaserPng(card, out double dots), CardRenderer.Preview(card, 48), dots);
                if (p.Dots > 0) { w.Picture($"{i + 1} {card.Name}", p.Png, p.Thumb, at); minutes += p.Dots * 640e-6 / 60; }
            }
            foreach (var item in card.Items)
            {
                using var o = TextOutliner.Build(item);
                if (o is null) continue;
                w.Shape($"{i + 1} {(item.Kind == ItemKind.Line ? "Line" : item.Text.Trim())}", o.Path, at, CardSpec.ArtWidth / 2, CardSpec.ArtHeight / 2);
                minutes += o.Bounds.Width * o.Bounds.Height * 40 / 250 / 60 * 1.3;
            }
            w.CoverCard(card, at);
        }
        progress?.Report("Writing the file …");
        return new(w.Finish(when), tray.Used, minutes);
    }

    /// <summary>The calibration test: a 76 x 44 mm frame and the slot number, one per card.</summary>
    public static Result WriteCalibration(JigProfile jig, IReadOnlyCollection<int> slots, DateTimeOffset when)
    {
        var w = new Writer("Card Maker Pro calibration", jig);
        const double cx = Calibration.Width / 2, cy = Calibration.Height / 2;
        foreach (int i in slots.Order())
        {
            using var frame = new SKPath { FillType = SKPathFillType.Winding };
            // The outer edge is what gets measured; the inner edge runs the other way round so the middle stays empty.
            frame.AddRect(new SKRect(0, 0, (float)Calibration.Width, (float)Calibration.Height), SKPathDirection.Clockwise);
            frame.AddRect(new SKRect(0.25f, 0.25f, (float)Calibration.Width - 0.25f, (float)Calibration.Height - 0.25f), SKPathDirection.CounterClockwise);
            w.Shape($"{i + 1} frame", frame, jig.Slots[i], cx, cy);
            using var number = TextOutliner.Text((i + 1).ToString(), "Montserrat", true, 14, cx, cy + 7, TextAlign.Centre, 0)!;
            w.Shape($"{i + 1} number", number.Path, jig.Slots[i], cx, cy);
            using var up = TextOutliner.Text("TOP LEFT", "Montserrat", false, 2, 3, 6, TextAlign.Left, 0)!;
            w.Shape($"{i + 1} top left", up.Path, jig.Slots[i], cx, cy);
        }
        return new(w.Finish(when), slots.Count, slots.Count * 0.15);
    }

    /// <summary>
    /// The card material as a file for MakeIt's Material preview, Import. With it in the library,
    /// MakeIt has the right thickness (so the right focus) whenever the material is picked.
    /// </summary>
    public static string WriteMaterial(JigProfile jig)
    {
        double t = Math.Round(jig.SurfaceHeight, 3);
        using var pic = new SKBitmap(400, 400);
        pic.Erase(new SKColor(16, 16, 18));
        using (var c = new SKCanvas(pic))
        using (var p = new SKPaint { Color = new SKColor(200, 202, 206), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 8 })
            c.DrawRoundRect(60, 110, 280, 177, 14, 14, p);
        using var img = SKImage.FromBitmap(pic);
        using var png = img.Encode(SKEncodedImageFormat.Png, 100);
        var mat = new JsonObject
        {
            ["mode"] = MaterialModes(), ["isGalvanometer"] = true,
            ["id"] = "6d1f7b42-3a0e-5c58-9a57-0c4b8b6f2e18", ["type"] = "custom", ["isDef"] = false,
            ["deviceType"] = "lumosUltra", ["power"] = "5w", ["title"] = MaterialName,
            ["reference"] = new JsonObject { ["param"] = new JsonObject(), ["originalImg"] = "", ["referenceImg"] = DataUrl(png.ToArray()) },
            ["thickness"] = t, ["thicknessList"] = new JsonArray(t), ["version"] = "3.0.6",
            ["cylinder"] = new JsonObject { ["perimeter"] = 314.16, ["diameter"] = 100, ["cylinderEnabled"] = false },
        };
        return new JsonArray(mat).ToJsonString(Plain);
    }

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly string ModesText = System.Text.Encoding.UTF8.GetString(Fonts.Resource("makeit-uv-settings.json"));

    /// <summary>The UV recipe: every process block MakeIt expects, with the picture and lettering settings that were tested.</summary>
    private static JsonObject Modes(bool custom)
    {
        var m = JsonNode.Parse(ModesText)!.AsObject();
        foreach (var (_, block) in m) block!.AsObject()["isCustomMaterialParameters"] = custom;
        return m;
    }

    /// <summary>The same for a material, where MakeIt keeps no dithering choice (projects carry it per object).</summary>
    private static JsonObject MaterialModes()
    {
        var m = Modes(true);
        m["bitmapEngrave"]!.AsObject().Remove("imgRevertMode");
        return m;
    }

    private static string DataUrl(byte[] png) => "data:image/png;base64," + Convert.ToBase64String(png);

    private sealed class Writer(string name, JigProfile jig)
    {
        private readonly JsonArray _objects = [];
        private readonly JsonObject _process = [];
        private readonly List<JsonObject> _pictures = [], _letters = [];
        private readonly SKBitmap _cover = MakeCover();
        private readonly string _canvas = "canvas-" + Guid.NewGuid();

        private static SKBitmap MakeCover() { var b = new SKBitmap(420, 420); b.Erase(SKColors.White); return b; }

        /// <summary>Art millimetres to canvas millimetres: turned about the card's centre, then moved there.</summary>
        private static Func<double, double, (double, double)> Map(SlotPosition at, double cx, double cy)
        {
            double a = at.Angle * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            return (x, y) => (at.X + (x - cx) * c - (y - cy) * s, at.Y + (x - cx) * s + (y - cy) * c);
        }

        private JsonObject Common(string type, string id, double left, double top, double width, double height, string mode) => new()
        {
            ["type"] = type, ["version"] = "5.3.0", ["originX"] = "left", ["originY"] = "top",
            ["left"] = Math.Round(left, 4), ["top"] = Math.Round(top, 4), ["width"] = Math.Round(width, 4), ["height"] = Math.Round(height, 4),
            ["fill"] = "", ["stroke"] = "", ["strokeWidth"] = 0, ["strokeDashArray"] = null, ["strokeLineCap"] = "butt",
            ["strokeDashOffset"] = 0, ["strokeLineJoin"] = "miter", ["strokeUniform"] = false, ["strokeMiterLimit"] = 4,
            ["scaleX"] = 1, ["scaleY"] = 1, ["angle"] = 0, ["flipX"] = false, ["flipY"] = false, ["opacity"] = 1, ["shadow"] = null,
            ["visible"] = true, ["backgroundColor"] = "", ["fillRule"] = "nonzero", ["paintFirst"] = "fill",
            ["globalCompositeOperation"] = "source-over", ["skewX"] = 0, ["skewY"] = 0,
            ["id"] = id, ["name"] = "element", ["hasControls"] = true, ["isLock"] = true,
            ["originStroke"] = PictureColour, ["originStrokeForCut"] = PictureColour, ["sequence"] = _objects.Count + 1,
            ["processMode"] = mode, ["isIgnoreWork"] = false, ["selectable"] = true,
        };

        private void Add(JsonObject o, string id, string label, string mode, string colour, string thumb, List<JsonObject> rows)
        {
            _objects.Add(o);
            _process[id] = new JsonObject { ["mode"] = Modes(true), ["processMode"] = mode, ["isGalvanometer"] = true };
            rows.Add(new JsonObject { ["id"] = id, ["parentGroupID"] = "", ["base64"] = thumb, ["type"] = "shape", ["name"] = label, ["color"] = colour, ["selected"] = false, ["show"] = true });
        }

        public void Picture(string label, byte[] png, byte[] thumb, SlotPosition at)
        {
            string id = "el-" + Guid.NewGuid();
            var (l, t) = Map(at, CardSpec.ArtWidth / 2, CardSpec.ArtHeight / 2)(0, 0);
            var o = Common("image", id, l, t, CardSpec.PixelWidth, CardSpec.PixelHeight, "bitmapEngrave");
            o["scaleX"] = CardSpec.ArtWidth / CardSpec.PixelWidth; o["scaleY"] = CardSpec.ArtWidth / CardSpec.PixelWidth;
            o["angle"] = at.Angle;
            o["cropX"] = 0; o["cropY"] = 0; o["src"] = DataUrl(png); o["crossOrigin"] = null; o["filters"] = new JsonArray();
            Add(o, id, label, "bitmapEngrave", PictureColour, DataUrl(thumb), _pictures);
        }

        public void Shape(string label, SKPath path, SlotPosition at, double cx, double cy)
        {
            string id = "el-" + Guid.NewGuid();
            var map = Map(at, cx, cy);
            var commands = TextOutliner.Commands(path, map);
            using var turned = new SKPath(path);
            var m = SKMatrix.CreateRotationDegrees((float)at.Angle, (float)cx, (float)cy).PostConcat(SKMatrix.CreateTranslation((float)(at.X - cx), (float)(at.Y - cy)));
            turned.Transform(m);
            var b = turned.TightBounds;
            var o = Common("path", id, b.Left, b.Top, b.Width, b.Height, "fillEngrave");
            o["fill"] = LetterColour; o["stroke"] = LetterColour; o["originStroke"] = LetterColour;
            o["originStrokeForCut"] = "#E61F19"; o["strokeUniform"] = true; o["isOffsetFill"] = false; o["fixed"] = false;
            o["path"] = new JsonArray(commands.Select(c => (JsonNode)new JsonArray(c.Select(v => v is string s ? JsonValue.Create(s) : (JsonNode)JsonValue.Create((double)v)).ToArray())).ToArray());
            Add(o, id, label, "fillEngrave", LetterColour, "", _letters);
            using var canvas = new SKCanvas(_cover);
            using var paint = new SKPaint { Color = SKColor.Parse(LetterColour), IsAntialias = true };
            canvas.Scale(2);
            canvas.DrawPath(turned, paint);
        }

        public void CoverCard(CardDesign card, SlotPosition at)
        {
            using var bmp = SKBitmap.Decode(CardRenderer.Preview(card, 336));
            using var canvas = new SKCanvas(_cover);
            using var paint = new SKPaint { FilterQuality = SKFilterQuality.Medium };
            float x = (float)((at.X - CardSpec.ArtWidth / 2) * 2), y = (float)((at.Y - CardSpec.ArtHeight / 2) * 2);
            canvas.DrawBitmap(bmp, new SKRect(x, y, x + (float)CardSpec.ArtWidth * 2, y + (float)CardSpec.ArtHeight * 2), paint);
        }

        public string Finish(DateTimeOffset when)
        {
            var layers = new JsonArray();
            foreach (var (colour, rows) in new[] { (PictureColour, _pictures), (LetterColour, _letters) })
            {
                if (rows.Count == 0) continue;
                layers.Add(new JsonObject { ["type"] = "color", ["id"] = colour, ["color"] = colour, ["selected"] = false, ["show"] = true, ["base64"] = "" });
                foreach (var r in rows) layers.Add(r);
            }
            using var img = SKImage.FromBitmap(_cover);
            using var cover = img.Encode(SKEncodedImageFormat.Png, 100);
            var cylinder = new JsonObject { ["perimeter"] = 314.16, ["diameter"] = 100, ["cylinderEnabled"] = false };
            var project = new JsonObject
            {
                ["name"] = name, ["deviceType"] = "LU25xx", ["zOffset"] = 0, ["crystalZOffset"] = 0, ["version"] = "3.0.8",
                ["projectId"] = "project-" + Guid.NewGuid(),
                ["canvasList"] = new JsonArray(new JsonObject
                {
                    ["id"] = _canvas, ["name"] = "canvas01", ["color"] = "#ffff00", ["objects"] = _objects,
                    ["workModeData"] = new JsonObject
                    {
                        ["baseplateDistance"] = 0, ["scanMode"] = "SCAN_ONE_WAY", ["canvasID"] = _canvas, ["perimeter"] = 314.16, ["diameter"] = 100,
                        ["workMode"] = "plane", ["pathPlanning"] = "LAYER", ["backgroundImage"] = null, ["rollerThickness"] = 0,
                        ["material"] = new JsonObject { ["materialThickness"] = jig.SurfaceHeight, ["type"] = "custom", ["materialName"] = MaterialName, ["mode"] = MaterialModes(), ["cylinder"] = cylinder },
                    },
                    ["guideLines"] = new JsonArray(), ["additional"] = new JsonObject { ["type"] = "2D" },
                }),
                ["processList"] = _process,
                ["time"] = when.ToUnixTimeMilliseconds(),
                ["currentCanvasId"] = _canvas,
                ["cover"] = DataUrl(cover.ToArray()),
                ["layerDataList"] = new JsonArray(new JsonObject { ["id"] = _canvas, ["data"] = layers }),
            };
            _cover.Dispose();
            return project.ToJsonString(Plain);
        }
    }
}
