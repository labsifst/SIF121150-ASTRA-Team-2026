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
        var menungguPersetujuan = pending.Count(r => r.Approvals.Any());

        var vm = new StaffDashboardViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Menunggu verifikasi", Value = pending.Count.ToString("D2"), Subtitle = "Antrean dokumen masuk", Tone = "orange" },
                new StatCardViewModel { Title = "Ruang aktif", Value = rooms.Count(r => r.IsActive).ToString(), Subtitle = $"{rooms.Count(r => !r.IsActive)} ruang tidak layak", Tone = "green" },
                new StatCardViewModel { Title = "Menunggu persetujuan", Value = menungguPersetujuan.ToString("D2"), Subtitle = "Siap ditinjau pimpinan", Tone = "purple" }
            ],
            QueueItems = pending.Take(10).Select(r => new VerificationQueueItemViewModel
            {
                Applicant = r.User?.FullName ?? "-",
                Activity = r.ActivityName,
                Room = r.Room?.RoomName ?? "Belum ditentukan",
                Status = string.IsNullOrWhiteSpace(r.RejectionReason) ? "Baru" : "Cek ulang",
                Priority = BuildPriorityLabel(r),
                TimeRange = $"{r.StartTime:HH\\:mm} - {r.EndTime:HH\\:mm}",
                Date = r.CreatedAt.ToString("dd/MM/yy HH:mm")
            }).ToList(),
            ApprovedAgenda = pending
                .Where(r => r.Approvals.Any())
                .Take(4)
                .Select(r => $"{r.ActivityName} {r.StartTime:HH\\:mm}")
                .ToList()
        };

        return View(vm);
    }

    public async Task<IActionResult> Verification()
    {
        ConfigureShell("StaffAkademik", nameof(Verification));

        var pending = await _reservationSvc.GetPendingAsync();
        var first = pending.FirstOrDefault();

        var vm = first is null
            ? new VerificationViewModel()
            : new VerificationViewModel
            {
                ReservationId = first.Id,
                Applicant = first.User?.FullName ?? "-",
                Activity = first.ActivityName,
                Organization = first.Organization ?? "-",
                Nim = first.Nim ?? "-",
                Room = first.Room?.RoomName ?? "-",
                EventDate = first.ReservationDate.ToString("dd MMMM yyyy"),
                TimeRange = $"{first.StartTime:HH\\:mm} - {first.EndTime:HH\\:mm}",
                Participants = first.ParticipantCount,
                Documents = string.IsNullOrWhiteSpace(first.DocumentPath) ? [] : [first.DocumentPath]
            };

        return View(vm);
    }

    public async Task<IActionResult> Rooms()
    {
        ConfigureShell("StaffAkademik", nameof(Rooms));

        var rooms = await _roomSvc.GetAllAsync();
        var layak = rooms.Count(r => r.IsActive);
        var tidakLayak = rooms.Count(r => !r.IsActive);

        var vm = new RoomManagementViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Total ruang", Value = rooms.Count.ToString(), Subtitle = "Inventaris ruang fakultas", Tone = "default" },
                new StatCardViewModel { Title = "Siap pakai", Value = layak.ToString(), Subtitle = "Ruang aktif dan dapat dipinjam", Tone = "green" },
                new StatCardViewModel { Title = "Tidak layak", Value = tidakLayak.ToString(), Subtitle = "Gabungan maintenance/nonaktif", Tone = "red" }
            ],
            Rooms = rooms.Select(r => new RoomInventoryItemViewModel
            {
                Id = r.Id,
                Name = r.RoomName,
                Location = r.Location ?? r.Building ?? "-",
                Capacity = r.CapacityDefault,
                Features = ExtractFacilities(r.Description),
                Status = r.IsActive ? "Layak" : "Tidak Layak",
                Notes = r.Notes ?? string.Empty
            }).ToList()
        };

        return View(vm);
    }

    public IActionResult Approvals()
    {
        ConfigureShell("StaffAkademik", nameof(Approvals));
        return RedirectToAction(nameof(Verification));
    }

    [HttpGet]
    public IActionResult GetRoomFormAdd()
    {
        return PartialView("Partials/_RoomForm", new RoomFormViewModel
        {
            Capacity = 0,
            Status = "Layak"
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetRoomFormEdit(Guid id)
    {
        var room = await _roomSvc.GetByIdAsync(id);
        if (room is null) return NotFound();

        return PartialView("Partials/_RoomForm", new RoomFormViewModel
        {
            Id = room.Id,
            RoomName = room.RoomName,
            Location = room.Location ?? room.Building ?? string.Empty,
            Facilities = ExtractFacilities(room.Description),
            Capacity = room.CapacityDefault,
            Status = room.IsActive ? "Layak" : "Tidak Layak",
            Description = ExtractShortDescription(room.Description),
            Notes = room.Notes ?? string.Empty
        });
    }

    [HttpPost]
    public async Task<IActionResult> SaveRoomAdd(
        string roomName,
        string? location,
        string? facilities,
        int capacity,
        string? status,
        string? description,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(roomName))
        {
            return Json(new { success = false, message = "Nama ruangan wajib diisi." });
        }

        var safeCapacity = Math.Max(capacity, 0);
        await _roomSvc.CreateAsync(new Room
        {
            RoomName = roomName.Trim(),
            Location = location,
            CapacityMin = safeCapacity,
            CapacityDefault = safeCapacity,
            CapacityMax = safeCapacity,
            Description = BuildRoomDescription(facilities, description),
            Notes = notes,
            RequiresLabPermit = false,
            IsActive = IsRoomActive(status)
        });

        return Json(new { success = true, message = "Ruangan berhasil ditambahkan." });
    }

    [HttpPost]
    public async Task<IActionResult> SaveRoomEdit(
        Guid id,
        string roomName,
        string? location,
        string? facilities,
        int capacity,
        string? status,
        string? description,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(roomName))
        {
            return Json(new { success = false, message = "Nama ruangan wajib diisi." });
        }

        var safeCapacity = Math.Max(capacity, 0);
        var updated = await _roomSvc.UpdateAsync(id, new Room
        {
            RoomName = roomName.Trim(),
            Location = location,
            CapacityMin = safeCapacity,
            CapacityDefault = safeCapacity,
            CapacityMax = safeCapacity,
            Description = BuildRoomDescription(facilities, description),
            Notes = notes,
            RequiresLabPermit = false
        });

        if (updated is null) return Json(new { success = false, message = "Ruangan tidak ditemukan." });

        await _roomSvc.SetActiveAsync(id, IsRoomActive(status));
        return Json(new { success = true, message = "Ruangan berhasil diperbarui." });
    }

    [HttpPost]
    public async Task<IActionResult> SetRoomStatus(Guid id, bool isActive)
    {
        var ok = await _roomSvc.SetActiveAsync(id, isActive);
        return Json(new { success = ok, message = ok ? "Status ruangan diperbarui." : "Ruangan tidak ditemukan." });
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
        return Json(new { success = ok, message = ok ? "Dokumen berhasil diverifikasi." : "Gagal memverifikasi dokumen." });
    }

    [HttpPost]
    public async Task<IActionResult> RequestRevision(Guid reservationId, string notes)
    {
        var ok = await _approvalSvc.RequestRevisionAsync(reservationId, Guid.Empty, notes);
        return Json(new { success = ok, message = ok ? "Dikembalikan untuk revisi." : "Gagal mengembalikan revisi." });
    }

    private static string BuildPriorityLabel(Reservation reservation)
    {
        if (reservation.SawScore.HasValue)
        {
            if (reservation.SawScore.Value >= 75) return "Tinggi";
            if (reservation.SawScore.Value >= 50) return "Sedang";
        }

        if (reservation.ParticipantCount >= 100) return "Tinggi";
        if (reservation.ParticipantCount >= 50) return "Sedang";
        return "Normal";
    }

    private static bool IsRoomActive(string? status) =>
        !string.Equals(status, "Tidak Layak", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(status, "Nonaktif", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(status, "Maintenance", StringComparison.OrdinalIgnoreCase);

    private static string BuildRoomDescription(string? facilities, string? description)
    {
        var cleanFacilities = facilities?.Trim() ?? string.Empty;
        var cleanDescription = description?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(cleanDescription)) return cleanFacilities;
        if (string.IsNullOrWhiteSpace(cleanFacilities)) return cleanDescription;
        return $"Fasilitas: {cleanFacilities}\nDeskripsi: {cleanDescription}";
    }

    private static string ExtractFacilities(string? description)
    {
        if (string.IsNullOrWhiteSpace(description)) return "-";
        var lines = description.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var facilityLine = lines.FirstOrDefault(line => line.StartsWith("Fasilitas:", StringComparison.OrdinalIgnoreCase));
        if (facilityLine is not null) return facilityLine.Replace("Fasilitas:", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
        return description.Trim();
    }

    private static string ExtractShortDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description)) return string.Empty;
        var lines = description.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var descLine = lines.FirstOrDefault(line => line.StartsWith("Deskripsi:", StringComparison.OrdinalIgnoreCase));
        return descLine is null ? string.Empty : descLine.Replace("Deskripsi:", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
    }
}
