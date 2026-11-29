#:property TargetFramework=net10.0
// build.sh's steps that make the romfs smaller without changing what the app reads (2026-11-29):
//   dedupe <dir>             identical images ship once; the other names go to <dir>/aliases.tsv (PackageFiles reads it)
//   strip <dir> <lists>      zeroes the IL of methods Mono compiled ahead of time, as .NET's ILStrip does
//                            (src/tasks/MonoTargetsTasks/ILStrip): full AOT never runs that IL, and zeros compress to nothing
//   compress <file>...       file -> file.br: an 8-byte little-endian length, then Brotli (main.c and PackageFiles unpack it)
using System.Buffers.Binary;
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;

switch (args.FirstOrDefault())
{
    case "dedupe": Dedupe(args[1]); break;
    case "strip": Strip(args[1], args[2]); break;
    case "compress": foreach (var file in args[1..]) Compress(file); break;
    default: Console.Error.WriteLine("usage: dedupe <dir> | strip <dir> <lists> | compress <file>..."); return 2;
}
return 0;

static void Dedupe(string dir)
{
    // Images only: other package files are also read by path (the test scripts, cacert.pem).
    var groups = Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories)
        .Select(path => (Name: Path.GetRelativePath(dir, path).Replace('\\', '/'), Path: path))
        .OrderBy(file => file.Name, StringComparer.Ordinal)
        .GroupBy(file => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file.Path))));
    var aliases = new List<string>();
    long saved = 0;
    foreach (var group in groups)
    {
        var kept = group.First();
        foreach (var copy in group.Skip(1))
        {
            saved += new FileInfo(copy.Path).Length;
            File.Delete(copy.Path);
            aliases.Add($"{copy.Name}\t{kept.Name}");
        }
    }
    File.WriteAllLines(Path.Combine(dir, "aliases.tsv"), aliases);
    Console.WriteLine($"dedupe: {aliases.Count} copies removed, {saved} bytes");
}

static void Strip(string dir, string lists)
{
    long zeroed = 0;
    foreach (var list in Directory.GetFiles(lists, "*.txt"))
    {
        // Mono's trimming-eligible-methods-outfile: the assembly's path, its MVID, then one hex method token per line.
        var lines = File.ReadAllLines(list);
        if (lines.Length < 3)
            continue;
        var assembly = Path.Combine(dir, Path.GetFileName(lines[0]));
        var bytes = File.ReadAllBytes(assembly);
        using (var pe = new PEReader(new MemoryStream(bytes, writable: false)))
        {
            var metadata = pe.GetMetadataReader();
            var mvid = metadata.GetGuid(metadata.GetModuleDefinition().Mvid);
            if (!Guid.TryParse(lines[1], out var listed) || listed != mvid)
                throw new InvalidDataException($"{list} lists methods of another build of {Path.GetFileName(assembly)}");
            // A body several methods share is zeroed only when all of them were compiled.
            var rvaOf = new Dictionary<int, int>();
            var uses = new Dictionary<int, int>();
            foreach (var handle in metadata.MethodDefinitions)
            {
                var rva = metadata.GetMethodDefinition(handle).RelativeVirtualAddress;
                rvaOf[MetadataTokens.GetToken(handle)] = rva;
                uses[rva] = uses.GetValueOrDefault(rva) + 1;
            }
            foreach (var line in lines.Skip(2).Where(line => line.Length > 0))
                if (rvaOf.TryGetValue(Convert.ToInt32(line, 16), out var rva))
                    uses[rva]--;
            foreach (var (rva, left) in uses)
            {
                if (rva == 0 || left != 0)
                    continue;
                var size = pe.GetMethodBody(rva).Size;
                var section = pe.PEHeaders.GetContainingSectionIndex(rva);
                var offset = pe.PEHeaders.SectionHeaders[section].PointerToRawData + rva - pe.PEHeaders.SectionHeaders[section].VirtualAddress;
                var header = (bytes[offset] & 0b11) == 0b10 ? 1 : 4;
                if (header == 1)
                    bytes[offset] = 0b10;  // a tiny header carries the code size: now 0
                Array.Clear(bytes, offset + header, size - header);
                zeroed += size - header;
            }
        }
        File.WriteAllBytes(assembly, bytes);
    }
    Console.WriteLine($"strip: {zeroed} bytes of IL zeroed");
}

static void Compress(string file)
{
    var data = File.ReadAllBytes(file);
    var packed = new byte[8 + BrotliEncoder.GetMaxCompressedLength(data.Length)];
    BinaryPrimitives.WriteInt64LittleEndian(packed, data.Length);
    if (!BrotliEncoder.TryCompress(data, packed.AsSpan(8), out var written, quality: 11, window: 24))
        throw new InvalidDataException($"{file} did not compress");
    // Checked before the original goes: the app has no other copy.
    var back = new byte[data.Length];
    if (!BrotliDecoder.TryDecompress(packed.AsSpan(8, written), back, out var length) || length != data.Length || !back.AsSpan().SequenceEqual(data))
        throw new InvalidDataException($"{file} does not unpack to itself");
    File.WriteAllBytes(file + ".br", packed[..(8 + written)]);
    File.Delete(file);
    Console.WriteLine($"compress: {Path.GetFileName(file)} {data.Length} -> {8 + written}");
}
