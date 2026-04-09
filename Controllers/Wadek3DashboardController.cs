using Astra.Mvc.Controllers;
using Astra.Mvc.Data;
using Astra.Mvc.ViewModels.Wadek; 
using Astra.Mvc.ViewModels.Common;
using ASTRA.Services;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.Wadek3.Controllers;

public class Wadek3Controller : BaseDashboardController
{
    private readonly ReportService _reportSvc;
    private readonly ApprovalService _approvalSvc;
    private readonly ReservationService _reservationSvc;

    public Wadek3Controller(
        ReportService reportSvc,
        ApprovalService approvalSvc,
        ReservationService reservationSvc)
    {
        _reportSvc = reportSvc;
        _approvalSvc = approvalSvc;
        _reservationSvc = reservationSvc;
    }

    public async Task<IActionResult> Index()
    {
        ConfigureShell("Wadek3", "Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", nameof(Index));
        
        var pending = await _approvalSvc.GetPendingVerificationAsync();
        
        var viewModel = new WadekDashboardViewModel
        {
            Stats = (await _reportSvc.GetGeneralReportAsync()).Stats, 
            QueueItems = pending.Select(r => new ApprovalQueueItemViewModel
            {
                Applicant = r.User?.FullName ?? "Mahasiswa",
                Activity = r.ActivityName,
                Room = r.Room?.RoomName ?? "Belum Ditentukan",
                Status = "Menunggu Persetujuan",
                Time = r.StartTime.ToString("HH:mm"),
                Priority = r.ParticipantCount > 100 ? "High" : "Normal"
            }).ToList()
        };

        return View(viewModel);
    }

    public async Task<IActionResult> Approval()
    {
        ConfigureShell("Wadek3", "Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", nameof(Approval));

        var listPersetujuan = await _approvalSvc.GetPendingVerificationAsync();

        return View(listPersetujuan); 
    }

    public async Task<IActionResult> Reports()
    {
        ConfigureShell("Wadek3", "Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", nameof(Reports));

        var reportData = await _reportSvc.GetGeneralReportAsync();
        return View(reportData);
    }

    public IActionResult Profile()
    {
        ConfigureShell("Wadek3", "Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", nameof(Profile));

        var currentProfile = BuildCurrentProfile(AstraDemoData.GetWadekProfile());
        return View(currentProfile);
    }

    [HttpPost]
    public async Task<IActionResult> Approve(Guid id, string notes)
    {
        var currentUserIdRaw = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        Guid currentUserId = Guid.TryParse(currentUserIdRaw, out var guid) ? guid : Guid.Empty;
        
        var success = await _approvalSvc.ApproveAsync(id, currentUserId, notes);

        if (success) return Json(new { success = true, message = "Permohonan berhasil disetujui." });
        return Json(new { success = false, message = "Gagal memproses persetujuan." });
    }
}