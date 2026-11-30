using System.Runtime.InteropServices;
using Microsoft.Maui.Devices;

namespace PKForge.Switch2.Platform;

/// <summary>The console's display: keeping the screen on (the Poképark's screensaver) goes to the host, as Android's
/// window flag does there; everything else is MauiLite's.</summary>
public sealed class ConsoleDisplay(Action<bool> keepAwake, IDeviceDisplay inner) : IDeviceDisplay
{
    bool _keepScreenOn;

    public DisplayInfo MainDisplayInfo => inner.MainDisplayInfo;

    public bool KeepScreenOn
    {
        get => _keepScreenOn;
        set
        {
            _keepScreenOn = value;
            keepAwake(value);
        }
    }
}

/// <summary>PKForge's haptic taps as short rumbles: a light one for a click, a longer and stronger one for a long
/// press. Strengths are a start, tuned on the console.</summary>
public sealed class ConsoleHaptics(Func<float, float, long> rumble, Func<TimeSpan, Task> delay) : IHapticFeedback
{
    const float Frequency = 160;

    public bool IsSupported => true;

    public void Perform(HapticFeedbackType type) =>
        _ = type == HapticFeedbackType.LongPress ? Pulse(0.6f, 80) : Pulse(0.4f, 30);

    async Task Pulse(float amplitude, int milliseconds)
    {
        // No controller that rumbles: nothing to stop either.
        if (rumble(amplitude, Frequency) < 0)
            return;
        await delay(TimeSpan.FromMilliseconds(milliseconds));
        rumble(0, Frequency);
    }
}

/// <summary>The host's calls behind <see cref="ConsoleDisplay"/> and <see cref="ConsoleHaptics"/>.</summary>
public static class NativeDevice
{
    const string Lib = "pkfhost";

    [DllImport(Lib)] private static extern void pkf_keep_awake(int on);
    [DllImport(Lib)] private static extern long pkf_rumble(float amplitude, float frequency);

    public static void KeepAwake(bool on) => pkf_keep_awake(on ? 1 : 0);

    public static long Rumble(float amplitude, float frequency) => pkf_rumble(amplitude, frequency);
}
