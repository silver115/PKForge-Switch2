using SkiaSharp;

namespace PKForge.Switch2.Platform;

/// <summary>Frames drawn on the GPU: Skia's OpenGL ES context over the EGL window <see cref="NativeVideo.Open"/>
/// made current on this thread. Frames are drawn into a texture that keeps its pixels between frames (EGL leaves the
/// window's back buffer undefined after a swap), then copied to the window and swapped.</summary>
public sealed class GpuFrames : IDisposable
{
    // Skia's GPU cache (textures for images, glyphs and paths): enough for a box browser page of sprites and art,
    // capped so it cannot crowd out the app on the console.
    const long CacheBytes = 192L * 1024 * 1024;
    const uint GlRgba8 = 0x8058;

    readonly GRContext _context;
    readonly GRBackendRenderTarget _target;
    readonly SKSurface _window;
    readonly SKImageInfo _info;

    GpuFrames(GRContext context, GRBackendRenderTarget target, SKSurface window, SKImageInfo info)
    {
        _context = context;
        _target = target;
        _window = window;
        _info = info;
    }

    /// <summary>Skia's GPU context and the window's render target, or null and the step that failed.</summary>
    public static (GpuFrames? Gpu, string Why) Start(SKSizeI size)
    {
        using var gl = GRGlInterface.Create();
        if (gl is null)
            return (null, "GRGlInterface.Create failed");
        var context = GRContext.CreateGl(gl);
        if (context is null)
            return (null, "GRContext.CreateGl failed");
        context.SetResourceCacheLimit(CacheBytes);
        var target = new GRBackendRenderTarget(size.Width, size.Height, 0, 8, new GRGlFramebufferInfo(0, GlRgba8));
        var window = SKSurface.Create(context, target, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);
        if (window is null)
        {
            target.Dispose();
            context.Dispose();
            return (null, "the window surface failed");
        }
        return (new GpuFrames(context, target, window, new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul)), "");
    }

    /// <summary>The GPU memory Skia's cache holds now, in bytes (capped at 192 MB).</summary>
    public long CacheUsage
    {
        get
        {
            _context.GetResourceCacheUsage(out _, out var bytes);
            return bytes;
        }
    }

    public SKSurface CreateFrame() =>
        SKSurface.Create(_context, false, _info) ?? throw new InvalidOperationException("Could not make a GPU frame");

    /// <summary>Copies the frame to the window and shows it; waits for the display.</summary>
    public void Present(SKSurface frame)
    {
        _window.Canvas.DrawSurface(frame, 0, 0);
        _window.Flush();
        NativeVideo.Swap();
    }

    public void Dispose()
    {
        _window.Dispose();
        _target.Dispose();
        _context.Dispose();
    }
}
