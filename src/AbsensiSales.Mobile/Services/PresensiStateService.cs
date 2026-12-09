using AbsensiSales.Core.Services;
using Microsoft.Maui.Storage;

namespace AbsensiSales.Mobile.Services;

/// <summary>Status clock in/out satu sales untuk satu hari (disimpan di perangkat).</summary>
public sealed class PresensiHariIni
{
    public string Tanggal { get; init; } = string.Empty;

    /// <summary>Jam clock in (HH:mm:ss), null bila belum clock in.</summary>
    public string? JamMasuk { get; init; }

    /// <summary>Jam clock out (HH:mm:ss), null bila belum clock out.</summary>
    public string? JamPulang { get; init; }

    public bool SudahMasuk => !string.IsNullOrEmpty(JamMasuk);
    public bool SudahPulang => !string.IsNullOrEmpty(JamPulang);
    public bool Selesai => SudahPulang;
}

/// <summary>
/// Menyimpan status clock in/out per sales di perangkat (Preferences).
/// Karena memakai jam perangkat, status otomatis dianggap baru saat
/// tanggal berganti (00:00): data hari sebelumnya dihapus saat diakses.
/// </summary>
public class PresensiStateService
{
    private const string NamaTanggal = "tanggal";
    private const string NamaMasuk = "jam_masuk";
    private const string NamaPulang = "jam_pulang";

    private readonly SessionService _session;

    public PresensiStateService(SessionService session)
    {
        _session = session;
    }

    /// <summary>Kunci per sales agar status tidak tertukar bila ganti akun.</summary>
    private string Awalan => $"presensi_{_session.SalesAktif?.Id ?? 0}_";

    /// <summary>Baca status hari ini, sekaligus mereset bila tanggal sudah berganti.</summary>
    public PresensiHariIni HariIni(DateTime? sekarang = null)
    {
        PastikanTanggal(sekarang);

        return new PresensiHariIni
        {
            Tanggal = Preferences.Get(Awalan + NamaTanggal, string.Empty),
            JamMasuk = KosongKeNull(Preferences.Get(Awalan + NamaMasuk, string.Empty)),
            JamPulang = KosongKeNull(Preferences.Get(Awalan + NamaPulang, string.Empty))
        };
    }

    /// <summary>
    /// Menghapus status clock in/out bila tanggal tersimpan bukan hari ini.
    /// Dipanggil sebelum membaca status sehingga reset tengah malam otomatis.
    /// </summary>
    public void PastikanTanggal(DateTime? sekarang = null)
    {
        var tanggal = (sekarang ?? DateTime.Now).ToString("yyyy-MM-dd");
        if (Preferences.Get(Awalan + NamaTanggal, string.Empty) == tanggal)
        {
            return;
        }

        Preferences.Set(Awalan + NamaTanggal, tanggal);
        Preferences.Remove(Awalan + NamaMasuk);
        Preferences.Remove(Awalan + NamaPulang);
    }

    public void ClockIn(DateTime waktu)
    {
        PastikanTanggal(waktu);
        Preferences.Set(Awalan + NamaMasuk, waktu.ToString("HH:mm:ss"));
    }

    public void ClockOut(DateTime waktu)
    {
        PastikanTanggal(waktu);
        Preferences.Set(Awalan + NamaPulang, waktu.ToString("HH:mm:ss"));
    }

    public void Reset()
    {
        Preferences.Remove(Awalan + NamaMasuk);
        Preferences.Remove(Awalan + NamaPulang);
    }

    private static string? KosongKeNull(string? nilai) =>
        string.IsNullOrWhiteSpace(nilai) ? null : nilai;
}
