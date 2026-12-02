using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PKForge.Domain;
using PKHeX.Core;

namespace PKForge.App.Services;

/// <summary>
/// Keeps the Switch games' Mystery Gift data current without a new release: at each start it asks GitHub for the cards
/// EventsGallery has added and for the distribution dates in PKHeX's source. Nothing about the player or the console is
/// sent. A gift that needs new PKHeX code (a new kind of shiny check, say) still needs a new release.
/// </summary>
public static partial class GiftUpdates
{
    private const string Gallery = "projectpokemon/EventsGallery";
    private const string Api = "api.github.com";
    private const string Raw = "raw.githubusercontent.com";
    private const string DatesSource = "/kwsch/PKHeX/master/PKHeX.Core/Legality/Encounters/Data/Live/EncounterServerDate.cs";
    private const int MaxCardBytes = 1 << 16, MaxListBytes = 8 << 20;

    // The part of each generation's gallery folder that is for Switch games.
    private static readonly (int Generation, string Below)[] Parts = [(7, "Switch/"), (8, ""), (9, "")];
    private static readonly string[] CardTypes = [".wb7", ".wb7full", ".wc8", ".wc8full", ".wb8", ".wa8", ".wc9", ".wa9"];

    private static readonly Lock Gate = new();
    private static string? _folder;
    private static bool _inUse;
    private static Task? _check;

    /// <summary>What the last check did, for the console's run report.</summary>
    public static string Status { get; private set; } = "off";

    private const string SettingKey = "gift_updates";

    /// <summary>The player's setting, on unless they turned it off. Off, the gift check does not go online; what earlier checks
    /// stored is still used.</summary>
    public static bool IsOn => Preferences.Default.Get(SettingKey, true);

    /// <summary>Takes effect at the next start.</summary>
    public static void Set(bool on) => Preferences.Default.Set(SettingKey, on);

    /// <summary>Takes up what earlier checks stored, then checks in the background. No connection means no check.</summary>
    /// <param name="connect">An HTTPS connection to a host, its certificate already checked.</param>
    public static void Start(string folder, Func<string, Stream>? connect, Func<string, Stream> openPackageFile)
    {
        _folder = folder;
        try
        {
            if (File.Exists(DatesFile(folder)))
                ApplyDates(File.ReadAllText(DatesFile(folder)));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("events", $"The stored gift dates could not be read: {error.Message}");
        }
        if (connect is null)
            return;
        if (!IsOn)
        {
            Status = "off in Settings";
            return;
        }
        Status = "checking";
        _check = Task.Run(() =>
        {
            try
            {
                var cards = Check(folder, connect, openPackageFile);
                bool now;
                // PKHeX's date tables must not change under a legality check, so they wait once one may be running.
                lock (Gate)
                    if (now = !_inUse)
                        ApplyDates(File.ReadAllText(DatesFile(folder)));
                Status = $"ok: {cards} new cards{(now ? "" : ", complete at the next start")}";
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // Offline is normal: the gifts the app has stay as they are.
                Status = $"failed: {error.Message}";
            }
            AppLog.Info("events", $"Gift update {Status}");
        });
    }

    /// <summary>Before the app exits, once the connection was cancelled: the check's thread must end before Mono does.</summary>
    public static void Wait(TimeSpan limit) => _check?.Wait(limit);

    private static string DatesFile(string folder) => Path.Combine(folder, "dates.txt");

    /// <summary>From here on PKHeX's tables may be read at any time.</summary>
    public static void MarkInUse()
    {
        lock (Gate) _inUse = true;
    }

    /// <summary>Puts the downloaded cards of a generation into the folder EventArchive unpacked its pack to.</summary>
    public static void CopyInto(string unpacked, int generation)
    {
        MarkInUse();
        if (_folder is { } folder)
            CopyInto(folder, unpacked, generation);
    }

    internal static void CopyInto(string folder, string unpacked, int generation)
    {
        var from = Path.Combine(folder, $"g{generation}");
        if (!Directory.Exists(from))
            return;
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(unpacked, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.WriteAllBytes(to, File.ReadAllBytes(file));
        }
    }

    /// <summary>Stores PKHeX's current dates and every card the app lacks; returns how many cards it stored.</summary>
    internal static int Check(string folder, Func<string, Stream> connect, Func<string, Stream> openPackageFile)
    {
        Directory.CreateDirectory(folder);
        var dates = Get(connect, Raw, DatesSource, 1 << 20);
        if (!DateTable().IsMatch(Encoding.UTF8.GetString(dates)))
            throw new IOException("PKHeX's gift dates have moved");
        File.WriteAllBytes(DatesFile(folder), dates);

        var commit = Encoding.ASCII.GetString(Get(connect, Api, $"/repos/{Gallery}/commits/master", 1024, "application/vnd.github.sha")).Trim();
        if (!CommitId().IsMatch(commit))
            throw new IOException("GitHub named no gallery commit");
        // The packs' sizes too: a new release's packs are compared once more.
        var state = $"{commit} {string.Join(' ', Parts.Select(part => PackSize(openPackageFile, part.Generation)))}";
        var stateFile = Path.Combine(folder, "checked.txt");
        if (File.Exists(stateFile) && File.ReadAllText(stateFile) == state)
            return 0;

        var stored = 0;
        foreach (var (generation, below) in Parts)
        {
            var root = Path.Combine(folder, $"g{generation}");
            var known = PackedCards(openPackageFile, generation)
                .Concat(Directory.Exists(root) ? Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(File.ReadAllBytes) : [])
                .Select(BlobId).ToHashSet(StringComparer.Ordinal);
            var gallery = $"Released/Gen%20{generation}/{below}";
            using var list = JsonDocument.Parse(Get(connect, Api, $"/repos/{Gallery}/git/trees/{commit}:{gallery.TrimEnd('/')}?recursive=1", MaxListBytes));
            if (list.RootElement.GetProperty("truncated").GetBoolean())
                throw new IOException("GitHub's list of cards is incomplete");
            foreach (var file in list.RootElement.GetProperty("tree").EnumerateArray())
            {
                var path = file.GetProperty("path").GetString()!;
                var id = file.GetProperty("sha").GetString()!;
                var parts = path.Split('/');
                if (file.GetProperty("type").GetString() != "blob" || known.Contains(id)
                    || !CardTypes.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)
                    || parts.Any(part => part is "" or "." or ".." || part.Contains('\\')))
                    continue;
                var card = Get(connect, Raw, $"/{Gallery}/{commit}/{gallery}{string.Join('/', parts.Select(Uri.EscapeDataString))}", MaxCardBytes);
                if (BlobId(card) != id)
                    throw new IOException($"{path} is not the card the gallery lists");
                if (MysteryGift.GetMysteryGift(card, Path.GetExtension(path)) is null)
                    continue;
                var to = Path.Combine([root, .. (below + path).Split('/')]);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.WriteAllBytes(to, card);
                stored++;
            }
        }
        File.WriteAllText(stateFile, state);  // last: a check that failed part way runs again
        return stored;
    }

    /// <summary>Adds the dates written out in PKHeX's source to this build's tables; a line it cannot read is left out.</summary>
    internal static void ApplyDates(string source)
    {
        foreach (Match table in DateTable().Matches(source))
        {
            if (typeof(EncounterServerDate).GetField(table.Groups[1].Value, BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null)
                is not Dictionary<int, DistributionWindow> dates)
                continue;
            foreach (Match line in DateLine().Matches(table.Groups[2].Value))
            {
                try
                {
                    var card = line.Groups[1].Value;
                    var key = card.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                        ? int.Parse(card.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)
                        : int.Parse(card, CultureInfo.InvariantCulture);
                    int[] n = [.. line.Groups[2].Value.Split(',').Select(part => int.Parse(part.Trim().TrimStart('+'), CultureInfo.InvariantCulture))];
                    DistributionWindow? window = n.Length switch
                    {
                        3 => new(n[0], n[1], n[2]),
                        4 => new(n[0], n[1], n[2], checked((byte)n[3])),
                        6 => new(n[0], n[1], n[2], n[3], n[4], n[5]),
                        7 => new(n[0], n[1], n[2], n[3], n[4], n[5], checked((byte)n[6])),
                        _ => null,
                    };
                    if (window is { } known)
                        dates[key] = known;
                }
                catch (Exception error) when (error is FormatException or OverflowException or ArgumentOutOfRangeException)
                {
                }
            }
        }
    }

    [GeneratedRegex(@"Dictionary<int, DistributionWindow> (\w+) = new\(\)\s*\{(.*?)\n\s*\};", RegexOptions.Singleline)]
    private static partial Regex DateTable();

    [GeneratedRegex(@"^\s*\{\s*(0x[0-9A-Fa-f]+|\d+)\s*,\s*new\(([\d\s,+]+)\)\s*\}", RegexOptions.Multiline)]
    private static partial Regex DateLine();

    [GeneratedRegex("^[0-9a-f]{40}$")]
    private static partial Regex CommitId();

    /// <summary>Git's name for a file's content, which GitHub lists beside its path.</summary>
    internal static string BlobId(byte[] data) =>
        Convert.ToHexStringLower(SHA1.HashData([.. Encoding.ASCII.GetBytes($"blob {data.Length}\0"), .. data]));

    private static string PackName(int generation) => $"events/events-g{generation}.bin.gz";

    private static long PackSize(Func<string, Stream> openPackageFile, int generation)
    {
        using var pack = openPackageFile(PackName(generation));
        return pack.Length;
    }

    // tools/EventGen/pack.py's format, as EventArchive reads it.
    private static List<byte[]> PackedCards(Func<string, Stream> openPackageFile, int generation)
    {
        using var pack = openPackageFile(PackName(generation));
        using var reader = new BinaryReader(new GZipStream(pack, CompressionMode.Decompress), Encoding.UTF8);
        var cards = new List<byte[]>();
        for (var left = reader.ReadInt32(); left > 0; left--)
        {
            reader.ReadBytes(reader.ReadUInt16());
            cards.Add(reader.ReadBytes(reader.ReadInt32()));
        }
        return cards;
    }

    /// <summary>One HTTPS GET. Only a complete 200 answer within the limit is returned; redirects are not followed.</summary>
    internal static byte[] Get(Func<string, Stream> connect, string host, string path, int maxBytes, string accept = "*/*")
    {
        var (status, body) = Send(connect, host, path, maxBytes, accept);
        return status == 200 ? body : throw new IOException($"{host}{path}: HTTP status {status}");
    }

    // pkfhost holds one TLS connection at a time, so the gift check and Community boxes take turns.
    private static readonly Lock Wire = new();

    /// <summary>One HTTPS GET: the answer's status and its whole body within the limit; redirects are not followed.</summary>
    internal static (int Status, byte[] Body) Send(Func<string, Stream> connect, string host, string path, int maxBytes, string accept = "*/*")
    {
        using var turn = Wire.EnterScope();
        using var connection = connect(host);
        connection.Write(Encoding.ASCII.GetBytes(
            $"GET {path} HTTP/1.1\r\nHost: {host}\r\nUser-Agent: PKForge-Switch2\r\nAccept: {accept}\r\nAccept-Encoding: identity\r\nConnection: close\r\n\r\n"));
        connection.Flush();
        var received = new MemoryStream();
        var buffer = new byte[1 << 14];
        // Headers and chunk sizes come on top of the body.
        for (int read; (read = connection.Read(buffer, 0, buffer.Length)) > 0; received.Write(buffer, 0, read))
            if (received.Length + read > maxBytes + (maxBytes >> 3) + (1 << 14))
                throw new IOException($"{host}{path}: the answer is too large");
        var answer = received.GetBuffer().AsSpan(0, (int)received.Length);

        var headEnd = answer.IndexOf("\r\n\r\n"u8);
        if (headEnd < 0)
            throw new IOException($"{host}{path}: no HTTP answer");
        var head = Encoding.ASCII.GetString(answer[..headEnd]).Split("\r\n");
        if (head[0].Split(' ') is not [_, var code, ..] || !int.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out var status))
            throw new IOException($"{host}{path}: no HTTP answer");
        string? Header(string name) => head.Skip(1).Select(line => line.Split(':', 2))
            .FirstOrDefault(pair => pair.Length == 2 && pair[0].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))?[1].Trim();
        var body = answer[(headEnd + 4)..];
        byte[]? whole = null;
        if (string.Equals(Header("Transfer-Encoding"), "chunked", StringComparison.OrdinalIgnoreCase))
            whole = Unchunk(body);
        else if (int.TryParse(Header("Content-Length"), NumberStyles.None, CultureInfo.InvariantCulture, out var length) && length == body.Length)
            whole = body.ToArray();
        return whole is not null && whole.Length <= maxBytes ? (status, whole) : throw new IOException($"{host}{path}: the answer is cut short or too large");
    }

    private static byte[]? Unchunk(ReadOnlySpan<byte> body)
    {
        var whole = new MemoryStream();
        while (true)
        {
            var lineEnd = body.IndexOf("\r\n"u8);
            if (lineEnd < 0 || !int.TryParse(Encoding.ASCII.GetString(body[..lineEnd]).Split(';')[0].Trim(), NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out var size) || size < 0)
                return null;
            if (size == 0)
                return whole.ToArray();
            body = body[(lineEnd + 2)..];
            if (body.Length - 2 < size)
                return null;
            whole.Write(body[..size]);
            body = body[(size + 2)..];
        }
    }
}

/// <summary>Legality with the gallery's cards loaded, downloaded ones too: before, only opening the gallery loaded them.</summary>
public sealed class GiftAwareLegality(ILegalityService inner) : ILegalityService
{
    public LegalityReport Analyze(ISaveEngineSession session, int box, int slot)
    {
        GiftUpdates.MarkInUse();
        return inner.Analyze(session, box, slot);
    }

    // Sweeps run off the UI thread, so this is where the cards can be read from the SD card.
    public IReadOnlyList<SlotLegality> Sweep(ISaveEngineSession session, Action<int, int>? onProgress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        EventArchive.EnsureLoaded(session.Generation);
        GiftUpdates.MarkInUse();
        return inner.Sweep(session, onProgress, cancellationToken);
    }
}
