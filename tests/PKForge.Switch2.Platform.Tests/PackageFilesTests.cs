using System.Buffers.Binary;
using System.IO.Compression;
using Xunit;

namespace PKForge.Switch2.Platform.Tests;

public sealed class PackageFilesTests : IDisposable
{
    readonly string _root = Directory.CreateTempSubdirectory("pkf-package-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    void Write(string name, byte[] data)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, data);
    }

    // The format switch2/host/romfs-tool.cs writes.
    static byte[] Pack(byte[] data)
    {
        var packed = new byte[8 + BrotliEncoder.GetMaxCompressedLength(data.Length)];
        BinaryPrimitives.WriteInt64LittleEndian(packed, data.Length);
        Assert.True(BrotliEncoder.TryCompress(data, packed.AsSpan(8), out var written, quality: 11, window: 24));
        return packed[..(8 + written)];
    }

    static byte[] Read(Stream stream)
    {
        using (stream)
        using (var copy = new MemoryStream())
        {
            stream.CopyTo(copy);
            return copy.ToArray();
        }
    }

    [Fact]
    public void Open_PlainFile_PackedFile_AndAlias()
    {
        byte[] font = [.. Enumerable.Range(0, 100_000).Select(i => (byte)(i % 7))];
        Write("logo.png", [1, 2, 3]);
        Write("Rounded.ttf.br", Pack(font));
        Write("aliases.tsv", "gamelogo/legends--arceus.png\tlogo.png\n"u8.ToArray());
        var files = new PackageFiles(_root);

        Assert.Equal([1, 2, 3], Read(files.Open("logo.png")));
        Assert.Equal(font, Read(files.Open("Rounded.ttf")));
        Assert.Equal([1, 2, 3], Read(files.Open("gamelogo/legends--arceus.png")));
        Assert.Equal(font.Length, files.Open("Rounded.ttf").Length);  // ClearStaleEvents reads a pack's length
    }

    [Fact]
    public void Open_MissingFile_IsNotFound_WithOrWithoutAliases()
    {
        Assert.Throws<FileNotFoundException>(() => new PackageFiles(_root).Open("nothing.png"));
        Write("aliases.tsv", "a.png\tgone.png\n"u8.ToArray());
        Assert.Throws<FileNotFoundException>(() => new PackageFiles(_root).Open("a.png"));
    }

    [Fact]
    public void Unpack_DamagedFile_IsInvalidData()
    {
        var packed = Pack([.. Enumerable.Repeat((byte)5, 5000)]);
        Assert.Throws<InvalidDataException>(() => PackageFiles.Unpack(packed[..^4]));
        BinaryPrimitives.WriteInt64LittleEndian(packed, 4000);
        Assert.Throws<InvalidDataException>(() => PackageFiles.Unpack(packed));
        Assert.Throws<InvalidDataException>(() => PackageFiles.Unpack([1, 2]));
    }
}
