using AbsensiSales.Core.Api;
using AbsensiSales.Core.Services;
using AbsensiSales.Mobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Storage;

namespace AbsensiSales.Mobile.ViewModels;

public partial class PengajuanIzinViewModel : ObservableObject
{
    private const int MaksUkuranLampiran = 10 * 1024 * 1024;

    private static readonly FilePickerFileType TipeLampiran = new(
        new Dictionary<DevicePlatform, IEnumerable<string>>
        {
            [DevicePlatform.WinUI] = new[] { ".pdf", ".jpg", ".jpeg", ".png" },
            [DevicePlatform.Android] = new[] { "application/pdf", "image/*" },
            [DevicePlatform.iOS] = new[] { "com.adobe.pdf", "public.jpeg", "public.png" },
            [DevicePlatform.MacCatalyst] = new[] { "com.adobe.pdf", "public.jpeg", "public.png" }
        });

    private readonly SessionService _session;
    private readonly ApiService _api;
    private readonly NotificationService _notif;

    public PengajuanIzinViewModel(
        SessionService session,
        ApiService api,
        NotificationService notif)
    {
        _session = session;
        _api = api;
        _notif = notif;
    }

    public string[] JenisPermohonan { get; } = { "Cuti", "Izin Sakit" };

    [ObservableProperty]
    private string _jenis = "Cuti";

    [ObservableProperty]
    private DateTime _tanggalMulai = DateTime.Today;

    [ObservableProperty]
    private DateTime _tanggalSelesai = DateTime.Today;

    [ObservableProperty]
    private string _alasan = string.Empty;

    /// <summary>Path relatif di server, mis. "uploads/izin_1_...pdf".</summary>
    [ObservableProperty]
    private string _lampiran = string.Empty;

    /// <summary>Nama file yang ditampilkan ke pengguna.</summary>
    [ObservableProperty]
    private string _namaLampiran = "Belum ada file dipilih.";

    [ObservableProperty]
    private bool _adaLampiran;

    [ObservableProperty]
    private bool _sedangMengunggah;

    [ObservableProperty]
    private bool _sedangMemproses;

    [RelayCommand]
    private void PilihCuti() => Jenis = "Cuti";

    [RelayCommand]
    private void PilihSakit() => Jenis = "Izin Sakit";

    [RelayCommand]
    private async Task PilihLampiranAsync()
    {
        if (SedangMengunggah || SedangMemproses)
        {
            return;
        }

        FileResult? file;
        try
        {
            file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Pilih lampiran surat / bukti",
                FileTypes = TipeLampiran
            });
        }
        catch (Exception)
        {
            await _notif.ShowErrorAsync("Berkas gagal dipilih. Silakan coba lagi.");
            return;
        }

        if (file is null)
        {
            return;
        }

        byte[] berkas;
        try
        {
            using var stream = await file.OpenReadAsync();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            berkas = ms.ToArray();
        }
        catch (Exception)
        {
            await _notif.ShowErrorAsync("Berkas gagal dibaca. Silakan pilih ulang.");
            return;
        }

        if (berkas.Length == 0)
        {
            await _notif.ShowErrorAsync("Berkas kosong. Silakan pilih berkas lain.");
            return;
        }

        if (berkas.Length > MaksUkuranLampiran)
        {
            await _notif.ShowErrorAsync("Ukuran lampiran terlalu besar (maksimal 10 MB).");
            return;
        }

        SedangMengunggah = true;
        try
        {
            var hasil = await _api.UploadLampiranAsync(berkas);
            if (!hasil.Sukses || hasil.Data is null)
            {
                await _notif.ShowErrorAsync(hasil.Pesan);
                return;
            }

            Lampiran = hasil.Data.File;
            NamaLampiran = Path.GetFileName(file.FileName);
            AdaLampiran = true;

            await _notif.ShowSuccessAsync("Lampiran berhasil diunggah.");
        }
        finally
        {
            SedangMengunggah = false;
        }
    }

    [RelayCommand]
    private void HapusLampiran()
    {
        Lampiran = string.Empty;
        NamaLampiran = "Belum ada file dipilih.";
        AdaLampiran = false;
    }

    [RelayCommand]
    private async Task KirimAsync()
    {
        if (SedangMemproses)
        {
            return;
        }

        if (SedangMengunggah)
        {
            await _notif.ShowInfoAsync("Tunggu lampiran selesai diunggah.");
            return;
        }

        if (_session.SalesAktif is null)
        {
            await _notif.ShowErrorAsync("Sesi login tidak ditemukan. Silakan masuk kembali.");
            return;
        }

        if (TanggalSelesai < TanggalMulai)
        {
            await _notif.ShowErrorAsync("Tanggal selesai tidak boleh sebelum tanggal mulai.");
            return;
        }

        if (string.IsNullOrWhiteSpace(Alasan))
        {
            await _notif.ShowErrorAsync("Alasan wajib diisi.");
            return;
        }

        SedangMemproses = true;
        try
        {
            var hasil = await _api.AjukanPermohonanAsync(new PermohonanRequest
            {
                Jenis = Jenis,
                TanggalMulai = TanggalMulai.ToString("yyyy-MM-dd"),
                TanggalSelesai = TanggalSelesai.ToString("yyyy-MM-dd"),
                Alasan = Alasan.Trim(),
                Lampiran = string.IsNullOrWhiteSpace(Lampiran) ? null : Lampiran.Trim()
            });

            if (!hasil.Sukses)
            {
                await _notif.ShowErrorAsync(hasil.Pesan);
                return;
            }

            await Shell.Current.GoToAsync("..");
            await _notif.ShowSuccessAsync("Permohonan terkirim dan menunggu persetujuan HR.");
        }
        finally
        {
            SedangMemproses = false;
        }
    }

    [RelayCommand]
    private async Task BatalAsync() => await Shell.Current.GoToAsync("..");
}
