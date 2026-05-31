using Astra.Mvc.Controllers;
using System.Globalization;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;
using ASTRA.Models;
using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Astra.Mvc.Mahasiswa.Controllers;

public class MahasiswaController : BaseDashboardController
{
    private readonly ReservationService _reservationSvc;
    private readonly RoomService _roomSvc;
    private readonly ModelPredictionService _modelPredictionSvc;

    public MahasiswaController(
        ReservationService reservationSvc,
        RoomService roomSvc,
        ModelPredictionService modelPredictionSvc)
    {
        _reservationSvc = reservationSvc;
        _roomSvc = roomSvc;
        _modelPredictionSvc = modelPredictionSvc;
    }

    public async Task<IActionResult> Index()
    {
        ConfigureShell("Mahasiswa", nameof(Index));

        var userIdString = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        if (!Guid.TryParse(userIdString, out var userId))
            return RedirectToAction("Index", "Home");

        var history = await _reservationSvc.GetByUserAsync(userId);
        var rooms = await _roomSvc.GetAllAsync();
        var activeRooms = rooms.Where(r => r.IsActive).ToList();
        var activeReservations = history.Where(r => string.IsNullOrWhiteSpace(r.RejectionReason)).ToList();
        var draft = history.Where(r => r.Approvals.Count == 0).ToList();

        var vm = new StudentDashboardViewModel
        {
            HeroTitle = "Pilih ruang yang tersedia untuk kegiatanmu.",
            HeroSubtitle = "Lihat daftar ruang, cek detail ketersediaan, lalu ajukan peminjaman dari slot yang masih kosong.",
            Stats =
            [
                new StatCardViewModel { Title = "Pengajuan aktif", Value = activeReservations.Count.ToString("D2"), Subtitle = $"{history.Count} total pengajuan tercatat", Tone = "orange" },
                new StatCardViewModel { Title = "Ruang tersedia", Value = activeRooms.Count.ToString(), Subtitle = "Berdasarkan data ruangan aktif", Tone = "green" },
                new StatCardViewModel { Title = "Draft tersimpan", Value = draft.Count.ToString("D2"), Subtitle = "Lanjutkan pengajuan kapan saja", Tone = "purple" }
            ],
            Rooms = activeRooms.Select(BuildRoomItem).ToList()
        };

        return View(vm);
    }

    public async Task<IActionResult> Calendar()
    {
        ConfigureShell("Mahasiswa", nameof(Calendar));

        var rooms = await _roomSvc.GetAllAsync();
        var activeRooms = rooms.Where(r => r.IsActive).ToList();

        var vm = new CalendarViewModel
        {
            MonthLabel = DateTime.Today.ToString("MMMM yyyy"),
            RoomType = string.Empty,
            Building = string.Empty,
            SearchKeyword = string.Empty,
            SelectedRoom = string.Empty,
            SelectedFacilities = string.Empty,
            SelectedLocation = string.Empty,
            Rooms = activeRooms.Select(BuildRoomItem).ToList()
        };

        return View(vm);
    }

    public async Task<IActionResult> Recommendation(string? date, string? startTime, string? endTime, int? capacity, string? selectedRoomId)
    {
        ConfigureShell("Mahasiswa", nameof(Recommendation));

        var defaultDate = DateOnly.FromDateTime(DateTime.Today);
        var parsedDate = defaultDate;
        var parsedStart = new TimeOnly(8, 0);
        var parsedEnd = new TimeOnly(16, 0);
        var parsedCapacity = capacity.GetValueOrDefault();
        Room? selectedRoom = null;

        var hasSearch = !string.IsNullOrWhiteSpace(date)
            || !string.IsNullOrWhiteSpace(startTime)
            || !string.IsNullOrWhiteSpace(endTime)
            || capacity.HasValue;

        if (!string.IsNullOrWhiteSpace(date) && DateOnly.TryParse(date, out var dateValue))
            parsedDate = dateValue;

        if (!string.IsNullOrWhiteSpace(startTime) && TimeOnly.TryParse(startTime, out var startValue))
            parsedStart = startValue;

        if (!string.IsNullOrWhiteSpace(endTime) && TimeOnly.TryParse(endTime, out var endValue))
            parsedEnd = endValue;

        if (!string.IsNullOrWhiteSpace(selectedRoomId) && Guid.TryParse(selectedRoomId, out var selectedRoomGuid))
        {
            selectedRoom = await _roomSvc.GetByIdAsync(selectedRoomGuid);
            parsedCapacity = parsedCapacity > 0 ? parsedCapacity : selectedRoom?.CapacityDefault ?? parsedCapacity;
        }

        var vm = new RecommendationViewModel
        {
            Date = parsedDate.ToString("yyyy-MM-dd"),
            StartTime = parsedStart.ToString("HH:mm"),
            EndTime = parsedEnd.ToString("HH:mm"),
            Capacity = parsedCapacity,
            SelectedRoomId = selectedRoom?.Id.ToString() ?? selectedRoomId ?? string.Empty,
            SelectedRoomName = selectedRoom?.RoomName ?? string.Empty,
            SelectedRoomLocation = selectedRoom?.Location ?? selectedRoom?.Building ?? string.Empty,
            SelectedRoomFacilities = selectedRoom is null ? string.Empty : BuildFacilities(selectedRoom),
            HasSearch = hasSearch
        };

        if (hasSearch && parsedEnd > parsedStart)
        {
            vm.Results = await BuildRecommendationResultsAsync(parsedDate, parsedStart, parsedEnd, parsedCapacity, selectedRoom);
        }

        return View(vm);
    }

    public async Task<IActionResult> Submission(string? roomId, string? date, string? startTime, string? endTime)
    {
        ConfigureShell("Mahasiswa", nameof(Submission));

        var rooms = await _roomSvc.GetAllAsync();
        var activeRooms = rooms.Where(r => r.IsActive).ToList();

        var selectedRoomName = string.Empty;
        if (!string.IsNullOrWhiteSpace(roomId) && Guid.TryParse(roomId, out var parsedRoomId))
        {
            selectedRoomName = activeRooms.FirstOrDefault(r => r.Id == parsedRoomId)?.RoomName ?? string.Empty;
        }

        var eventDate = DateTime.Today;
        if (!string.IsNullOrWhiteSpace(date) && DateTime.TryParse(date, out var parsedDate))
            eventDate = parsedDate;

        var eventStart = new TimeSpan(8, 0, 0);
        if (!string.IsNullOrWhiteSpace(startTime) && TimeSpan.TryParse(startTime, out var parsedStart))
            eventStart = parsedStart;

        var eventEnd = new TimeSpan(16, 0, 0);
        if (!string.IsNullOrWhiteSpace(endTime) && TimeSpan.TryParse(endTime, out var parsedEnd))
            eventEnd = parsedEnd;

        var vm = new SubmissionViewModel
        {
            BorrowerName = HttpContext.Session.GetString(AuthService.SessionFullNameKey) ?? string.Empty,
            BorrowerIdentifier = HttpContext.Session.GetString(AuthService.SessionUsernameKey) ?? string.Empty,
            EventDate = eventDate,
            StartTime = eventStart,
            EndTime = eventEnd,
            SelectedRoomId = roomId,
            SelectedRoomName = selectedRoomName,
            RoomOptions = activeRooms
                .Select(r => new SelectListItem
                {
                    Value = r.Id.ToString(),
                    Text = $"{r.RoomName} - {r.CapacityDefault} orang",
                    Selected = string.Equals(r.Id.ToString(), roomId, StringComparison.OrdinalIgnoreCase)
                })
                .ToList()
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> RoomAvailability(Guid roomId, int? year = null, int? month = null)
    {
        var room = await _roomSvc.GetByIdAsync(roomId);
        if (room is null)
        {
            return Json(new { success = false, message = "Ruangan tidak ditemukan." });
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var calendarYear = year.GetValueOrDefault(today.Year);
        var calendarMonth = month.GetValueOrDefault(today.Month);

        if (calendarMonth < 1 || calendarMonth > 12)
        {
            calendarYear += (calendarMonth - 1) / 12;
            calendarMonth = ((calendarMonth - 1) % 12) + 1;
            if (calendarMonth <= 0)
            {
                calendarMonth += 12;
                calendarYear -= 1;
            }
        }

        var firstDate = new DateOnly(calendarYear, calendarMonth, 1);
        var totalDays = DateTime.DaysInMonth(calendarYear, calendarMonth);
        var days = new List<object>();

        for (var day = 1; day <= totalDays; day++)
        {
            var slotDate = new DateOnly(calendarYear, calendarMonth, day);
            var reservations = await _reservationSvc.GetReservationsForDateAsync(slotDate, room.Id);
            var isBooked = reservations.Count > 0;
            var isPast = slotDate < today;
            var isAvailable = !isBooked && !isPast;

            days.Add(new
            {
                dateValue = slotDate.ToString("yyyy-MM-dd"),
                dayNumber = slotDate.Day,
                dayLabel = slotDate.ToString("dd MMM", new CultureInfo("id-ID")),
                statusLabel = isPast ? "Lewat" : (isAvailable ? "Tersedia" : "Dipinjam"),
                isAvailable,
                isPast,
                isBooked,
                startTime = "08:00",
                endTime = "16:00",
                bookedSlots = reservations.Select(r => new
                {
                    activity = r.ActivityName,
                    startTime = r.StartTime.ToString("HH:mm"),
                    endTime = r.EndTime.ToString("HH:mm")
                }).ToList()
            });
        }

        return Json(new
        {
            success = true,
            calendar = new
            {
                year = calendarYear,
                month = calendarMonth,
                monthLabel = firstDate.ToString("MMMM yyyy", new CultureInfo("id-ID")),
                firstDayOffset = ((int)new DateTime(calendarYear, calendarMonth, 1).DayOfWeek + 6) % 7
            },
            room = new
            {
                id = room.Id,
                name = room.RoomName,
                capacity = room.CapacityDefault,
                facilities = BuildFacilities(room),
                location = room.Location ?? room.Building ?? "-",
                notes = room.Notes ?? "-"
            },
            days
        });
    }

    [HttpPost]
    public IActionResult ExtractOcrDraft(IFormFile? letterDocument)
    {
        if (letterDocument is null || letterDocument.Length == 0)
        {
            return Json(new { success = false, message = "Surat peminjaman ruang belum diunggah." });
        }

        // Placeholder integrasi OCR sungguhan.
        // Teman pengembang dapat mengganti bagian ini dengan pemanggilan model AI OCR,
        // lalu mengembalikan field yang sama agar frontend tetap kompatibel.
        return Json(new
        {
            success = true,
            message = "Dokumen berhasil diterima. Hasil OCR sementara ditampilkan untuk pratinjau.",
            data = new
            {
                borrowerName = HttpContext.Session.GetString(AuthService.SessionFullNameKey) ?? string.Empty,
                borrowerIdentifier = HttpContext.Session.GetString(AuthService.SessionUsernameKey) ?? string.Empty,
                activityName = string.Empty,
                organization = string.Empty,
                letterNumber = string.Empty,
                date = DateTime.Today.ToString("yyyy-MM-dd"),
                startTime = "08:00",
                endTime = "16:00",
                participantCount = string.Empty
            }
        });
    }

    public async Task<IActionResult> History()
    {
        ConfigureShell("Mahasiswa", nameof(History));

        var userIdString = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        if (!Guid.TryParse(userIdString, out var userId))
            return RedirectToAction("Index", "Home");

        var reservations = await _reservationSvc.GetByUserAsync(userId);
        var disetujui = reservations.Count(r => r.Approvals.Any() && string.IsNullOrWhiteSpace(r.RejectionReason));
        var ditolak = 0;

        var vm = new HistoryViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Total pengajuan", Value = reservations.Count.ToString("D2"), Subtitle = "Sejak semester ini", Tone = "default" },
                new StatCardViewModel { Title = "Disetujui", Value = disetujui.ToString("D2"), Subtitle = $"Tingkat berhasil {(reservations.Count == 0 ? 0 : disetujui * 100 / reservations.Count)}%", Tone = "green" },
                new StatCardViewModel { Title = "Ditolak", Value = ditolak.ToString("D2"), Subtitle = "Cek keterangan pada daftar pengajuan", Tone = "red" }
            ],
            Items = reservations.Select(r => new HistoryItemViewModel
            {
                Activity = r.ActivityName,
                Date = r.ReservationDate.ToString("dd MMM yyyy"),
                Room = r.Room?.RoomName ?? "-",
                Status = string.IsNullOrWhiteSpace(r.RejectionReason)
                    ? (r.Approvals.Any() ? "Disetujui" : "Diproses")
                    : "Butuh revisi",
                Actor = string.Empty,
                Note = r.RejectionReason ?? r.Notes ?? string.Empty,
                Attachments = string.IsNullOrWhiteSpace(r.DocumentPath) ? [] : [r.DocumentPath]
            }).ToList()
        };

        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> SubmitReservation(
        Guid roomId,
        string? borrowerName,
        string? borrowerIdentifier,
        string? activityType,
        IFormFile? letterDocument,
        IFormFile? proposalDocument,
        IFormFile? signatureDocument,
        string activityName,
        string? organization,
        string? letterNumber,
        string date,
        string startTime,
        string endTime,
        int participantCount)
    {
        try
        {
            var userIdString = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
            if (!Guid.TryParse(userIdString, out var userId))
            {
                return Json(new { success = false, message = "Sesi pengguna tidak valid. Silakan login ulang." });
            }

            if (roomId == Guid.Empty)
                return Json(new { success = false, message = "Ruangan wajib dipilih." });

            if (string.IsNullOrWhiteSpace(activityName))
                return Json(new { success = false, message = "Nama kegiatan wajib diisi." });

            if (!DateOnly.TryParse(date, out var parsedDate))
                return Json(new { success = false, message = "Tanggal kegiatan tidak valid." });

            if (!TimeOnly.TryParse(startTime, out var parsedStart))
                return Json(new { success = false, message = "Waktu mulai tidak valid." });

            if (!TimeOnly.TryParse(endTime, out var parsedEnd))
                return Json(new { success = false, message = "Waktu selesai tidak valid." });

            if (parsedEnd <= parsedStart)
                return Json(new { success = false, message = "Waktu selesai harus lebih besar dari waktu mulai." });

            var room = await _roomSvc.GetByIdAsync(roomId);
            if (room is null)
                return Json(new { success = false, message = "Ruangan tidak ditemukan." });

            var busyRoomIds = await _reservationSvc.GetBusyRoomIdsAsync(parsedDate, parsedStart, parsedEnd);
            if (busyRoomIds.Contains(roomId))
            {
                return Json(new
                {
                    success = false,
                    message = $"Ruang {room.RoomName} sedang dipinjam pada slot tersebut. Silakan pilih tanggal lain."
                });
            }

            var letterPath = await SaveReservationFileAsync(letterDocument, "surat");
            var proposalPath = await SaveReservationFileAsync(proposalDocument, "proposal");
            var signaturePath = await SaveReservationFileAsync(signatureDocument, "ttd");

            var notes = string.Join(" | ", new[]
            {
                string.IsNullOrWhiteSpace(borrowerName) ? null : $"Peminjam: {borrowerName}",
                string.IsNullOrWhiteSpace(activityType) ? null : $"Jenis kegiatan: {activityType}",
                string.IsNullOrWhiteSpace(proposalPath) ? null : $"Proposal: {proposalPath}",
                string.IsNullOrWhiteSpace(signaturePath) ? null : $"TTD: {signaturePath}"
            }.Where(x => !string.IsNullOrWhiteSpace(x)));

            var reservation = new Reservation
            {
                UserId = userId,
                RoomId = roomId,
                Nim = borrowerIdentifier,
                Organization = organization,
                ActivityName = activityName,
                ParticipantCount = participantCount,
                ReservationDate = parsedDate,
                StartTime = parsedStart,
                EndTime = parsedEnd,
                NoSurat = letterNumber,
                DocumentPath = letterPath,
                Notes = notes,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await _reservationSvc.SubmitAsync(reservation);

            return Json(new
            {
                success = true,
                message = $"Pengajuan untuk ruang {room.RoomName} berhasil dikirim."
            });
        }
        catch (Exception ex)
        {
            return Json(new
            {
                success = false,
                message = ex.InnerException?.Message ?? ex.Message
            });
        }
    }

    public IActionResult Profile()
    {
        ConfigureShell("Mahasiswa", nameof(Profile));
        return View(BuildCurrentProfile(new ProfileViewModel()));
    }

    private async Task<List<RecommendedRoomViewModel>> BuildRecommendationResultsAsync(
        DateOnly date,
        TimeOnly start,
        TimeOnly end,
        int participantCount,
        Room? selectedRoom)
    {
        var rooms = await _roomSvc.GetAllAsync();
        var busyRoomIds = await _reservationSvc.GetBusyRoomIdsAsync(date, start, end);
        var activeRooms = rooms
            .Where(r => r.IsActive && !busyRoomIds.Contains(r.Id) && r.CapacityMax >= participantCount)
            .ToList();

        if (!activeRooms.Any())
            return [];

        var maxCapacity = Math.Max(1, activeRooms.Max(r => r.CapacityMax));
        var scoredRooms = activeRooms.Select(room =>
        {
            double capacityScore = participantCount > 0
                ? 1.0 - Math.Abs(room.CapacityDefault - participantCount) / (double)maxCapacity
                : room.CapacityDefault / (double)maxCapacity;
            capacityScore = Math.Max(0, capacityScore);

            double facilityScore = room.RequiresLabPermit ? 0.70 : 1.00;
            double similarityScore = selectedRoom is null ? 1.00 : CalculateRoomSimilarity(room, selectedRoom);
            double selectedRoomBonus = selectedRoom is not null && room.Id == selectedRoom.Id ? 0.08 : 0.00;

            var score = ((capacityScore * 0.40) + (facilityScore * 0.20) + (similarityScore * 0.40) + selectedRoomBonus) * 100;
            return (Room: room, Score: Math.Min(100, Math.Round(score, 2)));
        })
        .OrderByDescending(x => x.Score)
        .ThenBy(x => x.Room.CapacityDefault)
        .Take(5)
        .ToList();

        return scoredRooms.Select(x => new RecommendedRoomViewModel
        {
            RoomId = x.Room.Id.ToString(),
            Name = x.Room.RoomName,
            Location = x.Room.Location ?? x.Room.Building ?? "-",
            Facilities = BuildFacilities(x.Room),
            Capacity = x.Room.CapacityDefault,
            Score = (int)Math.Round(x.Score)
        }).ToList();
    }

    private static double CalculateRoomSimilarity(Room candidate, Room selectedRoom)
    {
        if (candidate.Id == selectedRoom.Id)
            return 1.00;

        var score = 0.35;

        if (!string.IsNullOrWhiteSpace(candidate.Building) &&
            string.Equals(candidate.Building, selectedRoom.Building, StringComparison.OrdinalIgnoreCase))
        {
            score += 0.20;
        }

        if (candidate.RequiresLabPermit == selectedRoom.RequiresLabPermit)
            score += 0.15;

        var maxCapacity = Math.Max(1, Math.Max(candidate.CapacityMax, selectedRoom.CapacityMax));
        var capacitySimilarity = 1.0 - Math.Abs(candidate.CapacityDefault - selectedRoom.CapacityDefault) / (double)maxCapacity;
        score += Math.Max(0, capacitySimilarity) * 0.30;

        return Math.Clamp(score, 0.0, 1.0);
    }

    private async Task<string?> SaveReservationFileAsync(IFormFile? file, string prefix)
    {
        if (file is null || file.Length == 0)
            return null;

        var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "reservations");
        Directory.CreateDirectory(uploadsFolder);

        var extension = Path.GetExtension(file.FileName);
        var safeFileName = $"{prefix}_{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(uploadsFolder, safeFileName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);

        return $"/uploads/reservations/{safeFileName}";
    }

    private static RoomAvailabilityItemViewModel BuildRoomItem(Room room) => new()
    {
        Id = room.Id.ToString(),
        Name = room.RoomName,
        Location = room.Location ?? room.Building ?? "-",
        Facilities = BuildFacilities(room),
        Notes = room.Notes ?? "-",
        Capacity = room.CapacityDefault,
        IsAvailable = room.IsActive
    };

    private static string BuildFacilities(Room room)
    {
        if (!string.IsNullOrWhiteSpace(room.Description))
            return room.Description;

        var facilities = new List<string> { $"Kapasitas {room.CapacityDefault} orang" };
        if (room.RequiresLabPermit)
            facilities.Add("Membutuhkan izin lab");

        return string.Join(", ", facilities);
    }
}
