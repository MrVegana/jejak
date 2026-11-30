using AbsensiSales.HR.ViewModels;

namespace AbsensiSales.HR.Controls;

public partial class PaginationBar : ContentView
{
    public static readonly BindableProperty SumberProperty = BindableProperty.Create(
        nameof(Sumber),
        typeof(Paginasi),
        typeof(PaginationBar),
        null,
        propertyChanged: OnSumberChanged);

    public Paginasi? Sumber
    {
        get => (Paginasi?)GetValue(SumberProperty);
        set => SetValue(SumberProperty, value);
    }

    public PaginationBar()
    {
        InitializeComponent();
    }

    private static void OnSumberChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is PaginationBar bar)
        {
            bar.Isi.BindingContext = newValue;
        }
    }
}
