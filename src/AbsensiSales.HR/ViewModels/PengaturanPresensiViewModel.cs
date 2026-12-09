using AbsensiSales.Core.Api;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AbsensiSales.HR.ViewModels;

/// <summary>
/// Pengaturan jam presensi (clock in / clock out) yang dipakai aplikasi mobile.
/// HR menentukan jam masuk, jam pulang, dan bisa menonaktifkan fitur presensi.
/// </summary>
public partial class PengaturanPresensiViewModel : ObservableObject
{
    private readonly ApiService _api;

    public PengaturanPresensiViewModel(ApiService api)
    {
        _api = api;
    }

    [ObservableProperty]
    private TimeSpan _jamMasuk = new(8, 0, 0);

    [ObservableProperty]
    private TimeSpan _jamPulang = new(17, 0, 0);

    [ObservableProperty]
    private bool _presensiAktif = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BisaSimpan))]
    private bool _sedangMemuat;

    [ObservableProperty]
    private string _pesanError = string.Empty;

    [ObservableProperty]
    private bool _adaError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AdaInfoTerakhir))]
    private string _infoTerakhir = string.Empty;

    public bool BisaSimpan => !SedangMemuat;

    public bool AdaInfoTerakhir => InfoTerakhir.Length > 0;

    /// <summary>Ringkasan aturan aktif untuk ditampilkan di bagian atas halaman.</summary>
    public string RingkasanAturan => !PresensiAktif
        ? "Presensi nonaktif. Sales bisa mencatat kunjungan kapan saja tanpa clock in."
        : $"Clock in dibuka mulai {JamMasuk:hh\\:mm} WIB. Clock out menutup pencatatan kunjungan hari itu; "
          + "status direset otomatis saat lewat tengah malam.";

    public async Task MuatAsync()
    {
        SedangMemuat = true;
        try
        {
            var hasil = await _api.GetPengaturanPresensiAsync();
            if (!hasil.Sukses || hasil.Data is null)
            {
                TampilkanError(hasil.Pesan);
                return;
            }

            AdaError = false;
            JamMasuk = ParseJam(hasil.Data.JamMasuk, new TimeSpan(8, 0, 0));
            JamPulang = ParseJam(hasil.Data.JamPulang, new TimeSpan(17, 0, 0));
            PresensiAktif = hasil.Data.PresensiAktif;
            InfoTerakhir = string.IsNullOrWhiteSpace(hasil.Data.Diperbarui)
                ? string.Empty
                : $"Terakhir diperbarui: {hasil.Data.Diperbarui}";
            OnPropertyChanged(nameof(RingkasanAturan));
        }
        finally
        {
            SedangMemuat = false;
        }
    }

    [RelayCommand]
    private async Task SimpanAsync()
    {
        SedangMemuat = true;
        try
        {
            var hasil = await _api.SimpanPengaturanPresensiAsync(new PengaturanPresensiRequest
            {
                JamMasuk = JamMasuk.ToString(@"hh\:mm"),
                JamPulang = JamPulang.ToString(@"hh\:mm"),
                PresensiAktif = PresensiAktif
            });

            if (!hasil.Sukses)
            {
                TampilkanError(hasil.Pesan);
                return;
            }

            AdaError = false;
            OnPropertyChanged(nameof(RingkasanAturan));

            await Shell.Current.DisplayAlert(
                "Pengaturan disimpan",
                PresensiAktif
                    ? $"Clock in dibuka mulai {JamMasuk:hh\\:mm} WIB. Perubahan berlaku untuk sales saat membuka aplikasi mobile."
                    : "Fitur presensi dinonaktifkan. Sales kini bebas mencatat kunjungan tanpa clock in.",
                "OK");
        }
        finally
        {
            SedangMemuat = false;
        }
    }

    [RelayCommand]
    private async Task NonaktifkanAsync()
    {
        PresensiAktif = false;
        OnPropertyChanged(nameof(RingkasanAturan));
        await SimpanAsync();
    }

    partial void OnPresensiAktifChanged(bool value) =>
        OnPropertyChanged(nameof(RingkasanAturan));

    partial void OnJamMasukChanged(TimeSpan value) =>
        OnPropertyChanged(nameof(RingkasanAturan));

    partial void OnJamPulangChanged(TimeSpan value) =>
        OnPropertyChanged(nameof(RingkasanAturan));

    private static TimeSpan ParseJam(string? nilai, TimeSpan fallback) =>
        !string.IsNullOrWhiteSpace(nilai)
        && TimeSpan.TryParse(nilai, System.Globalization.CultureInfo.InvariantCulture, out var hasil)
            ? hasil
            : fallback;

    private void TampilkanError(string pesan)
    {
        PesanError = pesan;
        AdaError = pesan.Length > 0;
    }
}
