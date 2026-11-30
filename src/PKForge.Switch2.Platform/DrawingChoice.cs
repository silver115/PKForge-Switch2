namespace PKForge.Switch2.Platform;

/// <summary>How PKForge picks, once at start, between drawing on the GPU and on the CPU.</summary>
public static class DrawingChoice
{
    /// <summary>Opens the screen on the GPU unless <paramref name="cpuForced"/>; falls back to the CPU when EGL fails
    /// (<paramref name="openVideo"/> says why) or when Skia's GPU context does (<paramref name="startGpu"/>), and then
    /// opens the screen again for the CPU. The mode is "gpu", "cpu: forced" or "cpu: " and the reason.</summary>
    public static (string Mode, T? Gpu) Pick<T>(bool cpuForced, Func<bool, (bool Gpu, string Why)> openVideo,
        Func<(T? Gpu, string Why)> startGpu, Action reopenCpu) where T : class
    {
        if (cpuForced)
        {
            openVideo(false);
            return ("cpu: forced", null);
        }
        var (onGpu, eglWhy) = openVideo(true);
        if (!onGpu)
            return ($"cpu: {eglWhy}", null);
        var (gpu, why) = startGpu();
        if (gpu is not null)
            return ("gpu", gpu);
        reopenCpu();
        return ($"cpu: {why}", null);
    }
}
