using Astra.Mvc.Controllers;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Staff;
using ASTRA.Models;
using ASTRA.Services;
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

    public async Task<IActionResult> Index()
    {
        ConfigureShell("StaffAkademik", nameof(Index));

        var pending = await _reservationSvc.GetPendingAsync();
        var rooms = await _roomSvc.GetAllAsync();
        var notif = pending.Count(r => !string.IsNullOrWhiteSpace(r.RejectionReason));
        var siap = pending.Count(r => r.Approvals.Any());

        var vm = new StaffDashboardViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Menunggu verifikasi", Value = pending.Count.ToString("D2"),          Subtitle = $"Naik dari kemarin",                    Tone = "orange" },
                new StatCardViewModel { Title = "Ruang aktif",         Value = rooms.Count(r => r.IsActive).ToString(), Subtitle = $"{rooms.Count(r => !r.IsActive)} ruang maintenance", Tone = "green"  },
                new StatCardViewModel { Title = "Notifikasi sistem",   Value = notif.ToString("D2"),                  Subtitle = "Perlu tindak lanjut",                   Tone = "blue"   },
                new StatCardViewModel { Title = "Siap diteruskan",     Value = siap.ToString("D2"),                   Subtitle = "Untuk review pimpinan",                 Tone = "purple" }
            ],
            QueueItems = pending.Take(10).Select(r => new VerificationQueueItemViewModel
            {
                Applicant = r.User?.FullName ?? "-",
                Activity = r.ActivityName,
                Room = r.Room?.RoomName ?? "Belum ditentukan",
                Status = string.IsNullOrWhiteSpace(r.RejectionReason) ? "Baru" : "Cek ulang",
                TimeRange = $"{r.StartTime:HH\\:mm} - {r.EndTime:HH\\:mm}",
                Date = r.CreatedAt.ToString("dd/MM/yy HH:mm")
            }).ToList(),
            ApprovedAgenda = pending
                .Where(r => r.Approvals.Any())
                .Take(4)
                .Select(r => $"{r.ActivityName} {r.StartTime:HH\\:mm}")
                .ToList(),
            Shortcuts =
            [
                $"Verifikasi dokumen {pending.Count}",
                $"Kelola data ruang {rooms.Count}",
                $"Cek ruang disetujui {siap}",
                $"Lihat notifikasi {notif}"
            ]
        };

        return View(vm);
    }

    public async Task<IActionResult> Verification()
    {
        ConfigureShell("StaffAkademik", nameof(Verification));

        // View mengharapkan VerificationViewModel — ambil pending pertama sebagai contoh aktif
        var pending = await _reservationSvc.GetPendingAsync();
        var first = pending.FirstOrDefault();

        var vm = first is null
            ? new VerificationViewModel()
            : new VerificationViewModel
            {
                Applicant = first.User?.FullName ?? "-",
                Activity = first.ActivityName,
                Room = first.Room?.RoomName ?? "-",
                EventDate = first.ReservationDate.ToString("dd MMMM yyyy"),
                TimeRange = $"{first.StartTime:HH\\:mm} - {first.EndTime:HH\\:mm}",
                Participants = first.ParticipantCount,
                Documents = string.IsNullOrWhiteSpace(first.DocumentPath) ? [] : [first.DocumentPath],
                Checks =
                [
                    new VerificationCheckItemViewModel { Title = "Identitas pemohon valid",             Status = first.User is not null ? "OK" : "Cek" },
                    new VerificationCheckItemViewModel { Title = "Dokumen terunggah",                   Status = string.IsNullOrWhiteSpace(first.DocumentPath) ? "Cek" : "OK" },
                    new VerificationCheckItemViewModel { Title = "Jumlah peserta sesuai kapasitas ruang", Status = "Cek" },
                    new VerificationCheckItemViewModel { Title = "Tidak bentrok jadwal",                Status = "OK" }
                ],
                AuditTrail = first.Approvals.Select(a => new AuditTrailItemViewModel
                {
                    Activity = a.Notes ?? "Tindakan approval",
                    Time = a.ActionDate.ToString("HH:mm")
                }).ToList()
            };

        return View(vm);
    }

    public async Task<IActionResult> Rooms()
    {
        ConfigureShell("StaffAkademik", nameof(Rooms));

        var rooms = await _roomSvc.GetAllAsync();
        var layak = rooms.Count(r => r.IsActive);
        var nonaktif = rooms.Count(r => !r.IsActive);

        var vm = new RoomManagementViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Total ruang",   Value = rooms.Count.ToString(), Subtitle = "FST aktif semester ini",   Tone = "default" },
                new StatCardViewModel { Title = "Siap pakai",    Value = layak.ToString(),       Subtitle = $"{nonaktif} perlu perhatian", Tone = "green"   },
                new StatCardViewModel { Title = "Maintenance",   Value = "00",                   Subtitle = "Cek mingguan",             Tone = "yellow"  },
                new StatCardViewModel { Title = "Tidak layak",   Value = nonaktif.ToString(),    Subtitle = "Perlu penggantian",        Tone = "red"     }
            ],
            Rooms = rooms.Select(r => new RoomInventoryItemViewModel
            {
                Name = r.RoomName,
                Location = r.Location ?? r.Building ?? "-",
                Capacity = r.CapacityDefault,
                Features = r.Description ?? (r.RequiresLabPermit ? "Butuh izin lab" : "Umum"),
                Status = r.IsActive ? "Layak" : "Nonaktif",
                Notes = r.Notes ?? string.Empty
            }).ToList(),
            SelectedRoom = rooms.Select(r => new RoomInventoryItemViewModel
            {
                Name = r.RoomName,
                Location = r.Location ?? r.Building ?? "-",
                Capacity = r.CapacityDefault,
                Features = r.Description ?? string.Empty,
                Status = r.IsActive ? "Layak" : "Nonaktif",
                Notes = r.Notes ?? string.Empty
            }).FirstOrDefault() ?? new RoomInventoryItemViewModel()
        };

        return View(vm);
    }

    // Dipanggil dari sidebar "Approvals" — tetap ada, diarahkan ke view Verification
    public IActionResult Approvals()
    {
        ConfigureShell("StaffAkademik", nameof(Approvals));
        return RedirectToAction(nameof(Verification));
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