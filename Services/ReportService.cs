using Astra.Mvc.Helpers;
using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

// DTO hasil kalkulasi report — bukan ViewModel, bisa dipakai semua controller
public sealed record ReportData(
    int TotalReservations,
    int ApprovalRate,
    string BusiestRoomLabel,
    int BusiestRoomCount,
    int TotalRooms,
    IReadOnlyList<(string Label, int Count)> MonthlyUsage,
    IReadOnlyDictionary<string, int> RejectionSummary,
    IReadOnlyList<(string Label, IReadOnlyList<int> Cells)> HeatmapRows,
    IReadOnlyList<string> TopRooms
);

public class ReportService
{
    private readonly AstraDbContext _db;

    public ReportService(AstraDbContext db) => _db = db;

    public async Task<ReportData> GetGeneralReportAsync()
    {
        var rooms = await _db.Rooms.AsNoTracking().ToListAsync();
        var reservations = await _db.Reservations
            .Include(r => r.Room)
            .Include(r => r.Approvals)
            .AsNoTracking()
            .ToListAsync();

        var total = reservations.Count;
        // Hanya status terkini "ditolak" yang dihitung sebagai penolakan (revisi/dikembalikan tidak ikut).
        var rejected = reservations.Where(r => ReservationStatus.Current(r) == ReservationStatus.Ditolak).ToList();
        var approvalRate = total == 0 ? 0 : (int)Math.Round((total - rejected.Count) * 100d / total);

        var busiestGroup = reservations
            .GroupBy(r => r.Room?.RoomName ?? "Umum")
            .OrderByDescending(g => g.Count())
            .FirstOrDefault();

        var rejectionSummary = BuildRejectionSummary(rejected);

        Console.WriteLine("===== MONTHLY USAGE =====");

        foreach (var item in BuildMonthlyUsage(reservations))
        {
            Console.WriteLine($"{item.Label} = {item.Count}");
        }

        Console.WriteLine("===== REJECTION =====");

        foreach (var item in rejectionSummary)
        {
            Console.WriteLine($"{item.Key} = {item.Value}");
        }

        foreach (var r in reservations)
        {
            Console.WriteLine(
                $"{r.ActivityName} - {r.ReservationDate}"
            );
        }

        return new ReportData(
            TotalReservations: total,
            ApprovalRate: approvalRate,
            BusiestRoomLabel: busiestGroup?.Key ?? "-",
            BusiestRoomCount: busiestGroup?.Count() ?? 0,
            TotalRooms: rooms.Count,
            MonthlyUsage: BuildMonthlyUsage(reservations),
            RejectionSummary: rejectionSummary,
            HeatmapRows: BuildHeatmapRows(reservations),
            TopRooms: reservations
                .GroupBy(r => r.Room?.RoomName ?? "Unknown")
                .OrderByDescending(g => g.Count())
                .Take(5)
                .Select(g => $"{g.Key} - {g.Count()}x")
                .ToList()
        );
    }

    private static IReadOnlyList<(string Label, int Count)> BuildMonthlyUsage(IEnumerable<Reservation> reservations)
    {
        var items = new List<(string, int)>();
        for (int i = 5; i >= 0; i--)
        {
            var month = DateTime.Today.AddMonths(-i);
            var count = reservations.Count(r =>
                r.ReservationDate.Month == month.Month &&
                r.ReservationDate.Year == month.Year);
            items.Add((month.ToString("MMM"), count));
        }
        return items;
    }

    private static IReadOnlyDictionary<string, int> BuildRejectionSummary(IEnumerable<Reservation> rejected)
    {
        var summary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Bentrok"] = 0,
            ["Dokumen"] = 0,
            ["Kapasitas"] = 0,
            ["Lainnya"] = 0
        };

        foreach (var r in rejected)
        {
            var reason = ReservationStatus.LatestNote(r).ToLowerInvariant();
            var category = reason switch
            {
                _ when reason.Contains("bentrok") || reason.Contains("jadwal") => "Bentrok",
                _ when reason.Contains("dokumen") || reason.Contains("proposal") || reason.Contains("surat") => "Dokumen",
                _ when reason.Contains("kapasitas") || reason.Contains("peserta") || reason.Contains("penuh") => "Kapasitas",
                _ => "Lainnya"
            };
            summary[category]++;
        }

        return summary;
    }

    private static IReadOnlyList<(string Label, IReadOnlyList<int> Cells)> BuildHeatmapRows(IEnumerable<Reservation> reservations)
    {
        var slotStarts = new[] { 8, 10, 12, 14, 16 };
        var weekdays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };

        return slotStarts.Select(slotStart =>
        {
            var from = new TimeOnly(slotStart, 0);
            var until = new TimeOnly(Math.Min(slotStart + 2, 23), 0);
            var cells = weekdays
                .Select(day => reservations.Count(r =>
                    r.ReservationDate.DayOfWeek == day &&
                    r.StartTime < until &&
                    r.EndTime > from))
                // level-0 berarti tidak ada reservasi, level-5 paling padat
                .Select(c => Math.Clamp(c, 0, 5))
                .ToList() as IReadOnlyList<int>;
            return (slotStart.ToString("00"), cells);
        }).ToList();
    }
}