namespace NxPlex;

internal enum CatalogSection
{
    All, Effects, Instruments, Midi, Favorites
}

internal enum PluginFormat
{
    Other, Jsfx, Vst, Clap, Chain
}

internal sealed record CatalogPlugin(string Name, string Title, PluginFormat Format, CatalogSection Section)
{
    private static readonly (string Label, string[] Terms)[] CategoryRules =
    [
        ("Bass", ["bass", "kicker", "subharmonic", "low end"]),
        ("Channel Strip", ["channel strip", "channelstrip"]),
        ("Delay", ["delay", "echo"]),
        ("Drums", ["drum", "snare", "hi hat", "percussion"]),
        ("Dynamics", ["compress", "reacomp", "limiter", "gate", "expander", "transient"]),
        ("Drive", ["distort", "saturat", "overdrive", "fuzz", "waveshap"]),
        ("EQ", ["equaliz", "reaeq", " eq", "eq ", "shelf"]),
        ("Filter", ["filter", "lowpass", "highpass", "bandpass"]),
        ("Modulation", ["chorus", "flanger", "phaser", "tremolo", "vibrato"]),
        ("Multi FX", ["multi fx", "multi effect"]),
        ("Pitch", ["pitch", "reapitch", "tune", "octave"]),
        ("Reverb", ["reverb", "reaverb", "room"]),
        ("Sampler", ["sampler", "reasamplomatic"]),
        ("Spatial", ["surround", "spatial", "binaural"]),
        ("Utility", ["utility", "gain", "volume", "meter", "routing", "phase"])
    ];

    private int ManufacturerStart
    {
        get
        {
            var start = Title.EndsWith(')') ? Title.LastIndexOf(" (", StringComparison.Ordinal) : -1;
            if (start < 0)
                return -1;
            var suffix = Title[(start + 2)..^1];
            return suffix.StartsWith("Mono", StringComparison.OrdinalIgnoreCase)
                || suffix.Equals("Stereo", StringComparison.OrdinalIgnoreCase) ? -1 : start;
        }
    }

    public string Manufacturer => ManufacturerStart < 0 ? "Sem fabricante" : Title[(ManufacturerStart + 2)..^1];

    public string ProductTitle => ManufacturerStart < 0 ? Title : Title[..ManufacturerStart];

    public string Category => CategoryRules.FirstOrDefault(
        rule => rule.Terms.Any(term => Title.Contains(term, StringComparison.OrdinalIgnoreCase))).Label ?? "Unsorted";

    public static string[] Categories => ["Todas as categorias", .. CategoryRules.Select(rule => rule.Label), "Unsorted"];

    public static CatalogPlugin Parse(string name)
    {
        var delimiter = name.IndexOf(": ", StringComparison.Ordinal);
        var prefix = delimiter < 0 ? "" : name[..delimiter];
        var title = delimiter < 0 ? name : name[(delimiter + 2)..];
        var format = prefix.ToUpperInvariant() switch
        {
            "JS" => PluginFormat.Jsfx,
            "VST" or "VSTI" or "VST3" or "VST3I" => PluginFormat.Vst,
            "CLAP" or "CLAPI" => PluginFormat.Clap,
            "FXCHAIN" => PluginFormat.Chain,
            _ => PluginFormat.Other
        };
        var section = prefix.ToUpperInvariant() switch
        {
            "VSTI" or "VST3I" or "CLAPI" or "AUI" or "LVI" => CatalogSection.Instruments,
            _ when format == PluginFormat.Jsfx && title.Contains("MIDI", StringComparison.OrdinalIgnoreCase)
                => CatalogSection.Midi,
            _ => CatalogSection.Effects
        };
        if (format == PluginFormat.Chain)
            title = Path.GetFileNameWithoutExtension(title);
        return new CatalogPlugin(name, title, format, section);
    }
}

internal sealed class CatalogFavorites
{
    private readonly string path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NX-PLEX", "favoritos.txt");
    private readonly HashSet<string> names = new(StringComparer.Ordinal);

    public CatalogFavorites()
    {
        try { names.UnionWith(File.ReadAllLines(path)); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public bool Contains(string name) => names.Contains(name);

    public void Toggle(string name)
    {
        var updated = new HashSet<string>(names, StringComparer.Ordinal);
        if (!updated.Add(name))
            updated.Remove(name);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllLines(temporary, updated.OrderBy(value => value, StringComparer.Ordinal));
            File.Move(temporary, path, overwrite: true);
            names.Clear();
            names.UnionWith(updated);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
