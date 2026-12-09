using AbsensiSales.Core.Api;
using AbsensiSales.Core.Services;
using AbsensiSales.HR.Services;
using AbsensiSales.HR.ViewModels;
using AbsensiSales.HR.Views;
using Microsoft.Extensions.Logging;

namespace AbsensiSales.HR;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // Catat setiap exception yang tidak tertangani ke crash.log sebelum
        // proses berhenti, supaya penyebab "program tiba-tiba tertutup" terlihat.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            CrashLog.Catat("AppDomain.UnhandledException", e.ExceptionObject as Exception);

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            CrashLog.Catat("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                fonts.AddFont("MaterialIcons-Regular.ttf", "MaterialIcons");
            });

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
        builder.Services.AddTransient<ApprovalViewModel>();
        builder.Services.AddTransient<HrDashboardViewModel>();
        builder.Services.AddTransient<HrPerizinanViewModel>();
        builder.Services.AddTransient<MasterDataViewModel>();
        builder.Services.AddTransient<PayrollViewModel>();
        builder.Services.AddTransient<PengaturanPresensiViewModel>();

        // Views
        builder.Services.AddTransient<HrLoginPage>();
        builder.Services.AddTransient<WorkspacePage>();
        builder.Services.AddTransient<MonitoringPage>();
        builder.Services.AddTransient<LaporanHrPage>();
        builder.Services.AddTransient<DetailKunjunganPage>();
        builder.Services.AddTransient<ApprovalPage>();
        builder.Services.AddTransient<HrDashboardPage>();
        builder.Services.AddTransient<HrPerizinanPage>();
        builder.Services.AddTransient<MasterDataPage>();
        builder.Services.AddTransient<PayrollPage>();
        builder.Services.AddTransient<PengaturanPresensiPage>();

        return builder.Build();
    }
}
