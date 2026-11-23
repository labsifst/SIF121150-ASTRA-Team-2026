using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;
using Astra.Mvc.ViewModels.Wadek;
using ASTRA.Models;
using ASTRA.Services;

namespace Astra.Mvc.Helpers;

/// <summary>
/// Membangun data halaman dashboard + persetujuan untuk Wakil Dekan 3 dan Bagian Umum
/// supaya kedua peran memakai logika yang sama (daftar, prioritas, dokumen, status).
/// </summary>
public static class ApprovalWorkspaceBuilder
{
    public static List<ApprovalQueueItemViewModel> BuildQueue(
        IEnumerable<Reservation> pending, Guid? selectedId = null)
    {
        var today = PriorityPolicy.TodayWib();
        return pending.Select(r =>
        {
            var p = PriorityPolicy.Evaluate(r, today);
            var status = ReservationStatus.Current(r);
            return new ApprovalQueueItemViewModel
            {
                ReservationId = r.Id,
                Applicant = r.User?.FullName ?? "-",
                Activity = r.ActivityName,
                Unit = RequesterPolicy.UnitName(r),
                Room = r.Room?.RoomName ?? "Belum ditentukan",
                Status = ReservationStatus.Label(status),
                StatusBadge = ReservationStatus.Badge(status),
                EventDate = r.ReservationDate.ToString("dd MMM yyyy"),
                Time = $"{r.StartTime:HH\\:mm} - {r.EndTime:HH\\:mm}",
                Priority = p.Level,
                PriorityBadge = p.Badge,
                PriorityReason = p.Reason,
                IsSelected = selectedId.HasValue && selectedId.Value == r.Id
            };
        }).ToList();
    }

    public static List<ApprovalHistoryItemViewModel> BuildHistory(IEnumerable<Reservation> decided) =>
        decided.Select(r =>
        {
            var status = ReservationStatus.Current(r);
            var last = r.Approvals.OrderByDescending(a => a.ActionDate).First();
            return new ApprovalHistoryItemViewModel
            {
                Applicant = r.User?.FullName ?? "-",
                Activity = r.ActivityName,
                Room = r.Room?.RoomName ?? "-",
                Unit = RequesterPolicy.UnitName(r),
                TimeRange = $"{r.StartTime:HH\\:mm} - {r.EndTime:HH\\:mm}",
                Status = ReservationStatus.Label(status),
                StatusBadge = ReservationStatus.Badge(status),
                Note = ReservationStatus.LatestNote(r),
                Date = WibDateTimeHelper.Format(last.ActionDate)
            };
        }).ToList();

    public static async Task<ApprovalViewModel> BuildDetailAsync(
        Reservation? first,
        List<Reservation> pending,
        ReservationService reservationSvc,
        ApprovalTrack track,
        string area)
    {
        var vm = new ApprovalViewModel
        {
            Area = area,
            ApproverLabel = RequesterPolicy.TrackLabel(track),
            Queue = BuildQueue(pending, first?.Id)
        };

        if (first is null) return vm;

        // Pemeriksaan jadwal: bentrok jam kuliah & bentrok dengan peminjaman lain
        var lectureRoomIds = await reservationSvc.GetLectureRoomIdsAsync(
            first.ReservationDate, first.StartTime, first.EndTime);
        var lectureConflict = lectureRoomIds.Contains(first.RoomId);

        var bookingClash = await reservationSvc.HasCollisionAsync(
            first.RoomId, first.ReservationDate, first.StartTime, first.EndTime, first.Id);

        var room = first.Room;
        var priority = PriorityPolicy.Evaluate(first);
        var status = ReservationStatus.Current(first);
        var kind = RequesterPolicy.KindOf(first);

        var docs = new[]
        {
            (Label: "Surat peminjaman", Path: first.DocumentPath),
            (Label: "Proposal / TOR",   Path: first.ProposalPath),
            (Label: "Tanda tangan",     Path: first.SignaturePath)
        }
        .Where(d => !string.IsNullOrWhiteSpace(d.Path))
        .ToList();

        vm.ReservationId = first.Id.ToString();
        vm.Activity = first.ActivityName;
        vm.Applicant = first.User?.FullName ?? "-";
        vm.Unit = RequesterPolicy.UnitName(first);
        vm.RequesterType = RequesterPolicy.KindLabel(kind);
        vm.EventDate = first.ReservationDate.ToString("dd MMMM yyyy");
        vm.TimeRange = $"{first.StartTime:HH\\:mm} - {first.EndTime:HH\\:mm}";
        vm.Participants = first.ParticipantCount;
        vm.ProposedRoom = room?.RoomName ?? "-";
        vm.RoomCapacityText = room is null
            ? string.Empty
            : $"Kapasitas {room.CapacityDefault} orang (maks. {room.CapacityMax})";
        vm.RoomFacilities = room is null ? [] : RoomFacilityHelper.GetFacilities(room);
        vm.MatchScore = (int)(first.SawScore ?? 0);
        vm.Conflicts = (lectureConflict ? 1 : 0) + (bookingClash ? 1 : 0);
        vm.DocumentStatus = docs.Count > 0 ? "Lengkap" : "Belum ada berkas";
        vm.StatusLabel = ReservationStatus.Label(status);
        vm.StatusBadge = ReservationStatus.Badge(status);
        vm.PriorityLevel = priority.Level;
        vm.PriorityBadge = priority.Badge;
        vm.PriorityReason = priority.Reason;
        vm.VerifierNote = first.Approvals
            .Where(a => ReservationStatus.Normalize(a.Status) == ReservationStatus.Diverifikasi)
            .OrderByDescending(a => a.ActionDate)
            .Select(a => a.Notes)
            .FirstOrDefault() ?? string.Empty;

        vm.Documents = docs.Select(d => d.Path!).ToList();
        vm.DocumentItems = docs.Select(d => new ApprovalDocumentViewModel
        {
            Label = d.Label,
            Url = d.Path!,
            IsImage = IsImage(d.Path!)
        }).ToList();

        vm.Considerations =
        [
            new() { Label = "Kegiatan akademik resmi",       Value = kind == RequesterKind.Prodi ? "Ya" : "Perlu ditinjau" },
            new() { Label = "Kapasitas sesuai kebutuhan",    Value = room is not null && room.CapacityMax >= first.ParticipantCount ? "Ya" : "Tidak" },
            new() { Label = "Dokumen terunggah",             Value = docs.Count > 0 ? "Ya" : "Tidak" },
            new() { Label = "Bebas dari jam kuliah",         Value = lectureConflict ? "Tidak" : "Ya" },
            new() { Label = "Bebas bentrok peminjaman lain", Value = bookingClash ? "Tidak" : "Ya" }
        ];

        vm.Steps =
        [
            new TimelineStepViewModel { Order = 1, Title = ReservationStatus.Label(ReservationStatus.Diajukan),     Status = "Selesai" },
            new TimelineStepViewModel { Order = 2, Title = ReservationStatus.Label(ReservationStatus.Diverifikasi), Status = "Selesai" },
            new TimelineStepViewModel { Order = 3, Title = ReservationStatus.Label(ReservationStatus.Disetujui),    Status = "Sedang berjalan" }
        ];

        return vm;
    }

    private static bool IsImage(string path)
    {
        var p = path.ToLowerInvariant();
        return p.EndsWith(".jpg") || p.EndsWith(".jpeg") || p.EndsWith(".png");
    }
}
