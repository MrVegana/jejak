using AbsensiSales.Core.Api;
using AbsensiSales.Core.Services;
using AbsensiSales.HR.ViewModels;
using AbsensiSales.HR.Views;
using Microsoft.Extensions.Logging;

namespace AbsensiSales.HR;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                fonts.AddFont("MaterialIcons-Regular.ttf", "MaterialIcons");
            });

#if WINDOWS
        // Hapus border bawaan WinUI TextBox: tidak boleh muncul garis hijau
        // focus atau border warna bawaan Windows, di dalam Border kustom Entry.
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping(
            nameof(Microsoft.Maui.IEntry.Background),
            (handler, entry) =>
            {
                var textBox = handler.PlatformView as Microsoft.UI.Xaml.Controls.TextBox;
                if (textBox is not null)
                {
                    textBox.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
                    textBox.BorderBrush = null;
                    textBox.Background = null;
                    textBox.UseSystemFocusVisuals = false;
                }
            });
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping(
            nameof(Microsoft.Maui.IEntry.Text),
            (handler, entry) =>
            {
                var textBox = handler.PlatformView as Microsoft.UI.Xaml.Controls.TextBox;
                if (textBox is not null)
                {
                    textBox.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
                    textBox.BorderBrush = null;
                    textBox.Background = null;
                    textBox.UseSystemFocusVisuals = false;
                }
            });
#endif

#if DEBUG
        builder.Logging.AddDebug();
#endif

        // Aplikasi HR hanya memakai backend API, tanpa database lokal.
        builder.Services.AddSingleton<ApiService>();
        builder.Services.AddSingleton<SessionService>();
        builder.Services.AddSingleton<AbsensiSales.HR.Services.HrNavigationService>();
        builder.Services.AddSingleton<AbsensiSales.HR.Services.PdfService>();

        // Shell
        builder.Services.AddSingleton<AppShell>();

        // ViewModels
        builder.Services.AddTransient<HrLoginViewModel>();
        builder.Services.AddTransient<MonitoringViewModel>();
        builder.Services.AddTransient<LaporanHrViewModel>();
        builder.Services.AddTransient<DetailKunjunganViewModel>();
        builder.Services.AddTransient<HrDashboardViewModel>();
        builder.Services.AddTransient<HrPerizinanViewModel>();
        builder.Services.AddTransient<MasterDataViewModel>();
        builder.Services.AddTransient<PayrollViewModel>();

        // Views
        builder.Services.AddTransient<HrLoginPage>();
        builder.Services.AddTransient<WorkspacePage>();
        builder.Services.AddTransient<MonitoringPage>();
        builder.Services.AddTransient<LaporanHrPage>();
        builder.Services.AddTransient<DetailKunjunganPage>();
        builder.Services.AddTransient<HrDashboardPage>();
        builder.Services.AddTransient<HrPerizinanPage>();
        builder.Services.AddTransient<MasterDataPage>();
        builder.Services.AddTransient<PayrollPage>();

        return builder.Build();
    }
}
