using Microsoft.Maui.Storage;
using PKForge.App.Views;
using PKForge.MauiLite;
using SkiaSharp.Views.Maui.Controls;

namespace PKForge.Switch2.App.Tests;

// The park's "Drawing: GPU / CPU" option picks Android's surface there. On the Switch the whole app already draws
// on the GPU, or on the CPU when the GPU fails, so the park always takes its GPU view: the option's CPU choice would
// put it on MauiLite's CPU canvas, about 4 times slower (2026-11-30 console runs: 36 ms a frame against 9.5).
[Collection("ConsoleHttps")]
public sealed class ParkCanvasTests : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("parkcanvas").FullName;

    public ParkCanvasTests() =>
        LitePlatform.Configure(new LitePaths(Path.Combine(_folder, "data"), Path.Combine(_folder, "cache"), Path.Combine(_folder, "preferences.json")), _ => Stream.Null);

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void CpuChoiceStillDrawsThroughTheGpuView()
    {
        Preferences.Default.Set(ParkCanvas.RendererKey, "cpu");
        Assert.IsType<SKGLView>(new ParkCanvas().View);
    }
}
