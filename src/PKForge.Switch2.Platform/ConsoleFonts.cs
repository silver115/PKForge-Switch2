using System.Runtime.InteropServices;
using System.Text;

namespace PKForge.Switch2.Platform;

/// <summary>What <see cref="ConsoleFonts"/> needs from Skia's Switch font manager and the console.</summary>
public interface IConsoleFontNative
{
    /// <summary>Adds a face read from <paramref name="data"/>, which must stay alive for as long as the app runs.</summary>
    void Add(byte[] data, string family);

    /// <summary>Adds the console's shared font of libnx's PlSharedFontType <paramref name="type"/>; false when the
    /// console does not give it.</summary>
    bool AddShared(int type, string family);

    void SetDefault(string family);

    void Alias(string name, string family);
}

/// <summary>The fonts Skia draws with on the console, which has no font folder: PKForge's Rounded face (the default,
/// as Android's system face is there), Android's own monospace face (Droid Sans Mono), then the console's shared
/// fonts, so a character neither app face has (Chinese, Korean, symbols) still draws. Call before the first frame.</summary>
public static class ConsoleFonts
{
    public const string Rounded = "Rounded", Monospace = "Monospace", Symbols = "Symbols";

    // libnx's PlSharedFontType values, in the order a missing character is looked for.
    static readonly (int Type, string Family)[] Shared =
        [(0, "Standard"), (1, "ChineseSimplified"), (2, "ExtChineseSimplified"), (3, "ChineseTraditional"), (4, "Korean")];

    public static void Install(Func<string, Stream> open, IConsoleFontNative native)
    {
        native.Add(Read(open, "MPLUSRounded1c-Regular.ttf"), Rounded);
        native.Add(Read(open, "DroidSansMono.ttf"), Monospace);
        // ⚠, ▣ and ▸: Android draws them with Noto Sans Symbols; here its shapes and symbols blocks (70 KB).
        native.Add(Read(open, "NotoSansSymbols2-Subset.ttf"), Symbols);
        native.SetDefault(Rounded);
        native.Alias("monospace", Monospace);
        foreach (var (type, family) in Shared)
            native.AddShared(type, family);
    }

    static byte[] Read(Func<string, Stream> open, string file)
    {
        using var stream = open(file);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}

/// <summary>The console side of <see cref="IConsoleFontNative"/>: Skia's Switch font manager (patch 0004) and the
/// host's pl service call.</summary>
public sealed unsafe class NativeConsoleFonts : IConsoleFontNative
{
    const string Skia = "libSkiaSharp", Host = "pkfhost";

    [DllImport(Skia)] private static extern void sk_fontmgr_switch_add(void* data, nuint size, byte* family);
    [DllImport(Skia)] private static extern void sk_fontmgr_switch_set_default(byte* family);
    [DllImport(Skia)] private static extern void sk_fontmgr_switch_alias(byte* name, byte* family);
    [DllImport(Host)] private static extern long pkf_shared_font(int type, void** data, ulong* size);

    // Skia reads the faces straight from these arrays for as long as the app runs.
    static readonly List<GCHandle> Pinned = [];

    public void Add(byte[] data, string family)
    {
        var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
        Pinned.Add(handle);
        fixed (byte* name = Text(family))
            sk_fontmgr_switch_add((void*)handle.AddrOfPinnedObject(), (nuint)data.Length, name);
    }

    public bool AddShared(int type, string family)
    {
        void* data;
        ulong size;
        if (pkf_shared_font(type, &data, &size) < 0)
            return false;
        fixed (byte* name = Text(family))
            sk_fontmgr_switch_add(data, (nuint)size, name);
        return true;
    }

    public void SetDefault(string family)
    {
        fixed (byte* name = Text(family))
            sk_fontmgr_switch_set_default(name);
    }

    public void Alias(string name, string family)
    {
        fixed (byte* alias = Text(name))
        fixed (byte* target = Text(family))
            sk_fontmgr_switch_alias(alias, target);
    }

    static byte[] Text(string text) => Encoding.UTF8.GetBytes(text + "\0");
}
