using Microsoft.Maui.Graphics;

namespace AbsensiSales.HR.Controls;

/// <summary>
/// Komponen kompatibilitas untuk bayangan halus tanpa lapisan kotak luar berlebih.
/// </summary>
public class SoftShadowView : GraphicsView, IDrawable
{
    public static readonly BindableProperty CornerRadiusProperty =
        BindableProperty.Create(nameof(CornerRadius), typeof(double), typeof(SoftShadowView), 16d);

    public static readonly BindableProperty ShadowColorProperty =
        BindableProperty.Create(nameof(ShadowColor), typeof(Color), typeof(SoftShadowView), Color.FromArgb("#2B2319"));

    public static readonly BindableProperty ShadowOpacityProperty =
        BindableProperty.Create(nameof(ShadowOpacity), typeof(double), typeof(SoftShadowView), 0.05d);

    public static readonly BindableProperty ShadowRadiusProperty =
        BindableProperty.Create(nameof(ShadowRadius), typeof(double), typeof(SoftShadowView), 8d);

    public static readonly BindableProperty ShadowOffsetProperty =
        BindableProperty.Create(nameof(ShadowOffset), typeof(double), typeof(SoftShadowView), 2d);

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

    public SoftShadowView()
    {
        InputTransparent = true;
        BackgroundColor = Colors.Transparent;
        IsVisible = false;
        Drawable = this;
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        // Tidak menggambar tumpukan kotak luar agar kartu tampil bersih sebagai 1 kartu tunggal.
    }
}