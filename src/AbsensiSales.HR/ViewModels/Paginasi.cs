using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AbsensiSales.HR.ViewModels;

/// <summary>
/// Nomor halaman pada bar pagination. Nomor 0 dipakai sebagai elipsis.
/// </summary>
public class HalamanNomorItem
{
    public int Nomor { get; init; }
    public bool Aktif { get; init; }
    public bool BisaKlik => Nomor > 0;
    public string Teks => Nomor > 0 ? Nomor.ToString() : "…";

    /// <summary>Perintah pagination induk, dibawa per item agar template tidak perlu RelativeSource.</summary>
    public ICommand? Perintah { get; init; }
}

/// <summary>
/// Status dan logika pagination yang dipakai ulang oleh seluruh tabel HR.
/// ViewModel cukup memanggil <see cref="Atur"/> setiap data berubah dan
/// memakai <see cref="Potong{T}"/> untuk mengambil item halaman aktif.
/// </summary>
public partial class Paginasi : ObservableObject
{
    public Paginasi(int ukuranHalaman = 7)
    {
        UkuranHalaman = ukuranHalaman;
    }

    public int UkuranHalaman { get; }

    public ObservableCollection<HalamanNomorItem> Nomor { get; } = new();

    [ObservableProperty]
    private int _totalItem;

    [ObservableProperty]
    private int _halaman = 1;

    [ObservableProperty]
    private int _totalHalaman = 1;

    [ObservableProperty]
    private string _info = "Menampilkan 0-0 dari 0 data";

    [ObservableProperty]
    private bool _bisaSebelumnya;

    [ObservableProperty]
    private bool _bisaBerikutnya;

    /// <summary>Dipanggil setiap halaman aktif berubah agar VM menyegarkan daftar tampil.</summary>
    public event EventHandler? Berubah;

    public void Atur(int totalItem, int? halamanBaru = null)
    {
        TotalItem = totalItem;
        TotalHalaman = Math.Max(1, (int)Math.Ceiling(totalItem / (double)UkuranHalaman));

        int target = halamanBaru ?? Halaman;
        Halaman = Math.Clamp(target, 1, TotalHalaman);

        int mulai = totalItem == 0 ? 0 : (Halaman - 1) * UkuranHalaman + 1;
        int akhir = Math.Min(totalItem, Halaman * UkuranHalaman);

        Info = $"Menampilkan {mulai}-{akhir} dari {totalItem} data";
        BisaSebelumnya = Halaman > 1;
        BisaBerikutnya = Halaman < TotalHalaman;

        BangunNomor();
        Berubah?.Invoke(this, EventArgs.Empty);
    }

    public IEnumerable<T> Potong<T>(IEnumerable<T> sumber) =>
        sumber.Skip((Halaman - 1) * UkuranHalaman).Take(UkuranHalaman);

    [RelayCommand]
    private void Sebelumnya()
    {
        if (BisaSebelumnya)
        {
            Atur(TotalItem, Halaman - 1);
        }
    }

    [RelayCommand]
    private void Berikutnya()
    {
        if (BisaBerikutnya)
        {
            Atur(TotalItem, Halaman + 1);
        }
    }

    [RelayCommand]
    private void Pilih(int nomor)
    {
        if (nomor >= 1 && nomor <= TotalHalaman)
        {
            Atur(TotalItem, nomor);
        }
    }

    private void BangunNomor()
    {
        Nomor.Clear();

        if (TotalHalaman <= 7)
        {
            for (int i = 1; i <= TotalHalaman; i++)
            {
                Nomor.Add(BuatNomor(i));
            }

            return;
        }

        var tampil = new SortedSet<int> { 1, TotalHalaman };
        for (int i = Halaman - 1; i <= Halaman + 1; i++)
        {
            if (i >= 1 && i <= TotalHalaman)
            {
                tampil.Add(i);
            }
        }

        int? sebelumnya = null;
        foreach (int nomor in tampil)
        {
            if (sebelumnya.HasValue && nomor - sebelumnya.Value > 1)
            {
                Nomor.Add(new HalamanNomorItem { Nomor = 0, Aktif = false, Perintah = PilihCommand });
            }

            Nomor.Add(BuatNomor(nomor));
            sebelumnya = nomor;
        }
    }

    private HalamanNomorItem BuatNomor(int nomor) =>
        new() { Nomor = nomor, Aktif = nomor == Halaman, Perintah = PilihCommand };
}
