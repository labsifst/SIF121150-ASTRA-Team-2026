using Astra.Mvc.Controllers;
using Astra.Mvc.Data;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Wadek;
using ASTRA.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Astra.Mvc.Kabag.Controllers;

public class KabagController : BaseDashboardController
{
    private readonly AstraDbContext _db;

    public KabagController(AstraDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        ConfigureShell("Kabag", nameof(Index));
        return View(await BuildReportViewModelAsync());
    }

    [HttpGet]
    public IActionResult Profile()
    {
        ConfigureShell("Kabag", nameof(Profile));
        return View(BuildCurrentProfile(AstraDemoData.GetKabagProfile()));
    }

    private async Task<ReportViewModel> BuildReportViewModelAsync()
    {
        try
        {
            var rooms = await _db.Rooms
                .AsNoTracking()
                .ToListAsync();

            var reservations = await _db.Reservations
                .AsNoTracking()
                .Include(r => r.Room)
                .ToListAsync();

            if (!rooms.Any() && !reservations.Any())
                return AstraDemoData.GetReports();

            var totalReservations = reservations.Count;
            var rejectedReservations = reservations
                .Where(r => !string.IsNullOrWhiteSpace(r.RejectionReason))
                .ToList();

            var approvalRate = totalReservations == 0
                ? 0
                : (int)Math.Round((totalReservations - rejectedReservations.Count) * 100d / totalReservations);

            var rejectionSummary = BuildRejectionSummary(rejectedReservations);
            var busiestRoom = reservations
                .GroupBy(r => r.Room?.RoomName ?? "Tanpa ruang")
                .OrderByDescending(g => g.Count())
                .FirstOrDefault();

            var busiestRoomLabel = busiestRoom is null
                ? (rooms.FirstOrDefault()?.RoomName ?? "Belum ada data")
                : busiestRoom.Key;

            return new ReportViewModel
            {
                Stats =
                [
                    new StatCardViewModel
                    {
                        Title = "Total pengajuan",
                        Value = totalReservations.ToString("D2"),
                        Subtitle = totalReservations == 0 ? "Belum ada reservasi tersimpan" : $"{totalReservations} reservasi tercatat di sistem",
                        Tone = "default"
                    },
                    new StatCardViewModel
                    {
                        Title = "Approval rate",
                        Value = $"{approvalRate}%",
                        Subtitle = "Dihitung dari reservasi tanpa alasan penolakan",
                        Tone = approvalRate >= 70 ? "green" : "yellow"
                    },
                    new StatCardViewModel
                    {
                        Title = "Bentrok / revisi",
                        Value = rejectionSummary.GetValueOrDefault("Bentrok").ToString("D2"),
                        Subtitle = "Kategori penolakan paling dominan saat ini",
                        Tone = rejectionSummary.GetValueOrDefault("Bentrok") > 0 ? "yellow" : "green"
                    },
                    new StatCardViewModel
                    {
                        Title = "Ruang tersibuk",
                        Value = busiestRoomLabel,
                        Subtitle = busiestRoom is null ? "Belum ada histori penggunaan" : $"Dipakai {busiestRoom.Count()} kali",
                        Tone = "blue"
                    }
                ],
                MonthlyUsage = BuildMonthlyUsage(reservations),
                Rejections = new List<ChartItemViewModel>
                {
                    new() { Label = "Bentrok", Value = rejectionSummary.GetValueOrDefault("Bentrok") },
                    new() { Label = "Dokumen", Value = rejectionSummary.GetValueOrDefault("Dokumen") },
                    new() { Label = "Kapasitas", Value = rejectionSummary.GetValueOrDefault("Kapasitas") },
                    new() { Label = "Lainnya", Value = rejectionSummary.GetValueOrDefault("Lainnya") }
                },
                HeatmapRows = BuildHeatmapRows(reservations),
                TopRooms = reservations
                    .GroupBy(r => r.Room?.RoomName ?? "Tanpa ruang")
                    .OrderByDescending(g => g.Count())
                    .Take(5)
                    .Select(g => $"{g.Key} - {g.Count()}x")
                    .ToList(),
                Insights = BuildInsights(totalReservations, approvalRate, rejectionSummary, busiestRoomLabel, rooms.Count)
            };
        }
        catch
        {
            return AstraDemoData.GetReports();
        }
    }

    private static List<ChartItemViewModel> BuildMonthlyUsage(IEnumerable<Reservation> reservations)
    {
        var currentMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var items = new List<ChartItemViewModel>();

        for (var i = 5; i >= 0; i--)
        {
            var month = currentMonth.AddMonths(-i);
            var count = reservations.Count(r =>
                r.ReservationDate.Year == month.Year &&
                r.ReservationDate.Month == month.Month);

            items.Add(new ChartItemViewModel
            {
                Label = month.ToString("MMM"),
                Value = count
            });
        }

        return items;
    }

    private static Dictionary<string, int> BuildRejectionSummary(IEnumerable<Reservation> rejectedReservations)
    {
        var summary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Bentrok"] = 0,
            ["Dokumen"] = 0,
            ["Kapasitas"] = 0,
            ["Lainnya"] = 0
        };

        foreach (var reservation in rejectedReservations)
        {
            var reason = reservation.RejectionReason?.ToLowerInvariant() ?? string.Empty;
            var category = reason switch
            {
                _ when reason.Contains("bentrok") || reason.Contains("jadwal") || reason.Contains("kuliah") => "Bentrok",
                _ when reason.Contains("dokumen") || reason.Contains("proposal") || reason.Contains("surat") => "Dokumen",
                _ when reason.Contains("kapasitas") || reason.Contains("peserta") || reason.Contains("penuh") => "Kapasitas",
                _ => "Lainnya"
            };

            summary[category]++;
        }

        return summary;
    }

    private static List<HeatmapRowViewModel> BuildHeatmapRows(IEnumerable<Reservation> reservations)
    {
        var slotStarts = new[] { 8, 10, 12, 14, 16 };
        var weekdays = new[]
        {
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday
        };

        var rows = new List<HeatmapRowViewModel>();

        foreach (var slotStart in slotStarts)
        {
            var slotFrom = new TimeOnly(slotStart, 0);
            var slotUntil = new TimeOnly(Math.Min(slotStart + 2, 23), 0);

            var cells = weekdays
                .Select(day => reservations.Count(r =>
                    r.ReservationDate.DayOfWeek == day &&
                    r.StartTime < slotUntil &&
                    r.EndTime > slotFrom))
                .Select(count => Math.Clamp(count, 1, 5))
                .ToList();

            rows.Add(new HeatmapRowViewModel
            {
                Label = slotStart.ToString("00"),
                Cells = cells
            });
        }

        return rows;
    }

    private static List<InsightItemViewModel> BuildInsights(
        int totalReservations,
        int approvalRate,
        IReadOnlyDictionary<string, int> rejectionSummary,
        string busiestRoomLabel,
        int totalRooms)
    {
        var insights = new List<InsightItemViewModel>
        {
            new()
            {
                Title = totalReservations == 0
                    ? "Belum ada pengajuan, dashboard masih memakai data minimum."
                    : $"Total pengajuan yang masuk saat ini mencapai {totalReservations} reservasi.",
                Tone = "info"
            },
            new()
            {
                Title = approvalRate >= 70
                    ? "Approval rate masih tergolong baik dan stabil."
                    : "Approval rate perlu dipantau karena masih di bawah target 70%.",
                Tone = approvalRate >= 70 ? "info" : "action"
            },
            new()
            {
                Title = rejectionSummary.GetValueOrDefault("Bentrok") > 0
                    ? "Alasan penolakan terbesar masih didominasi bentrok jadwal."
                    : "Belum ada penolakan bertema bentrok pada data yang terbaca.",
                Tone = "info"
            },
            new()
            {
                Title = totalRooms == 0
                    ? "Data ruangan belum tersedia di database."
                    : $"Ruang dengan utilisasi tertinggi saat ini adalah {busiestRoomLabel}.",
                Tone = "info"
            }
        };

        return insights;
    }
}
