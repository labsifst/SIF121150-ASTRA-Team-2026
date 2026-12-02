namespace Astra.Mvc.Helpers;

/// <summary>
/// Aturan jam peminjaman ruangan (WIB):
///   Senin - Jumat  : 16:00 - 17:00
///   Sabtu - Minggu : 06:00 - 17:00
/// Batas atas 17:00 mengikuti constraint chk_operational_hours di database (05:00 - 17:00),
/// jadi jam selesai tidak boleh lebih dari 17:00.
/// Jika aturan berubah, ganti angka di bawah, lalu samakan juga di
/// SQL/03_jam_peminjaman.sql dan fungsi fnBookingWindow() di Views/Mahasiswa/Submission.cshtml.
/// </summary>
public static class BookingHoursPolicy
{
    public static readonly TimeOnly WeekdayStart = new(16, 0);
    public static readonly TimeOnly WeekdayEnd = new(17, 0);
    public static readonly TimeOnly WeekendStart = new(6, 0);
    public static readonly TimeOnly WeekendEnd = new(17, 0);

    public static bool IsWeekend(DateOnly date) =>
        date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>Jendela jam peminjaman yang diizinkan pada tanggal tersebut.</summary>
    public static (TimeOnly Start, TimeOnly End) WindowFor(DateOnly date) =>
        IsWeekend(date) ? (WeekendStart, WeekendEnd) : (WeekdayStart, WeekdayEnd);

    public static bool IsWithin(DateOnly date, TimeOnly start, TimeOnly end)
    {
        var (windowStart, windowEnd) = WindowFor(date);
        return start >= windowStart && end <= windowEnd;
    }

    public static string Message(DateOnly date)
    {
        var (start, end) = WindowFor(date);
        var days = IsWeekend(date) ? "Sabtu dan Minggu" : "Senin sampai Jumat";
        return $"Pada hari {days}, peminjaman hanya bisa pukul {start:HH\\.mm} - {end:HH\\.mm} WIB.";
    }
}