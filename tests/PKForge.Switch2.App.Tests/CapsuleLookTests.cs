using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using PKForge.App.Theme;
using PKForge.App.Views;
using PKForge.MauiLite;
using SkiaSharp;
using SkiaSharp.Views.Maui;

namespace PKForge.Switch2.App.Tests;

// PKForge's buttons (Kit.Capsule) on the Switch wear the Android skin: gradient body, top light, a hard drop under
// it, a leading accent strip on signal buttons; pressed sinks, disabled dims.
public class CapsuleLookTests
{
    const float Scale = 2.25f;
    const int Width = 200, Height = 44;

    static CapsuleLookTests() => CapsuleSkin.Register();

    static SKBitmap Render(Button button)
    {
        button.WidthRequest = Width;
        button.HeightRequest = Height;
        button.HorizontalOptions = LayoutOptions.Start;
        button.VerticalOptions = LayoutOptions.Start;
        var root = new Grid { BackgroundColor = Colors.Black, Children = { button } };
        LayoutPass.Run(root, new Size(400, 100));
        var bitmap = new SKBitmap((int)(400 * Scale), (int)(100 * Scale), SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        new Renderer(Scale).Render(root, canvas, full: true);
        return bitmap;
    }

    static double Luminance(SKBitmap bitmap, int top, int bottom)
    {
        double sum = 0;
        var count = 0;
        for (var y = top; y < bottom; y++)
            for (var x = 20; x < (int)(Width * Scale) - 20; x++)
            {
                var c = bitmap.GetPixel(x, y);
                sum += 0.3 * c.Red + 0.59 * c.Green + 0.11 * c.Blue;
                count++;
            }
        return sum / count;
    }

    [Fact]
    public void PressedLooksDifferent()
    {
        var button = Kit.Capsule("Open", UiTokens.AccentNeutral);
        using var resting = Render(button);
        button.SendPressed();
        using var pressed = Render(button);
        Assert.False(resting.GetPixelSpan().SequenceEqual(pressed.GetPixelSpan()));
    }

    [Fact]
    public void DisabledIsDimmer()
    {
        using var enabled = Render(Kit.Capsule("Open", UiTokens.AccentNeutral));
        var off = Kit.Capsule("Open", UiTokens.AccentNeutral);
        off.IsEnabled = false;
        using var disabled = Render(off);
        var bodyBottom = (int)((Height - 2) * Scale);
        Assert.True(Luminance(disabled, 4, bodyBottom) < Luminance(enabled, 4, bodyBottom));
    }

    [Fact]
    public void SignalButtonHasItsStrip()
    {
        using var danger = Render(Kit.Capsule("Release", UiTokens.Bad));
        using var neutral = Render(Kit.Capsule("Release", UiTokens.AccentNeutral));
        var strip = UiTokens.Bad.ToSKColor();
        // Inside the 1.2-unit edge, half way down the body.
        var x = (int)(1.2 * Scale) + 2;
        var y = (int)(Height * Scale / 2);
        Assert.Equal(strip.WithAlpha(255), danger.GetPixel(x, y));
        Assert.NotEqual(strip.WithAlpha(255), neutral.GetPixel(x, y));
    }

    [Fact]
    public void DropShadowBelowBody()
    {
        using var bitmap = Render(Kit.Capsule("Open", UiTokens.AccentNeutral));
        var x = (int)(Width * Scale / 2);
        var bottom = bitmap.GetPixel(x, (int)(Height * Scale) - 2);
        var body = bitmap.GetPixel(x, (int)(Height * Scale / 2));
        // The 2-unit drop under the body is the shadow, darker than the body above it.
        Assert.True(0.3 * bottom.Red + 0.59 * bottom.Green + 0.11 * bottom.Blue < 0.3 * body.Red + 0.59 * body.Green + 0.11 * body.Blue);
    }
}
