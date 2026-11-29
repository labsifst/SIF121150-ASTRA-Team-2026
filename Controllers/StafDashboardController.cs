using Astra.Mvc.Controllers;
using Astra.Mvc.Helpers;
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

    private readonly ModelPredictionService _modelSvc;

    public StaffAkademikController(RoomService roomSvc, ReservationService reservationSvc, ApprovalService approvalSvc, ModelPredictionService modelSvc)
    {
        _roomSvc = roomSvc;
        _reservationSvc = reservationSvc;
        _approvalSvc = approvalSvc;
        _modelSvc = modelSvc;
    }

    public async Task<IActionResult> Index()
    {
        ConfigureShell("StaffAkademik", nameof(Index));

        var pending = await _reservationSvc.GetPendingAsync();
        var rooms = await _roomSvc.GetAllAsync();
        var allReservations = await _reservationSvc.GetAllAsync();

        var sudahDiverifikasi = allReservations.Count(r =>
            r.Approvals.Any(a => a.Status == "diverifikasi"));

        // Antrean sudah diurutkan berdasarkan prioritas (tanggal kegiatan + jenis pemohon) — lihat PriorityPolicy
        var sortedPending = pending.ToList();
        var today = PriorityPolicy.TodayWib();

        var vm = new StaffDashboardViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Menunggu verifikasi", Value = pending.Count.ToString("D2"), Subtitle = "Antrean dokumen masuk", Tone = "orange", Icon = "clipboard-clock" },
                new StatCardViewModel { Title = "Ruang aktif", Value = rooms.Count(r => r.IsActive).ToString(), Subtitle = $"{rooms.Count(r => !r.IsActive)} ruang tidak layak", Tone = "green", Icon = "building" },
                new StatCardViewModel { Title = "Sudah diverifikasi", Value = sudahDiverifikasi.ToString("D2"), Subtitle = "Diteruskan ke Wakil Dekan 3", Tone = "purple", Icon = "check-circle" }
            ],
            QueueItems = sortedPending.Select(r =>
            {
                var priority = PriorityPolicy.Evaluate(r, today);

                return new VerificationQueueItemViewModel
                {
                    ReservationId = r.Id,

                    Applicant = r.User?.FullName ?? "-",
                    Activity = r.ActivityName,
                    Room = r.Room?.RoomName ?? "Belum ditentukan",
                    Status = ReservationStatus.LabelFor(r),
                    StatusBadge = ReservationStatus.Badge(ReservationStatus.Current(r)),
                    Priority = priority.Level,
                    PriorityBadge = priority.Badge,
                    PriorityReason = priority.Reason,
                    TimeRange = $"{r.StartTime:HH\\:mm} - {r.EndTime:HH\\:mm}",
                    Date = WibDateTimeHelper.Format(r.CreatedAt),
                    EventDate = FormatIdDate(r.ReservationDate.Day, r.ReservationDate.Month, r.ReservationDate.Year),
                    EventDateSort = r.ReservationDate.ToString("yyyyMMdd"),
                    SubmittedSort = r.CreatedAt.ToString("yyyyMMddHHmmss")
                };
            }).ToList(),
            ApprovedAgenda = pending
                .Where(r => r.Approvals.Any())
                .Take(4)
                .Select(r => $"{r.ActivityName} {r.StartTime:HH\\:mm}")
                .ToList(),

            VerificationHistory = allReservations
                .Where(r => r.Approvals.Any())
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new VerificationHistoryItemViewModel
                {
                    Applicant = r.User?.FullName ?? "-",
                    Activity = r.ActivityName,
                    Room = r.Room?.RoomName ?? "-",
                    Unit = RequesterPolicy.UnitName(r),
                    TimeRange = $"{r.StartTime:HH\\:mm} - {r.EndTime:HH\\:mm}",
                    Status = ReservationStatus.LabelFor(r),
                    StatusBadge = ReservationStatus.Badge(ReservationStatus.Current(r)),
                    Date = WibDateTimeHelper.Format(r.CreatedAt)
                })
            .Take(10)
            .ToList()
        };

        return View(vm);
    }

    public async Task<IActionResult> NodinQueue()
    {
        ConfigureShell("StaffAkademik", nameof(NodinQueue));
        var reservations = await _approvalSvc.GetApprovedWithoutNodinAsync();
        var vm = reservations.Select(r => new NodinQueueItemViewModel
        {
            ReservationId = r.Id,
            Applicant = r.User?.FullName ?? "-",
            Activity = r.ActivityName,
            Room = r.Room?.RoomName ?? "-",
            EventDate = r.ReservationDate.ToString("dd MMMM yyyy")
        }).ToList();
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> IssueNodin(Guid reservationId, string nodinNumber)
    {
        if (CurrentUserId() == Guid.Empty) return Unauthorized();
        var result = await _approvalSvc.IssueNodinAsync(reservationId, nodinNumber);
        TempData[result.Ok ? "Success" : "Error"] = result.Ok
            ? "Nota Dinas berhasil diterbitkan dan dikirim kepada pemohon."
            : result.Error;
        return RedirectToAction(nameof(NodinQueue));
    }

    public async Task<IActionResult> Verification(Guid? reservationId)
    {
        ConfigureShell("StaffAkademik", nameof(Verification));

        var pending = await _reservationSvc.GetPendingAsync();
        if (!pending.Any()) return View(new VerificationViewModel());

        // Antrean sudah urut prioritas; default tampilkan prioritas tertinggi (paling atas)
        Guid topId = pending.First().Id;

        Reservation first;

        if (reservationId.HasValue)
        {
            first = pending.FirstOrDefault(r => r.Id == reservationId.Value)
                    ?? pending.First();
        }
        else
        {
            first = pending.FirstOrDefault(r => r.Id == topId)
                    ?? pending.First();
        }

        var vm = new VerificationViewModel
        {
            ReservationId = first.Id,
            Applicant = first.User?.FullName ?? "-",
            Activity = first.ActivityName,
            Organization = RequesterPolicy.UnitName(first),
            RequesterType = RequesterPolicy.KindLabel(RequesterPolicy.KindOf(first)),
            NextApprover = RequesterPolicy.TrackLabel(RequesterPolicy.TrackOf(first)),
            PriorityLevel = PriorityPolicy.Evaluate(first).Level,
            PriorityBadge = PriorityPolicy.Evaluate(first).Badge,
            PriorityReason = PriorityPolicy.Evaluate(first).Reason,
            StatusLabel = ReservationStatus.LabelFor(first),
            Nim = first.Nim ?? "-",
            Room = first.Room?.RoomName ?? "-",
            EventDate = first.ReservationDate.ToString("dd MMMM yyyy"),
            TimeRange = $"{first.StartTime:HH\\:mm} - {first.EndTime:HH\\:mm}",
            Participants = first.ParticipantCount,
            Documents = new List<string>()
            {
                first.DocumentPath ?? "",
                first.ProposalPath ?? "",
                first.SignaturePath ?? ""
            }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList(),
            DocumentItems = new[]
            {
                (Label: "Surat Peminjaman", Path: first.DocumentPath),
                (Label: "Proposal Kegiatan", Path: first.ProposalPath),
                (Label: "TTD Peminjam", Path: first.SignaturePath)
            }
            .Where(d => !string.IsNullOrWhiteSpace(d.Path))
            .Select(d => new VerificationDocumentViewModel { Label = d.Label, Path = d.Path! })
            .ToList()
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
                new StatCardViewModel { Title = "Total ruang", Value = rooms.Count.ToString(), Subtitle = "Inventaris ruang fakultas", Tone = "default", Icon = "building" },
                new StatCardViewModel { Title = "Siap pakai", Value = layak.ToString(), Subtitle = "Ruang aktif dan dapat dipinjam", Tone = "green", Icon = "check-circle" },
                new StatCardViewModel { Title = "Tidak layak", Value = tidakLayak.ToString(), Subtitle = "Gabungan maintenance/nonaktif", Tone = "red", Icon = "alert" }
            ],
            Rooms = rooms.Select(r => new RoomInventoryItemViewModel
            {
                Id = r.Id,
                Name = r.RoomName,
                Location = r.Location ?? r.Building ?? "-",
                Capacity = r.CapacityDefault,
                Features = ExtractFacilities(r.Description),
                FacilityItems = RoomFacilityHelper.GetFacilities(r),
                RequiresLabPermit = r.RequiresLabPermit,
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
            Facilities = string.Join(", ",
                RoomFacilityHelper.GetFacilities(room, includeLabPermit: false).Select(f => f.Name)),
            Capacity = room.CapacityDefault,
            RequiresLabPermit = room.RequiresLabPermit,
            Status = room.IsActive ? "Layak" : "Tidak Layak",
            Description = ExtractShortDescription(room.Description),
            Notes = room.Notes ?? string.Empty,
            ImageUrls = room.ImageUrls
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
string? notes,
bool requiresLabPermit,
List<IFormFile>? roomImages)
    {
        if (string.IsNullOrWhiteSpace(roomName))
        {
            return Json(new { success = false, message = "Nama ruangan wajib diisi." });
        }

        if (capacity < 1)
        {
            return Json(new { success = false, message = "Kapasitas ruangan minimal 1 orang." });
        }

        var imageUrls = await SaveRoomImagesAsync(roomImages);
        await _roomSvc.CreateAsync(new Room
        {
            RoomName = roomName.Trim(),
            Location = location,
            CapacityMin = capacity,
            CapacityDefault = capacity,
            CapacityMax = capacity,
            Description = BuildRoomDescription(CleanFacilities(facilities), description),
            Notes = notes,
            RequiresLabPermit = requiresLabPermit,
            IsActive = IsRoomActive(status),
            ImageUrls = imageUrls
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
    string? notes,
    bool requiresLabPermit,
    List<IFormFile>? roomImages,
    string? keepImageUrls)
    {
        if (string.IsNullOrWhiteSpace(roomName))
        {
            return Json(new { success = false, message = "Nama ruangan wajib diisi." });
        }

        if (capacity < 1)
        {
            return Json(new { success = false, message = "Kapasitas ruangan minimal 1 orang." });
        }

        var keptUrls = string.IsNullOrWhiteSpace(keepImageUrls)
            ? new List<string>()
            : keepImageUrls.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        var newUrls = await SaveRoomImagesAsync(roomImages);
        var finalUrls = keptUrls.Concat(newUrls).ToList();

        var updated = await _roomSvc.UpdateAsync(id, new Room
        {
            RoomName = roomName.Trim(),
            Location = location,
            CapacityMin = capacity,
            CapacityDefault = capacity,
            CapacityMax = capacity,
            Description = BuildRoomDescription(CleanFacilities(facilities), description),
            Notes = notes,
            RequiresLabPermit = requiresLabPermit,
            ImageUrls = finalUrls
        });

        if (updated is null) return Json(new { success = false, message = "Ruangan tidak ditemukan." });

        await _roomSvc.SetActiveAsync(id, IsRoomActive(status));
        return Json(new { success = true, message = "Ruangan berhasil diperbarui." });
    }

    // "-" (isi kosong dari form lama) tidak boleh tersimpan sebagai fasilitas
    private static string CleanFacilities(string? facilities)
    {
        var clean = facilities?.Trim() ?? string.Empty;
        return clean == "-" ? string.Empty : clean;
    }

    private async Task<List<string>> SaveRoomImagesAsync(List<IFormFile>? files)
    {
        var result = new List<string>();
        if (files is null || files.Count == 0) return result;

        var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "rooms");
        Directory.CreateDirectory(uploadsFolder);

        foreach (var file in files)
        {
            if (file is null || file.Length == 0) continue;

            var extension = Path.GetExtension(file.FileName);
            var safeFileName = $"room_{Guid.NewGuid():N}{extension}";
            var fullPath = Path.Combine(uploadsFolder, safeFileName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await file.CopyToAsync(stream);

            result.Add($"/uploads/rooms/{safeFileName}");
        }

        return result;
    }

    [HttpPost]
    public async Task<IActionResult> SetRoomStatus(Guid id, bool isActive)
    {
        var ok = await _roomSvc.SetActiveAsync(id, isActive);
        return Json(new { success = ok, message = ok ? "Status ruangan diperbarui." : "Ruangan tidak ditemukan." });
    }

    // ===================== JADWAL KULIAH =====================
    private static readonly string[] LectureDayNames =
        { "", "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu", "Minggu" };

    [HttpGet]
    public async Task<IActionResult> LectureSchedules()
    {
        var rooms = (await _roomSvc.GetAllAsync())
            .Where(r => r.IsActive)
            .Select(r => new { id = r.Id, name = r.RoomName })
            .ToList();

        var groups = (await _reservationSvc.GetLectureGroupsAsync())
            .Select(g => new
            {
                roomId = g.RoomId,
                roomName = g.RoomName,
                weekday = g.Weekday,
                dayName = LectureDayNames[Math.Clamp(g.Weekday, 1, 7)],
                startTime = g.StartTime.ToString("HH:mm"),
                endTime = g.EndTime.ToString("HH:mm"),
                fromDate = g.FromDate.ToString("dd MMM yyyy"),
                toDate = g.ToDate.ToString("dd MMM yyyy"),
                total = g.Total,
                label = g.Label ?? string.Empty
            })
            .ToList();

        return Json(new { success = true, rooms, groups });
    }

    [HttpPost]
    public async Task<IActionResult> SaveLectureSchedule(
        Guid roomId, int weekday, string startTime, string endTime,
        string fromDate, string toDate, string? label)
    {
        if (roomId == Guid.Empty)
            return Json(new { success = false, message = "Pilih ruangan." });

        if (weekday < 1 || weekday > 7)
            return Json(new { success = false, message = "Hari tidak valid." });

        if (!TimeOnly.TryParse(startTime, out var start) || !TimeOnly.TryParse(endTime, out var end))
            return Json(new { success = false, message = "Jam mulai / selesai tidak valid." });

        if (end <= start)
            return Json(new { success = false, message = "Jam selesai harus lebih besar dari jam mulai." });

        if (!DateOnly.TryParse(fromDate, out var firstDate) || !DateOnly.TryParse(toDate, out var lastDate))
            return Json(new { success = false, message = "Tanggal awal / akhir semester tidak valid." });

        if (lastDate < firstDate)
            return Json(new { success = false, message = "Tanggal akhir harus setelah tanggal awal." });

        if (lastDate.DayNumber - firstDate.DayNumber > 400)
            return Json(new { success = false, message = "Rentang tanggal maksimal 1 tahun." });

        var room = await _roomSvc.GetByIdAsync(roomId);
        if (room is null)
            return Json(new { success = false, message = "Ruangan tidak ditemukan." });

        var added = await _reservationSvc.AddWeeklyLectureAsync(
            roomId, weekday, start, end, firstDate, lastDate,
            string.IsNullOrWhiteSpace(label) ? "Jam kuliah" : label.Trim());

        return Json(new
        {
            success = true,
            message = added == 0
                ? "Tidak ada jadwal baru (jadwal yang sama sudah ada)."
                : $"{added} jadwal kuliah ditambahkan untuk {room.RoomName}."
        });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteLectureSchedule(Guid roomId, int weekday, string startTime, string endTime)
    {
        if (!TimeOnly.TryParse(startTime, out var start) || !TimeOnly.TryParse(endTime, out var end))
            return Json(new { success = false, message = "Jam tidak valid." });

        var deleted = await _reservationSvc.DeleteLectureGroupAsync(roomId, weekday, start, end);
        return Json(new { success = true, message = $"{deleted} jadwal kuliah dihapus." });
    }

    [HttpGet]
    public async Task<IActionResult> GetVerificationDetail(Guid reservationId)
    {
        var reservation = await _reservationSvc.GetByIdAsync(reservationId);
        if (reservation is null) return NotFound();
        return PartialView("Partials/_VerificationDetail", reservation);
    }

    private Guid CurrentUserId() =>
        Guid.TryParse(HttpContext.Session.GetString(AuthService.SessionUserIdKey), out var guid) ? guid : Guid.Empty;

    [HttpPost]
    public async Task<IActionResult> VerifyDocument(Guid reservationId, string? notes)
    {
        var approverId = CurrentUserId();
        if (approverId == Guid.Empty)
            return Json(new { success = false, message = "User session tidak ditemukan." });

        try
        {
            var result = await _approvalSvc.VerifyAsync(reservationId, approverId, notes);
            return Json(new
            {
                success = result.Ok,
                message = result.Ok
                    ? "Dokumen berhasil diverifikasi dan diteruskan untuk keputusan."
                    : result.Error ?? "Gagal memverifikasi dokumen."
            });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.InnerException?.Message ?? ex.Message });
        }
    }

    [HttpPost]
    public async Task<IActionResult> RequestRevision(Guid reservationId, string notes)
    {
        var approverId = CurrentUserId();
        if (approverId == Guid.Empty)
            return Json(new { success = false, message = "User session tidak ditemukan." });

        var result = await _approvalSvc.RequestRevisionAsync(reservationId, approverId, notes, "Staf Akademik");

        return Json(new
        {
            success = result.Ok,
            message = result.Ok
                ? "Pengajuan dikembalikan ke pemohon untuk revisi."
                : result.Error ?? "Gagal mengembalikan pengajuan."
        });
    }

    private static readonly string[] IdMonthsShort =
        { "Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des" };

    // "25 Apr 2026" — tidak bergantung pada culture server.
    private static string FormatIdDate(int day, int month, int year) =>
        $"{day:00} {IdMonthsShort[Math.Clamp(month, 1, 12) - 1]} {year}";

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
