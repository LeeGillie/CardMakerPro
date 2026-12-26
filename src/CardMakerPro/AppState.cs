using System.Text.Json;
using System.Text.Json.Serialization;

namespace CardMakerPro;

/// <summary>Files this program keeps in the user's profile, beside the preferences.</summary>
internal static class AppState
{
    public static string JigFile => Path.Combine(AppPreferences.Folder, "jigs.json");
    private static string LayoutFile => Path.Combine(AppPreferences.Folder, "layouts.json");

    private static JigStore? _jigs;
    public static JigStore Jigs => _jigs ??= JigStore.Load(JigFile);
    public static void SaveJigs() => Jigs.Save(JigFile);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    /// <summary>Layouts the user saved, by name.</summary>
    public static List<CardTemplate> LoadLayouts()
    {
        try { return JsonSerializer.Deserialize<List<CardTemplate>>(File.ReadAllText(LayoutFile), Json) ?? []; }
        catch (Exception) { return []; }
    }

    public static void SaveLayout(CardTemplate t)
    {
        var all = LoadLayouts();
        all.RemoveAll(x => string.Equals(x.Name, t.Name, StringComparison.OrdinalIgnoreCase));
        all.Add(t);
        Directory.CreateDirectory(AppPreferences.Folder);
        File.WriteAllText(LayoutFile, JsonSerializer.Serialize(all.OrderBy(x => x.Name).ToList(), Json));
    }

    public static byte[] Asset(string name)
    {
        using var s = typeof(AppState).Assembly.GetManifestResourceStream("CardMakerPro." + name) ?? throw new FileNotFoundException(name);
        var b = new byte[s.Length];
        s.ReadExactly(b);
        return b;
    }

    /// <summary>Embedded files under a prefix ("Jig."), as (file name, bytes).</summary>
    public static IEnumerable<(string Name, byte[] Bytes)> Assets(string prefix) =>
        typeof(AppState).Assembly.GetManifestResourceNames().Where(n => n.StartsWith("CardMakerPro." + prefix)).Select(n => (n[("CardMakerPro." + prefix).Length..], Asset(n["CardMakerPro.".Length..])));

    /// <summary>The Examples folder: beside the program (beside the .app on a Mac), or the project's own in a copy built from source.</summary>
    public static string? ExamplesFolder()
    {
        try
        {
            string start = Updates.UpdateService.CurrentLayout()?.Folder ?? AppContext.BaseDirectory;
            for (var d = new DirectoryInfo(start); d is not null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "Examples")) && Directory.EnumerateFiles(Path.Combine(d.FullName, "Examples"), "*" + Tray.Extension, SearchOption.AllDirectories).Any())
                    return Path.Combine(d.FullName, "Examples");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return null;
    }

    public static Tray SampleTray()
    {
        var t = new Tray { Name = "Sample" };
        var card = SampleCard();
        t.Fill(card, 3);
        var b = card.Clone(); b.Name = "Moon"; b.Items.Clear(); b.Panel.Enabled = false; b.Qr.Enabled = false;
        t.Fill(b, 1);
        return t;
    }

    /// <summary>The sample card (made-up person), for the demo and for trying things out.</summary>
    public static CardDesign SampleCard()
    {
        var d = new CardDesign { Name = "Sample card", Picture = Asset("Samples.Moonlit Mountains.jpg"), PictureName = "Moonlit Mountains.jpg" };
        CardTemplate.BusinessRight().ApplyTo(d);
        string[] words = ["Alex Morgan", "Backcountry Guide", "Moonlit Mountain Tours", "100 Summit Road", "Anytown, USA", "(555) 555-0100", "alex@example.com", "example.com"];
        int n = 0;
        foreach (var i in d.Items) if (i.Kind == ItemKind.Text) i.Text = words[n++];
        d.Qr = new() { Enabled = true, Content = "https://example.com" };
        return d;
    }
}
