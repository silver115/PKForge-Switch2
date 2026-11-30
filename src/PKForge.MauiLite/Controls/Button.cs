using System.Windows.Input;
using Microsoft.Maui.Graphics;
using PKForge.MauiLite.Rendering;
using SkiaSharp;
using SkiaSharp.Views.Maui;

namespace Microsoft.Maui.Controls;

/// <summary>
/// MAUI's button: text on a rounded background, clicked by a tap that ends inside it.
/// Drawn as a plain filled button unless <see cref="Skin"/> dresses it (PKForge's CapsuleSkin on the Switch, as its
/// Android drawables do there).
/// </summary>
public class Button : View
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(nameof(Text), typeof(string), typeof(Button), null).Measured();
    public static readonly BindableProperty TextColorProperty = BindableProperty.Create(nameof(TextColor), typeof(Color), typeof(Button), null);
    public static readonly BindableProperty FontFamilyProperty = BindableProperty.Create(nameof(FontFamily), typeof(string), typeof(Button), null).Measured();
    public static readonly BindableProperty FontSizeProperty = BindableProperty.Create(nameof(FontSize), typeof(double), typeof(Button), 14d).Measured();
    public static readonly BindableProperty FontAttributesProperty = BindableProperty.Create(nameof(FontAttributes), typeof(FontAttributes), typeof(Button), FontAttributes.None).Measured();
    public static readonly BindableProperty CharacterSpacingProperty = BindableProperty.Create(nameof(CharacterSpacing), typeof(double), typeof(Button), 0d).Measured();
    public static readonly BindableProperty CornerRadiusProperty = BindableProperty.Create(nameof(CornerRadius), typeof(int), typeof(Button), -1);
    public static readonly BindableProperty BorderColorProperty = BindableProperty.Create(nameof(BorderColor), typeof(Color), typeof(Button), null);
    public static readonly BindableProperty BorderWidthProperty = BindableProperty.Create(nameof(BorderWidth), typeof(double), typeof(Button), -1d);
    public static readonly BindableProperty PaddingProperty = BindableProperty.Create(nameof(Padding), typeof(Thickness), typeof(Button), new Thickness(16, 10)).Measured();
    public static readonly BindableProperty LineBreakModeProperty = BindableProperty.Create(nameof(LineBreakMode), typeof(LineBreakMode), typeof(Button), LineBreakMode.NoWrap).Measured();
    public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(Button), null);
    public static readonly BindableProperty CommandParameterProperty = BindableProperty.Create(nameof(CommandParameter), typeof(object), typeof(Button), null);

    public string? Text { get => (string?)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public Color? TextColor { get => (Color?)GetValue(TextColorProperty); set => SetValue(TextColorProperty, value); }
    public string? FontFamily { get => (string?)GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }
    public double FontSize { get => (double)GetValue(FontSizeProperty)!; set => SetValue(FontSizeProperty, value); }
    public FontAttributes FontAttributes { get => (FontAttributes)GetValue(FontAttributesProperty)!; set => SetValue(FontAttributesProperty, value); }
    public double CharacterSpacing { get => (double)GetValue(CharacterSpacingProperty)!; set => SetValue(CharacterSpacingProperty, value); }
    public int CornerRadius { get => (int)GetValue(CornerRadiusProperty)!; set => SetValue(CornerRadiusProperty, value); }
    public Color? BorderColor { get => (Color?)GetValue(BorderColorProperty); set => SetValue(BorderColorProperty, value); }
    public double BorderWidth { get => (double)GetValue(BorderWidthProperty)!; set => SetValue(BorderWidthProperty, value); }
    public Thickness Padding { get => (Thickness)GetValue(PaddingProperty)!; set => SetValue(PaddingProperty, value); }
    public LineBreakMode LineBreakMode { get => (LineBreakMode)GetValue(LineBreakModeProperty)!; set => SetValue(LineBreakModeProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }

    public bool IsPressed { get; private set; }

    public event EventHandler? Clicked;
    public event EventHandler? Pressed;
    public event EventHandler? Released;

    /// <summary>MauiLite only: paints buttons' bodies in place of the plain fill (PKForge sets its CapsuleSkin), as a
    /// MAUI app's handler mapper would on Android.</summary>
    public static IButtonSkin? Skin { get; set; }

    /// <summary>MauiLite only: draws and measures the button again after its skin's state changed (MAUI re-runs the
    /// handler's mapper instead).</summary>
    public void RefreshSkin()
    {
        InvalidateMeasure();
        Invalidate();
    }

    public void SendClicked()
    {
        if (Command is { } command && command.CanExecute(CommandParameter))
            command.Execute(CommandParameter);
        Clicked?.Invoke(this, EventArgs.Empty);
    }

    public void SendPressed()
    {
        IsPressed = true;
        Invalidate();
        Pressed?.Invoke(this, EventArgs.Empty);
    }

    public void SendReleased()
    {
        IsPressed = false;
        Invalidate();
        Released?.Invoke(this, EventArgs.Empty);
    }

    TextStyle Style => new(FontFamily, FontSize, FontAttributes, TextColor?.ToSKColor() ?? SKColors.White, null, CharacterSpacing, TextDecorations.None);

    TextLayout Layout(float widthPixels) =>
        TextLayout.Build([(Text ?? "", Style)], widthPixels, LineBreakMode, -1, -1, Display.Density);

    internal override Size MeasureContent(double availableWidth, double availableHeight)
    {
        var padding = Padding;
        var scale = Display.Density;
        var width = double.IsInfinity(availableWidth) ? float.PositiveInfinity : (float)Math.Max(0, (availableWidth - padding.HorizontalThickness) * scale);
        var extra = Skin?.Extra(this) ?? Size.Zero;
        var layout = Layout(Math.Max(0, width - (float)extra.Width * scale));
        return new Size(layout.Width / scale + padding.HorizontalThickness + extra.Width, layout.Height / scale + padding.VerticalThickness + extra.Height);
    }

    internal override SKPath ShapePath(SKSize size, float scale) =>
        Paths.RoundRect(SKRect.Create(size), new CornerRadius(Math.Max(0, CornerRadius)), scale);

    // Laid out on the UI thread before drawing, which may run on several threads.
    TextLayout? _drawLayout;

    internal override void Prepare(SKSize size, float scale) =>
        _drawLayout = Layout(Math.Max(0, size.Width - (float)(Padding.HorizontalThickness + (Skin?.Extra(this).Width ?? 0)) * scale));

    internal override void Draw(SKCanvas canvas, SKSize size, float scale)
    {
        var skin = Skin?.Paint(this, canvas, size, scale);
        // Without a skin (or for a button it does not dress): the plain fill and border.
        if (skin is null)
        using (var outline = ShapePath(size, scale))
        {
            using (var fill = BackgroundPaint.Create(Background, BackgroundColor, size))
                if (fill is not null)
                    canvas.DrawPath(outline, fill);
            if (BorderColor is { } border && BorderWidth > 0)
            {
                using var stroke = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = (float)BorderWidth * scale, Color = border.ToSKColor() };
                canvas.DrawPath(outline, stroke);
            }
        }
        var padding = Padding;
        var width = Math.Max(0, size.Width - (float)padding.HorizontalThickness * scale);
        var layout = _drawLayout ?? Layout(width);
        var parts = skin ?? new ButtonSkinParts(Drop: 0);
        // The text (and the skin's icon before it) is centred in the body, above the skin's drop.
        var body = size.Height - parts.Drop;
        var top = (body - layout.Height) / 2;
        var lead = parts.Icon is null ? 0 : parts.IconSize + parts.IconGap;
        var start = (float)padding.Left * scale + (width - lead - layout.Width) / 2;
        if (parts.Icon is { } icon)
        {
            using var faded = new SKPaint { Color = SKColors.White.WithAlpha((byte)Math.Round(parts.TextOpacity * 255)) };
            canvas.DrawImage(icon, SKRect.Create(start, (body - parts.IconSize) / 2, parts.IconSize, parts.IconSize), new SKSamplingOptions(SKFilterMode.Nearest), faded);
        }
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var line in layout.Lines)
        {
            var left = start + lead + (layout.Width - line.Width) / 2;
            var baseline = top + line.Top + (line.Height - (line.Descent - line.Ascent)) / 2 - line.Ascent;
            foreach (var piece in line.Pieces)
            {
                if (parts.TextShadow is { } shadow)
                {
                    paint.Color = shadow;
                    canvas.DrawText(piece.Text, left + piece.X, baseline + parts.ShadowOffset, SKTextAlign.Left, piece.Font, paint);
                }
                paint.Color = piece.Style.Color.WithAlpha((byte)Math.Round(piece.Style.Color.Alpha * parts.TextOpacity));
                canvas.DrawText(piece.Text, left + piece.X, baseline, SKTextAlign.Left, piece.Font, paint);
            }
        }
    }
}

/// <summary>MauiLite only: paints a button's body (see <see cref="Button.Skin"/>).</summary>
public interface IButtonSkin
{
    /// <summary>The room, in units, the skin adds to the text's: the drop under the body and an icon before it.</summary>
    Size Extra(Button button);

    /// <summary>Paints the body and says what the button adds to its text, or null for a button the skin leaves plain.</summary>
    ButtonSkinParts? Paint(Button button, SKCanvas canvas, SKSize size, float scale);
}

/// <summary>What a skin asks the button to add to its text, in pixels: the drop under the body that the text keeps
/// clear of, the text's opacity, a shadow drawn <paramref name="ShadowOffset"/> below it, and an icon before it.</summary>
public readonly record struct ButtonSkinParts(float Drop = 0, float TextOpacity = 1, SKColor? TextShadow = null, float ShadowOffset = 0,
    SKImage? Icon = null, float IconSize = 0, float IconGap = 0);
