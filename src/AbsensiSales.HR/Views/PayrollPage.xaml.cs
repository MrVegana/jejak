using AbsensiSales.HR.ViewModels;

namespace AbsensiSales.HR.Views;

public partial class PayrollPage : ContentPage
{
    public PayrollPage(PayrollViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    private PayrollViewModel? Vm => BindingContext as PayrollViewModel;

    // Tombol aksi baris memakai Clicked (bukan RelativeSource) agar tetap
    // berfungsi walau konten halaman dipindah ke Frame oleh WorkspacePage.
    private void OnEditKomponenClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: PayrollItem item })
        {
            Vm?.EditNilaiKomponenCommand.Execute(item);
        }
    }

    private void OnCetakClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: PayrollItem item })
        {
            Vm?.CetakSlipCommand.Execute(item);
        }
    }

    private void OnUbahKomponenClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: KomponenGajiItem item })
        {
            Vm?.UbahKomponenCommand.Execute(item);
        }
    }

    private void OnHapusKomponenClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: KomponenGajiItem item })
        {
            Vm?.HapusKomponenCommand.Execute(item);
        }
    }
}
