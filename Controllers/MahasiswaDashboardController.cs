using Astra.Mvc.Controllers;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;
using ASTRA.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Astra.Mvc.Mahasiswa.Controllers;

public class MahasiswaController : BaseDashboardController
{
    private readonly ReservationService _reservationSvc;
    private readonly RoomService _roomSvc;

    public MahasiswaController(ReservationService reservationSvc, RoomService roomSvc)
    {
        _reservationSvc = reservationSvc;
        _roomSvc = roomSvc;
    }

    public async Task<IActionResult> Index()
    {
        ConfigureShell("Mahasiswa", nameof(Index));

        var userIdString = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        if (!Guid.TryParse(userIdString, out var userId))
            return RedirectToAction("Index", "Home");

        var history = await _reservationSvc.GetByUserAsync(userId);
        var aktif = history.Where(r => string.IsNullOrWhiteSpace(r.RejectionReason)).ToList();
        var draft = history.Where(r => r.Approvals.Count == 0).ToList();
        var rooms = await _roomSvc.GetAllAsync();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var recommended = await _reservationSvc.RecommendRoomsAsync(today, new TimeOnly(8, 0), new TimeOnly(16, 0), 30);

        var vm = new StudentDashboardViewModel
        {
            HeroTitle = "Cari ruang yang pas untuk kegiatanmu.",
            HeroSubtitle = "Mulai dari filter waktu, kapasitas, fasilitas, hingga rekomendasi ruang berbasis skor kecocokan.",
            Stats =
            [
                new StatCardViewModel { Title = "Pengajuan aktif",  Value = aktif.Count.ToString("D2"),  Subtitle = $"{history.Count} total pengajuan tercatat",  Tone = "orange" },
                new StatCardViewModel { Title = "Ruang tersedia",   Value = rooms.Count(r => r.IsActive).ToString(), Subtitle = "Untuk rentang 08:00 - 16:00", Tone = "green"  },
                new StatCardViewModel { Title = "Notifikasi baru",  Value = "00",                        Subtitle = "Tidak ada keputusan baru",                 Tone = "blue"   },
                new StatCardViewModel { Title = "Draft tersimpan",  Value = draft.Count.ToString("D2"),  Subtitle = "Lanjutkan kapan saja",                     Tone = "purple" }
            ],
            RecommendedRooms = recommended.Select(x => new RoomCardViewModel
            {
                Name = x.Room.RoomName,
                Location = x.Room.Location ?? x.Room.Building ?? "-",
                Features = $"{x.Room.CapacityDefault} kursi" + (x.Room.RequiresLabPermit ? " • Butuh izin lab" : ""),
                MatchScore = (int)x.Score
            }).ToList(),
            SubmissionSteps =
            [
                new TimelineStepViewModel { Order = 1, Title = "Diajukan",    Status = "Selesai"          },
                new TimelineStepViewModel { Order = 2, Title = "Diproses",    Status = "Menunggu"         },
                new TimelineStepViewModel { Order = 3, Title = "Diverifikasi",Status = "Menunggu"         },
                new TimelineStepViewModel { Order = 4, Title = "Disetujui",   Status = "Menunggu"         }
            ],
            QuickRecommendations = recommended
                .Select(x => $"{x.Room.RoomName} - {(int)x.Score}%")
                .ToList()
        };

        return View(vm);
    }

    public async Task<IActionResult> Calendar()
    {
        ConfigureShell("Mahasiswa", nameof(Calendar));

        var rooms = await _roomSvc.GetAllAsync();

        var vm = new CalendarViewModel
        {
            MonthLabel = DateTime.Today.ToString("MMMM yyyy"),
            RoomType = string.Empty,
            Building = string.Empty,
            SearchKeyword = string.Empty,
            SelectedRoom = string.Empty,
            SelectedFacilities = string.Empty,
            SelectedLocation = string.Empty,
            Rooms = rooms
                .Where(r => r.IsActive)
                .Select(r => new RoomAvailabilityItemViewModel
                {
                    Name = r.RoomName,
                    IsAvailable = true
                }).ToList(),
            Days = Enumerable.Range(1, DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month))
                .Select(d => new CalendarDayViewModel
                {
                    DayLabel = d.ToString(),
                    IsAvailable = true,
                    StatusLabel = "Tersedia"
                }).ToList()
        };

        return View(vm);
    }

    public async Task<IActionResult> Submission()
    {
        ConfigureShell("Mahasiswa", nameof(Submission));

        var rooms = await _roomSvc.GetAllAsync();

        var vm = new SubmissionViewModel
        {
            RoomOptions = rooms
                .Where(r => r.IsActive)
                .Select(r => new SelectListItem
                {
                    Value = r.Id.ToString(),
                    Text = $"{r.RoomName} - {r.CapacityDefault} orang"
                })
                .ToList(),

            SubmissionSteps =
            [
                new TimelineStepViewModel { Order = 1, Title = "Diajukan",     Status = "Sedang berjalan" },
            new TimelineStepViewModel { Order = 2, Title = "Diproses",     Status = "Menunggu"        },
            new TimelineStepViewModel { Order = 3, Title = "Diverifikasi", Status = "Menunggu"        },
            new TimelineStepViewModel { Order = 4, Title = "Disetujui",    Status = "Menunggu"        }
            ],

            Recommendations = rooms
                .Where(r => r.IsActive)
                .Take(3)
                .Select(r => new RoomCardViewModel
                {
                    Name = r.RoomName,
                    Location = r.Location ?? r.Building ?? "-",
                    Features = $"{r.CapacityDefault} kursi",
                    MatchScore = 0
                }).ToList()
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> CheckCollision(
        string date, string startTime, string endTime, int participantCount)
    {
        try
        {
            if (!DateOnly.TryParse(date, out var parsedDate))
                return Json(new { success = false, message = "Format tanggal tidak valid." });

            if (!TimeOnly.TryParse(startTime, out var parsedStart) ||
                !TimeOnly.TryParse(endTime, out var parsedEnd))
                return Json(new { success = false, message = "Format waktu tidak valid." });

            if (parsedEnd <= parsedStart)
                return Json(new { success = false, message = "Waktu selesai harus lebih dari waktu mulai." });

            // Cek bentrok waktu saja — tanpa filter kapasitas
            var allRooms = await _roomSvc.GetAllAsync();
            var activeRooms = allRooms.Where(r => r.IsActive).ToList();

            var busyRoomIds = await _reservationSvc.GetBusyRoomIdsAsync(parsedDate, parsedStart, parsedEnd);

            var availableCount = activeRooms.Count(r => !busyRoomIds.Contains(r.Id));
            var busyCount = activeRooms.Count(r => busyRoomIds.Contains(r.Id));
            bool hasCollision = availableCount == 0;

            return Json(new
            {
                success = true,
                hasCollision,
                availableCount,
                busyCount,
                message = hasCollision
                    ? "Semua ruang sudah terpakai pada slot waktu ini."
                    : $"{availableCount} dari {activeRooms.Count} ruang tersedia pada slot ini."
            });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    public async Task<IActionResult> History()
    {
        ConfigureShell("Mahasiswa", nameof(History));

        var userIdString = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        if (!Guid.TryParse(userIdString, out var userId))
            return RedirectToAction("Index", "Home");

        var reservations = await _reservationSvc.GetByUserAsync(userId);

        // Mapping Reservation → HistoryViewModel sesuai @model di view
        var disetujui = reservations.Count(r => r.Approvals.Any() && string.IsNullOrWhiteSpace(r.RejectionReason));
        var butuhRevisi = reservations.Count(r => !string.IsNullOrWhiteSpace(r.RejectionReason));
        var ditolak = 0; // belum ada flag khusus ditolak di model

        var vm = new HistoryViewModel
        {
            Stats =
            [
                new StatCardViewModel { Title = "Total pengajuan", Value = reservations.Count.ToString("D2"),   Subtitle = "Sejak semester ini",          Tone = "default" },
                new StatCardViewModel { Title = "Disetujui",       Value = disetujui.ToString("D2"),            Subtitle = $"Tingkat berhasil {(reservations.Count == 0 ? 0 : disetujui * 100 / reservations.Count)}%", Tone = "green"   },
                new StatCardViewModel { Title = "Butuh revisi",    Value = butuhRevisi.ToString("D2"),          Subtitle = "Lengkapi dokumen",             Tone = "yellow"  },
                new StatCardViewModel { Title = "Ditolak",         Value = ditolak.ToString("D2"),              Subtitle = "Cek keterangan detail",        Tone = "red"     }
            ],
            Items = reservations.Select(r => new HistoryItemViewModel
            {
                Activity = r.ActivityName,
                Date = r.ReservationDate.ToString("dd MMM yyyy"),
                Room = r.Room?.RoomName ?? "-",
                Status = string.IsNullOrWhiteSpace(r.RejectionReason)
                                  ? (r.Approvals.Any() ? "Disetujui" : "Diproses")
                                  : "Butuh revisi",
                Actor = r.Approvals.LastOrDefault()?.Approver?.FullName ?? "Sistem",
                Note = r.RejectionReason ?? r.Notes ?? string.Empty,
                Attachments = string.IsNullOrWhiteSpace(r.DocumentPath)
                                  ? []
                                  : [r.DocumentPath]
            }).ToList()
        };

        return View(vm);
    }

    public IActionResult Profile()
    {
        ConfigureShell("Mahasiswa", nameof(Profile));
        return View(BuildCurrentProfile(new ProfileViewModel()));
    }
}