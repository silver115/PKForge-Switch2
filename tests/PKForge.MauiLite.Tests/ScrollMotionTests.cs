using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace PKForge.MauiLite.Tests;

// Scrolling that moves like Android's: ScrollToAsync(animated) glides over 250 ms, and a flick keeps the content
// moving after the finger lifts, slowing to a stop at or before the ends.
public class ScrollMotionTests
{
    static readonly UiLoop Loop = UiLoop.Current;
    TimeSpan _now = TimeSpan.FromSeconds(1000);

    readonly ScrollView _scroll = new() { Content = new BoxView { HeightRequest = 3000, Color = Colors.Red } };
    readonly Grid _root;
    readonly GestureDispatcher _input = new();

    public ScrollMotionTests()
    {
        _root = new Grid { Children = { _scroll } };
        LayoutPass.Run(_root, new Size(400, 300));
        Loop.RunOnce(_now);
    }

    void Advance(double milliseconds)
    {
        for (var left = milliseconds; left > 0; left -= 16)
        {
            _now += TimeSpan.FromMilliseconds(Math.Min(16, left));
            Loop.RunOnce(_now);
        }
    }

    void Touch(PointerAction action, double y) => _input.Handle(_root, new PointerEvent(action, 1, new Point(200, y)), _now);

    // A flick upward: the finger moves 150 units in about 100 ms, so the content scrolls down.
    void Flick()
    {
        Touch(PointerAction.Pressed, 250);
        for (var y = 235; y >= 100; y -= 15)
        {
            _now += TimeSpan.FromMilliseconds(10);
            Touch(PointerAction.Moved, y);
        }
        Touch(PointerAction.Released, 100);
    }

    [Fact]
    public void AnimatedScrollTakes250Ms()
    {
        var done = _scroll.ScrollToAsync(0, 400, true);
        Advance(125);
        Assert.InRange(_scroll.ScrollY, 1, 399);
        Advance(135);
        Assert.Equal(400, _scroll.ScrollY);
        Assert.True(done.IsCompleted);
    }

    [Fact]
    public void FlingContinuesAfterRelease()
    {
        Flick();
        var released = _scroll.ScrollY;
        Advance(200);
        Assert.True(_scroll.ScrollY > released + 20, $"{_scroll.ScrollY} after {released}");
    }

    [Fact]
    public void FlingSlowsAndStopsWithin2500Ms()
    {
        Flick();
        var last = _scroll.ScrollY;
        var lastStep = double.MaxValue;
        for (var frame = 0; frame < 2500 / 16; frame++)
        {
            Advance(16);
            var step = _scroll.ScrollY - last;
            Assert.True(step <= lastStep + 0.001, $"step {step} after {lastStep}");
            lastStep = step;
            last = _scroll.ScrollY;
        }
        Advance(500);
        Assert.Equal(last, _scroll.ScrollY);
    }

    [Fact]
    public void FlingNeverPassesTheEnds()
    {
        _scroll.ScrollToAsync(0, 2650, false);
        Flick();
        Advance(3000);
        Assert.Equal(2700, _scroll.ScrollY);
    }

    [Fact]
    public void PressStopsFling()
    {
        Flick();
        Advance(50);
        Touch(PointerAction.Pressed, 150);
        var held = _scroll.ScrollY;
        Advance(300);
        Assert.Equal(held, _scroll.ScrollY);
        Touch(PointerAction.Released, 150);
    }

    // As on Android, a tap on a moving list only stops it: the item under the finger is not tapped.
    [Fact]
    public void TapThatStopsAFlingDoesNotTap()
    {
        var taps = 0;
        var item = new BoxView { HeightRequest = 3000, Color = Colors.Red };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => taps++;
        item.GestureRecognizers.Add(tap);
        _scroll.Content = item;
        LayoutPass.Run(_root, new Size(400, 300));
        Flick();
        Advance(50);
        Touch(PointerAction.Pressed, 150);
        Touch(PointerAction.Released, 150);
        Assert.Equal(0, taps);
        _now += TimeSpan.FromSeconds(1);
        Touch(PointerAction.Pressed, 150);
        Touch(PointerAction.Released, 150);
        Assert.Equal(1, taps);
    }

    [Fact]
    public void ScrollToAsyncStopsFling()
    {
        Flick();
        Advance(50);
        _scroll.ScrollToAsync(0, 0, false);
        Advance(300);
        Assert.Equal(0, _scroll.ScrollY);
    }
}
