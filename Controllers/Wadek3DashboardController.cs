using Astra.Mvc.Controllers;
using Astra.Mvc.Helpers;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Wadek;
using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Astra.Mvc.ViewModels.Mahasiswa;
using ASTRA.Models;

namespace Astra.Mvc.Wadek3.Controllers;

public class Wadek3Controller : BaseDashboardController
{
    private readonly ReportService _reportSvc;
    private readonly ApprovalService _approvalSvc;
    private readonly ReservationService _reservationSvc;

    public Wadek3Controller(ReportService reportSvc, ApprovalService approvalSvc, ReservationService reservationSvc)
    {
        _reportSvc = reportSvc;
        _approvalSvc = approvalSvc;
        _reservationSvc = reservationSvc;
    }

    private const ApprovalTrack Track = ApprovalTrack.Wadek3;

    public async Task<IActionResult> Index()
    {
        ConfigureShell("Wadek3", nameof(Index));

        // Antrean = pengajuan organisasi/perorangan yang sudah diverifikasi staf (jalur Wadek 3), urut prioritas
        var pending = await _approvalSvc.GetPendingDecisionAsync(Track);
        var decided = await _approvalSvc.GetDecisionHistoryAsync(Track, 200);
        var data = await _reportSvc.GetGeneralReportAsync();

        var today = PriorityPolicy.TodayWib();
        bool DecidedToday(Reservation r, string status) =>
            ReservationStatus.Current(r) == status &&
            DateOnly.FromDateTime(WibDateTimeHelper.ToWib(
                r.Approvals.Max(a => a.ActionDate))) == today;

        var disetujuiHariIni = decided.Count(r => DecidedToday(r, ReservationStatus.Disetujui));
        var ditolakHariIni = decided.Count(r => DecidedToday(r, ReservationStatus.Ditolak));
        var queue = ApprovalWorkspaceBuilder.BuildQueue(pending);

        var vm = new WadekDashboardViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Menunggu keputusan", Value = pending.Count.ToString("D2"), Subtitle = $"{queue.Count(q => q.Priority == "Tinggi")} prioritas tinggi", Tone = "orange" },
                new StatCardViewModel { Title = "Disetujui hari ini", Value = disetujuiHariIni.ToString("D2"), Subtitle = "Keputusan Wakil Dekan 3", Tone = "green" },
                new StatCardViewModel { Title = "Ditolak hari ini", Value = ditolakHariIni.ToString("D2"), Subtitle = "Lihat alasan di riwayat keputusan", Tone = "red" },
                new StatCardViewModel { Title = "Ruang tersibuk", Value = data.BusiestRoomLabel, Subtitle = data.BusiestRoomCount > 0 ? $"Dipakai {data.BusiestRoomCount} kali" : "Belum ada data", Tone = "blue" }
            ],
            QueueItems = queue,
            ApprovalHistory = ApprovalWorkspaceBuilder.BuildHistory(decided.Take(10))
        };
        return View(vm);
    }

    public async Task<IActionResult> Approval(Guid? reservationId)
    {
        ConfigureShell("Wadek3", nameof(Approval));

        // Menu "Persetujuan": daftar pengajuan yang sama dengan dashboard + detail pengajuan terpilih
        var pending = await _approvalSvc.GetPendingDecisionAsync(Track);
        var first = reservationId.HasValue
            ? pending.FirstOrDefault(x => x.Id == reservationId.Value) ?? pending.FirstOrDefault()
            : pending.FirstOrDefault();

        var vm = await ApprovalWorkspaceBuilder.BuildDetailAsync(first, pending, _reservationSvc, Track, "Wadek3");
        return View(vm);
    }

    public async Task<IActionResult> Reports()
    {
        ConfigureShell("Wadek3", nameof(Reports));

        var data = await _reportSvc.GetGeneralReportAsync();

        // Mapping ReportData → ReportViewModel di controller, bukan di service
        var vm = new ReportViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Total pengajuan",  Value = data.TotalReservations.ToString("D2"), Subtitle = "Semester genap 2026",           Tone = "default" },
                new StatCardViewModel { Title = "Approval rate",    Value = $"{data.ApprovalRate}%",               Subtitle = "Tingkat persetujuan",            Tone = data.ApprovalRate >= 70 ? "green" : "yellow" },
                new StatCardViewModel { Title = "Ruang tersibuk",   Value = data.BusiestRoomLabel,                 Subtitle = data.BusiestRoomCount > 0 ? $"Dipakai {data.BusiestRoomCount} kali" : "Belum ada data", Tone = "blue" }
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
            Insights =
            [
                new InsightItemViewModel { Title = data.TotalReservations > 50 ? "Volume pengajuan tinggi bulan ini." : "Volume pengajuan terpantau stabil.", Tone = "info" },
                new InsightItemViewModel { Title = data.ApprovalRate < 70 ? "Segera tinjau alasan penolakan dokumen." : "Proses verifikasi berjalan sangat baik.", Tone = data.ApprovalRate < 70 ? "action" : "info" }
            ]
        };

        return View(vm);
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

    public IActionResult Profile()
    {
        return RedirectToAction(nameof(Index));
    }

    private Guid CurrentUserId() =>
        Guid.TryParse(HttpContext.Session.GetString(AuthService.SessionUserIdKey), out var guid) ? guid : Guid.Empty;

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
}
