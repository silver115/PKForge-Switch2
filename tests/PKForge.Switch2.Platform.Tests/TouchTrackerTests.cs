using Microsoft.Maui.Graphics;
using PKForge.MauiLite;
using Xunit;

namespace PKForge.Switch2.Platform.Tests;

// The console reports up to 10 touch points per poll in libnx's 1280x720, each with its finger id. MauiLite's
// window is 1920x1080 pixels at the Thor's 2.25 pixels per unit, 853⅓ by 480 units, so a raw point is two thirds
// of a unit point.
public class TouchTrackerTests
{
    static IReadOnlyList<PointerEvent> Update(TouchTracker touch, params HostTouch[] touches) => touch.Update(touches);

    [Fact]
    public void Touch_PressMoveRelease()
    {
        var touch = new TouchTracker();
        Assert.Empty(Update(touch));
        var pressed = Assert.Single(Update(touch, new HostTouch(0, 300, 600)));
        var moved = Assert.Single(Update(touch, new HostTouch(0, 330, 600)));
        var released = Assert.Single(Update(touch));
        Assert.Equal((PointerAction.Pressed, new Point(200, 400)), (pressed.Action, pressed.Units));
        Assert.Equal((PointerAction.Moved, new Point(220, 400)), (moved.Action, moved.Units));
        Assert.Equal((PointerAction.Released, new Point(220, 400)), (released.Action, released.Units));
    }

    [Fact]
    public void Touch_SamePoint_NoMoveEvent()
    {
        var touch = new TouchTracker();
        Update(touch, new HostTouch(0, 300, 600));
        Assert.Empty(Update(touch, new HostTouch(0, 300, 600)));
    }

    [Fact]
    public void Touch_AtRawEdge_ClampedInsideWindow()
    {
        var pressed = Assert.Single(Update(new TouchTracker(), new HostTouch(0, 1280, 720)));
        Assert.True(pressed.Units.X < 1920 / 2.25 && pressed.Units.X > 853, $"{pressed.Units}");
        Assert.True(pressed.Units.Y < 480 && pressed.Units.Y > 479.9, $"{pressed.Units}");
    }

    [Fact]
    public void Touch_NewPress_NewId()
    {
        var touch = new TouchTracker();
        var first = Update(touch, new HostTouch(0, 10, 10))[0].Id;
        Update(touch);
        Assert.NotEqual(first, Update(touch, new HostTouch(0, 10, 10))[0].Id);
    }

    [Fact]
    public void TwoFingersGiveTwoPressedEvents()
    {
        var events = Update(new TouchTracker(), new HostTouch(0, 300, 300), new HostTouch(1, 600, 300));
        Assert.Equal([PointerAction.Pressed, PointerAction.Pressed], events.Select(e => e.Action));
        Assert.NotEqual(events[0].Id, events[1].Id);
        Assert.Equal(new Point(400, 200), events[1].Units);
    }

    [Fact]
    public void LiftingOneReleasesOnlyIt()
    {
        var touch = new TouchTracker();
        var pressed = Update(touch, new HostTouch(0, 300, 300), new HostTouch(1, 600, 300));
        var events = Update(touch, new HostTouch(0, 330, 300));
        Assert.Equal([(PointerAction.Moved, pressed[0].Id), (PointerAction.Released, pressed[1].Id)], events.Select(e => (e.Action, e.Id)));
    }
}
