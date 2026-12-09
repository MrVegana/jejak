namespace AbsensiSales.HR.Services;

/// <summary>
/// Menulis detail exception ke %LOCALAPPDATA%\AbsensiSalesHR\crash.log.
/// Dipakai agar kesalahan runtime tidak langsung menutup aplikasi tanpa jejak.
/// </summary>
public static class CrashLog
{
    public static void Catat(string sumber, Exception? ex)
    {
        try
        {
            var folder = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AbsensiSalesHR");
            Directory.CreateDirectory(folder);

            var teks =
                $"=== {DateTime.Now:yyyy-MM-dd HH:mm:ss} | {sumber} ===\n" +
                (ex?.ToString() ?? "(exception null)") +
                "\n\n";

            File.AppendAllText(System.IO.Path.Combine(folder, "crash.log"), teks);
        }
        catch
        {
            // Jangan pernah membuat crash baru saat mencatat crash.
        }
    }
}
