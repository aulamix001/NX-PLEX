using System.Text.RegularExpressions;

namespace NxPlex;

internal enum ChannelMode
{
    Automatic, Stereo, MonoToStereo, Mono
}

internal sealed record PluginVariant(CatalogPlugin Plugin, ChannelMode Mode)
{
    private static readonly Regex ModeSuffix = new(
        @"(?:[\s_-]+|\s*\()(?<mode>mono\s*(?:[/→-]|to)\s*stereo|mono2stereo|m\s*(?:[/→-]|to)\s*st|stereo|mono)\)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public string Abbreviation => Mode switch
    {
        ChannelMode.Stereo => "ST",
        ChannelMode.MonoToStereo => "M→ST",
        ChannelMode.Mono => "M",
        _ => "Auto"
    };

    public string Caption => Mode switch
    {
        ChannelMode.Stereo => "Stereo",
        ChannelMode.MonoToStereo => "Mono → Stereo",
        ChannelMode.Mono => "Mono",
        _ => "Configuração do REAPER"
    };

    public static (string Title, ChannelMode Mode) Parse(CatalogPlugin plugin)
    {
        var title = plugin.ProductTitle;
        var match = ModeSuffix.Match(title);
        if (!match.Success)
            return (title, ChannelMode.Automatic);
        var mode = match.Groups["mode"].Value.ToLowerInvariant() switch
        {
            "stereo" => ChannelMode.Stereo,
            "mono" => ChannelMode.Mono,
            _ => ChannelMode.MonoToStereo
        };
        return (title[..match.Index].TrimEnd(' ', '-', '_'), mode);
    }
}

internal sealed record PluginEntry(string Title, PluginVariant[] Variants)
{
    public PluginVariant Default => Variants.FirstOrDefault(variant => variant.Mode == ChannelMode.Stereo)
        ?? Variants[0];
    public CatalogPlugin Plugin => Default.Plugin;

    public static IEnumerable<PluginEntry> Group(IEnumerable<CatalogPlugin> plugins) => plugins
        .Select(plugin => (Plugin: plugin, Variant: PluginVariant.Parse(plugin)))
        .GroupBy(item => (item.Variant.Title.ToUpperInvariant(),
            item.Plugin.Manufacturer.ToUpperInvariant(), item.Plugin.Format, item.Plugin.Section))
        .SelectMany(group =>
        {
            var items = group.ToArray();
            if (items.All(item => item.Variant.Mode == ChannelMode.Automatic)
                || items.GroupBy(item => item.Variant.Mode).Any(mode => mode.Count() > 1))
                return items.Select(item => new PluginEntry(item.Variant.Title,
                    [new PluginVariant(item.Plugin, item.Variant.Mode)]));
            return new[] { new PluginEntry(items[0].Variant.Title,
                items.Select(item => new PluginVariant(item.Plugin, item.Variant.Mode)).ToArray()) };
        });
}
