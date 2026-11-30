using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace PKForge.MauiLite.Tests;

// Page changes move as MAUI's on Android (its nav_default_* and nav_modal_default_* animations): a pushed page
// slides in from half the width while fading in, as the old one slides half out the other way and fades, over
// 400 ms; a pop runs that backwards; a modal page rises from the bottom over 300 ms. Off, they are instant.
public sealed class PageTransitionTests : IDisposable
{
    static readonly UiLoop Loop = UiLoop.Current;
    TimeSpan _now = TimeSpan.FromSeconds(2000);
    readonly ContentPage _first = new() { Content = new BoxView { Color = Colors.Red } };
    readonly ContentPage _second = new() { Content = new BoxView { Color = Colors.Blue } };
    readonly NavigationPage _navigation;

    public PageTransitionTests()
    {
        PageTransitions.Enabled = true;
        _navigation = new NavigationPage(_first);
        LayoutPass.Run(_navigation, new Size(800, 400));
        Loop.RunOnce(_now);
    }

    public void Dispose() => PageTransitions.Enabled = false;

    // Navigation starts on the UI loop, as PKForge's page code does, so its awaits resume on the loop.
    T OnLoop<T>(Func<T> start)
    {
        T result = default!;
        Loop.Post(() => result = start());
        _now += TimeSpan.FromMilliseconds(1);
        Loop.RunOnce(_now);
        return result;
    }

    void Advance(double milliseconds)
    {
        for (var left = milliseconds; left > 0; left -= 16)
        {
            _now += TimeSpan.FromMilliseconds(Math.Min(16, left));
            Loop.RunOnce(_now);
        }
    }

    [Fact]
    public void PushWaitsForTheSlide()
    {
        var push = OnLoop(() => _navigation.PushAsync(_second, true));
        Advance(200);
        Assert.False(push.IsCompleted);
        Advance(220);
        Assert.True(push.IsCompleted);
        Assert.Equal([_second], _navigation.VisualChildren);
        Assert.Equal((0d, 1d), (_second.TranslationX, _second.Opacity));
        Assert.Equal((0d, 1d), (_first.TranslationX, _first.Opacity));
    }

    [Fact]
    public void BothPagesDrawnMidway()
    {
        OnLoop(() => _navigation.PushAsync(_second, true));
        Advance(200);
        Assert.Equal([_first, _second], _navigation.VisualChildren);
        Assert.InRange(_second.TranslationX, 1, 399);
        Assert.InRange(_second.Opacity, 0.01, 0.99);
        Assert.InRange(_first.TranslationX, -399, -1);
        Assert.InRange(_first.Opacity, 0.01, 0.99);
    }

    [Fact]
    public void DisabledIsInstant()
    {
        PageTransitions.Enabled = false;
        Assert.True(OnLoop(() => _navigation.PushAsync(_second, true)).IsCompleted);
        Assert.Equal([_second], _navigation.VisualChildren);
    }

    [Fact]
    public void PopRunsBackwards()
    {
        OnLoop(() => _navigation.PushAsync(_second, false));
        var pop = OnLoop(() => _navigation.PopAsync(true));
        Advance(200);
        Assert.False(pop.IsCompleted);
        Assert.InRange(_second.TranslationX, 1, 399);
        Assert.InRange(_first.TranslationX, -399, -1);
        Advance(220);
        Assert.True(pop.IsCompleted);
        Assert.Equal([_first], _navigation.VisualChildren);
        Assert.Equal(0d, _second.TranslationX);
    }

    [Fact]
    public void ModalRisesFromBelow()
    {
        var push = OnLoop(() => _navigation.PushModalAsync(_second, true));
        Advance(150);
        Assert.InRange(_second.TranslationY, 1, 399);
        Assert.Equal(0d, _first.TranslationX);
        Advance(170);
        Assert.True(push.IsCompleted);
        Assert.Equal(0d, _second.TranslationY);
    }
}
