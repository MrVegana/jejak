using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.Maui;
using Microsoft.Maui.Graphics;

namespace AbsensiSales.HR.ViewModels;

/// <summary>Satu kolom di tabel payroll (dibangun dari tbl_komponen_gaji).</summary>
public sealed class PayrollColumn
{
    public required string Nama { get; init; }
    public double Lebar { get; init; } = 140;
    public TextAlignment Rata { get; init; } = TextAlignment.Start;
}

/// <summary>Isi satu sel tabel payroll.</summary>
public sealed class PayrollCell
{
    public string Teks { get; init; } = string.Empty;
    public string? SubTeks { get; init; }
    public bool AdaSubTeks => !string.IsNullOrWhiteSpace(SubTeks);
    public double Lebar { get; init; } = 140;
    public TextAlignment Rata { get; init; } = TextAlignment.Start;
    public Color Warna { get; init; } = Color.FromArgb("#1E1E1E");
    public string FontFamily { get; init; } = "OpenSansRegular";
    public double UkuranFont { get; init; } = 12;
}

/// <summary>Satu baris rincian komponen gaji (untuk slip PDF & edit HR).</summary>
public sealed class PayrollRincian
{
    public int IdKomponen { get; init; }
    public string Kode { get; init; } = string.Empty;
    public string Nama { get; init; } = string.Empty;
    public string Jenis { get; init; } = string.Empty;
    public string Tipe { get; init; } = string.Empty;
    public decimal Qty { get; init; }
    public string? Satuan { get; init; }
    public decimal NilaiSatuan { get; init; }
    public decimal Subtotal { get; init; }
    public bool BisaDiedit { get; init; }
    public bool Diedit { get; init; }
    public string? Keterangan { get; init; }

    public bool IsPotongan => string.Equals(Jenis, "Potongan", StringComparison.OrdinalIgnoreCase);

    public string SubtotalText =>
        (IsPotongan ? "-" : string.Empty) + "Rp " + Subtotal.ToString("N0", PayrollFormat.Indonesia);

    public string KeteranganTampil
    {
        get
        {
            var qty = Qty.ToString("0.##", CultureInfo.InvariantCulture);
            var satuan = string.IsNullOrWhiteSpace(Satuan) ? "bulan" : Satuan;
            var hasil = Tipe switch
            {
                "Per_kunjungan" => $"{qty} x Rp {NilaiSatuan.ToString("N0", PayrollFormat.Indonesia)}",
                "Per_hari" => $"{qty} hari x Rp {NilaiSatuan.ToString("N0", PayrollFormat.Indonesia)}",
                "Potongan_izin" => $"{qty} hari izin",
                "Persen_gaji_pokok" => $"{Qty.ToString("0.##", CultureInfo.InvariantCulture)}% x gaji pokok",
                _ => $"{qty} {satuan} x Rp {NilaiSatuan.ToString("N0", PayrollFormat.Indonesia)}"
            };

            if (Diedit)
            {
                hasil += " (dikoreksi HR)";
            }

            return hasil;
        }
    }
}

public sealed partial class PayrollItem
{
    public int IdSales { get; init; }
    public required string NamaSales { get; init; }
    public required string KodeSales { get; init; }
    public int HariKerja { get; init; }
    public int HariHadir { get; init; }
    public int KunjunganToko { get; init; }
    public int JumlahIzin { get; init; }
    public required string StatusTarget { get; init; }
    public decimal TotalGaji { get; init; }

    public decimal GajiPokok { get; init; }
    public decimal TotalUangOngkos { get; init; }
    public decimal TotalInsentif { get; init; }
    public decimal TotalPotongan { get; init; }
    public bool SudahDiproses { get; init; }

    public List<PayrollRincian> Rincian { get; init; } = new();
    public ObservableCollection<PayrollCell> Sel { get; } = new();

    public bool AdaKoreksi => Rincian.Any(item => item.Diedit);

    public string TotalGajiText =>
        "Rp " + TotalGaji.ToString("N0", PayrollFormat.Indonesia);
}

/// <summary>Baris daftar komponen pada panel pengaturan payroll.</summary>
public sealed class KomponenGajiItem
{
    public int IdKomponen { get; init; }
    public string Kode { get; init; } = string.Empty;
    public string Nama { get; init; } = string.Empty;
    public string Jenis { get; init; } = "Pendapatan";
    public string Tipe { get; init; } = "Nominal";
    public decimal Nilai { get; init; }
    public string Sumber { get; init; } = "Manual";
    public bool BisaDiedit { get; init; }
    public int Urutan { get; init; }
    public bool Aktif { get; init; }
    public string? Keterangan { get; init; }

    public string NilaiText =>
        "Rp " + Nilai.ToString("N0", PayrollFormat.Indonesia);

    public string TipeLabel => PayrollFormat.LabelTipe(Tipe);

    public string Ringkasan =>
        $"{Jenis} • {TipeLabel} • {NilaiText} • {PayrollFormat.LabelSumber(Sumber)}";

    public string StatusText => Aktif ? "Aktif" : "Nonaktif";
}

public static class PayrollFormat
{
    public static readonly CultureInfo Indonesia = CultureInfo.GetCultureInfo("id-ID");

    public static string Rupiah(decimal nilai) =>
        "Rp " + nilai.ToString("N0", Indonesia);

    public static string LabelTipe(string tipe) => tipe switch
    {
        "Nominal" => "Nominal tetap / bulan",
        "Per_hari" => "Per hari hadir",
        "Per_kunjungan" => "Per kunjungan valid",
        "Persen_gaji_pokok" => "Persen gaji pokok",
        "Potongan_izin" => "Potongan per hari izin",
        _ => tipe
    };

    public static string LabelSumber(string sumber) => sumber switch
    {
        "Manual" => "Manual (1x/bulan)",
        "Hari_hadir" => "Hari hadir (check-in pertama)",
        "Kunjungan_valid" => "Kunjungan valid",
        "Izin" => "Hari izin disetujui",
        _ => sumber
    };
}
