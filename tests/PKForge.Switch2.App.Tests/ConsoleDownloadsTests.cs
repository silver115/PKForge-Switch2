using Microsoft.Maui.Storage;
using PKForge.App.Services;
using PKForge.Domain;
using PKForge.MauiLite;
using PKForge.Switch2;

namespace PKForge.Switch2.App.Tests;

[Collection("ConsoleHttps")]
public sealed class ConsoleDownloadsTests : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("console-downloads-").FullName;

    public ConsoleDownloadsTests() =>
        LitePlatform.Configure(new LitePaths(Path.Combine(_folder, "data"), Path.Combine(_folder, "cache"), Path.Combine(_folder, "preferences.json")), _ => Stream.Null);

    public void Dispose()
    {
        ConsoleHttps.Default = null;
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Client_WithoutConsole_FailsAtOnce()
    {
        ConsoleHttps.Default = null;
        await Assert.ThrowsAsync<HttpRequestException>(() => ConsoleHttps.Client.GetAsync("https://example.invalid/"));
    }

    [Fact]
    public async Task Client_RequestCancelledWhileWaiting_NeverReachesTheConnection()
    {
        var entered = new ManualResetEventSlim();
        var release = new ManualResetEventSlim();
        var connects = 0;
        var inner = GiftUpdatesTests.Answering(GiftUpdatesTests.Ok("a"u8.ToArray()));
        ConsoleHttps.Default = new ConsoleHttps(host =>
        {
            if (Interlocked.Increment(ref connects) == 1) { entered.Set(); release.Wait(); }
            return inner(host);
        });
        var first = ConsoleHttps.Client.GetAsync("https://example.invalid/a");
        Assert.True(entered.Wait(5000));
        using var cancel = new CancellationTokenSource(100);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ConsoleHttps.Client.GetAsync("https://example.invalid/b", cancel.Token));
        release.Set();
        await first;
        await Task.Delay(300);
        Assert.Equal(1, connects);
    }

    [Fact]
    public async Task ItemArt_DownloadsThroughTheConsole()
    {
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(GiftUpdatesTests.Ok("png"u8.ToArray())));
        var path = await ItemArt.GetAsync("Master Ball");
        Assert.Equal(Path.Combine(FileSystem.AppDataDirectory, "items", "master-ball.png"), path);
        Assert.Equal("png"u8.ToArray(), File.ReadAllBytes(path!));
    }

    [Fact]
    public async Task ItemLore_DownloadsThroughTheConsole()
    {
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(GiftUpdatesTests.Ok("{}"u8.ToArray())));
        Assert.NotNull(await ItemLoreSource.GetAsync("Master Ball"));
        Assert.True(File.Exists(Path.Combine(FileSystem.AppDataDirectory, "items", "lore", "master-ball.json")));
    }

    [Fact]
    public async Task ItemArt_TimeoutLeavesNoMiss()
    {
        ConsoleHttps.Default = new ConsoleHttps(_ => throw new OperationCanceledException());
        Assert.Null(await ItemArt.GetAsync("Antidote"));
        Assert.False(File.Exists(Path.Combine(FileSystem.AppDataDirectory, "items", "antidote.png.miss")));
    }

    [Fact]
    public async Task ItemLore_TimeoutLeavesNoMiss()
    {
        ConsoleHttps.Default = new ConsoleHttps(_ => throw new OperationCanceledException());
        Assert.Null(await ItemLoreSource.GetAsync("Antidote"));
        Assert.False(File.Exists(Path.Combine(FileSystem.AppDataDirectory, "items", "lore", "antidote.json.miss")));
    }

    [Fact]
    public async Task ItemArt_OfflineStillLeavesMiss()
    {
        ConsoleHttps.Default = null;
        Assert.Null(await ItemArt.GetAsync("Potion"));
        Assert.True(File.Exists(Path.Combine(FileSystem.AppDataDirectory, "items", "potion.png.miss")));
    }

    [Fact]
    public async Task Weather_ReadsThroughTheConsole()
    {
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(request => GiftUpdatesTests.Ok(request.Contains("geocoding")
            ? """{"results":[{"name":"Paris","latitude":48.85,"longitude":2.35}]}"""u8.ToArray()
            : """{"current":{"weather_code":61}}"""u8.ToArray())));
        var weather = new PokeparkWeatherService { City = "Paris" };
        Assert.Equal("Paris", (await weather.RefreshAsync())?.City);
    }

    [Fact]
    public async Task HomeRender_DownloadsThroughTheConsole()
    {
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(GiftUpdatesTests.Ok("png"u8.ToArray())));
        new SpriteService().WarmHome(new SpriteLook(25, 0, false), () => { });
        var home = Path.Combine(FileSystem.AppDataDirectory, "home");
        Assert.True(await EventuallyAsync(() => Directory.Exists(home) && Directory.EnumerateFiles(home).Any()));
    }

    [Fact]
    public void BdspIcon_KnowsPikachu()
    {
        Assert.True(BdspIconSource.TryGetUrl("bdsp/25-0.png", out var url));
        Assert.StartsWith(BdspIconSource.Root, url);
        Assert.EndsWith(".png", url);
        Assert.False(BdspIconSource.TryGetUrl("bdsp/9999-0.png", out _));
    }

    [Fact]
    public async Task BdspIcon_DownloadsOnDemand()
    {
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(GiftUpdatesTests.Ok("png"u8.ToArray())));
        new SpriteService().TryGetBdspIcon(new SpriteLook(25, 0, false), () => { }, out _);
        Assert.True(await EventuallyAsync(() => File.Exists(Path.Combine(FileSystem.AppDataDirectory, "bdsp", "25-0.png"))));
    }

    [Fact]
    public async Task BdspIcon_NotUpstream_SendsNothing()
    {
        var asked = 0;
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(_ => { Interlocked.Increment(ref asked); return GiftUpdatesTests.Ok([]); }));
        new SpriteService().TryGetBdspIcon(new SpriteLook(9999, 0, false), () => { }, out _);
        await Task.Delay(1000);
        Assert.Equal(0, asked);
    }

    [Fact]
    public async Task BdspIcon_Failure_IsNotRetriedEachRepaint()
    {
        var asked = 0;
        var notFound = "HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\n\r\n"u8.ToArray();
        ConsoleHttps.Default = new ConsoleHttps(GiftUpdatesTests.Answering(_ => { Interlocked.Increment(ref asked); return notFound; }));
        var sprites = new SpriteService();
        var look = new SpriteLook(25, 0, false);
        sprites.TryGetBdspIcon(look, () => { }, out _);
        await Task.Delay(2000);
        var first = asked;
        sprites.TryGetBdspIcon(look, () => { }, out _);
        sprites.TryGetBdspIcon(look, () => { }, out _);
        await Task.Delay(2000);
        Assert.InRange(first, 1, BdspIcons.Candidates(look).Count);
        Assert.Equal(first, asked);
    }

    // Polls every 100 ms for 10 s; Tasks 2 and 3 reuse it.
    static async Task<bool> EventuallyAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100; i++)
        {
            if (condition()) return true;
            await Task.Delay(100);
        }
        return condition();
    }
}
