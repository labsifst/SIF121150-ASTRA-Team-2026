using Astra.Mvc.Controllers;
using Astra.Mvc.Data;
using ASTRA.Services;
using ASTRA.Models;
using Microsoft.AspNetCore.Mvc;

namespace Astra.Mvc.StaffAkademik.Controllers;

public class StaffAkademikController : BaseDashboardController
{
    private readonly RoomService _roomSvc;
    private readonly ReservationService _reservationSvc;
    private readonly ApprovalService _approvalSvc;

    public StaffAkademikController(RoomService roomSvc, ReservationService reservationSvc, ApprovalService approvalSvc)
    {
        _roomSvc = roomSvc;
        _reservationSvc = reservationSvc;
        _approvalSvc = approvalSvc;
    }

    public IActionResult Index()
    {
        ConfigureShell("StaffAkademik", "Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", nameof(Index));
        return View(AstraDemoData.GetStaffDashboard());
    }

    public IActionResult Verification()
    {
        ConfigureShell("StaffAkademik", "Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", nameof(Verification));
        return View(AstraDemoData.GetVerification());
    }

    public IActionResult Rooms()
    {
        ConfigureShell("StaffAkademik", "Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", nameof(Rooms));
        return View(AstraDemoData.GetRoomManagement());
    }

    public IActionResult Approvals()
    {
        ConfigureShell("StaffAkademik", "Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", nameof(Approvals));
        return View("Verification", AstraDemoData.GetVerification());
    }

    [HttpGet]
    public IActionResult GetRoomFormAdd()
    {
        return PartialView("Partials/_RoomForm", new Room
        {
            IsActive = true,
            CapacityDefault = 0,
            CapacityMin = 0,
            CapacityMax = 0
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetRoomFormEdit(Guid id)
    {
        var room = await _roomSvc.GetByIdAsync(id);
        if (room is null) return NotFound();
        return PartialView("Partials/_RoomForm", room);
    }

    [HttpPost]
    public async Task<IActionResult> SaveRoomAdd(
        string roomName, string? roomCode, string? building, int? floor,
        string? location, int capacityMin, int capacityDefault, int capacityMax,
        string? description, string? notes, bool requiresLabPermit, bool isActive)
    {
        await _roomSvc.CreateAsync(new Room
        {
            RoomName = roomName,
            RoomCode = roomCode,
            Building = building,
            Floor = floor,
            Location = location,
            CapacityMin = capacityMin,
            CapacityDefault = capacityDefault,
            CapacityMax = capacityMax,
            Description = description,
            Notes = notes,
            RequiresLabPermit = requiresLabPermit,
            IsActive = isActive
        });
        return Json(new { success = true, message = "Ruangan berhasil ditambahkan." });
    }

    [HttpPost]
    public async Task<IActionResult> SaveRoomEdit(
        Guid id, string roomName, string? roomCode, string? building, int? floor,
        string? location, int capacityMin, int capacityDefault, int capacityMax,
        string? description, string? notes, bool requiresLabPermit, bool isActive)
    {
        var updated = await _roomSvc.UpdateAsync(id, new Room
        {
            RoomName = roomName,
            RoomCode = roomCode,
            Building = building,
            Floor = floor,
            Location = location,
            CapacityMin = capacityMin,
            CapacityDefault = capacityDefault,
            CapacityMax = capacityMax,
            Description = description,
            Notes = notes,
            RequiresLabPermit = requiresLabPermit,
            IsActive = isActive
        });
        if (updated is null) return Json(new { success = false, message = "Ruangan tidak ditemukan." });
        return Json(new { success = true, message = "Ruangan berhasil diperbarui." });
    }

    [HttpPost]
    public async Task<IActionResult> SetRoomStatus(Guid id, bool isActive)
    {
        var ok = await _roomSvc.SetActiveAsync(id, isActive);
        return Json(new { success = ok, message = ok ? "Status diperbarui." : "Ruangan tidak ditemukan." });
    }

    [HttpGet]
    public async Task<IActionResult> GetVerificationDetail(Guid reservationId)
    {
        var reservation = await _reservationSvc.GetByIdAsync(reservationId);
        if (reservation is null) return NotFound();
        return PartialView("Partials/_VerificationDetail", reservation);
    }

    [HttpPost]
    public async Task<IActionResult> VerifyDocument(Guid reservationId, string? notes)
    {
        var ok = await _approvalSvc.VerifyAsync(reservationId, Guid.Empty, notes);
        return Json(new { success = ok, message = ok ? "Dokumen berhasil diverifikasi." : "Gagal." });
    }

    [HttpPost]
    public async Task<IActionResult> RequestRevision(Guid reservationId, string notes)
    {
        var ok = await _approvalSvc.RequestRevisionAsync(reservationId, Guid.Empty, notes);
        return Json(new { success = ok, message = ok ? "Dikembalikan untuk revisi." : "Gagal." });
    }
}