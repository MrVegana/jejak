using System.Globalization;

namespace AbsensiSales.HR.Converters;

/// <summary>
/// Mengubah string status permohonan menjadi warna badge.
/// </summary>
public class StatusPermohonanToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value as string) switch
        {
            "Approved" or "Disetujui" or "Hadir" or "Tersimpan" or "Valid" => Color.FromArgb("#2F7D52"),
            "Rejected" or "Ditolak" or "Tidak hadir" or "Gagal validasi" or "Invalid" => Color.FromArgb("#C82333"),
            _ => Color.FromArgb("#B45309")
        };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotImplementedException();
}
