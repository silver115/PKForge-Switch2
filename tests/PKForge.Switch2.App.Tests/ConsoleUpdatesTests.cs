using System.Text;
using System.Text.RegularExpressions;
using PKForge.App.Services;
using PKForge.Switch2;

namespace PKForge.Switch2.App.Tests;

[Collection("ConsoleHttps")]
public sealed class ConsoleUpdatesTests : IDisposable
{
    public void Dispose() => ConsoleHttps.Default = null;

    static byte[] Release(string tag, string asset) => GiftUpdatesTests.Ok(Encoding.UTF8.GetBytes(
        $$"""{"tag_name":"{{tag}}","html_url":"https://github.com/silver115/PKForge-Switch2/releases/tag/{{tag}}","assets":[{"name":"{{asset}}","browser_download_url":"https://example.invalid/{{asset}}","size":204603601}]}"""));

    [Fact]
    public async Task NewerNro_IsOffered()
    {
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(Release("v9.9.9", "PKForge.nro")));
        var check = await ConsoleUpdates.CheckAsync(default);
        Assert.True(check.IsAvailable);
        Assert.Equal("v9.9.9", check.Update!.Version);
        Assert.Equal(204603601L, check.Update.SizeBytes);
    }

    [Fact]
    public async Task SameVersion_IsUpToDate()
    {
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(Release("v" + AppHost.ReleaseVersion, "PKForge.nro")));
        var check = await ConsoleUpdates.CheckAsync(default);
        Assert.False(check.IsAvailable);
        Assert.Equal($"PKForge Console {AppHost.ReleaseVersion} is up to date.", check.Message);
    }

    [Fact]
    public async Task ReleaseWithoutNro_IsAnError()
    {
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(Release("v9.9.9", "PKForge.apk")));
        await Assert.ThrowsAsync<InvalidDataException>(() => ConsoleUpdates.CheckAsync(default));
    }

    [Fact]
    public void ReleaseVersion_MatchesTheMakefile()
    {
        // Walk up from the folder holding switch2/host/Makefile.
        var makefile = File.ReadAllText(Path.Combine(AssetListTests.RepoRoot(), "switch2", "host", "Makefile"));
        Assert.Equal(AppHost.ReleaseVersion, Regex.Match(makefile, @"^APP_VERSION\s*:=\s*(\S+)", RegexOptions.Multiline).Groups[1].Value);
    }
}
