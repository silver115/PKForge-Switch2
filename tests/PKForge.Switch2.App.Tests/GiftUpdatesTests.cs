using System.IO.Compression;
using System.Text;
using PKForge.App.Services;
using PKForge.MauiLite;
using PKHeX.Core;

namespace PKForge.Switch2.App.Tests;

[Collection("ConsoleHttps")]
public sealed class GiftUpdatesTests : IDisposable
{
    const string Commit = "1111111111111111111111111111111111111111";

    readonly string _folder = Directory.CreateTempSubdirectory("pkf-gift-updates-").FullName;
    readonly List<string> _asked = [];
    readonly Dictionary<string, byte[]> _served = [];

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    // One request and its answer, as a connection the server closes.
    sealed class Connection(Func<string, byte[]> answer) : Stream
    {
        readonly MemoryStream _request = new();
        MemoryStream? _reply;
        public override void Write(byte[] buffer, int offset, int count) => _request.Write(buffer, offset, count);
        public override int Read(byte[] buffer, int offset, int count) =>
            (_reply ??= new MemoryStream(answer(Encoding.ASCII.GetString(_request.ToArray())))).Read(buffer, offset, count);
        public override void Flush() { }
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    static byte[] Http(string head, byte[] body) => [.. Encoding.ASCII.GetBytes(head + "\r\n\r\n"), .. body];

    internal static byte[] Ok(byte[] body) => Http($"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}", body);

    internal static Func<string, Stream> Answering(byte[] reply) => _ => new Connection(_ => reply);
    internal static Func<string, Stream> Answering(Func<string, byte[]> answer) => _ => new Connection(answer);

    Stream Server(string host) => new Connection(request =>
    {
        var url = host + request.Split(' ')[1];
        _asked.Add(url);
        return _served.TryGetValue(url, out var body) ? Ok(body) : Http("HTTP/1.1 404 Not Found\r\nContent-Length: 0", []);
    });

    static byte[] Card(int cardId) => new WA9 { CardID = cardId, Species = (ushort)Species.Yveltal, CardType = WA9.GiftType.Pokemon }.Write().ToArray();

    // The pack the app ships holds one card, for every generation asked.
    static Stream Pack(string name)
    {
        var packed = new MemoryStream();
        using (var gz = new GZipStream(packed, CompressionLevel.Fastest, leaveOpen: true))
        using (var writer = new BinaryWriter(gz))
        {
            var path = Encoding.UTF8.GetBytes("ZA/Wondercards/shipped.wa9");
            var card = Card(1);
            writer.Write(1);
            writer.Write((ushort)path.Length);
            writer.Write(path);
            writer.Write(card.Length);
            writer.Write(card);
        }
        packed.Position = 0;
        return packed;
    }

    static string Tree(params (string Path, byte[] Data, string? Sha)[] files) =>
        "{\"truncated\":false,\"tree\":[" + string.Join(',', files.Select(file =>
            $"{{\"path\":\"{file.Path}\",\"type\":\"blob\",\"sha\":\"{file.Sha ?? GiftUpdates.BlobId(file.Data)}\",\"size\":{file.Data.Length}}}")) + "]}";

    void Serve(string gen9Tree, string commit = Commit)
    {
        _served["raw.githubusercontent.com/kwsch/PKHeX/master/PKHeX.Core/Legality/Encounters/Data/Live/EncounterServerDate.cs"] = Encoding.UTF8.GetBytes(Dates(""));
        _served["api.github.com/repos/projectpokemon/EventsGallery/commits/master"] = Encoding.ASCII.GetBytes(commit);
        var trees = $"api.github.com/repos/projectpokemon/EventsGallery/git/trees/{commit}:Released/";
        _served[trees + "Gen%207/Switch?recursive=1"] = Encoding.UTF8.GetBytes(Tree());
        _served[trees + "Gen%208?recursive=1"] = Encoding.UTF8.GetBytes(Tree());
        _served[trees + "Gen%209?recursive=1"] = Encoding.UTF8.GetBytes(gen9Tree);
    }

    static string Raw(string path) => $"raw.githubusercontent.com/projectpokemon/EventsGallery/{Commit}/Released/Gen%209/{path}";

    static string Dates(string lines) => $$"""
        public static class EncounterServerDate
        {
            private static readonly Dictionary<int, DistributionWindow> WA9Gifts = new()
            {
        {{lines}}
            };
        }
        """;

    [Fact]
    public void BlobId_IsGitsOwn() => Assert.Equal("ce013625030ba8dba906f756967f9e9ca394464a", GiftUpdates.BlobId("hello\n"u8.ToArray()));

    [Fact]
    public void Get_ReadsAPlainAndAChunkedBody()
    {
        Assert.Equal("hello"u8.ToArray(), GiftUpdates.Get(Answering(Ok("hello"u8.ToArray())), "host", "/", 100));
        Assert.Equal("hello world"u8.ToArray(), GiftUpdates.Get(Answering(
            Http("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked", "5\r\nhello\r\n6;x=1\r\n world\r\n0\r\n\r\n"u8.ToArray())), "host", "/", 100));
    }

    public static TheoryData<string> BadAnswers => [
        "HTTP/1.1 404 Not Found\r\nContent-Length: 5\r\n\r\nhello",
        "HTTP/1.1 302 Found\r\nLocation: https://elsewhere/\r\nContent-Length: 0\r\n\r\n",
        "HTTP/1.1 200 OK\r\nContent-Length: 9\r\n\r\nhello",                      // cut short
        "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n",   // cut short
        "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\nzz\r\nhello\r\n0\r\n\r\n",
        "HTTP/1.1 200 OK\r\n\r\nhello",                                          // no way to tell it is whole
        "HTTP/1.1 200 OK\r\nContent-Length: 101\r\n\r\n",                        // over the limit
        "not http",
        "",
    ];

    [Theory, MemberData(nameof(BadAnswers))]
    public void Get_RefusesAnythingButAWholeAnswer(string reply) =>
        Assert.Throws<IOException>(() => GiftUpdates.Get(Answering(Encoding.ASCII.GetBytes(reply)), "host", "/", 100));

    [Fact]
    public async Task ConsoleHttps_KeepsTheStatusAndTheBody()
    {
        using var ok = new HttpClient(new ConsoleHttps(Answering(Ok("hello"u8.ToArray()))));
        Assert.Equal("hello", await ok.GetStringAsync("https://api.github.com/x"));
        using var limited = new HttpClient(new ConsoleHttps(Answering(Http("HTTP/1.1 403 Forbidden\r\nContent-Length: 2", "{}"u8.ToArray()))));
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await limited.GetAsync("https://api.github.com/x")).StatusCode);
    }

    [Fact]
    public void ApplyDates_AddsWrittenOutDates_AndSkipsTheRest()
    {
        GiftUpdates.ApplyDates(Dates("""
                    {29001, new(2026, 12, 10, 2027, 02, 04)}, // Shiny Yveltal
                  //{29002, new(2026, 12, 10, 2027, 02, 04)}, // not out yet
                    {29003, new(2026, 13, 40)}, // no such day
                    {29004, HOME3}, // a name, not a date
                    {0x7150, new(2026, 01, 02, +2)},
            """));

        Assert.True(new WA9 { CardID = 29001 }.GetDistributionWindow(out var window));
        Assert.Equal(new DistributionWindow(2026, 12, 10, 2027, 02, 04), window);
        Assert.All([29002, 29003, 29004], card => Assert.False(new WA9 { CardID = card }.GetDistributionWindow(out _)));
        Assert.True(new WA9 { CardID = 0x7150 }.GetDistributionWindow(out window));
        Assert.Equal(new DistributionWindow(2026, 01, 02, 2), window);
    }

    [Fact]
    public void Check_DownloadsOnlyCardsTheAppLacks_ThenAsksNoMoreUntilTheGalleryChanges()
    {
        var yveltal = Card(2);
        Serve(Tree(("ZA/Wondercards/shipped.wa9", Card(1), null), ("ZA/Wondercards/1700 ZA - Yveltal é.wa9", yveltal, null), ("ZA/readme.txt", [1], null)));
        _served[Raw("ZA/Wondercards/1700%20ZA%20-%20Yveltal%20%C3%A9.wa9")] = yveltal;

        Assert.Equal(1, GiftUpdates.Check(_folder, Server, Pack));

        Assert.Equal(yveltal, File.ReadAllBytes(Path.Combine(_folder, "g9", "ZA", "Wondercards", "1700 ZA - Yveltal é.wa9")));
        Assert.Single(_asked, url => url.Contains("/Released/Gen%209/", StringComparison.Ordinal));

        _asked.Clear();
        Assert.Equal(0, GiftUpdates.Check(_folder, Server, Pack));
        Assert.DoesNotContain(_asked, url => url.Contains("/git/trees/", StringComparison.Ordinal));
    }

    [Fact]
    public void Check_CardThatIsNotWhatTheGalleryLists_IsNotKept_AndIsAskedForAgain()
    {
        Serve(Tree(("ZA/new.wa9", Card(2), null)));
        _served[Raw("ZA/new.wa9")] = Card(3);

        Assert.Throws<IOException>(() => GiftUpdates.Check(_folder, Server, Pack));
        Assert.False(File.Exists(Path.Combine(_folder, "g9", "ZA", "new.wa9")));

        _served[Raw("ZA/new.wa9")] = Card(2);
        Assert.Equal(1, GiftUpdates.Check(_folder, Server, Pack));
    }

    [Theory]
    [InlineData("../../escape.wa9")]
    [InlineData("ZA/../../../escape.wa9")]
    [InlineData("ZA//escape.wa9")]
    [InlineData("/escape.wa9")]
    public void Check_PathOutsideTheFolder_IsSkipped(string path)
    {
        Serve(Tree((path, Card(2), null)));

        Assert.Equal(0, GiftUpdates.Check(_folder, Server, Pack));
        Assert.DoesNotContain(_asked, url => url.Contains("escape", StringComparison.Ordinal));
    }

    [Fact]
    public void Check_AnswerThatIsNoCommit_IsRefused()
    {
        Serve(Tree());
        _served["api.github.com/repos/projectpokemon/EventsGallery/commits/master"] = "../../../evil"u8.ToArray();

        Assert.Throws<IOException>(() => GiftUpdates.Check(_folder, Server, Pack));
    }

    [Fact]
    public void Start_OnByDefault_AndTurnedOffInSettings_DoesNotGoOnline()
    {
        LitePlatform.Configure(new LitePaths(Path.Combine(_folder, "data"), Path.Combine(_folder, "cache"), Path.Combine(_folder, "preferences.json")),
            _ => Stream.Null);
        Assert.True(GiftUpdates.IsOn);

        GiftUpdates.Set(false);
        GiftUpdates.Start(_folder, _ => throw new InvalidOperationException("went online"), Pack);

        Assert.Equal("off in Settings", GiftUpdates.Status);
    }

    [Fact]
    public void CopyInto_PutsDownloadedCardsBesideTheUnpackedOnes()
    {
        var unpacked = Directory.CreateDirectory(Path.Combine(_folder, "cache")).FullName;
        Directory.CreateDirectory(Path.Combine(_folder, "g9", "ZA"));
        File.WriteAllBytes(Path.Combine(_folder, "g9", "ZA", "new.wa9"), Card(2));

        GiftUpdates.CopyInto(_folder, unpacked, 9);
        GiftUpdates.CopyInto(_folder, unpacked, 8);

        Assert.Equal(Card(2), File.ReadAllBytes(Path.Combine(unpacked, "ZA", "new.wa9")));
        Assert.Single(Directory.GetFiles(unpacked, "*", SearchOption.AllDirectories));
    }
}
