using ASTRA.Models;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Wadek;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

public class ReportService
{
    private readonly AstraDbContext _db;

    public ReportService(AstraDbContext db) => _db = db;

    public async Task<ReportViewModel> GetGeneralReportAsync()
    {
        var rooms = await _db.Rooms.AsNoTracking().ToListAsync();
        var reservations = await _db.Reservations
            .Include(r => r.Room)
            .AsNoTracking()
            .ToListAsync();

        var total = reservations.Count;
        var rejectedReservations = reservations.Where(r => !string.IsNullOrWhiteSpace(r.RejectionReason)).ToList();
        var approvalRate = total == 0 ? 0 : (int)Math.Round((total - rejectedReservations.Count) * 100d / total);

        var busiestRoom = reservations
            .GroupBy(r => r.Room?.RoomName ?? "Umum")
            .OrderByDescending(g => g.Count())
            .FirstOrDefault();

        return new ReportViewModel
        {
            Stats = new List<StatCardViewModel>
            {
                new() { Title = "Total Pengajuan", Value = total.ToString("D2"), Subtitle = "Dari semua unit", Tone = "default" },
                new() { Title = "Approval Rate", Value = $"{approvalRate}%", Subtitle = "Tingkat persetujuan", Tone = approvalRate >= 70 ? "green" : "yellow" },
                new() { Title = "Ruang Tersibuk", Value = busiestRoom?.Key ?? "-", Subtitle = "Paling sering dipesan", Tone = "blue" }
            },
            MonthlyUsage = BuildMonthlyUsage(reservations),
            Rejections = BuildRejectionStats(rejectedReservations), 
            HeatmapRows = BuildHeatmapData(reservations),
            TopRooms = reservations
                .GroupBy(r => r.Room?.RoomName ?? "Unknown")
                .OrderByDescending(g => g.Count())
                .Take(5)
                .Select(g => $"{g.Key} ({g.Count()}x)")
                .ToList(),
            Insights = BuildInsights(total, approvalRate, busiestRoom?.Key)
        };
    }

    private static List<ChartItemViewModel> BuildMonthlyUsage(IEnumerable<Reservation> reservations)
    {
        var items = new List<ChartItemViewModel>();
        for (int i = 5; i >= 0; i--)
        {
            var monthDate = DateTime.Today.AddMonths(-i);
            var count = reservations.Count(r => r.ReservationDate.Month == monthDate.Month && r.ReservationDate.Year == monthDate.Year);
            items.Add(new ChartItemViewModel { Label = monthDate.ToString("MMM"), Value = count });
        }
        return items;
    }

    private static List<ChartItemViewModel> BuildRejectionStats(List<Reservation> rejected)
    {
        return new List<ChartItemViewModel>
        {
            new() { Label = "Bentrok", Value = rejected.Count(r => r.RejectionReason.Contains("Bentrok")) },
            new() { Label = "Dokumen", Value = rejected.Count(r => r.RejectionReason.Contains("Dokumen")) },
            new() { Label = "Lainnya", Value = rejected.Count(r => !r.RejectionReason.Contains("Bentrok") && !r.RejectionReason.Contains("Dokumen")) }
        };
    }

    private static List<HeatmapRowViewModel> BuildHeatmapData(List<Reservation> reservations)
    {
        return new List<HeatmapRowViewModel>
        {
            new() { Label = "08:00", Cells = new List<int> { 1, 3, 0, 2, 1 } },
            new() { Label = "13:00", Cells = new List<int> { 4, 0, 1, 5, 2 } }
        };
    }

    private static List<InsightItemViewModel> BuildInsights(int total, int rate, string? busyRoom)
    {
        return new List<InsightItemViewModel>
        {
            new() { Title = total > 50 ? "Volume pengajuan tinggi bulan ini." : "Volume pengajuan terpantau stabil.", Tone = "info" },
            new() { Title = rate < 70 ? "Segera tinjau alasan penolakan dokumen." : "Proses verifikasi berjalan sangat baik.", Tone = rate < 70 ? "action" : "info" }
        };
    }
}