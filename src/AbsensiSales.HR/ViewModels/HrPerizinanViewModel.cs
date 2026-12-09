using System.Collections.ObjectModel;
using System.Globalization;
using AbsensiSales.Core.Api;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AbsensiSales.HR.ViewModels;

/// <summary>
/// Halaman perizinan HR &amp; sales. Data dan proses approve/reject
/// seluruhnya lewat API, dilengkapi pemisahan tab (Kelola Izin vs Keputusan/Hasil)
/// dan pagination untuk menjaga performa aplikasi.
/// </summary>
public partial class HrPerizinanViewModel : ObservableObject
{
    private const int UkuranHalaman = 5;

    private readonly ApiService _api;
    private readonly List<PermohonanItem> _semua = new();

    private bool _isTabKelola = true;
    private int _halamanAktif = 1;
    private int _totalHalaman = 1;

    public HrPerizinanViewModel(ApiService api)
    {
        _api = api;
        Paginasi.Berubah += (_, _) => TampilkanHalaman();
        PerbaruiTampilanTab();
        PerbaruiPagination();
    }

    public ObservableCollection<PermohonanItem> DaftarPerizinan { get; } = new();

    public ObservableCollection<PermohonanItem> DaftarPerizinanHalaman { get; } = new();

    public Paginasi Paginasi { get; } = new(7);

    [ObservableProperty]
    private PermohonanItem? _detailTerpilih;

    [ObservableProperty]
    private bool _isDetailTerbuka;

    [ObservableProperty]
    private bool _tidakAdaData = true;

    [ObservableProperty]
    private string _totalPerizinan = "0";

    [ObservableProperty]
    private string _jumlahPending = "0";

    [ObservableProperty]
    private string _jumlahDisetujui = "0";

    [ObservableProperty]
    private string _jumlahDitolak = "0";

    [ObservableProperty]
    private string _updatePada = string.Empty;

    [ObservableProperty]
    private string _pesanError = string.Empty;

    [ObservableProperty]
    private bool _adaError;

    // Properti Tab Switcher
    [ObservableProperty]
    private string _labelTabKelola = "Kelola izin (0)";

    [ObservableProperty]
    private string _labelTabHasil = "Keputusan / hasil izin (0)";

    [ObservableProperty]
    private Color _tabKelolaBg = Color.FromArgb("#FED766");

    [ObservableProperty]
    private Color _tabKelolaTextColor = Color.FromArgb("#3D2C00");

    [ObservableProperty]
    private Color _tabHasilBg = Colors.Transparent;

    [ObservableProperty]
    private Color _tabHasilTextColor = Color.FromArgb("#7A7063");

    [ObservableProperty]
    private string _pesanKosongTab = "Tidak ada pengajuan izin yang menunggu keputusan.";

    // Properti Pagination
    [ObservableProperty]
    private string _infoPagination = "Menampilkan 0 dari 0 data";

    [ObservableProperty]
    private string _labelNomorHalaman = "Halaman 1 dari 1";

    [ObservableProperty]
    private bool _bisaSebelumnya;

    [ObservableProperty]
    private bool _bisaBerikutnya;

    public async Task MuatAsync()
    {
        var hasil = await _api.GetPermohonanAsync();

        PesanError = hasil.Sukses ? string.Empty : hasil.Pesan;
        AdaError = PesanError.Length > 0;

        _semua.Clear();
        if (hasil.Data is not null)
        {
            _semua.AddRange(hasil.Data.Select(PermohonanItem.DariApi));
        }

        Paginasi.Atur(_semua.Count, 1);

        PerbaruiRingkasan();
        PerbaruiPagination();
        UpdatePada = $"Diperbarui {DateTime.Now.ToString("dd MMM yyyy HH.mm", CultureInfo.GetCultureInfo("id-ID"))} WIB";
    }

    [RelayCommand]
    private void PilihTabKelola()
    {
        if (_isTabKelola)
        {
            return;
        }

        _isTabKelola = true;
        _halamanAktif = 1;
        PerbaruiTampilanTab();
        PerbaruiPagination();
    }

    [RelayCommand]
    private void PilihTabHasil()
    {
        if (!_isTabKelola)
        {
            return;
        }

        _isTabKelola = false;
        _halamanAktif = 1;
        PerbaruiTampilanTab();
        PerbaruiPagination();
    }

    [RelayCommand]
    private void HalamanSebelumnya()
    {
        if (_halamanAktif <= 1)
        {
            return;
        }

        _halamanAktif--;
        PerbaruiPagination();
    }

    [RelayCommand]
    private void HalamanBerikutnya()
    {
        if (_halamanAktif >= _totalHalaman)
        {
            return;
        }

        _halamanAktif++;
        PerbaruiPagination();
    }

    [RelayCommand]
    private async Task ApproveAsync(PermohonanItem? item)
    {
        if (item is null || !item.Pending)
        {
            return;
        }

        var hasil = await _api.SetujuiPermohonanAsync(
            item.Id,
            setujui: true,
            catatan: "Disetujui oleh HR.");

        if (!hasil.Sukses)
        {
            await Shell.Current.DisplayAlert("Gagal menyetujui", hasil.Pesan, "OK");
            return;
        }

        item.Status = ApiMapper.StatusPermohonan(hasil.Data?.Status ?? "Approved");
        item.CatatanHr = string.IsNullOrWhiteSpace(hasil.Data?.CatatanHr)
            ? "Disetujui oleh HR."
            : hasil.Data!.CatatanHr!;

        PerbaruiRingkasan();
        PerbaruiPagination();

        await Shell.Current.DisplayAlert(
            "Permohonan disetujui",
            $"Permohonan {item.Jenis} dari {item.NamaSales} telah disetujui dan dipindahkan ke tab Keputusan / hasil izin.",
            "OK");
    }

    [RelayCommand]
    private async Task RejectAsync(PermohonanItem? item)
    {
        if (item is null || !item.Pending)
        {
            return;
        }

        var alasan = await Shell.Current.DisplayPromptAsync(
            "Tolak permohonan",
            $"Masukkan alasan penolakan untuk {item.NamaSales}:",
            accept: "Tolak",
            cancel: "Batal",
            placeholder: "Contoh: jadwal kunjungan padat dan belum ada pengganti.",
            maxLength: 250,
            keyboard: Keyboard.Text);

        if (alasan is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(alasan))
        {
            await Shell.Current.DisplayAlert(
                "Alasan wajib diisi",
                "Alasan penolakan tidak boleh kosong.",
                "OK");
            return;
        }

        var hasil = await _api.SetujuiPermohonanAsync(
            item.Id,
            setujui: false,
            catatan: alasan.Trim());

        if (!hasil.Sukses)
        {
            await Shell.Current.DisplayAlert("Gagal menolak", hasil.Pesan, "OK");
            return;
        }

        item.Status = ApiMapper.StatusPermohonan(hasil.Data?.Status ?? "Rejected");
        item.CatatanHr = alasan.Trim();

        PerbaruiRingkasan();
        PerbaruiPagination();

        await Shell.Current.DisplayAlert(
            "Permohonan ditolak",
            $"Permohonan {item.Jenis} dari {item.NamaSales} ditolak dan dipindahkan ke tab Keputusan / hasil izin.",
            "OK");
    }

    [RelayCommand]
    private async Task SegarkanAsync() => await MuatAsync();

    [RelayCommand]
    private void BukaDetail(PermohonanItem? item)
    {
        if (item is null)
        {
            return;
        }

        DetailTerpilih = item;
        IsDetailTerbuka = true;
    }

    [RelayCommand]
    private void TutupDetail()
    {
        IsDetailTerbuka = false;
        DetailTerpilih = null;
    }

    private void TampilkanHalaman()
    {
        DaftarPerizinan.Clear();
        foreach (var item in Paginasi.Potong(_semua))
        {
            DaftarPerizinan.Add(item);
        }

        TidakAdaData = DaftarPerizinan.Count == 0;
    }

    private void PerbaruiRingkasan()
    {
        int pending = _semua.Count(item => item.Pending);
        int approved = _semua.Count(item => item.Approved);
        int rejected = _semua.Count(item => item.Rejected);
        int selesai = _semua.Count(item => item.Selesai);

        TotalPerizinan = _semua.Count.ToString();
        JumlahPending = pending.ToString();
        JumlahDisetujui = approved.ToString();
        JumlahDitolak = rejected.ToString();

        LabelTabKelola = $"Kelola izin ({pending})";
        LabelTabHasil = $"Keputusan / hasil izin ({selesai})";
    }

    private void PerbaruiTampilanTab()
    {
        var warnaAktifBg = Color.FromArgb("#FED766");
        var warnaAktifText = Color.FromArgb("#3D2C00");
        var warnaNonAktifText = Color.FromArgb("#7A7063");

        if (_isTabKelola)
        {
            TabKelolaBg = warnaAktifBg;
            TabKelolaTextColor = warnaAktifText;
            TabHasilBg = Colors.Transparent;
            TabHasilTextColor = warnaNonAktifText;
            PesanKosongTab = "Tidak ada pengajuan izin yang perlu ditinjau saat ini.";
        }
        else
        {
            TabKelolaBg = Colors.Transparent;
            TabKelolaTextColor = warnaNonAktifText;
            TabHasilBg = warnaAktifBg;
            TabHasilTextColor = warnaAktifText;
            PesanKosongTab = "Belum ada riwayat keputusan izin (Approved / Rejected).";
        }
    }

    private void PerbaruiPagination()
    {
        var sumberFilter = _isTabKelola
            ? _semua.Where(item => item.Pending).ToList()
            : _semua.Where(item => item.Selesai).ToList();

        int totalData = sumberFilter.Count;
        _totalHalaman = Math.Max(1, (int)Math.Ceiling(totalData / (double)UkuranHalaman));

        if (_halamanAktif > _totalHalaman)
        {
            _halamanAktif = _totalHalaman;
        }

        if (_halamanAktif < 1)
        {
            _halamanAktif = 1;
        }

        var itemHalaman = sumberFilter
            .Skip((_halamanAktif - 1) * UkuranHalaman)
            .Take(UkuranHalaman)
            .ToList();

        DaftarPerizinanHalaman.Clear();
        foreach (var item in itemHalaman)
        {
            DaftarPerizinanHalaman.Add(item);
        }

        int mulaiDari = totalData == 0 ? 0 : ((_halamanAktif - 1) * UkuranHalaman) + 1;
        int sampaiDengan = Math.Min(_halamanAktif * UkuranHalaman, totalData);

        InfoPagination = $"Menampilkan {mulaiDari}-{sampaiDengan} dari {totalData} data";
        LabelNomorHalaman = $"Halaman {_halamanAktif} dari {_totalHalaman}";
        BisaSebelumnya = _halamanAktif > 1;
        BisaBerikutnya = _halamanAktif < _totalHalaman;
    }
}