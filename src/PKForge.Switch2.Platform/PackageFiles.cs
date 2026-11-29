using System.Buffers.Binary;
using System.IO.Compression;

namespace PKForge.Switch2.Platform;

/// <summary>
/// The app's package files in the console's romfs, as switch2/host/romfs-tool.cs left them: identical images ship once,
/// with the other names in aliases.tsv ("name&lt;TAB&gt;the file it shares"), and files that compress well ship as
/// name.br, an 8-byte little-endian length followed by a Brotli stream, unpacked into memory when opened.
/// </summary>
public sealed class PackageFiles(string root)
{
    Dictionary<string, string>? _aliases;

    public Stream Open(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        _aliases ??= LoadAliases(Path.Combine(root, "aliases.tsv"));  // a second load on a race reads the same file
        var path = Path.Combine(root, _aliases.GetValueOrDefault(name, name));
        if (File.Exists(path))
            return File.OpenRead(path);
        if (File.Exists(path + ".br"))
            return new MemoryStream(Unpack(File.ReadAllBytes(path + ".br")), writable: false);
        throw new FileNotFoundException($"The app package has no {name}.", name);
    }

    public static byte[] Unpack(ReadOnlySpan<byte> packed)
    {
        var length = packed.Length >= 8 ? BinaryPrimitives.ReadInt64LittleEndian(packed) : -1;
        if (length is < 0 or > int.MaxValue)
            throw new InvalidDataException("A packed package file has no valid length.");
        var data = new byte[length];
        if (!BrotliDecoder.TryDecompress(packed[8..], data, out var written) || written != length)
            throw new InvalidDataException("A packed package file did not unpack to its length.");
        return data;
    }

    static Dictionary<string, string> LoadAliases(string file) => File.Exists(file)
        ? File.ReadLines(file).Select(line => line.Split('\t')).Where(pair => pair.Length == 2)
            .ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal)
        : [];
}
