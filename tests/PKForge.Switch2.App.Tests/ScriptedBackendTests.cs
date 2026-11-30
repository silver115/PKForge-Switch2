using PKForge.MauiLite;
using PKForge.Switch2;
using SkiaSharp;

namespace PKForge.Switch2.App.Tests;

public class ScriptedBackendTests
{
    sealed class Screen : IHostBackend
    {
        public SKSizeI PixelSize => new(64, 36);
        public float Scale => 1;
        public TimeSpan Now => TimeSpan.Zero;
        public bool QuitRequested => false;
        public IReadOnlyList<PointerEvent> PollPointers() => [];
        public PadState PollPad() => default;
        public SKSurface CreateFrame() => SKSurface.Create(new SKImageInfo(64, 36, SKColorType.Rgba8888, SKAlphaType.Premul));
        public void Present(SKSurface frame) { }
        public void WaitForNextFrame() { }
    }

    [Fact]
    public void SnapshotReadsTheLastFrame()
    {
        var backend = new ScriptedBackend(new Screen());
        Assert.Null(backend.Snapshot());
        using var frame = backend.CreateFrame();
        frame.Canvas.Clear(SKColors.Blue);
        frame.Canvas.DrawRect(0, 0, 64, 18, new SKPaint { Color = SKColors.Red });
        backend.Present(frame);
        using var shot = backend.Snapshot();
        Assert.NotNull(shot);
        Assert.Equal(SKColors.Red, shot.GetPixel(0, 0));
        Assert.Equal(SKColors.Blue, shot.GetPixel(0, 35));
    }
}
