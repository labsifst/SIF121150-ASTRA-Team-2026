using Astra.Mvc.Controllers;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Wadek;
using ASTRA.Services;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Kabag.Controllers;

public class KabagController : BaseDashboardController
{
    private readonly ReportService _reportSvc;

    // AstraDbContext tidak perlu di-inject langsung — semua lewat ReportService
    public KabagController(ReportService reportSvc)
    {
        _reportSvc = reportSvc;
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
        // ProfileViewModel sekarang dari Common
        return View(BuildCurrentProfile(new ProfileViewModel()));
    }

    private async Task<ReportViewModel> BuildReportViewModelAsync()
    {
        try
        {
            var data = await _reportSvc.GetGeneralReportAsync();

            return new ReportViewModel
            {
                Stats =
                [
                    new StatCardViewModel
                    {
                        Title = "Total pengajuan",
                        Value = data.TotalReservations.ToString("D2"),
                        Subtitle = data.TotalReservations == 0 ? "Belum ada reservasi" : $"{data.TotalReservations} reservasi tercatat",
                        Tone = "default"
                    },
                    new StatCardViewModel
                    {
                        Title = "Approval rate",
                        Value = $"{data.ApprovalRate}%",
                        Subtitle = "Dihitung dari reservasi tanpa penolakan",
                        Tone = data.ApprovalRate >= 70 ? "green" : "yellow"
                    },
                    new StatCardViewModel
                    {
                        Title = "Bentrok / revisi",
                        Value = data.RejectionSummary.GetValueOrDefault("Bentrok").ToString("D2"),
                        Subtitle = "Kategori penolakan dominan",
                        Tone = data.RejectionSummary.GetValueOrDefault("Bentrok") > 0 ? "yellow" : "green"
                    },
                    new StatCardViewModel
                    {
                        Title = "Ruang tersibuk",
                        Value = data.BusiestRoomLabel,
                        Subtitle = data.BusiestRoomCount > 0 ? $"Dipakai {data.BusiestRoomCount} kali" : "Belum ada histori",
                        Tone = "blue"
                    }
                ],
                MonthlyUsage = data.MonthlyUsage
                    .Select(m => new ChartItemViewModel { Label = m.Label, Value = m.Count })
                    .ToList(),
                Rejections = data.RejectionSummary
                    .Select(kvp => new ChartItemViewModel { Label = kvp.Key, Value = kvp.Value })
                    .ToList(),
                HeatmapRows = data.HeatmapRows
                    .Select(h => new HeatmapRowViewModel { Label = h.Label, Cells = h.Cells.ToList() })
                    .ToList(),
                TopRooms = data.TopRooms.ToList(),
                Insights = BuildInsights(data)
            };
        }
        catch
        {
            return new ReportViewModel();
        }
    }

    private static List<InsightItemViewModel> BuildInsights(ReportData data)
    {
        return
        [
            new InsightItemViewModel
            {
                Title = data.TotalReservations == 0
                    ? "Belum ada pengajuan masuk."
                    : $"Total pengajuan saat ini mencapai {data.TotalReservations} reservasi.",
                Tone = "info"
            },
            new InsightItemViewModel
            {
                Title = data.ApprovalRate >= 70
                    ? "Approval rate masih tergolong baik dan stabil."
                    : "Approval rate perlu dipantau, masih di bawah target 70%.",
                Tone = data.ApprovalRate >= 70 ? "info" : "action"
            },
            new InsightItemViewModel
            {
                Title = data.RejectionSummary.GetValueOrDefault("Bentrok") > 0
                    ? "Penolakan terbesar didominasi bentrok jadwal."
                    : "Belum ada penolakan bertema bentrok.",
                Tone = "info"
            },
            new InsightItemViewModel
            {
                Title = data.TotalRooms == 0
                    ? "Data ruangan belum tersedia di database."
                    : $"Ruang dengan utilisasi tertinggi: {data.BusiestRoomLabel}.",
                Tone = "info"
            }
        ];
    }
}