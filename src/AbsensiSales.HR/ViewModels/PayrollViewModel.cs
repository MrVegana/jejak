using System.Collections.ObjectModel;
using System.Globalization;
using AbsensiSales.Core.Api;
using AbsensiSales.HR.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Graphics;

namespace AbsensiSales.HR.ViewModels;

public partial class PayrollViewModel : ObservableObject
{
    private readonly ApiService _api;
    private readonly PdfService _pdfService;
    private readonly List<PayrollItem> _semuaGaji = new();
    private int? _editingKomponenId;

    public PayrollViewModel(ApiService api, PdfService pdfService)
    {
        _api = api;
        _pdfService = pdfService;
        Paginasi.Berubah += (_, _) => TampilkanHalaman();
    }

    public ObservableCollection<PayrollItem> DaftarGaji { get; } = new();
    public ObservableCollection<PayrollColumn> KolomGaji { get; } = new();
    public ObservableCollection<KomponenGajiItem> DaftarKomponen { get; } = new();

    public Paginasi Paginasi { get; } = new(7);

    [ObservableProperty]
    private string _periode = string.Empty;

    [ObservableProperty]
    private string _totalHariKerja = "-";

    [ObservableProperty]
    private string _totalKunjunganTarget = "-";

    [ObservableProperty]
    private string _rekapSiap = "Memuat data...";

    [ObservableProperty]
    private string _pesanError = string.Empty;

    [ObservableProperty]
    private bool _adaError;

    // ---- Panel pengaturan komponen gaji ----

    [ObservableProperty]
    private bool _isPanelKomponenTerbuka;

    [ObservableProperty]
    private bool _isFormKomponenTerbuka;

    [ObservableProperty]
    private string _formKomponenJudul = "Tambah komponen gaji";

    [ObservableProperty]
    private string _formKomponenKode = string.Empty;

    [ObservableProperty]
    private string _formKomponenNama = string.Empty;

    [ObservableProperty]
    private string _formKomponenJenis = "Pendapatan";

    [ObservableProperty]
    private string _formKomponenTipe = "Nominal";

    [ObservableProperty]
    private string _formKomponenNilai = "0";

    [ObservableProperty]
    private string _formKomponenSumber = "Manual";

    [ObservableProperty]
    private bool _formKomponenBisaDiedit = true;

    [ObservableProperty]
    private string _formKomponenUrutan = "0";

    [ObservableProperty]
    private string _formKomponenKeterangan = string.Empty;

    [ObservableProperty]
    private string _pesanErrorKomponen = string.Empty;

    [ObservableProperty]
    private bool _adaErrorKomponen;

    public string[] JenisKomponenPilihan { get; } = { "Pendapatan", "Potongan" };

    public string[] TipeKomponenPilihan { get; } =
    {
        "Nominal", "Per_hari", "Per_kunjungan", "Persen_gaji_pokok", "Potongan_izin"
    };

    public string[] SumberKomponenPilihan { get; } =
    {
        "Manual", "Hari_hadir", "Kunjungan_valid", "Izin"
    };

    private string PeriodeApi { get; set; } = DateTime.Now.ToString("yyyy-MM");

    /// <summary>Tampilkan dialog dengan aman; kegagalan dialog tidak menutup aplikasi.</summary>
    private static async Task PesanAsync(string judul, string isi)
    {
        try
        {
            if (Shell.Current is not null)
            {
                await Shell.Current.DisplayAlert(judul, isi, "OK");
            }
        }
        catch (Exception ex)
        {
            CrashLog.Catat("PesanAsync:" + judul, ex);
        }
    }

    /// <summary>Catat exception lalu tampilkan pesannya ke pengguna.</summary>
    private static async Task GagalAsync(string judul, Exception ex, string awalan = "")
    {
        CrashLog.Catat(judul, ex);
        await PesanAsync(judul, awalan + ex.Message);
    }

    public async Task MuatAsync()
    {
        try
        {
            var sekarang = DateTime.Now;
            PeriodeApi = sekarang.ToString("yyyy-MM");
            Periode = sekarang.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("id-ID"));

            var hasil = await _api.GetPenggajianAsync(PeriodeApi);
            if (!hasil.Sukses || hasil.Data is null)
            {
                _semuaGaji.Clear();
                KolomGaji.Clear();
                Paginasi.Atur(0, 1);
                PesanError = hasil.Pesan;
                AdaError = true;
                RekapSiap = "Rekap gaji belum dapat dimuat.";
                TotalHariKerja = "-";
                TotalKunjunganTarget = "-";
                await MuatKomponenAsync();
                return;
            }

            var data = hasil.Data;
            PesanError = string.Empty;
            AdaError = false;

            TotalHariKerja = $"{data.HariKerjaBulanan} hari";
            TotalKunjunganTarget = $"{data.TargetKunjungan} kunjungan";

            BangunKolom(data.Komponen ?? new List<KomponenGajiDto>());

            _semuaGaji.Clear();
            foreach (var item in data.Items ?? new List<PayrollItemDto>())
            {
                var payroll = new PayrollItem
                {
                    IdSales = item.IdSales,
                    NamaSales = item.NamaSales,
                    KodeSales = item.NomorSales,
                    HariKerja = item.HariKerja,
                    HariHadir = item.HariHadir,
                    KunjunganToko = item.KunjunganValid,
                    JumlahIzin = item.JumlahIzin,
                    StatusTarget = item.StatusTarget,
                    TotalGaji = item.TotalGaji,
                    GajiPokok = item.GajiPokok,
                    TotalUangOngkos = item.TotalUangOngkos,
                    TotalInsentif = item.TotalInsentif,
                    TotalPotongan = item.TotalPotongan,
                    SudahDiproses = item.SudahDiproses
                };

                foreach (var rincian in item.Rincian ?? new List<PayrollRincianDto>())
                {
                    payroll.Rincian.Add(new PayrollRincian
                    {
                        IdKomponen = rincian.IdKomponen,
                        Kode = rincian.Kode,
                        Nama = rincian.Nama,
                        Jenis = rincian.Jenis,
                        Tipe = rincian.Tipe,
                        Qty = rincian.Qty,
                        Satuan = rincian.Satuan,
                        NilaiSatuan = rincian.NilaiSatuan,
                        Subtotal = rincian.Subtotal,
                        BisaDiedit = rincian.BisaDiedit,
                        Diedit = rincian.Diedit,
                        Keterangan = rincian.Keterangan
                    });
                }

                BangunSel(payroll, data.Komponen ?? new List<KomponenGajiDto>());
                _semuaGaji.Add(payroll);
            }

            Paginasi.Atur(_semuaGaji.Count, 1);

            var totalKunjungan = _semuaGaji.Sum(item => item.KunjunganToko);
            var totalHadir = _semuaGaji.Sum(item => item.HariHadir);
            RekapSiap = $"{totalKunjungan} kunjungan valid • {totalHadir} hari masuk - siap ditinjau";

            // Backend lama tidak mengirim komponen/rincian gaji. Tanpa peringatan
            // ini tombol Edit terlihat "tidak berfungsi" padahal datanya kosong.
            if (_semuaGaji.Count > 0 && _semuaGaji.All(item => item.Rincian.Count == 0))
            {
                PesanError =
                    "Backend belum mengirim rincian komponen gaji. Upload ulang " +
                    "backend/api/penggajian.php, komponen_gaji.php, helpers.php, dan index.php " +
                    "versi terbaru, lalu jalankan database/08_komponen_gaji_fleksibel.sql.";
                AdaError = true;
            }

            await MuatKomponenAsync();
        }
        catch (Exception ex)
        {
            CrashLog.Catat("MuatAsync", ex);
            PesanError = ex.Message;
            AdaError = true;
            RekapSiap = "Rekap gaji gagal dimuat.";
        }
    }

    private async Task MuatKomponenAsync()
    {
        var hasil = await _api.GetKomponenGajiAsync();
        if (!hasil.Sukses || hasil.Data is null)
        {
            return;
        }

        DaftarKomponen.Clear();
        foreach (var komponen in hasil.Data)
        {
            DaftarKomponen.Add(new KomponenGajiItem
            {
                IdKomponen = komponen.IdKomponen,
                Kode = komponen.Kode,
                Nama = komponen.Nama,
                Jenis = komponen.Jenis,
                Tipe = komponen.Tipe,
                Nilai = komponen.Nilai,
                Sumber = komponen.Sumber,
                BisaDiedit = komponen.BisaDiedit,
                Urutan = komponen.Urutan,
                Aktif = komponen.Aktif,
                Keterangan = komponen.Keterangan
            });
        }
    }

    private void BangunKolom(IEnumerable<KomponenGajiDto> komponen)
    {
        KolomGaji.Clear();
        KolomGaji.Add(new PayrollColumn { Nama = "Sales", Lebar = 190 });

        foreach (var item in komponen.Where(k => k.Aktif).OrderBy(k => k.Urutan))
        {
            KolomGaji.Add(new PayrollColumn
            {
                Nama = item.Nama,
                Lebar = LebarKolom(item.Tipe),
                Rata = TextAlignment.End
            });
        }
    }

    private static void BangunSel(PayrollItem payroll, IEnumerable<KomponenGajiDto> komponen)
    {
        payroll.Sel.Clear();
        payroll.Sel.Add(new PayrollCell
        {
            Teks = payroll.NamaSales,
            SubTeks = payroll.KodeSales,
            Lebar = 190,
            FontFamily = "OpenSansSemibold",
            UkuranFont = 13
        });

        foreach (var item in komponen.Where(k => k.Aktif).OrderBy(k => k.Urutan))
        {
            var rincian = payroll.Rincian.FirstOrDefault(r => r.Kode == item.Kode);
            if (rincian is null)
            {
                payroll.Sel.Add(new PayrollCell
                {
                    Teks = "—",
                    Lebar = LebarKolom(item.Tipe),
                    Rata = TextAlignment.End
                });
                continue;
            }

            var subTeks = rincian.Kode switch
            {
                "gaji_pokok" => "per bulan",
                "uang_ongkos" => $"{rincian.Qty:0.##} hari x {PayrollFormat.Rupiah(rincian.NilaiSatuan)}",
                _ => rincian.KeteranganTampil
            };

            payroll.Sel.Add(new PayrollCell
            {
                Teks = rincian.SubtotalText,
                SubTeks = subTeks,
                Lebar = LebarKolom(item.Tipe),
                Rata = TextAlignment.End,
                Warna = rincian.IsPotongan
                    ? Color.FromArgb("#C82333")
                    : Color.FromArgb("#1E1E1E"),
                FontFamily = rincian.Kode == "gaji_pokok"
                    ? "OpenSansSemibold"
                    : "OpenSansRegular"
            });
        }
    }

    private static double LebarKolom(string tipe) => tipe switch
    {
        "Per_kunjungan" => 155,
        "Per_hari" => 150,
        "Potongan_izin" => 145,
        _ => 145
    };

    [RelayCommand]
    private async Task HitungUlangAsync()
    {
        try
        {
            await MuatAsync();

            await PesanAsync(
                AdaError ? "Gagal menghitung" : "Perhitungan selesai",
                AdaError
                    ? PesanError
                    : "Rekap dihitung dari gaji pokok, uang ongkos hari masuk, insentif kunjungan, dan komponen lain yang aktif.");
        }
        catch (Exception ex)
        {
            await GagalAsync("Gagal menghitung", ex);
        }
    }

    [RelayCommand]
    private async Task SetujuiRekapAsync()
    {
        try
        {
            if (_semuaGaji.Count == 0)
            {
                await PesanAsync(
                    "Belum ada data",
                    "Tidak ada sales yang dapat diproses pada periode ini.");
                return;
            }

            var hasil = await _api.ProsesPenggajianAsync(PeriodeApi);
            if (!hasil.Sukses)
            {
                await PesanAsync("Gagal menyimpan", hasil.Pesan);
                return;
            }

            await MuatAsync();

            await PesanAsync(
                "Rekap disimpan",
                $"Rekapitulasi gaji periode {Periode} berhasil disimpan ke database.");
        }
        catch (Exception ex)
        {
            await GagalAsync("Gagal menyimpan rekap", ex);
        }
    }

    [RelayCommand]
    private async Task CetakSlipAsync(PayrollItem? item)
    {
        try
        {
            var filePath = item is null
                ? await _pdfService.BuatRekapGajiAsync(_semuaGaji, Periode)
                : await _pdfService.BuatSlipGajiAsync(item, Periode);

            await Launcher.Default.OpenAsync(new OpenFileRequest
            {
                File = new ReadOnlyFile(filePath),
                Title = item is null ? "Rekap Gaji" : $"Slip Gaji {item.NamaSales}"
            });
        }
        catch (Exception ex)
        {
            await GagalAsync(
                "Gagal mencetak slip",
                ex,
                "File PDF tidak dapat dibuat atau dibuka.\n\n");
        }
    }

    [RelayCommand]
    private async Task EditNilaiKomponenAsync(PayrollItem? item)
    {
        if (item is null)
        {
            return;
        }

        try
        {
            if (item.Rincian.Count == 0)
            {
                await PesanAsync(
                    "Rincian gaji belum tersedia",
                    "Backend belum mengirim rincian komponen. Pastikan file backend/api/penggajian.php " +
                    "versi terbaru sudah di-upload dan migrasi 08_komponen_gaji_fleksibel.sql sudah dijalankan.");
                return;
            }

            var opsi = item.Rincian.Where(r => r.BisaDiedit).ToList();
            if (opsi.Count == 0)
            {
                await PesanAsync(
                    "Tidak ada komponen yang bisa diedit",
                    "Komponen pada sales ini dikunci otomatis. Aktifkan 'Bisa dikoreksi HR' pada " +
                    "komponen yang ingin diedit di panel Kelola komponen.");
                return;
            }

            var pilihan = await Shell.Current.DisplayActionSheet(
                $"Koreksi komponen - {item.NamaSales}",
                "Batal",
                null,
                opsi.Select(r => r.Nama).Append("Reset ke hitungan otomatis").ToArray());

            if (string.IsNullOrWhiteSpace(pilihan) || pilihan == "Batal")
            {
                return;
            }

            if (pilihan == "Reset ke hitungan otomatis")
            {
                var diedit = item.Rincian.Where(r => r.Diedit).ToList();
                if (diedit.Count == 0)
                {
                    await PesanAsync("Tidak ada koreksi", "Semua komponen masih memakai hitungan otomatis.");
                    return;
                }

                foreach (var rincian in diedit)
                {
                    var reset = await _api.KoreksiKomponenGajiAsync(new KoreksiKomponenGajiRequest
                    {
                        Periode = PeriodeApi,
                        IdSales = item.IdSales,
                        IdKomponen = rincian.IdKomponen,
                        Qty = null,
                        NilaiSatuan = null
                    });

                    if (!reset.Sukses)
                    {
                        await PesanAsync("Gagal reset", reset.Pesan);
                        return;
                    }
                }

                await MuatAsync();
                return;
            }

            var dipilih = opsi.FirstOrDefault(r => r.Nama == pilihan);
            if (dipilih is null)
            {
                return;
            }

            var input = await Shell.Current.DisplayPromptAsync(
                $"Koreksi {dipilih.Nama}",
                $"Jumlah otomatis saat ini: {dipilih.Qty:0.##} {dipilih.Satuan}. Masukkan jumlah baru.",
                "Simpan",
                "Batal",
                keyboard: Keyboard.Numeric,
                initialValue: dipilih.Qty.ToString("0.##", CultureInfo.InvariantCulture));

            if (input is null)
            {
                return;
            }

            if (!CobaAngka(input, out var qty) || qty < 0)
            {
                await PesanAsync("Angka tidak valid", "Masukkan angka 0 atau lebih.");
                return;
            }

            var hasil = await _api.KoreksiKomponenGajiAsync(new KoreksiKomponenGajiRequest
            {
                Periode = PeriodeApi,
                IdSales = item.IdSales,
                IdKomponen = dipilih.IdKomponen,
                Qty = qty,
                NilaiSatuan = null,
                Keterangan = $"Dikoreksi HR dari {dipilih.Qty:0.##} menjadi {qty:0.##}"
            });

            if (!hasil.Sukses)
            {
                await PesanAsync("Gagal menyimpan koreksi", hasil.Pesan);
                return;
            }

            await MuatAsync();
        }
        catch (Exception ex)
        {
            await GagalAsync("Gagal mengoreksi komponen", ex);
        }
    }

    private static bool CobaAngka(string teks, out decimal nilai)
    {
        teks = teks.Trim().Replace("Rp", string.Empty).Replace(" ", string.Empty);

        if (decimal.TryParse(teks, NumberStyles.Number, CultureInfo.InvariantCulture, out nilai))
        {
            return true;
        }

        return decimal.TryParse(teks, NumberStyles.Number, CultureInfo.GetCultureInfo("id-ID"), out nilai);
    }

    [RelayCommand]
    private void TogglePanelKomponen()
    {
        IsPanelKomponenTerbuka = !IsPanelKomponenTerbuka;
    }

    [RelayCommand]
    private void TambahKomponen()
    {
        _editingKomponenId = null;
        FormKomponenJudul = "Tambah komponen gaji";
        FormKomponenKode = string.Empty;
        FormKomponenNama = string.Empty;
        FormKomponenJenis = "Pendapatan";
        FormKomponenTipe = "Nominal";
        FormKomponenNilai = "0";
        FormKomponenSumber = "Manual";
        FormKomponenBisaDiedit = true;
        FormKomponenUrutan = (DaftarKomponen.Count + 1).ToString();
        FormKomponenKeterangan = string.Empty;
        PesanErrorKomponen = string.Empty;
        AdaErrorKomponen = false;
        IsFormKomponenTerbuka = true;
    }

    [RelayCommand]
    private void UbahKomponen(KomponenGajiItem? item)
    {
        if (item is null)
        {
            return;
        }

        _editingKomponenId = item.IdKomponen;
        FormKomponenJudul = "Ubah komponen gaji";
        FormKomponenKode = item.Kode;
        FormKomponenNama = item.Nama;
        FormKomponenJenis = item.Jenis;
        FormKomponenTipe = item.Tipe;
        FormKomponenNilai = item.Nilai.ToString("0.##", CultureInfo.InvariantCulture);
        FormKomponenSumber = item.Sumber;
        FormKomponenBisaDiedit = item.BisaDiedit;
        FormKomponenUrutan = item.Urutan.ToString();
        FormKomponenKeterangan = item.Keterangan ?? string.Empty;
        PesanErrorKomponen = string.Empty;
        AdaErrorKomponen = false;
        IsFormKomponenTerbuka = true;
    }

    [RelayCommand]
    private void BatalKomponen()
    {
        IsFormKomponenTerbuka = false;
        PesanErrorKomponen = string.Empty;
        AdaErrorKomponen = false;
    }

    [RelayCommand]
    private async Task SimpanKomponenAsync()
    {
        try
        {
            var kode = FormKomponenKode.Trim().ToLowerInvariant();
            if (kode.Length < 2)
            {
                PesanErrorKomponen = "Kode komponen minimal 2 karakter (huruf kecil, angka, garis bawah).";
                AdaErrorKomponen = true;
                return;
            }

            if (string.IsNullOrWhiteSpace(FormKomponenNama))
            {
                PesanErrorKomponen = "Nama komponen wajib diisi.";
                AdaErrorKomponen = true;
                return;
            }

            if (!CobaAngka(FormKomponenNilai, out var nilai) || nilai < 0)
            {
                PesanErrorKomponen = "Nilai komponen harus berupa angka 0 atau lebih.";
                AdaErrorKomponen = true;
                return;
            }

            if (!int.TryParse(FormKomponenUrutan, out var urutan))
            {
                urutan = DaftarKomponen.Count + 1;
            }

            var request = new KomponenGajiRequest
            {
                Action = _editingKomponenId.HasValue ? "update" : "create",
                IdKomponen = _editingKomponenId,
                Kode = kode,
                Nama = FormKomponenNama.Trim(),
                Jenis = FormKomponenJenis,
                Tipe = FormKomponenTipe,
                Nilai = nilai,
                Sumber = FormKomponenSumber,
                BisaDiedit = FormKomponenBisaDiedit,
                Urutan = urutan,
                Aktif = true,
                Keterangan = string.IsNullOrWhiteSpace(FormKomponenKeterangan)
                    ? null
                    : FormKomponenKeterangan.Trim()
            };

            var hasil = await _api.SimpanKomponenGajiAsync(request);
            if (!hasil.Sukses)
            {
                PesanErrorKomponen = hasil.Pesan;
                AdaErrorKomponen = true;
                return;
            }

            IsFormKomponenTerbuka = false;
            await MuatAsync();
        }
        catch (Exception ex)
        {
            PesanErrorKomponen = ex.Message;
            AdaErrorKomponen = true;
            CrashLog.Catat("SimpanKomponen", ex);
        }
    }

    [RelayCommand]
    private async Task HapusKomponenAsync(KomponenGajiItem? item)
    {
        if (item is null)
        {
            return;
        }

        try
        {
            var yakin = await Shell.Current.DisplayAlert(
                "Hapus komponen?",
                $"Komponen \"{item.Nama}\" akan hilang dari tabel payroll periode berikutnya. " +
                "Riwayat gaji yang sudah diproses tetap tersimpan.",
                "Hapus",
                "Batal");

            if (!yakin)
            {
                return;
            }

            var hasil = await _api.SimpanKomponenGajiAsync(new KomponenGajiRequest
            {
                Action = "delete",
                IdKomponen = item.IdKomponen
            });

            if (!hasil.Sukses)
            {
                await PesanAsync("Gagal menghapus", hasil.Pesan);
                return;
            }

            await MuatAsync();
        }
        catch (Exception ex)
        {
            await GagalAsync("Gagal menghapus komponen", ex);
        }
    }

    private void TampilkanHalaman()
    {
        DaftarGaji.Clear();
        foreach (var item in Paginasi.Potong(_semuaGaji))
        {
            DaftarGaji.Add(item);
        }
    }
}
