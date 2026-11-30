using System.Diagnostics;
using Microsoft.Maui.Graphics;
using PKForge.MauiLite;
using SkiaSharp;

namespace PKForge.Switch2.Platform;

/// <summary>
/// The console's touch points as pointer events, one pointer per finger (HID's finger ids), so the Poképark can pinch. libnx reports touch in 1280x720; MauiLite's window is the
/// 1920x1080 screen at the Thor's 2.25 pixels per unit, 853⅓ by 480 units, so a raw point is two thirds of a unit point.
/// </summary>
public sealed class TouchTracker
{
    // Divided last, so whole raw points land on whole unit points where they can (300 raw is exactly 200 units).
    static double ToUnits(int raw) => raw * 1920.0 / (1280 * 2.25);
    const double MaxX = 1920.0 / 2.25 - 0.01, MaxY = 480 - 0.01;

    long _id;
    // HID's finger id: this pointer's id and its last place.
    readonly Dictionary<int, (long Id, Point At)> _down = [];

    /// <summary>Pressed for a new finger, Moved for one that moved, Released for one that lifted.</summary>
    public IReadOnlyList<PointerEvent> Update(ReadOnlySpan<HostTouch> touches)
    {
        var events = new List<PointerEvent>();
        var seen = new HashSet<int>();
        foreach (var touch in touches)
        {
            seen.Add(touch.Id);
            var at = new Point(Math.Clamp(ToUnits(touch.X), 0, MaxX), Math.Clamp(ToUnits(touch.Y), 0, MaxY));
            if (!_down.TryGetValue(touch.Id, out var down))
            {
                _down[touch.Id] = (++_id, at);
                events.Add(new PointerEvent(PointerAction.Pressed, _id, at));
            }
            else if (at != down.At)
            {
                _down[touch.Id] = (down.Id, at);
                events.Add(new PointerEvent(PointerAction.Moved, down.Id, at));
            }
        }
        foreach (var (finger, down) in _down.Where(pair => !seen.Contains(pair.Key)).ToList())
        {
            _down.Remove(finger);
            events.Add(new PointerEvent(PointerAction.Released, down.Id, down.At));
        }
        return events;
    }
}

/// <summary>MauiLite on the Switch 2: the host's linear framebuffer, the touch screen and the controller.</summary>
/// <remarks>With <paramref name="gpu"/>, frames are drawn on the GPU and swapped on the UI thread instead.</remarks>
public sealed class ConsoleBackend(GpuFrames? gpu = null) : IHostBackend, IDisposable
{
    static readonly double FrameMs = 1000.0 / 60;

    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly TouchTracker _touch = new();
    HostInput _input;

    // framebufferEnd and the display refresh take about 16 ms a frame: a thread of their own takes them off the UI thread.
    readonly FramePresenter? _presenter = gpu is not null ? null : new(new SKImageInfo(1920, 1080, SKColorType.Rgba8888, SKAlphaType.Premul),
        frame => NativeVideo.Present(frame.GetPixels(), frame.RowBytes));

    public SKSizeI PixelSize => new(1920, 1080);

    /// <summary>The AYN Thor's Android density: PKForge's layouts were tuned on its 1920×1080 screen at 2.25.</summary>
    public float Scale => 2.25f;

    public TimeSpan Now => _clock.Elapsed;
    public bool QuitRequested => _input.AppletQuit != 0;

    /// <summary>Polls the host once per frame (the runner asks for pointers first) and returns the touch changes.</summary>
    public IReadOnlyList<PointerEvent> PollPointers()
    {
        _input = NativeVideo.Poll();
        return _touch.Update(_input.TouchPoints());
    }

    // libnx's sticks are up-positive; PKForge reads Android's, which are down-positive.
    public PadState PollPad() => new(_input.ButtonsHeld, Axis(_input.StickLX), -Axis(_input.StickLY), Axis(_input.StickRX), -Axis(_input.StickRY));

    static float Axis(int value) => Math.Clamp(value / 32767f, -1f, 1f);

    public SKSurface CreateFrame() =>
        gpu?.CreateFrame() ?? SKSurface.Create(new SKImageInfo(PixelSize.Width, PixelSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul));

    public void Present(SKSurface frame)
    {
        if (gpu is not null)
        {
            gpu.Present(frame);
            return;
        }
        using var pixels = frame.PeekPixels();
        _presenter!.Submit(pixels);
    }

    public void WaitForNextFrame()
    {
        var wait = FrameMs - _clock.Elapsed.TotalMilliseconds % FrameMs;
        Thread.Sleep(TimeSpan.FromMilliseconds(wait));
    }

    /// <summary>Stops presenting; the display may be closed after this.</summary>
    public void Dispose()
    {
        _presenter?.Dispose();
        gpu?.Dispose();
    }
}
