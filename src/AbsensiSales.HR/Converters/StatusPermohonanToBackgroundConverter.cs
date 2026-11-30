using System.Globalization;

namespace AbsensiSales.HR.Converters;

/// <summary>
/// Mengubah string status perizinan menjadi warna latar badge.
/// Mendukung status versi tampilan (Approved/Rejected) maupun database
/// (Disetujui/Ditolak).
/// </summary>
public class StatusPermohonanToBackgroundConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value as string) switch
        {
            "Approved" or "Disetujui" or "Hadir" or "Tersimpan" or "Valid" => Color.FromArgb("#EEF8F1"),
            "Rejected" or "Ditolak" or "Tidak hadir" or "Gagal validasi" or "Invalid" => Color.FromArgb("#FEF2F2"),
            _ => Color.FromArgb("#FEF9E7")
        };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}
