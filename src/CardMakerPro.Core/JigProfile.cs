using System.Text.Json;

namespace CardMakerPro;

/// <summary>Centre of one card on MakeIt's canvas (mm, x right, y down) and its turn (degrees, clockwise).</summary>
public sealed record SlotPosition(double X, double Y, double Angle);

/// <summary>Where the six cards lie, and how high.</summary>
public sealed class JigProfile
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Note { get; set; } = "";
    public SlotPosition[] Slots { get; set; } = [];
    /// <summary>What MakeIt calls Thickness: the top of the card above the machine's bed, mm.</summary>
    public double SurfaceHeight { get; set; } = 4.88;
    /// <summary>When these positions were last measured on this machine; null for a built-in starting point.</summary>
    public DateTimeOffset? Calibrated { get; set; }

    public JigProfile Clone() => new() { Id = Id, Name = Name, Note = Note, Slots = [.. Slots], SurfaceHeight = SurfaceHeight, Calibrated = Calibrated };

    /// <summary>
    /// The jig in this project's jig folder. Measured 2026-12-25 on Lee Gillie's Lumos Ultra: six
    /// test cards read under a microscope, then a straight-line fit through them (every card within
    /// 0.05 mm of it). The machine's own scale differs slightly from true, which the fit includes.
    /// </summary>
    public static JigProfile Standard() => new()
    {
        Id = "cardmaker-6up", Name = "Card Maker Pro jig (6 cards)",
        Note = "The jig supplied with this program, bolted through its centre holes.",
        Slots = [new(57.72, 40.25, .15), new(148.74, 40.29, .15), new(57.40, 106.65, .15), new(148.42, 106.70, .15), new(57.08, 173.06, .15), new(148.11, 173.10, .15)],
    };

    /// <summary>The MakerWorld six-card jig, which the calibration was made on (one of its pockets sits 0.25 mm off the grid).</summary>
    public static JigProfile MakerWorld() => new()
    {
        Id = "makerworld-6up", Name = "MakerWorld business card jig (6 cards)",
        Note = "The MakerWorld business card jig for the Lumos Ultra, mounted with its odd pocket at the top left.",
        Slots = [new(57.46, 40.24, .10), new(148.73, 40.31, .20), new(57.39, 106.64, .18), new(148.47, 106.68, .10), new(57.10, 173.08, .44), new(148.07, 173.10, 0)],
    };

    public static IReadOnlyList<JigProfile> BuiltIn => [Standard(), MakerWorld()];

    /// <summary>MakeIt's canvas for the Lumos Ultra is 210 mm square; art outside it cannot be engraved.</summary>
    public const double Canvas = 210;

    public IReadOnlyList<string> Problems()
    {
        var p = new List<string>();
        if (Slots.Length != Tray.SlotCount) { p.Add("A jig needs six slots."); return p; }
        for (int i = 0; i < 6; i++)
        {
            var s = Slots[i];
            if (s.X < 42 || s.X > Canvas - 42 || s.Y < 26.25 || s.Y > Canvas - 26.25) p.Add($"Slot {i + 1} would reach off the machine's work area.");
            if (Math.Abs(s.Angle) > 3) p.Add($"Slot {i + 1} is turned {s.Angle:0.0}°. Check the jig is seated.");
        }
        if (SurfaceHeight is < 0 or > 60) p.Add("The surface height should be between 0 and 60 mm.");
        return p;
    }
}

/// <summary>What was measured on one test card, mm: the black gaps between the burned rectangle and the card's edges.</summary>
public sealed record SlotReading(double Left, double Right, double TopAtLeft, double? TopAtRight, double Bottom);

/// <summary>
/// The test: a 76 x 44 mm rectangle and the slot's number on each card. On an 85.5 x 54 mm card
/// that is dead centre when left = right and top = bottom.
/// </summary>
public static class Calibration
{
    public const double Width = 76, Height = 44;
    /// <summary>How far apart the two readings along the top are taken, mm (3 mm in from the rectangle's corners).</summary>
    public const double TopSpan = 70;

    /// <summary>The corrected position of a slot, given what its test card showed.</summary>
    public static SlotPosition Correct(SlotPosition burned, SlotReading r)
    {
        double top = r.TopAtRight is { } tr ? (r.TopAtLeft + tr) / 2 : r.TopAtLeft;
        double turn = r.TopAtRight is { } t2 ? Math.Atan2(t2 - r.TopAtLeft, TopSpan) * 180 / Math.PI : 0;
        return new(Math.Round(burned.X + (r.Right - r.Left) / 2, 3), Math.Round(burned.Y + (r.Bottom - top) / 2, 3), Math.Round(burned.Angle - turn, 3));
    }

    /// <summary>Null when the numbers fit a credit-card-size card; otherwise what looks wrong.</summary>
    public static string? Check(SlotReading r)
    {
        double w = r.Left + r.Right + Width, top = r.TopAtRight is { } t ? (r.TopAtLeft + t) / 2 : r.TopAtLeft, h = top + r.Bottom + Height;
        if (r.Left < 0 || r.Right < 0 || r.TopAtLeft < 0 || r.Bottom < 0 || r.TopAtRight < 0) return "Gaps cannot be negative. If the rectangle ran off the card, move the jig closer first and burn again.";
        if (Math.Abs(w - CardSpec.CardWidth) > 0.8) return $"Left and right make the card {w:0.0} mm wide; it should be about {CardSpec.CardWidth:0.0}. Measure again.";
        if (Math.Abs(h - CardSpec.CardHeight) > 0.8) return $"Top and bottom make the card {h:0.0} mm tall; it should be about {CardSpec.CardHeight:0.0}. Measure again.";
        if (r.TopAtRight is { } tr && Math.Abs(tr - r.TopAtLeft) > 2.5) return "The two top gaps differ by more than 2.5 mm. Check the card was lying flat in its pocket.";
        return null;
    }
}

/// <summary>The jigs the user has: built-in ones plus their calibrated versions, in one small file.</summary>
public sealed class JigStore
{
    public string Current { get; set; } = "cardmaker-6up";
    public List<JigProfile> Calibrated { get; set; } = [];

    public JigProfile Get(string id) => (Calibrated.FirstOrDefault(p => p.Id == id) ?? JigProfile.BuiltIn.FirstOrDefault(p => p.Id == id) ?? JigProfile.Standard()).Clone();
    public JigProfile Active => Get(Current);

    public void Put(JigProfile p) { Calibrated.RemoveAll(q => q.Id == p.Id); Calibrated.Add(p.Clone()); }
    public void Reset(string id) => Calibrated.RemoveAll(p => p.Id == id);

    public static JigStore Load(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<JigStore>(File.ReadAllText(path)) is { } s)
            {
                s.Calibrated.RemoveAll(p => p.Slots.Length != Tray.SlotCount);
                return s;
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            try { File.Copy(path, path + ".unreadable", overwrite: true); } catch (Exception) { }
        }
        return new();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
