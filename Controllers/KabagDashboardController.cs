using Astra.Mvc.Controllers;
using Astra.Mvc.Helpers;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Wadek;
using ASTRA.Services;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Kabag.Controllers;

public class KabagController : BaseDashboardController
{
    private readonly ReportService _reportSvc;
    private readonly ReservationService _reservationSvc;

    public KabagController(
        ReportService reportSvc,
        ReservationService reservationSvc)
    {
        _reportSvc = reportSvc;
        _reservationSvc = reservationSvc;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        ConfigureShell("Kabag", nameof(Index));
        return View(await BuildReportViewModelAsync());
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv()
    {
        var reservations = await _reservationSvc.GetAllAsync();

        var csv = new System.Text.StringBuilder();
        csv.AppendLine("No,Pemohon,NIM,Kegiatan,Ruang,Tanggal,Jam Mulai,Jam Selesai,Peserta,Status,Organisasi/Prodi,Catatan,Dibuat");

        int no = 1;
        foreach (var r in reservations)
        {
            var row = string.Join(",",
                no++,
                $"\"{r.User?.FullName ?? "-"}\"",
                $"\"{r.Nim ?? "-"}\"",
                $"\"{r.ActivityName}\"",
                $"\"{r.Room?.RoomName ?? "-"}\"",
                r.ReservationDate.ToString("dd/MM/yyyy"),
                r.StartTime.ToString("HH:mm"),
                r.EndTime.ToString("HH:mm"),
                r.ParticipantCount,
                $"\"{r.Approvals
                    .OrderByDescending(a => a.ActionDate)
                    .FirstOrDefault()?.Status ?? "Diajukan"}\"",
                $"\"{r.Organization ?? r.Prodi ?? "-"}\"",
                $"\"{(r.Notes ?? "").Replace("\"", "'")}\"",
                WibDateTimeHelper.Format(r.CreatedAt)
            );
            csv.AppendLine(row);
        }

        var bytes = System.Text.Encoding.UTF8.GetPreamble()
            .Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString()))
            .ToArray();

        return File(bytes, "text/csv", $"laporan-pengajuan-{DateTime.Today:yyyyMMdd}.csv");
    }

    [HttpGet]
    public IActionResult Profile()
    {
        return RedirectToAction(nameof(Index));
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
                    .Where(x => x.Value > 0)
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
                Title = data.TotalRooms == 0
                    ? "Data ruangan belum tersedia di database."
                    : $"Ruang dengan utilisasi tertinggi: {data.BusiestRoomLabel}.",
                Tone = "info"
            }
        ];
    }
}