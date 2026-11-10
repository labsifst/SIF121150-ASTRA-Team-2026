using Astra.Mvc.Controllers;
using Astra.Mvc.Helpers;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Wadek;
using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Astra.Mvc.ViewModels.Mahasiswa;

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

    public async Task<IActionResult> Index()
    {
        ConfigureShell("Wadek3", nameof(Index));

        var pending = await _approvalSvc.GetPendingVerificationAsync();
        var allReservations = await _reservationSvc.GetAllAsync();
        var data = await _reportSvc.GetGeneralReportAsync();
        var ditolak = pending.Count(r => !string.IsNullOrWhiteSpace(r.RejectionReason));
        var disetujui = pending.Count(r => r.Approvals.Any() && string.IsNullOrWhiteSpace(r.RejectionReason));

        var vm = new WadekDashboardViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Menunggu keputusan", Value = pending.Count.ToString("D2"),    Subtitle = $"{pending.Count(r => r.ParticipantCount > 50)} prioritas tinggi", Tone = "orange" },
                new StatCardViewModel { Title = "Disetujui hari ini",  Value = disetujui.ToString("D2"),        Subtitle = "Sebagian besar kegiatan akademik",                                Tone = "green"  },
                new StatCardViewModel { Title = "Ditolak hari ini",    Value = ditolak.ToString("D2"),          Subtitle = "Mayoritas bentrok jadwal",                                        Tone = "red"    },
                new StatCardViewModel { Title = "Ruang tersibuk",      Value = data.BusiestRoomLabel,           Subtitle = data.BusiestRoomCount > 0 ? $"Dipakai {data.BusiestRoomCount} kali" : "Belum ada data", Tone = "blue" }
            ],
            QueueItems = pending.Select(r => new ApprovalQueueItemViewModel
            {
                ReservationId = r.Id,
                Applicant = r.User?.FullName ?? "Mahasiswa",
                Activity = r.ActivityName,
                Room = r.Room?.RoomName ?? "Belum Ditentukan",
                Status = string.IsNullOrWhiteSpace(r.RejectionReason) ? "Lengkap" : "Cek ulang",
                Time = r.StartTime.ToString("HH\\:mm"),
                Priority = r.ParticipantCount > 100 ? "Tinggi" : r.ParticipantCount > 50 ? "Sedang" : "Rendah"
            }).ToList(),

            ApprovalHistory = allReservations
                .Where(r => r.Approvals.Any(a => a.Status == "disetujui"))
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ApprovalHistoryItemViewModel
                {
                    Applicant = r.User?.FullName ?? "-",
                    Activity = r.ActivityName,

                    Room = r.Room?.RoomName ?? "-",

                    Unit = !string.IsNullOrWhiteSpace(r.Organization)
                        ? r.Organization
                        : r.Prodi ?? "-",

                    TimeRange =
                        $"{r.StartTime:HH\\:mm} - {r.EndTime:HH\\:mm}",

                    Status = "Disetujui",

                    Date = WibDateTimeHelper.Format(r.CreatedAt)
                })
            .Take(10)
            .ToList()
        };
        return View(vm);
    }

    public async Task<IActionResult> Approval(Guid? reservationId)
    {
        ConfigureShell("Wadek3", nameof(Approval));

        // Menu "Persetujuan" tanpa ID -> tampilkan pengajuan pertama yang menunggu keputusan
        var pending = await _approvalSvc.GetPendingVerificationAsync();
        var first = reservationId.HasValue
            ? pending.FirstOrDefault(x => x.Id == reservationId.Value) ?? pending.FirstOrDefault()
            : pending.FirstOrDefault();

        if (first is null)
            return View(new ApprovalViewModel());

        // Pemeriksaan jadwal: bentrok jam kuliah & bentrok dengan peminjaman lain
        var lectureRoomIds = await _reservationSvc.GetLectureRoomIdsAsync(
            first.ReservationDate, first.StartTime, first.EndTime);
        var lectureConflict = lectureRoomIds.Contains(first.RoomId);

        var bookingClash = await _reservationSvc.HasCollisionAsync(
            first.RoomId, first.ReservationDate, first.StartTime, first.EndTime, first.Id);

        var room = first.Room;

        var vm = new ApprovalViewModel
        {
            ReservationId = first.Id.ToString(),
            Activity = first.ActivityName,
            Documents = new List<string?>
            {
                first.DocumentPath,
                first.ProposalPath,
                first.SignaturePath
            }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Cast<string>()
            .ToList(),

            DocumentStatus = "Lengkap",
            Applicant = first.User?.FullName ?? "-",
            Unit = first.Organization ?? first.Prodi ?? "-",
            EventDate = first.ReservationDate.ToString("dd MMMM yyyy"),
            TimeRange = $"{first.StartTime:HH\\:mm} - {first.EndTime:HH\\:mm}",
            ProposedRoom = room?.RoomName ?? "-",
            RoomCapacityText = room is null
                ? string.Empty
                : $"Kapasitas {room.CapacityDefault} orang (maks. {room.CapacityMax})",
            RoomFacilities = room is null ? [] : RoomFacilityHelper.GetFacilities(room),
            MatchScore = (int)(first.SawScore ?? 0),
            Conflicts = (lectureConflict ? 1 : 0) + (bookingClash ? 1 : 0),
            Considerations =
            [
                new ApprovalConsiderationItemViewModel { Label = "Kegiatan akademik resmi",       Value = "Ya" },
                new ApprovalConsiderationItemViewModel { Label = "Kapasitas sesuai kebutuhan",    Value = room is not null && room.CapacityMax >= first.ParticipantCount ? "Ya" : "Tidak" },
                new ApprovalConsiderationItemViewModel { Label = "Dokumen terunggah",             Value = string.IsNullOrWhiteSpace(first.DocumentPath) ? "Tidak" : "Ya" },
                new ApprovalConsiderationItemViewModel { Label = "Bebas dari jam kuliah",         Value = lectureConflict ? "Tidak" : "Ya" },
                new ApprovalConsiderationItemViewModel { Label = "Bebas bentrok peminjaman lain", Value = bookingClash ? "Tidak" : "Ya" }
            ],
            Steps =
            [
                new TimelineStepViewModel { Order = 1, Title = "Diajukan",     Status = "Selesai"          },
                new TimelineStepViewModel { Order = 2, Title = "Diproses",     Status = "Selesai"          },
                new TimelineStepViewModel { Order = 3, Title = "Diverifikasi", Status = "Selesai"          },
                new TimelineStepViewModel { Order = 4, Title = "Disetujui",    Status = "Sedang berjalan"  }
            ]
        };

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

    public IActionResult Profile()
    {
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Approve(Guid id, string notes)
    {
        var currentUserIdRaw = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        var currentUserId = Guid.TryParse(currentUserIdRaw, out var guid) ? guid : Guid.Empty;

        var success = await _approvalSvc.ApproveAsync(id, currentUserId, notes);
        return Json(success
            ? new { success = true, message = "Permohonan berhasil disetujui." }
            : new { success = false, message = "Gagal memproses persetujuan." });
    }

    [HttpPost]
    public async Task<IActionResult> Reject(Guid id, string reason)
    {
        var currentUserIdRaw = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        var currentUserId = Guid.TryParse(currentUserIdRaw, out var guid) ? guid : Guid.Empty;

        var success = await _approvalSvc.RejectAsync(id, currentUserId, reason);
        return Json(success
            ? new { success = true, message = "Permohonan berhasil ditolak." }
            : new { success = false, message = "Gagal memproses penolakan." });
    }
}