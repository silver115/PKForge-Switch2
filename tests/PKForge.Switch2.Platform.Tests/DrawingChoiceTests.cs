using PKForge.Switch2.Platform;
using Xunit;

namespace PKForge.Switch2.Platform.Tests;

// How PKForge picks between drawing on the GPU and on the CPU when it starts.
public class DrawingChoiceTests
{
    sealed class Gpu;

    readonly List<string> _calls = [];

    (bool, string) Open(bool tryGpu, (bool, string) result)
    {
        _calls.Add($"open {tryGpu}");
        return tryGpu ? result : (false, "");
    }

    (Gpu?, string) Start(Gpu? gpu, string why)
    {
        _calls.Add("start");
        return (gpu, why);
    }

    void Reopen() => _calls.Add("reopen");

    [Fact]
    public void ForcedFileMeansCpu()
    {
        var (mode, gpu) = DrawingChoice.Pick(true, tryGpu => Open(tryGpu, (true, "")), () => Start(new Gpu(), ""), Reopen);
        Assert.Equal("cpu: forced", mode);
        Assert.Null(gpu);
        Assert.Equal(["open False"], _calls);
    }

    [Fact]
    public void EglFailureMeansCpu()
    {
        var (mode, gpu) = DrawingChoice.Pick(false, tryGpu => Open(tryGpu, (false, "eglInitialize 0x3001")), () => Start(new Gpu(), ""), Reopen);
        Assert.Equal("cpu: eglInitialize 0x3001", mode);
        Assert.Null(gpu);
        Assert.Equal(["open True"], _calls);
    }

    [Fact]
    public void ContextFailureReopensCpu()
    {
        var (mode, gpu) = DrawingChoice.Pick(false, tryGpu => Open(tryGpu, (true, "")), () => Start(null, "GRContext.CreateGl failed"), Reopen);
        Assert.Equal("cpu: GRContext.CreateGl failed", mode);
        Assert.Null(gpu);
        Assert.Equal(["open True", "start", "reopen"], _calls);
    }

    [Fact]
    public void AllWellMeansGpu()
    {
        var made = new Gpu();
        var (mode, gpu) = DrawingChoice.Pick(false, tryGpu => Open(tryGpu, (true, "")), () => Start(made, ""), Reopen);
        Assert.Equal("gpu", mode);
        Assert.Same(made, gpu);
        Assert.Equal(["open True", "start"], _calls);
    }
}
