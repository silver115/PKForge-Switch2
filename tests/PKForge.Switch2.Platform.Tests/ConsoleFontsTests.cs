using PKForge.Switch2.Platform;
using Xunit;

namespace PKForge.Switch2.Platform.Tests;

// The fonts PKForge gives Skia's font manager on the console: its Rounded face as the default, Android's monospace
// face, then the console's own shared fonts, so a character no app font has still draws.
public class ConsoleFontsTests
{
    sealed class Native(params int[] missing) : IConsoleFontNative
    {
        public readonly List<string> Calls = [];
        public void Add(byte[] data, string family) => Calls.Add($"add {family} {data.Length}");
        public bool AddShared(int type, string family)
        {
            Calls.Add($"shared {type} {family}");
            return !missing.Contains(type);
        }
        public void SetDefault(string family) => Calls.Add($"default {family}");
        public void Alias(string name, string family) => Calls.Add($"alias {name} {family}");
    }

    static Stream Open(string name) => new MemoryStream(new byte[name.Length]);

    [Fact]
    public void RoundedIsTheDefault()
    {
        var native = new Native();
        ConsoleFonts.Install(Open, native);
        Assert.Equal("add Rounded 26", native.Calls[0]);
        Assert.Contains("default Rounded", native.Calls);
    }

    [Fact]
    public void SharedFontsComeAfterTheAppsInThisOrder()
    {
        var native = new Native();
        ConsoleFonts.Install(Open, native);
        var shared = native.Calls.Where(call => call.StartsWith("shared ")).ToList();
        Assert.Equal(["shared 0 Standard", "shared 1 ChineseSimplified", "shared 2 ExtChineseSimplified",
            "shared 3 ChineseTraditional", "shared 4 Korean"], shared);
        Assert.True(native.Calls.IndexOf(shared[0]) > native.Calls.FindLastIndex(call => call.StartsWith("add ")));
    }

    [Fact]
    public void MonospaceIsAliased()
    {
        var native = new Native();
        ConsoleFonts.Install(Open, native);
        Assert.Contains("add Monospace 17", native.Calls);
        Assert.Contains("alias monospace Monospace", native.Calls);
    }

    // ⚠, ▣ and ▸, which PKForge shows and neither Rounded nor the console has, come from Noto Sans Symbols 2, as on
    // Android.
    [Fact]
    public void SymbolsComeBeforeTheConsoleFonts()
    {
        var native = new Native();
        ConsoleFonts.Install(Open, native);
        var symbols = native.Calls.IndexOf("add Symbols 27");
        Assert.True(symbols >= 0);
        Assert.True(symbols > native.Calls.IndexOf("add Monospace 17"));
        Assert.True(symbols < native.Calls.IndexOf("shared 0 Standard"));
    }

    [Fact]
    public void MissingSharedFontIsSkipped()
    {
        var native = new Native(missing: 1);
        ConsoleFonts.Install(Open, native);
        Assert.Contains("shared 4 Korean", native.Calls);
    }
}
