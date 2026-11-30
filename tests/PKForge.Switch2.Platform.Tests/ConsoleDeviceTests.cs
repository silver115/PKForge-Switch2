using Microsoft.Maui.Devices;
using PKForge.Switch2.Platform;
using Xunit;

namespace PKForge.Switch2.Platform.Tests;

// The park's screensaver keeps the console awake, and PKForge's haptic taps rumble the controller.
public class ConsoleDeviceTests
{
    readonly List<string> _calls = [];

    ConsoleHaptics Haptics(long result = 0) => new(
        (amplitude, frequency) =>
        {
            _calls.Add($"rumble {amplitude} {frequency}");
            return result;
        },
        wait =>
        {
            _calls.Add($"wait {wait.TotalMilliseconds}");
            return Task.CompletedTask;
        });

    [Fact]
    public void KeepScreenOnCallsTheHost()
    {
        var display = new ConsoleDisplay(on => _calls.Add($"awake {on}"), DeviceDisplay.Current);
        display.KeepScreenOn = true;
        Assert.True(display.KeepScreenOn);
        display.KeepScreenOn = false;
        Assert.Equal(["awake True", "awake False"], _calls);
        Assert.Equal(1920, display.MainDisplayInfo.Width);
    }

    [Fact]
    public void ClickPulsesThenStops()
    {
        var haptics = Haptics();
        Assert.True(haptics.IsSupported);
        haptics.Perform(HapticFeedbackType.Click);
        Assert.Equal(["rumble 0.4 160", "wait 30", "rumble 0 160"], _calls);
    }

    [Fact]
    public void LongPressIsLongerThanClick()
    {
        Haptics().Perform(HapticFeedbackType.LongPress);
        Assert.Equal(["rumble 0.6 160", "wait 80", "rumble 0 160"], _calls);
    }

    [Fact]
    public void RumbleFailureDoesNotThrow()
    {
        Haptics(result: -2).Perform(HapticFeedbackType.Click);
        Assert.Equal(["rumble 0.4 160"], _calls);
    }
}
