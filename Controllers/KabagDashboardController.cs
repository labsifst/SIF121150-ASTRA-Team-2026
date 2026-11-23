using Astra.Mvc.Controllers;
using Astra.Mvc.Helpers;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Wadek;
using ASTRA.Models;
using ASTRA.Services;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Kabag.Controllers;

public class KabagController : BaseDashboardController
{
    private readonly ReportService _reportSvc;
    private readonly ReservationService _reservationSvc;
    private readonly ApprovalService _approvalSvc;

    // Bagian Umum memutuskan pengajuan Program Studi / Dosen (tanpa melalui Wadek 3)
    private const ApprovalTrack Track = ApprovalTrack.BagianUmum;

    public KabagController(
        ReportService reportSvc,
        ReservationService reservationSvc,
        ApprovalService approvalSvc)
    {
        _reportSvc = reportSvc;
        _reservationSvc = reservationSvc;
        _approvalSvc = approvalSvc;
    }

    private Guid CurrentUserId() =>
        Guid.TryParse(HttpContext.Session.GetString(AuthService.SessionUserIdKey), out var guid) ? guid : Guid.Empty;

    [HttpGet]
    public async Task<IActionResult> Approval(Guid? reservationId)
    {
        ConfigureShell("Kabag", nameof(Approval));

        var pending = await _approvalSvc.GetPendingDecisionAsync(Track);
        var first = reservationId.HasValue
            ? pending.FirstOrDefault(x => x.Id == reservationId.Value) ?? pending.FirstOrDefault()
            : pending.FirstOrDefault();

        var vm = await ApprovalWorkspaceBuilder.BuildDetailAsync(first, pending, _reservationSvc, Track, "Kabag");
        var decided = await _approvalSvc.GetDecisionHistoryAsync(Track, 10);
        ViewData["History"] = ApprovalWorkspaceBuilder.BuildHistory(decided);
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Approve(Guid id, string? notes)
    {
        var result = await _approvalSvc.ApproveAsync(id, CurrentUserId(), notes, Track);
        return Json(result.Ok
            ? new { success = true, message = "Permohonan berhasil disetujui." }
            : new { success = false, message = result.Error ?? "Gagal memproses persetujuan." });
    }

    [HttpPost]
    public async Task<IActionResult> Reject(Guid id, string reason)
    {
        var result = await _approvalSvc.RejectAsync(id, CurrentUserId(), reason, Track);
        return Json(result.Ok
            ? new { success = true, message = "Permohonan berhasil ditolak." }
            : new { success = false, message = result.Error ?? "Gagal memproses penolakan." });
    }

    [HttpPost]
    public async Task<IActionResult> ReturnForRevision(Guid id, string notes)
    {
        var result = await _approvalSvc.RequestRevisionAsync(id, CurrentUserId(), notes, RequesterPolicy.TrackLabel(Track));
        return Json(result.Ok
            ? new { success = true, message = "Permohonan dikembalikan ke pemohon untuk revisi." }
            : new { success = false, message = result.Error ?? "Gagal mengembalikan permohonan." });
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
                $"\"{ReservationStatus.LabelFor(r)}\"",
                $"\"{RequesterPolicy.UnitName(r)}\"",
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