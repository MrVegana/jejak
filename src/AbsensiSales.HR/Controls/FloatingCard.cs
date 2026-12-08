using Microsoft.Maui.Controls.Shapes;

namespace AbsensiSales.HR.Controls;

/// <summary>
/// Kartu tunggal modern dengan sudut membulat presisi, border tipis,
/// dan bayangan halus tanpa blok pembungkus ganda di bagian luar.
/// </summary>
public class FloatingCard : Border
{
    public static readonly BindableProperty CornerRadiusProperty =
        BindableProperty.Create(nameof(CornerRadius), typeof(double), typeof(FloatingCard), 16d, propertyChanged: OnVisualPropertyChanged);

    public static readonly BindableProperty ShadowColorProperty =
        BindableProperty.Create(nameof(ShadowColor), typeof(Color), typeof(FloatingCard), Color.FromArgb("#2B2319"), propertyChanged: OnVisualPropertyChanged);

    public static readonly BindableProperty ShadowOpacityProperty =
        BindableProperty.Create(nameof(ShadowOpacity), typeof(double), typeof(FloatingCard), 0.06d, propertyChanged: OnVisualPropertyChanged);

    public static readonly BindableProperty ShadowRadiusProperty =
        BindableProperty.Create(nameof(ShadowRadius), typeof(double), typeof(FloatingCard), 10d, propertyChanged: OnVisualPropertyChanged);

    public static readonly BindableProperty ShadowOffsetProperty =
        BindableProperty.Create(nameof(ShadowOffset), typeof(double), typeof(FloatingCard), 3d, propertyChanged: OnVisualPropertyChanged);

    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public Color ShadowColor
    {
        get => (Color)GetValue(ShadowColorProperty);
        set => SetValue(ShadowColorProperty, value);
    }

    public double ShadowOpacity
    {
        get => (double)GetValue(ShadowOpacityProperty);
        set => SetValue(ShadowOpacityProperty, value);
    }

    public double ShadowRadius
    {
        get => (double)GetValue(ShadowRadiusProperty);
        set => SetValue(ShadowRadiusProperty, value);
    }

    public double ShadowOffset
    {
        get => (double)GetValue(ShadowOffsetProperty);
        set => SetValue(ShadowOffsetProperty, value);
    }

    public FloatingCard()
    {
        BackgroundColor = Colors.White;
        Stroke = Color.FromArgb("#E6DFCE");
        StrokeThickness = 1;
        Padding = new Thickness(20);
        UpdateVisuals();
    }

    private static void OnVisualPropertyChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is FloatingCard card)
            card.UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        StrokeShape = new RoundRectangle
        {
            CornerRadius = new CornerRadius(CornerRadius)
        };

        if (ShadowOpacity <= 0 || ShadowRadius <= 0)
        {
            Shadow = null;
            return;
        }

        Shadow = new Shadow
        {
            Brush = new SolidColorBrush(ShadowColor),
            Offset = new Point(0, ShadowOffset),
            Radius = (float)ShadowRadius,
            Opacity = (float)Math.Min(ShadowOpacity, 0.12)
        };
    }
}