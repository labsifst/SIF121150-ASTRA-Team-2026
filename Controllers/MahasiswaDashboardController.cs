using Astra.Mvc.Controllers;
using Astra.Mvc.Helpers;
using System.Globalization;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;
using ASTRA.Models;
using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Tesseract;

namespace Astra.Mvc.Mahasiswa.Controllers;

public class MahasiswaController : BaseDashboardController
{
    // Bobot skor rekomendasi (sama dengan notebook SAW). Total 1.00
    private const double WeightAvailability = 0.40;
    private const double WeightFeasibility = 0.20;
    private const double WeightCapacity = 0.20;
    private const double WeightHistory = 0.20;

    private readonly ReservationService _reservationSvc;
    private readonly RoomService _roomSvc;
    private readonly ModelPredictionService _modelPredictionSvc;
    private readonly OcrService _ocrSvc;
    private readonly AstraDbContext _db;
    private readonly ApprovalService _approvalSvc;

    public MahasiswaController(
        ReservationService reservationSvc,
        RoomService roomSvc,
        ModelPredictionService modelPredictionSvc,
        OcrService ocrSvc,
        AstraDbContext db,
        ApprovalService approvalSvc)
    {
        _approvalSvc = approvalSvc;
        _reservationSvc = reservationSvc;
        _roomSvc = roomSvc;
        _modelPredictionSvc = modelPredictionSvc;
        _ocrSvc = ocrSvc;
        _db = db;
    }

    // =====================================================================
    // DASHBOARD (halaman "Ruangan Tersedia" / Calendar sudah digabung ke sini)
    // =====================================================================
    public async Task<IActionResult> Index()
    {
        ConfigureShell("Mahasiswa", nameof(Index));

        var userIdString = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        if (!Guid.TryParse(userIdString, out var userId))
            return RedirectToAction("Index", "Home");

        var history = await _reservationSvc.GetByUserAsync(userId);
        var rooms = await _roomSvc.GetAllAsync();
        var activeRooms = rooms.Where(r => r.IsActive).ToList();
        var activeReservations = history.Where(r => ReservationStatus.Current(r) is not (ReservationStatus.Ditolak or ReservationStatus.Dibatalkan)).ToList();
        var needRevision = history.Where(r => ReservationStatus.Current(r) == ReservationStatus.Dikembalikan).ToList();

        var vm = new StudentDashboardViewModel
        {
            HeroTitle = "Pilih ruang yang tersedia untuk kegiatanmu.",
            HeroSubtitle = "Lihat daftar ruang, cek detail ketersediaan, lalu ajukan peminjaman dari slot yang masih kosong.",
            Stats =
            [
                new StatCardViewModel { Title = "Pengajuan aktif", Value = activeReservations.Count.ToString("D2"), Subtitle = $"{history.Count} total pengajuan tercatat", Tone = "orange", Icon = "file-text" },
                new StatCardViewModel { Title = "Ruang tersedia", Value = activeRooms.Count.ToString(), Subtitle = "Berdasarkan data ruangan aktif", Tone = "green", Icon = "door" },
                new StatCardViewModel { Title = "Dikembalikan (Revisi)", Value = needRevision.Count.ToString("D2"), Subtitle = "Perbaiki lalu ajukan ulang di menu Riwayat", Tone = "purple", Icon = "rotate-ccw" }
            ],
            Rooms = activeRooms.Select(BuildRoomItem).ToList()
        };

        return View(vm);
    }

    // Dipertahankan supaya link lama /Mahasiswa/Calendar tidak error
    public IActionResult Calendar() => RedirectToAction(nameof(Index));

    [HttpPost]
    public async Task<IActionResult> ExtractOcrDraft(
    IFormFile? letterDocument)
    {
        if (letterDocument == null ||
            letterDocument.Length == 0)
        {
            return Json(new
            {
                success = false,
                message = "Surat belum dipilih."
            });
        }

        using var ms = new MemoryStream();

        await letterDocument.CopyToAsync(ms);

        var result =
            await _ocrSvc.ExtractAsync(
                ms.ToArray(),
                letterDocument.FileName);

        return Json(result);
    }

    // =====================================================================
    // REKOMENDASI RUANG -> filter biasa + skor probabilitas per ruangan
    // =====================================================================
    public async Task<IActionResult> Recommendation(
        string? date,
        string? startTime,
        string? endTime,
        int? capacity,
        string? keyword,
        string[]? facilities)
    {
        ConfigureShell("Mahasiswa", nameof(Index));

        var allRooms = (await _roomSvc.GetAllAsync()).Where(r => r.IsActive).ToList();
        var selectedFacilities = (facilities ?? Array.Empty<string>())
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => f.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var parsedDate = DateOnly.FromDateTime(DateTime.Today);

        var hasSearch = !string.IsNullOrWhiteSpace(date)
            || !string.IsNullOrWhiteSpace(startTime)
            || !string.IsNullOrWhiteSpace(endTime)
            || capacity.HasValue
            || !string.IsNullOrWhiteSpace(keyword)
            || selectedFacilities.Count > 0;

        if (!string.IsNullOrWhiteSpace(date) && DateOnly.TryParse(date, out var dateValue))
            parsedDate = dateValue;

        // Jam bawaan = jendela jam peminjaman pada tanggal tersebut
        var bookingWindow = BookingHoursPolicy.WindowFor(parsedDate);
        var parsedStart = bookingWindow.Start;
        var parsedEnd = bookingWindow.End;

        if (!string.IsNullOrWhiteSpace(startTime) && TimeOnly.TryParse(startTime, out var startValue))
            parsedStart = startValue;
        if (!string.IsNullOrWhiteSpace(endTime) && TimeOnly.TryParse(endTime, out var endValue))
            parsedEnd = endValue;

        var participantCount = Math.Max(capacity.GetValueOrDefault(), 0);

        var vm = new RecommendationViewModel
        {
            Date = parsedDate.ToString("yyyy-MM-dd"),
            StartTime = parsedStart.ToString("HH:mm"),
            EndTime = parsedEnd.ToString("HH:mm"),
            Capacity = participantCount,
            Keyword = keyword?.Trim() ?? string.Empty,
            SelectedFacilities = selectedFacilities,
            FacilityOptions = allRooms
                .SelectMany(r => RoomFacilityHelper.GetFacilities(r))
                .Where(f => !string.IsNullOrWhiteSpace(f.Tag))
                .Select(f => f.Tag)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(t => t)
                .ToList(),
            HasSearch = hasSearch,
            WeightAvailability = WeightAvailability,
            WeightFeasibility = WeightFeasibility,
            WeightCapacity = WeightCapacity,
            WeightHistory = WeightHistory
        };

        if (!hasSearch)
            return View(vm);

        if (parsedEnd <= parsedStart)
        {
            vm.Notice = "Jam selesai harus lebih besar dari jam mulai.";
            return View(vm);
        }

        if (!BookingHoursPolicy.IsWithin(parsedDate, parsedStart, parsedEnd))
        {
            vm.Notice = BookingHoursPolicy.Message(parsedDate);
            return View(vm);
        }

        var blocked = await _reservationSvc.GetBlockedRoomsAsync(parsedDate, parsedStart, parsedEnd);
        vm.HiddenBusyCount = allRooms.Count(r => blocked.Busy.Contains(r.Id));
        vm.HiddenLectureCount = allRooms.Count(r => !blocked.Busy.Contains(r.Id) && blocked.Lecture.Contains(r.Id));

        var candidates = allRooms
            .Where(r => !blocked.IsBlocked(r.Id))
            .Where(r => r.CapacityMax >= participantCount)
            .Where(r => MatchesKeyword(r, vm.Keyword))
            .Where(r => MatchesFacilities(r, selectedFacilities))
            .ToList();

        var approvalStats = await _reservationSvc.GetRoomApprovalStatsAsync();
        vm.Results = BuildRecommendedRooms(candidates, participantCount, approvalStats);

        return View(vm);
    }

    // =====================================================================
    // FORM PEMINJAMAN
    // =====================================================================
    public async Task<IActionResult> Submission(string? roomId, string? date, string? startTime, string? endTime)
    {
        ConfigureShell("Mahasiswa", nameof(Index));

        var rooms = await _roomSvc.GetAllAsync();
        var activeRooms = rooms.Where(r => r.IsActive).ToList();

        DateTime? eventDate = null;
        if (!string.IsNullOrWhiteSpace(date) && DateTime.TryParse(date, out var parsedDate))
            eventDate = parsedDate;

        TimeSpan? eventStart = null;
        if (!string.IsNullOrWhiteSpace(startTime) && TimeSpan.TryParse(startTime, out var parsedStart))
            eventStart = parsedStart;

        TimeSpan? eventEnd = null;
        if (!string.IsNullOrWhiteSpace(endTime) && TimeSpan.TryParse(endTime, out var parsedEnd))
            eventEnd = parsedEnd;

        // Kalau tanggal + jam sudah diketahui, tampilkan HANYA ruangan yang masih kosong
        var notice = string.Empty;
        var visibleRooms = activeRooms;
        if (eventDate.HasValue && eventStart.HasValue && eventEnd.HasValue && eventEnd > eventStart)
        {
            var slotDate = DateOnly.FromDateTime(eventDate.Value);
            var slotStart = TimeOnly.FromTimeSpan(eventStart.Value);
            var slotEnd = TimeOnly.FromTimeSpan(eventEnd.Value);

            var blocked = await _reservationSvc.GetBlockedRoomsAsync(slotDate, slotStart, slotEnd);
            visibleRooms = activeRooms.Where(r => !blocked.IsBlocked(r.Id)).ToList();

            if (Guid.TryParse(roomId, out var wantedId) && blocked.IsBlocked(wantedId))
            {
                var wantedName = activeRooms.FirstOrDefault(r => r.Id == wantedId)?.RoomName ?? "Ruangan pilihan";
                var reason = blocked.Busy.Contains(wantedId) ? "sudah dipinjam" : "dipakai untuk jam pembelajaran";
                notice = $"{wantedName} {reason} pada jadwal tersebut. Ubah jam kegiatan atau pilih ruangan lain yang masih kosong.";
            }
        }

        if (string.IsNullOrEmpty(notice) && eventDate.HasValue && eventStart.HasValue && eventEnd.HasValue
    && !BookingHoursPolicy.IsWithin(
        DateOnly.FromDateTime(eventDate.Value),
        TimeOnly.FromTimeSpan(eventStart.Value),
        TimeOnly.FromTimeSpan(eventEnd.Value)))
        {
            notice = BookingHoursPolicy.Message(DateOnly.FromDateTime(eventDate.Value));
        }

        var selectedRoomName = string.Empty;
        if (!string.IsNullOrWhiteSpace(roomId) && Guid.TryParse(roomId, out var parsedRoomId))
        {
            selectedRoomName = visibleRooms.FirstOrDefault(r => r.Id == parsedRoomId)?.RoomName ?? string.Empty;
        }

        var vm = new SubmissionViewModel
        {
            BorrowerName = HttpContext.Session.GetString(AuthService.SessionFullNameKey) ?? string.Empty,
            BorrowerIdentifier = HttpContext.Session.GetString(AuthService.SessionNimKey) ?? string.Empty,
            EventDate = eventDate,
            StartTime = eventStart,
            EndTime = eventEnd,
            SelectedRoomId = Guid.TryParse(roomId, out var safeRoomId) ? safeRoomId.ToString() : null,
            SelectedRoomName = selectedRoomName,
            Notice = notice,
            RoomOptions = visibleRooms.Select(BuildRoomItem).ToList()
        };
        return View(vm);
    }

    // Dipanggil JavaScript di form setiap tanggal / jam berubah
    [HttpGet]
    public async Task<IActionResult> AvailableRooms(string? date, string? startTime, string? endTime)
    {
        var activeRooms = (await _roomSvc.GetAllAsync()).Where(r => r.IsActive).ToList();

        if (!TryParseSlot(date, startTime, endTime, out var slotDate, out var slotStart, out var slotEnd))
        {
            return Json(new
            {
                success = true,
                filtered = false,
                hiddenBusy = 0,
                hiddenLecture = 0,
                rooms = activeRooms.Select(BuildRoomItem).ToList()
            });
        }

        if (slotEnd <= slotStart)
            return Json(new { success = false, message = "Jam selesai harus lebih besar dari jam mulai." });

        if (!BookingHoursPolicy.IsWithin(slotDate, slotStart, slotEnd))
            return Json(new { success = false, message = BookingHoursPolicy.Message(slotDate) });

        var blocked = await _reservationSvc.GetBlockedRoomsAsync(slotDate, slotStart, slotEnd);

        return Json(new
        {
            success = true,
            filtered = true,
            hiddenBusy = activeRooms.Count(r => blocked.Busy.Contains(r.Id)),
            hiddenLecture = activeRooms.Count(r => !blocked.Busy.Contains(r.Id) && blocked.Lecture.Contains(r.Id)),
            rooms = activeRooms.Where(r => !blocked.IsBlocked(r.Id)).Select(BuildRoomItem).ToList()
        });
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
        var lastDate = new DateOnly(calendarYear, calendarMonth, totalDays);
        var days = new List<object>();

        // Jadwal kuliah satu bulan penuh (1 query)
        var lectureSlots = await _reservationSvc.GetLectureSlotsAsync(room.Id, firstDate, lastDate);

        for (var day = 1; day <= totalDays; day++)
        {
            var slotDate = new DateOnly(calendarYear, calendarMonth, day);
            var reservations = await _reservationSvc.GetReservationsForDateAsync(slotDate, room.Id);
            var isBooked = reservations.Count > 0;
            var isPast = slotDate < today;
            var isAvailable = !isBooked && !isPast;

            var bookedSlots = reservations
                .Select(r => new
                {
                    activity = r.ActivityName,
                    startTime = r.StartTime.ToString("HH:mm"),
                    endTime = r.EndTime.ToString("HH:mm"),
                    isLecture = false
                })
                .Concat(lectureSlots
                    .Where(l => l.SlotDate == slotDate)
                    .Select(l => new
                    {
                        activity = string.IsNullOrWhiteSpace(l.Label) ? "Jam kuliah" : l.Label!,
                        startTime = l.StartTime.ToString("HH:mm"),
                        endTime = l.EndTime.ToString("HH:mm"),
                        isLecture = true
                    }))
                .OrderBy(x => x.startTime)
                .ToList();

            var bookingWindow = BookingHoursPolicy.WindowFor(slotDate);

            days.Add(new
            {
                dateValue = slotDate.ToString("yyyy-MM-dd"),
                dayNumber = slotDate.Day,
                dayLabel = slotDate.ToString("dd MMM", new CultureInfo("id-ID")),
                statusLabel = isPast ? "Lewat" : (isAvailable ? "Tersedia" : "Dipinjam"),
                isAvailable,
                isPast,
                isBooked,
                startTime = bookingWindow.Start.ToString("HH:mm"),
                endTime = bookingWindow.End.ToString("HH:mm"),
                bookedSlots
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
            room = BuildRoomItem(room),
            days
        });
    }

    public async Task<IActionResult> History()
    {
        ConfigureShell("Mahasiswa", nameof(History));

        var userIdString = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        if (!Guid.TryParse(userIdString, out var userId))
            return RedirectToAction("Index", "Home");

        var reservations = await _reservationSvc.GetByUserAsync(userId);

        // Hitung berdasarkan status TERKINI (bukan "pernah punya status"), supaya angka tidak ganda
        int Count(string status) => reservations.Count(r => ReservationStatus.Current(r) == status);
        var disetujui = Count(ReservationStatus.Disetujui);
        var ditolak = Count(ReservationStatus.Ditolak);
        var dikembalikan = Count(ReservationStatus.Dikembalikan);

        var vm = new HistoryViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Total pengajuan", Value = reservations.Count.ToString("D2"), Subtitle = "Sejak semester ini", Tone = "default" },
                new StatCardViewModel { Title = "Disetujui", Value = disetujui.ToString("D2"), Subtitle = $"Tingkat berhasil {(reservations.Count == 0 ? 0 : disetujui * 100 / reservations.Count)}%", Tone = "green" },
                new StatCardViewModel { Title = "Dikembalikan (Revisi)", Value = dikembalikan.ToString("D2"), Subtitle = "Perbaiki lalu ajukan ulang", Tone = "orange" },
                new StatCardViewModel { Title = "Ditolak", Value = ditolak.ToString("D2"), Subtitle = "Cek keterangan pada daftar pengajuan", Tone = "red" }
            ],
            Items = reservations.Select(r =>
            {
                var status = ReservationStatus.Current(r);
                return new HistoryItemViewModel
                {
                    ReservationId = r.Id,
                    Activity = r.ActivityName,
                    Date = WibDateTimeHelper.Format(r.CreatedAt),
                    Room = r.Room?.RoomName ?? "-",
                    Status = ReservationStatus.Label(status),
                    StatusBadge = ReservationStatus.Badge(status),
                    StatusDescription = ReservationStatus.Description(status),
                    CanResubmit = status == ReservationStatus.Dikembalikan,
                    Actor = string.Empty,
                    Note = ReservationStatus.LatestNote(r),
                    Attachments = string.IsNullOrWhiteSpace(r.DocumentPath) ? [] : [r.DocumentPath],
                    NodinPath = status == ReservationStatus.Disetujui ? (r.NodinPath ?? string.Empty) : string.Empty
                };
            }).ToList()
        };

        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> SubmitReservation(
    List<Guid> roomIds,
    string? borrowerName,
    string? borrowerIdentifier,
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

            roomIds = (roomIds ?? new List<Guid>()).Distinct().Where(id => id != Guid.Empty).ToList();
            if (roomIds.Count == 0)
                return Json(new { success = false, message = "Pilih minimal satu ruangan." });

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

            if (!BookingHoursPolicy.IsWithin(parsedDate, parsedStart, parsedEnd))
                return Json(new { success = false, message = BookingHoursPolicy.Message(parsedDate) });

            var rooms = new List<Room>();
            foreach (var id in roomIds)
            {
                var r = await _roomSvc.GetByIdAsync(id);
                if (r is null)
                    return Json(new { success = false, message = "Salah satu ruangan yang dipilih tidak ditemukan." });
                rooms.Add(r);
            }

            // Cek di server: ruangan sudah dipinjam / bentrok jam kuliah
            var blocked = await _reservationSvc.GetBlockedRoomsAsync(parsedDate, parsedStart, parsedEnd);

            var busyRooms = rooms.Where(r => blocked.Busy.Contains(r.Id)).ToList();
            if (busyRooms.Count > 0)
            {
                var names = string.Join(", ", busyRooms.Select(r => r.RoomName));
                return Json(new
                {
                    success = false,
                    message = $"Ruang berikut sedang dipinjam pada slot tersebut: {names}. Silakan ubah pilihan atau tanggal."
                });
            }

            var lectureRooms = rooms.Where(r => blocked.Lecture.Contains(r.Id)).ToList();
            if (lectureRooms.Count > 0)
            {
                var names = string.Join(", ", lectureRooms.Select(r => r.RoomName));
                return Json(new
                {
                    success = false,
                    message = $"Ruang berikut dipakai untuk jam pembelajaran (kuliah) pada slot tersebut dan tidak bisa dipinjam: {names}. Silakan pilih jam atau ruangan lain."
                });
            }

            var letterPath = await SaveReservationFileAsync(letterDocument, "surat");
            var proposalPath = await SaveReservationFileAsync(proposalDocument, "proposal");
            var signaturePath = await SaveReservationFileAsync(signatureDocument, "ttd");

            foreach (var room in rooms)
            {
                var reservation = new Reservation
                {
                    UserId = userId,
                    RoomId = room.Id,
                    Nim = borrowerIdentifier,
                    Organization = organization,
                    ActivityName = activityName,
                    ParticipantCount = participantCount,
                    ReservationDate = parsedDate,
                    StartTime = parsedStart,
                    EndTime = parsedEnd,
                    NoSurat = letterNumber,

                    DocumentPath = letterPath,
                    ProposalPath = proposalPath,
                    SignaturePath = signaturePath,

                    Notes = "",
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                await _reservationSvc.SubmitAsync(reservation);
            }

            var roomNames = string.Join(", ", rooms.Select(r => r.RoomName));
            return Json(new
            {
                success = true,
                message = $"Pengajuan untuk {rooms.Count} ruang ({roomNames}) berhasil dikirim."
            });
        }
        catch (Exception ex)
        {
            return Json(new
            {
                success = false,
                message = UserFacingErrors.From(ex)
            });
        }
    }

    /// <summary>Pemohon memperbaiki pengajuan yang dikembalikan lalu mengajukannya ulang.</summary>
    [HttpPost]
    public async Task<IActionResult> ResubmitReservation(
        Guid reservationId,
        IFormFile? letterDocument,
        IFormFile? proposalDocument,
        IFormFile? signatureDocument)
    {
        try
        {
            var userIdString = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
            if (!Guid.TryParse(userIdString, out var userId))
                return Json(new { success = false, message = "Sesi pengguna tidak valid. Silakan login ulang." });

            var letterPath = await SaveReservationFileAsync(letterDocument, "surat");
            var proposalPath = await SaveReservationFileAsync(proposalDocument, "proposal");
            var signaturePath = await SaveReservationFileAsync(signatureDocument, "ttd");

            var result = await _approvalSvc.ResubmitAsync(reservationId, userId, letterPath, proposalPath, signaturePath);
            return Json(new
            {
                success = result.Ok,
                message = result.Ok
                    ? "Pengajuan berhasil diajukan ulang dan masuk antrean verifikasi."
                    : result.Error ?? "Gagal mengajukan ulang."
            });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = UserFacingErrors.From(ex) });
        }
    }

    public IActionResult Profile()
    {
        ConfigureShell("Mahasiswa", nameof(Profile));
        return View(BuildCurrentProfile(new ProfileViewModel()));
    }

    [HttpPost]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var userIdString = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        if (!Guid.TryParse(userIdString, out var userId))
            return RedirectToAction("Index", "Home");

        var user = await _db.Users.FindAsync(userId);
        if (user != null)
        {
            user.FullName = model.FullName;
            user.Email = model.Email;
            user.PhoneNumber = model.PhoneNumber;

            if (!string.IsNullOrWhiteSpace(model.NewPassword))
            {
                user.Password = model.NewPassword;
            }

            _db.Users.Update(user);
            await _db.SaveChangesAsync();

            HttpContext.Session.SetString(AuthService.SessionFullNameKey, model.FullName ?? string.Empty);
            HttpContext.Session.SetString(AuthService.SessionEmailKey, model.Email ?? string.Empty);
            HttpContext.Session.SetString(AuthService.SessionPhoneKey, model.PhoneNumber ?? string.Empty);

            TempData["SuccessMessage"] = "Profil berhasil diperbarui!";
        }

        ConfigureShell("Mahasiswa", nameof(Profile));
        return View(BuildCurrentProfile(model));
    }

    // =====================================================================
    // HELPER
    // =====================================================================

    private static bool TryParseSlot(
        string? date, string? startTime, string? endTime,
        out DateOnly slotDate, out TimeOnly slotStart, out TimeOnly slotEnd)
    {
        slotDate = default;
        slotStart = default;
        slotEnd = default;

        return !string.IsNullOrWhiteSpace(date) && DateOnly.TryParse(date, out slotDate)
            && !string.IsNullOrWhiteSpace(startTime) && TimeOnly.TryParse(startTime, out slotStart)
            && !string.IsNullOrWhiteSpace(endTime) && TimeOnly.TryParse(endTime, out slotEnd);
    }

    private static bool MatchesKeyword(Room room, string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return true;

        var haystack = string.Join(" ",
            room.RoomName,
            room.Location ?? string.Empty,
            room.Building ?? string.Empty,
            RoomFacilityHelper.GetFacilitiesText(room));

        return haystack.Contains(keyword, StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesFacilities(Room room, List<string> selectedFacilities)
    {
        if (selectedFacilities.Count == 0) return true;

        var tags = RoomFacilityHelper.GetFacilities(room)
            .Select(f => f.Tag)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return selectedFacilities.All(f => tags.Contains(f));
    }

    /// <summary>
    /// Skor probabilitas per ruangan (0-100), SAW dengan 4 komponen:
    ///  - Ketersediaan (40%), Kelayakan ruang (20%), Kecocokan kapasitas (20%), Riwayat persetujuan (20%)
    /// </summary>
    private static List<RecommendedRoomViewModel> BuildRecommendedRooms(
        List<Room> candidates,
        int participantCount,
        Dictionary<Guid, (int Approved, int Decided)> approvalStats)
    {
        if (candidates.Count == 0) return [];

        var maxCapacity = Math.Max(1, candidates.Max(r => r.CapacityMax));

        return candidates
            .Select(room =>
            {
                double availability = 1.0;
                double feasibility = room.RequiresLabPermit ? 0.60 : 1.00;

                double capacityFit = participantCount > 0
                    ? 1.0 - Math.Abs(room.CapacityDefault - participantCount) / (double)maxCapacity
                    : room.CapacityDefault / (double)maxCapacity;
                capacityFit = Math.Clamp(capacityFit, 0.0, 1.0);

                approvalStats.TryGetValue(room.Id, out var stat);
                double history = stat.Decided > 0 ? stat.Approved / (double)stat.Decided : 0.50;

                var availabilityPts = availability * WeightAvailability * 100;
                var feasibilityPts = feasibility * WeightFeasibility * 100;
                var capacityPts = capacityFit * WeightCapacity * 100;
                var historyPts = history * WeightHistory * 100;

                var photo = RoomImageHelper.GetImageUrls(room).FirstOrDefault() ?? string.Empty;

                return new RecommendedRoomViewModel
                {
                    RoomId = room.Id.ToString(),
                    Name = room.RoomName,
                    Location = room.Location ?? room.Building ?? "-",
                    ImageUrl = photo,
                    Capacity = room.CapacityDefault,
                    CapacityMax = room.CapacityMax,
                    RequiresLabPermit = room.RequiresLabPermit,
                    Facilities = RoomFacilityHelper.GetFacilitiesText(room),
                    FacilityItems = RoomFacilityHelper.GetFacilities(room),

                    Score = (int)Math.Round(availabilityPts + feasibilityPts + capacityPts + historyPts),

                    AvailabilityValue = (int)Math.Round(availability * 100),
                    FeasibilityValue = (int)Math.Round(feasibility * 100),
                    CapacityValue = (int)Math.Round(capacityFit * 100),
                    HistoryValue = (int)Math.Round(history * 100),
                    AvailabilityPoints = Math.Round(availabilityPts, 1),
                    FeasibilityPoints = Math.Round(feasibilityPts, 1),
                    CapacityPoints = Math.Round(capacityPts, 1),
                    HistoryPoints = Math.Round(historyPts, 1),

                    ApprovedCount = stat.Approved,
                    DecidedCount = stat.Decided
                };
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Capacity)
            .ThenBy(x => x.Name)
            .ToList();
    }

    private static readonly string[] AllowedUploadExtensions = { ".pdf", ".doc", ".docx", ".jpg", ".jpeg", ".png" };
    private const long MaxUploadBytes = 10 * 1024 * 1024; // 10 MB

    private async Task<string?> SaveReservationFileAsync(IFormFile? file, string prefix)
    {
        if (file is null || file.Length == 0)
            return null;

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (!AllowedUploadExtensions.Contains(extension))
            throw new UserFacingException("Format file tidak didukung. Gunakan PDF, DOC/DOCX, JPG, atau PNG.");

        if (file.Length > MaxUploadBytes)
            throw new UserFacingException("Ukuran file maksimal 10 MB.");

        // File berekstensi .pdf harus benar-benar PDF (diawali "%PDF"), supaya tidak tersimpan file rusak
        if (extension == ".pdf")
        {
            var header = new byte[4];
            await using (var check = file.OpenReadStream())
            {
                var read = await check.ReadAsync(header, 0, header.Length);
                if (read < 4 || header[0] != 0x25 || header[1] != 0x50 || header[2] != 0x44 || header[3] != 0x46)
                    throw new UserFacingException("File PDF rusak atau bukan PDF yang valid. Silakan unggah ulang.");
            }
        }

        // Pakai WebRootPath (sama seperti PdfService), bukan Directory.GetCurrentDirectory(),
        // supaya file selalu tersimpan di folder yang benar-benar dilayani web server.
        var env = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        var uploadsFolder = Path.Combine(webRoot, "uploads", "reservations");
        Directory.CreateDirectory(uploadsFolder);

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
        Building = room.Building ?? string.Empty,
        Floor = room.Floor,
        Facilities = RoomFacilityHelper.GetFacilitiesText(room),
        FacilityItems = RoomFacilityHelper.GetFacilities(room),
        Description = RoomFacilityHelper.GetShortDescription(room),
        Notes = room.Notes ?? "-",
        Capacity = room.CapacityDefault,
        CapacityMin = room.CapacityMin,
        CapacityMax = room.CapacityMax,
        RequiresLabPermit = room.RequiresLabPermit,
        IsAvailable = room.IsActive,
        ImageUrls = RoomImageHelper.GetImageUrls(room)
    };
}