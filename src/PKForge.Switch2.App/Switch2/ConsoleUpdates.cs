using System.Text.Json;
using PKForge.Domain;
using PKForge.Switch2;

namespace PKForge.App.Services;

/// <summary>The console's update check: it reads the Switch release repo and only reports a newer version.</summary>
public static class ConsoleUpdates
{
    public const string LatestUrl = "https://api.github.com/repos/silver115/PKForge-Switch2/releases/latest";

    public static async Task<AppUpdateCheck> CheckAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestUrl);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await ConsoleHttps.Client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var root = document.RootElement;
        var version = root.TryGetProperty("tag_name", out var tag) ? tag.GetString() : null;
        var releaseUrl = root.TryGetProperty("html_url", out var html) ? html.GetString() : null;
        if (string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(releaseUrl))
            throw new InvalidDataException("The latest release did not include a version.");
        var asset = root.TryGetProperty("assets", out var assets)
            ? assets.EnumerateArray().FirstOrDefault(a => a.TryGetProperty("name", out var name)
                && name.GetString()?.EndsWith(".nro", StringComparison.OrdinalIgnoreCase) == true)
            : default;
        if (asset.ValueKind == JsonValueKind.Undefined)
            throw new InvalidDataException("The latest release did not include PKForge.nro.");
        var downloadUrl = asset.GetProperty("browser_download_url").GetString();
        if (string.IsNullOrWhiteSpace(downloadUrl))
            throw new InvalidDataException("The latest release did not include a download URL.");
        var size = asset.TryGetProperty("size", out var sizeElement) && sizeElement.TryGetInt64(out var bytes) ? bytes : 0;
        var update = new AvailableAppUpdate(version, releaseUrl, downloadUrl, size);
        var newer = AppUpdateRules.IsNewerVersion(AppHost.ReleaseVersion, update.Version);
        return new AppUpdateCheck(newer, update, newer
            ? $"Version {update.Version} is available."
            : $"PKForge Console {AppHost.ReleaseVersion} is up to date.");
    }
}
