using Astra.Mvc.Controllers;
using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;
using ASTRA.Services;
using ASTRA.Models;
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
        string date,
        string startTime,
        string endTime,
        int participantCount,
        string? selectedRoomId)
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

            var allRooms = await _roomSvc.GetAllAsync();
            var activeRooms = allRooms.Where(r => r.IsActive).ToList();

            if (activeRooms.Count == 0)
            {
                return Json(new
                {
                    success = false,
                    message = "Belum ada ruangan aktif yang bisa direkomendasikan."
                });
            }

            var busyRoomIds = await _reservationSvc.GetBusyRoomIdsAsync(parsedDate, parsedStart, parsedEnd);
            var availableCount = activeRooms.Count(r => !busyRoomIds.Contains(r.Id));
            var busyCount = activeRooms.Count - availableCount;

            Room? selectedRoom = null;
            Guid selectedGuid;
            if (!string.IsNullOrWhiteSpace(selectedRoomId) &&
                Guid.TryParse(selectedRoomId, out selectedGuid))
            {
                selectedRoom = activeRooms.FirstOrDefault(r => r.Id == selectedGuid)
                    ?? await _roomSvc.GetByIdAsync(selectedGuid);
            }

            var selectedRoomReservations = selectedRoom is null
                ? new List<Reservation>()
                : await _reservationSvc.GetReservationsForDateAsync(parsedDate, selectedRoom.Id);

            var predictionRequest = new RoomCheckPredictionRequest
            {
                EventDate = parsedDate.ToString("yyyy-MM-dd"),
                StartTime = parsedStart.ToString("HH:mm"),
                EndTime = parsedEnd.ToString("HH:mm"),
                Participants = participantCount,
                SelectedRoomName = selectedRoom?.RoomName,
                ExistingSchedules = selectedRoomReservations
                    .Select(r => new ModelScheduleItem
                    {
                        RoomName = r.Room?.RoomName ?? selectedRoom?.RoomName,
                        StartTime = r.StartTime.ToString("HH:mm"),
                        EndTime = r.EndTime.ToString("HH:mm")
                    })
                    .ToList(),
                CandidateRooms = activeRooms
                    .Select(r => new ModelCandidateRoom
                    {
                        RoomId = r.Id.ToString(),
                        RoomName = r.RoomName,
                        CapacityDefault = r.CapacityDefault,
                        CapacityMax = r.CapacityMax,
                        RequiresLabPermit = r.RequiresLabPermit,
                        IsAvailable = !busyRoomIds.Contains(r.Id),
                        IsActive = r.IsActive
                    })
                    .ToList()
            };

            var modelResult = await _modelPredictionSvc.PredictRoomCheckAsync(
                predictionRequest,
                HttpContext.RequestAborted);

            Console.WriteLine($"Model success: {modelResult.Success}");
            Console.WriteLine($"SAW count: {modelResult.Saw?.Recommendations?.Count ?? 0}");
            Console.WriteLine($"SAW message: {modelResult.Saw?.Message}");

            var selectedRoomBusy = selectedRoom is not null && busyRoomIds.Contains(selectedRoom.Id);
            var hasCollision = selectedRoom is not null
                ? (selectedRoomBusy || modelResult.Collision.HasCollision)
                : availableCount == 0;

            string message;
            if (selectedRoom is not null)
            {
                message = hasCollision
                    ? $"Ruang {selectedRoom.RoomName} bentrok pada slot {parsedStart:HH:mm}-{parsedEnd:HH:mm}. Sistem menampilkan alternatif dari model SAW."
                    : $"Ruang {selectedRoom.RoomName} masih tersedia pada slot {parsedStart:HH:mm}-{parsedEnd:HH:mm}.";
            }
            else
            {
                message = hasCollision
                    ? "Semua ruang sudah terpakai pada slot waktu ini."
                    : $"{availableCount} dari {activeRooms.Count} ruang tersedia pada slot ini.";
            }

            List<object> sawRecommendations;

            if (modelResult.Success && modelResult.Saw.Recommendations.Count > 0)
            {
                sawRecommendations = modelResult.Saw.Recommendations
                    .Select(x => (object)new
                    {
                        roomName = x.RoomName,
                        canonicalRoomName = x.CanonicalRoomName,
                        finalScore = x.FinalScore,
                        availabilityScore = x.AvailabilityScore,
                        capacityScore = x.CapacityScore,
                        feasibilityScore = x.FeasibilityScore,
                        acceptanceRate = x.AcceptanceRate,
                        isAvailable = x.IsAvailable,
                        operatingHoursValid = x.OperatingHoursValid,
                        requiresLabPermit = x.RequiresLabPermit
                    })
                    .ToList();
            }
            else
            {
                sawRecommendations = (await _reservationSvc.RecommendRoomsAsync(
                        parsedDate,
                        parsedStart,
                        parsedEnd,
                        participantCount))
                    .Where(x => selectedRoom is null || x.Room.Id != selectedRoom.Id)
                    .Take(3)
                    .Select(x => (object)new
                    {
                        roomName = x.Room.RoomName,
                        canonicalRoomName = x.Room.RoomName,
                        finalScore = x.Score,
                        availabilityScore = busyRoomIds.Contains(x.Room.Id) ? 0 : 1,
                        capacityScore = x.Room.CapacityMax == 0 || participantCount <= 0
                            ? 1
                            : Math.Min(1d, participantCount / (double)x.Room.CapacityMax),
                        feasibilityScore = x.Room.RequiresLabPermit ? 0.6 : 1.0,
                        acceptanceRate = 0,
                        isAvailable = !busyRoomIds.Contains(x.Room.Id),
                        operatingHoursValid = true,
                        requiresLabPermit = x.Room.RequiresLabPermit
                    })
                    .ToList();
            }

            var sawMessage = sawRecommendations.Count == 0
                ? "Belum ada rekomendasi SAW yang bisa ditampilkan."
                : "Top rekomendasi SAW sudah diperbarui berdasarkan tanggal, jam, dan jumlah peserta.";

            var modelMessage = selectedRoom is null
                ? "Pilih ruangan agar model collision mengecek bentrok spesifik. Ketersediaan umum dan rekomendasi SAW sudah dihitung."
                : modelResult.Collision.Message;

            return Json(new
            {
                success = true,
                hasCollision,
                availableCount,
                busyCount,
                selectedRoomName = selectedRoom?.RoomName,
                message,
                debug = new
                {
                    modelSuccess = modelResult.Success,
                    sawApiCount = modelResult.Saw?.Recommendations?.Count ?? 0,
                    sawApiMessage = modelResult.Saw?.Message,
                    fallbackCount = sawRecommendations.Count
                },
                collisionModel = new
                {
                    success = modelResult.Success,
                    probability = modelResult.Collision.MaxProbability,
                    checkedScheduleCount = modelResult.Collision.CheckedScheduleCount,
                    conflictRoomName = modelResult.Collision.ConflictRoomName,
                    conflictStartTime = modelResult.Collision.ConflictStartTime,
                    conflictEndTime = modelResult.Collision.ConflictEndTime,
                    message = modelResult.Collision.Message
                },
                sawRecommendations,
                sawMessage,
                modelMessage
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

    [HttpPost]
    public async Task<IActionResult> SubmitReservation(
    Guid roomId,
    string activityName,
    string? organization,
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
                    message = $"Ruang {room.RoomName} sedang bentrok pada slot tersebut."
                });
            }

            var reservation = new Reservation
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RoomId = roomId,
                Organization = organization,
                ActivityName = activityName,
                ParticipantCount = participantCount,
                ReservationDate = parsedDate,
                StartTime = parsedStart,
                EndTime = parsedEnd,
                Notes = null,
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
}