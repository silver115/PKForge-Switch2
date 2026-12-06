using System.Diagnostics.CodeAnalysis;

namespace PKForge.App.Services;

/// <summary>Where each BDSP box icon lives upstream: the add-on's pinned commit, so a download is the same file the add-on archive holds.</summary>
internal static class BdspIconSource
{
    public const string Root = "https://raw.githubusercontent.com/BlupBlurp/bdsp-shiny-icons/3c888d6876ba1dce716699e6b17ffd8615f48083/";

    // Read on first use: the map is a few thousand lines the console may never need.
    private static readonly Lazy<Dictionary<string, string>> Map = new(() =>
    {
        using var reader = new StreamReader(typeof(BdspIconSource).Assembly.GetManifestResourceStream("PKForge.Switch2.bdspicons.tsv")!);
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        for (string? line; (line = reader.ReadLine()) is not null;)
            if (line.Split('\t') is [var cachePath, var upstream]) map[cachePath] = upstream;
        return map;
    });

    public static bool TryGetUrl(string cachePath, [NotNullWhen(true)] out string? url)
    {
        url = Map.Value.TryGetValue(cachePath, out var upstream)
            ? Root + string.Join('/', upstream.Split('/').Select(Uri.EscapeDataString))
            : null;
        return url is not null;
    }
}
