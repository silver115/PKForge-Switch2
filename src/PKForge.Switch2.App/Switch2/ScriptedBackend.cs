using Microsoft.Maui.Graphics;
using PKForge.MauiLite;
using SkiaSharp;

namespace PKForge.Switch2;

/// <summary>
/// Input from a test script instead of a person: <see cref="ScriptRunner"/> gives the touches and held buttons, and the
/// last frame is kept for its shots. Screen, time and pacing are the wrapped backend's: the console's, or the headless
/// host's screen in memory.
/// </summary>
public sealed class ScriptedBackend(IHostBackend inner) : IHostBackend
{
    readonly Queue<PointerEvent> _pointers = new();

    public SKSizeI PixelSize => inner.PixelSize;
    public float Scale => inner.Scale;
    public TimeSpan Now => inner.Now;
    public bool QuitRequested => inner.QuitRequested;

    /// <summary>The npad buttons held now.</summary>
    public ulong Held { get; set; }

    SKSurface? _last;

    public void Touch(PointerAction action, double x, double y) => _pointers.Enqueue(new PointerEvent(action, 1, new Point(x, y)));

    public IReadOnlyList<PointerEvent> PollPointers()
    {
        inner.PollPointers();  // still polled: the console reads all of its input, and the HOME button, in this call
        var events = _pointers.ToArray();
        _pointers.Clear();
        return events;
    }

    public PadState PollPad()
    {
        inner.PollPad();
        return new(Held, 0, 0, 0, 0);
    }

    public SKSurface CreateFrame() => inner.CreateFrame();

    public void Present(SKSurface frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        _last = frame;
        inner.Present(frame);
    }

    /// <summary>A copy of the last frame presented, or null before the first. It is read only when a shot asks, since
    /// reading a GPU frame back stalls the GPU.</summary>
    public SKBitmap? Snapshot()
    {
        if (_last is null)
            return null;
        var copy = new SKBitmap(new SKImageInfo(PixelSize.Width, PixelSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        _last.ReadPixels(copy.Info, copy.GetPixels(), copy.RowBytes, 0, 0);
        return copy;
    }

    public void WaitForNextFrame() => inner.WaitForNextFrame();
}
