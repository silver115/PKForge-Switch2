using Microsoft.Maui.Storage;
using PKForge.MauiLite;
using PKForge.App.Services;
using PKForge.Switch2;

namespace PKForge.Switch2.App.Tests;

[Collection("ConsoleHttps")]
public sealed class PokeparkSpritesTests
{
    [Fact]
    public async Task ParkDownloads_GoThroughTheConsoleHttps()
    {
        var folder = Directory.CreateTempSubdirectory("parksprites").FullName;
        LitePlatform.Configure(new LitePaths(Path.Combine(folder, "data"), Path.Combine(folder, "cache"), Path.Combine(folder, "preferences.json")), _ => Stream.Null);
        // credit_names.txt is cached for a week; an old copy would hide the download.
        var cached = Path.Combine(FileSystem.CacheDirectory, "pokepark-pmd-v1", "names");
        if (Directory.Exists(cached)) Directory.Delete(cached, true);
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(GiftUpdatesTests.Ok("Name\tDiscord\nAlice\t123\n"u8.ToArray())));
        try
        {
            var names = await new PokeparkSpriteService().CreditNamesAsync();
            Assert.Equal("Alice", names["123"]);
        }
        finally { ConsoleHttps.Default = null; Directory.Delete(folder, true); }
    }
}
