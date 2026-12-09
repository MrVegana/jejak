using AbsensiSales.HR.Services;

namespace AbsensiSales.HR;

public partial class App : Application
{
    public App(AppShell shell)
    {
        InitializeComponent();

#if WINDOWS
        // Exception pada UI thread WinUI tidak selalu sampai ke AppDomain;
        // tangkap di sini agar tetap tercatat di crash.log.
        Microsoft.UI.Xaml.Application.Current.UnhandledException += (_, e) =>
            CrashLog.Catat("WinUI.UnhandledException", e.Exception);
#endif

        MainPage = shell;

        // Seluruh isi halaman diskalakan 80% begitu tampil.
        PageAppearing += (_, page) =>
        {
            Diagnosa.Catat("SEBELUM", page);
            UiScale.Terapkan(page);
            Diagnosa.Catat("SESUDAH", page);
        };
    }
}
