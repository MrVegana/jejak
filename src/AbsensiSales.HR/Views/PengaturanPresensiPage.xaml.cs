using AbsensiSales.HR.ViewModels;

namespace AbsensiSales.HR.Views;

public partial class PengaturanPresensiPage : ContentPage
{
    public PengaturanPresensiPage(PengaturanPresensiViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
