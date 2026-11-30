using System.Runtime.InteropServices;

namespace PKForge.Switch2.Platform;

/// <summary>One poll of the controller and the touch screen (switch2/pkfhost/pkf_host.h, field for field): touch in frame
/// pixels, buttons pressed since the last poll and the largest raw touch values seen (the phase 0 spike's fields); then
/// held buttons, the sticks (up positive), the raw touch in 1280×720, and whether the system asked the app to close.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct HostInput
{
    public int TouchCount, TouchX, TouchY;
    public ulong ButtonsDown;
    public int Quit;
    public int RawMaxX, RawMaxY;
    public ulong ButtonsHeld;
    public int StickLX, StickLY, StickRX, StickRY;
    public int RawX, RawY;
    public int AppletQuit;
    /// <summary>Every touch point now: <see cref="Touches"/> triples of HID finger id, raw x and raw y.</summary>
    public int Touches;
    public unsafe fixed int Touch[MaxTouches * 3];

    public const int MaxTouches = 10;

    /// <summary>The touch points as <see cref="HostTouch"/>es.</summary>
    public unsafe HostTouch[] TouchPoints()
    {
        var points = new HostTouch[Math.Clamp(Touches, 0, MaxTouches)];
        for (var i = 0; i < points.Length; i++)
            points[i] = new HostTouch(Touch[i * 3], Touch[i * 3 + 1], Touch[i * 3 + 2]);
        return points;
    }
}

/// <summary>One finger on the touch screen: HID's finger id and its place in libnx's raw 1280x720.</summary>
public readonly record struct HostTouch(int Id, int X, int Y);

/// <summary>The screen and input through the native host's <c>pkf_video_*</c> functions (switch2/pkfhost/pkf_video.c).</summary>
public static unsafe class NativeVideo
{
    private const string Lib = "pkfhost";

    [DllImport(Lib)] private static extern long pkf_video_init(int width, int height, int tryGpu, byte* why, int whyLength);
    [DllImport(Lib)] private static extern long pkf_gpu_swap();
    [DllImport(Lib)] private static extern long pkf_present(void* rgba, int stride);
    [DllImport(Lib)] private static extern long pkf_poll(HostInput* output);
    [DllImport(Lib)] private static extern void pkf_video_exit();
    [DllImport(Lib)] private static extern void pkf_present_times(ulong* output);

    /// <summary>Opens the screen: with <paramref name="tryGpu"/>, an OpenGL ES context current on this thread (true);
    /// otherwise, or when the GPU fails (<paramref name="why"/> says how), the CPU framebuffer (false).</summary>
    /// <param name="failAfterWindow">Tests only: the GPU start fails right after the window surface exists.</param>
    public static bool Open(int width, int height, bool tryGpu, out string why, bool failAfterWindow = false)
    {
        var buffer = stackalloc byte[160];
        var mode = pkf_video_init(width, height, tryGpu ? (failAfterWindow ? 2 : 1) : 0, buffer, 160);
        Check(mode, "open the screen");
        why = new string((sbyte*)buffer);
        return mode == 1;
    }

    /// <summary>Shows the GPU frame; waits for the display.</summary>
    public static void Swap() => Check(pkf_gpu_swap(), "show a frame");

    /// <summary>Shows one RGBA8888 frame; waits for a free buffer, so it paces the caller to the display.</summary>
    public static void Present(nint rgba, int stride) => Check(pkf_present((void*)rgba, stride), "present a frame");

    /// <summary>Average milliseconds per presented frame: waiting for a free buffer, copying the frame, queueing it.</summary>
    public static (double WaitMs, double CopyMs, double QueueMs) PresentTimes()
    {
        var times = stackalloc ulong[4];
        pkf_present_times(times);
        var frames = Math.Max(1, times[3]);
        return (times[0] / 1e6 / frames, times[1] / 1e6 / frames, times[2] / 1e6 / frames);
    }

    public static HostInput Poll()
    {
        HostInput input;
        Check(pkf_poll(&input), "read the input");
        return input;
    }

    public static void Close() => pkf_video_exit();

    private static void Check(long result, string what)
    {
        if (result < 0) throw new IOException($"Could not {what}: result 0x{-result:X}");
    }
}
