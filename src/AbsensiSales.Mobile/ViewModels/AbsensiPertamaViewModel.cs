using System.IO;
using AbsensiSales.Core.Api;
using AbsensiSales.Core.Services;
using AbsensiSales.Mobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;

namespace AbsensiSales.Mobile.ViewModels;

public partial class AbsensiPertamaViewModel : ObservableObject
{
    private const int TargetKunjunganHarian = 8;

    private static readonly TimeSpan JamMasukDefault = new(8, 0, 0);

    private readonly SessionService _session;
    private readonly ApiService _api;
    private readonly GpsService _gps;
    private readonly NotificationService _notif;
    private readonly AbsensiFlowState _flow;
    private readonly PresensiStateService _presensi;

    private double _latitude;
    private double _longitude;
    private double _akurasi;
    private IDispatcherTimer? _jamTimer;
    private DateTime _tanggalAktif = DateTime.Today;

    public AbsensiPertamaViewModel(
        SessionService session,
        ApiService api,
        GpsService gps,
        NotificationService notif,
        AbsensiFlowState flowState,
        PresensiStateService presensi)
    {
        _session = session;
        _api = api;
        _gps = gps;
        _notif = notif;
        _flow = flowState;
        _presensi = presensi;
    }

    [ObservableProperty]
    private string _waktuSekarang = string.Empty;

    [ObservableProperty]
    private string _tanggalManusia = string.Empty;

    [ObservableProperty]
    private string _statusAbsensi = "Belum absen";

    [ObservableProperty]
    private int _kunjunganTercatat;

    [ObservableProperty]
    private string _alamatLokasi = "Lokasi belum tersedia";

    [ObservableProperty]
    private string _akurasiLokasi = "-";

    [ObservableProperty]
    private string _labelLokasi = "Lokasi perangkat";

    public WebViewSource? PetaUrl
    {
        get => _petaUrl;
        private set => SetProperty(ref _petaUrl, value);
    }

    private WebViewSource? _petaUrl;

    [ObservableProperty]
    private bool _gpsSiap;

    [ObservableProperty]
    private bool _kameraSiap = true;

    // ---- Presensi (clock in / clock out) ----

    private TimeSpan _jamMasuk = JamMasukDefault;

    [ObservableProperty]
    private bool _presensiAktif;

    [ObservableProperty]
    private bool _sudahClockIn;

    [ObservableProperty]
    private bool _sudahClockOut;

    [ObservableProperty]
    private bool _bisaClockIn;

    [ObservableProperty]
    private bool _bisaClockOut;

    [ObservableProperty]
    private string _jamMasukLabel = "08:00";

    [ObservableProperty]
    private string _jamClockIn = string.Empty;

    [ObservableProperty]
    private string _jamClockOut = string.Empty;

    /// <summary>Fitur clock in/out tampil hanya bila HR mengaktifkannya.</summary>
    public bool TampilkanPresensi => PresensiAktif;

    /// <summary>Masih menunggu jam masuk (belum boleh clock in).</summary>
    public bool MenungguJamMasuk => PresensiAktif && !SudahClockIn && !BisaClockIn;

    /// <summary>Sudah clock out: pencatatan kunjungan hari ini ditutup.</summary>
    public bool PresensiSelesai => PresensiAktif && SudahClockOut;

    public string LabelClockIn => SudahClockIn
        ? $"Masuk {JamClockIn}"
        : $"Clock in ({JamMasukLabel})";

    public string LabelClockOut => SudahClockOut
        ? $"Pulang {JamClockOut}"
        : "Clock out";

    public double Progress => Math.Min(1, (double)KunjunganTercatat / TargetKunjunganHarian);

    public string LabelProgress => $"{KunjunganTercatat} dari {TargetKunjunganHarian} toko";

    /// <summary>Nomor absensi yang akan dicatat berikutnya (1-8).</summary>
    public int NomorAbsensi => Math.Min(TargetKunjunganHarian, KunjunganTercatat + 1);

    public bool TargetTercapai => KunjunganTercatat >= TargetKunjunganHarian;

    /// <summary>
    /// Kunjungan hanya bisa dicatat bila target belum penuh, dan bila presensi
    /// aktif: sudah clock in dan belum clock out.
    /// </summary>
    public bool BisaAbsen => !TargetTercapai && PresensiBolehKunjungan;

    private bool PresensiBolehKunjungan => !PresensiAktif || (SudahClockIn && !SudahClockOut);

    public string JudulAbsensi => TargetTercapai
        ? "Target harian tercapai"
        : KunjunganTercatat == 0
            ? "Absensi pertama"
            : $"Absensi ke-{NomorAbsensi}";

    public string LabelTombol => KunjunganTercatat == 0
        ? "Catat absensi pertama"
        : $"Catat absensi ke-{NomorAbsensi}";

    partial void OnKunjunganTercatatChanged(int value)
    {
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(LabelProgress));
        OnPropertyChanged(nameof(NomorAbsensi));
        OnPropertyChanged(nameof(TargetTercapai));
        OnPropertyChanged(nameof(BisaAbsen));
        OnPropertyChanged(nameof(JudulAbsensi));
        OnPropertyChanged(nameof(LabelTombol));
    }

    partial void OnPresensiAktifChanged(bool value)
    {
        OnPropertyChanged(nameof(TampilkanPresensi));
        OnPropertyChanged(nameof(MenungguJamMasuk));
        OnPropertyChanged(nameof(PresensiSelesai));
        OnPropertyChanged(nameof(BisaAbsen));
    }

    partial void OnSudahClockInChanged(bool value)
    {
        OnPropertyChanged(nameof(LabelClockIn));
        OnPropertyChanged(nameof(MenungguJamMasuk));
        OnPropertyChanged(nameof(BisaAbsen));
    }

    partial void OnSudahClockOutChanged(bool value)
    {
        OnPropertyChanged(nameof(LabelClockOut));
        OnPropertyChanged(nameof(PresensiSelesai));
        OnPropertyChanged(nameof(BisaAbsen));
    }

    partial void OnBisaClockInChanged(bool value)
    {
        OnPropertyChanged(nameof(MenungguJamMasuk));
    }

    partial void OnJamMasukLabelChanged(string value)
    {
        OnPropertyChanged(nameof(LabelClockIn));
    }

    partial void OnJamClockInChanged(string value)
    {
        OnPropertyChanged(nameof(LabelClockIn));
    }

    partial void OnJamClockOutChanged(string value)
    {
        OnPropertyChanged(nameof(LabelClockOut));
    }

    public async void OnAppearing()
    {
        var sales = _session.SalesAktif;
        if (sales is null)
        {
            await Shell.Current.GoToAsync("//login");
            return;
        }

        TanggalManusia = ApiMapper.Tanggal(DateTime.Now);
        WaktuSekarang = DateTime.Now.ToString("HH:mm:ss");
        _tanggalAktif = DateTime.Today;
        MulaiJam();

        await MuatPengaturanPresensiAsync();
        TerapkanPresensi(DateTime.Now);

        await MuatKunjunganHariIniAsync();

        // Simpan jam absensi pertama hari ini; jangan ditimpa saat kunjungan berikutnya.
        // Bila presensi aktif, jam clock in menjadi acuan absensi pertama.
        if (string.IsNullOrWhiteSpace(_flow.WaktuAbsensiAwal)
            || _flow.Tanggal != _session.TanggalHariIni)
        {
            _flow.WaktuAbsensiAwal = PresensiAktif && SudahClockIn && !string.IsNullOrEmpty(JamClockIn)
                ? JamClockIn
                : WaktuSekarang;
            _flow.Tanggal = _session.TanggalHariIni;
        }

        var lokasi = await _gps.GetLokasiAsync();
        if (lokasi is null)
        {
            GpsSiap = false;
            AlamatLokasi = "Lokasi perangkat belum tersedia";
            AkurasiLokasi = "Aktifkan izin lokasi untuk melanjutkan absensi.";
            LabelLokasi = "GPS tidak siap";
            MuatPetaDefault();
            return;
        }

        await PerbaruiLokasiAsync(lokasi);
    }

    private async Task PerbaruiLokasiAsync(GpsService.Lokasi lokasi)
    {
        GpsSiap = true;
        LabelLokasi = $"GPS +/-{lokasi.AkurasiMeter:F0} m";
        AkurasiLokasi = $"Akurasi +/-{lokasi.AkurasiMeter:F0} meter";
        AlamatLokasi = "Mencari alamat...";
        PerbaruiPeta(lokasi.Latitude, lokasi.Longitude, lokasi.AkurasiMeter);

        var alamat = await _gps.GetAlamatAsync(lokasi.Latitude, lokasi.Longitude);
        AlamatLokasi = string.IsNullOrWhiteSpace(alamat)
            ? "Alamat tidak tersedia"
            : alamat;
    }

    private void MulaiJam()
    {
        PerbaruiJam();

        if (_jamTimer is null)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null)
            {
                return;
            }

            _jamTimer = dispatcher.CreateTimer();
            _jamTimer.Interval = TimeSpan.FromSeconds(1);
            _jamTimer.Tick += (_, _) => PerbaruiJam();
        }

        _jamTimer.Start();
    }

    /// <summary>Menghentikan pembaruan jam saat halaman tidak lagi tampil.</summary>
    public void HentikanJam() => _jamTimer?.Stop();

    private void PerbaruiJam()
    {
        var sekarang = DateTime.Now;
        WaktuSekarang = sekarang.ToString("HH:mm:ss");
        TanggalManusia = ApiMapper.Tanggal(sekarang);

        // Lewat tengah malam (tanggal device berganti): mulai hari baru.
        if (sekarang.Date != _tanggalAktif)
        {
            _tanggalAktif = sekarang.Date;
            _flow.Reset();
            _flow.WaktuAbsensiAwal = string.Empty;
            _flow.Tanggal = string.Empty;
            _ = MuatAwalHariBaruAsync(sekarang);
            return;
        }

        // Perbarui status clock in setiap detik: terbuka otomatis saat
        // jam masuk tercapai, tanpa perlu membuka ulang halaman.
        if (PresensiAktif && !SudahClockIn && !SudahClockOut)
        {
            TerapkanPresensi(sekarang);
        }
    }

    /// <summary>Memuat ulang data saat tanggal berganti (00:00) memakai jam device.</summary>
    private async Task MuatAwalHariBaruAsync(DateTime sekarang)
    {
        await MuatPengaturanPresensiAsync();
        TerapkanPresensi(sekarang);
        await MuatKunjunganHariIniAsync();
    }

    private async void PerbaruiPeta(double lat, double lon, double akurasi)
    {
        _latitude = lat;
        _longitude = lon;
        _akurasi = akurasi;

        try
        {
            var html = await BuatHtmlPetaAsync(lat, lon, akurasi);
            PetaUrl = new HtmlWebViewSource { Html = html };
        }
        catch
        {
            PetaUrl = null;
        }
    }

    private async Task<string> BuatHtmlPetaAsync(double lat, double lon, double akurasi)
    {
        using var stream = await FileSystem.OpenAppPackageFileAsync("peta.html");
        using var reader = new StreamReader(stream);
        var html = await reader.ReadToEndAsync();

        var ci = System.Globalization.CultureInfo.InvariantCulture;
        return html
            .Replace("{LAT}", lat.ToString("F4", ci))
            .Replace("{LON}", lon.ToString("F4", ci))
            .Replace("{ZOOM}", "16")
            .Replace("{AKURASI}", akurasi.ToString("F0", ci));
    }

    /// <summary>Menampilkan peta default (Jakarta) saat GPS belum tersedia, agar WebView tidak kosong.</summary>
    private async void MuatPetaDefault()
    {
        try
        {
            // Koordinat pusat Jakarta
            var html = await BuatHtmlPetaAsync(-6.2088, 106.8456, 0);
            PetaUrl = new HtmlWebViewSource { Html = html };
        }
        catch
        {
            PetaUrl = null;
        }
    }

    private async Task MuatKunjunganHariIniAsync()
    {
        var hasil = await _api.GetKunjunganAsync(tanggal: _session.TanggalHariIni);
        if (!hasil.Sukses)
        {
            KunjunganTercatat = 0;
            StatusAbsensi = "Belum absen";
            await _notif.ShowErrorAsync(hasil.Pesan);
            return;
        }

        var daftar = hasil.Data ?? new List<KunjunganDto>();
        var tercatat = daftar
            .Where(k => !string.Equals(k.StatusVerifikasi, "Invalid", StringComparison.OrdinalIgnoreCase))
            .ToList();

        KunjunganTercatat = tercatat.Count;

        var pertama = tercatat
            .OrderBy(k => ApiMapper.Waktu(k.WaktuCheckin))
            .FirstOrDefault();

        StatusAbsensi = pertama is null
            ? "Belum absen"
            : $"Tercatat - pukul {ApiMapper.Jam(pertama.WaktuCheckin)}";
    }

    private async Task MuatPengaturanPresensiAsync()
    {
        var hasil = await _api.GetPengaturanPresensiAsync();
        if (!hasil.Sukses || hasil.Data is null)
        {
            // Gagal baca pengaturan: jangan memblokir sales. Anggap presensi
            // nonaktif sehingga kunjungan tetap bisa dicatat seperti biasa.
            PresensiAktif = false;
            return;
        }

        PresensiAktif = hasil.Data.PresensiAktif;
        _jamMasuk = ParseJam(hasil.Data.JamMasuk, JamMasukDefault);
        JamMasukLabel = _jamMasuk.ToString(@"hh\:mm");
    }

    /// <summary>
    /// Sinkronkan status clock in/out di layar dari penyimpanan perangkat +
    /// jam device. Dipanggil saat halaman tampil dan setiap detik oleh timer.
    /// </summary>
    private void TerapkanPresensi(DateTime sekarang)
    {
        if (!PresensiAktif)
        {
            SudahClockIn = false;
            SudahClockOut = false;
            BisaClockIn = false;
            BisaClockOut = false;
            JamClockIn = string.Empty;
            JamClockOut = string.Empty;
            return;
        }

        var status = _presensi.HariIni(sekarang);
        SudahClockIn = status.SudahMasuk;
        SudahClockOut = status.SudahPulang;
        JamClockIn = status.JamMasuk ?? string.Empty;
        JamClockOut = status.JamPulang ?? string.Empty;

        // Clock in terbuka bila jam device sudah melewati jam masuk.
        BisaClockIn = !SudahClockIn && !SudahClockOut && sekarang.TimeOfDay >= _jamMasuk;
        BisaClockOut = SudahClockIn && !SudahClockOut;
    }

    private static TimeSpan ParseJam(string? nilai, TimeSpan fallback)
    {
        if (!string.IsNullOrWhiteSpace(nilai)
            && TimeSpan.TryParse(nilai, System.Globalization.CultureInfo.InvariantCulture, out var hasil))
        {
            return hasil;
        }

        return fallback;
    }

    [RelayCommand]
    private async Task ClockInAsync()
    {
        var sekarang = DateTime.Now;
        TerapkanPresensi(sekarang);

        if (!PresensiAktif)
        {
            return;
        }

        if (!BisaClockIn)
        {
            await _notif.ShowErrorAsync(SudahClockIn
                ? "Anda sudah clock in hari ini."
                : $"Clock in dibuka mulai pukul {JamMasukLabel}.");
            return;
        }

        _presensi.ClockIn(sekarang);
        _flow.WaktuAbsensiAwal = sekarang.ToString("HH:mm:ss");
        _flow.Tanggal = _session.TanggalHariIni;

        TerapkanPresensi(sekarang);
        await _notif.ShowSuccessAsync($"Clock in tercatat pukul {JamClockIn} WIB.");
    }

    [RelayCommand]
    private async Task ClockOutAsync()
    {
        var sekarang = DateTime.Now;
        TerapkanPresensi(sekarang);

        if (!PresensiAktif)
        {
            return;
        }

        if (!SudahClockIn)
        {
            await _notif.ShowErrorAsync("Clock in terlebih dahulu sebelum clock out.");
            return;
        }

        if (SudahClockOut)
        {
            await _notif.ShowErrorAsync("Anda sudah clock out hari ini.");
            return;
        }

        bool yakin = await Shell.Current.DisplayAlert(
            "Clock out",
            "Clock out akan menutup pencatatan kunjungan hari ini. Lanjutkan?",
            "Clock out",
            "Batal");

        if (!yakin)
        {
            return;
        }

        _presensi.ClockOut(sekarang);
        TerapkanPresensi(sekarang);
        await _notif.ShowSuccessAsync(
            $"Clock out tercatat pukul {JamClockOut} WIB. Pencatatan kunjungan hari ini ditutup.");
    }

    [RelayCommand]
    private async Task CatatAbsensiAsync()
    {
        TerapkanPresensi(DateTime.Now);

        if (PresensiAktif && !SudahClockIn)
        {
            await _notif.ShowErrorAsync(
                $"Clock in terlebih dahulu sebelum mencatat kunjungan ({JamMasukLabel}).");
            return;
        }

        if (PresensiAktif && SudahClockOut)
        {
            await _notif.ShowErrorAsync(
                "Anda sudah clock out. Pencatatan kunjungan hari ini sudah ditutup.");
            return;
        }

        var lokasi = await _gps.GetLokasiAsync();
        if (lokasi is null)
        {
            await _notif.ShowErrorAsync(
                "Lokasi perangkat tidak tersedia. Aktifkan GPS dan izin lokasi terlebih dahulu.");
            return;
        }

        GpsSiap = true;
        await PerbaruiLokasiAsync(lokasi);

        _flow.NomorAbsensi = NomorAbsensi;
        _flow.Tanggal = _session.TanggalHariIni;
        _flow.Latitude = lokasi.Latitude;
        _flow.Longitude = lokasi.Longitude;

        await Shell.Current.GoToAsync("pengisian-toko");
    }
}
