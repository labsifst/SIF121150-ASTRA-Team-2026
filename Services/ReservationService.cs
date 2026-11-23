using Astra.Mvc.Helpers;
using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

public class ReservationService
{
    private readonly AstraDbContext _db;

    public ReservationService(AstraDbContext db) => _db = db;

    // Pengajuan yang sudah DITOLAK tidak lagi menahan ruangan.
    // Pengajuan "dikembalikan (revisi)" tetap menahan slot supaya pemohon bisa memperbaiki tanpa kehilangan jadwal.
    private IQueryable<Reservation> ActiveReservations =>
        _db.Reservations.Where(r => !r.Approvals.Any(a => a.Status == "ditolak"));

    //collision detection
    public async Task<bool> HasCollisionAsync(Guid roomId, DateOnly date, TimeOnly start, TimeOnly end, Guid? excludeId = null)
    {
        var query = ActiveReservations
            .Where(r => r.RoomId == roomId
                     && r.ReservationDate == date
                     && r.StartTime < end
                     && r.EndTime > start);

        if (excludeId.HasValue)
            query = query.Where(r => r.Id != excludeId.Value);

        return await query.AnyAsync();
    }

    public async Task<List<Guid>> GetBusyRoomIdsAsync(DateOnly date, TimeOnly start, TimeOnly end)
    {
        return await ActiveReservations
            .Where(r => r.ReservationDate == date && r.StartTime < end && r.EndTime > start)
            .Select(r => r.RoomId)
            .Distinct()
            .ToListAsync();
    }

    // RoomId yang dipakai untuk JAM PEMBELAJARAN (schedules.status = 'kuliah')
    public async Task<List<Guid>> GetLectureRoomIdsAsync(DateOnly date, TimeOnly start, TimeOnly end)
    {
        return await _db.Database.SqlQuery<Guid>(
            $@"SELECT DISTINCT room_id AS ""Value""
               FROM public.schedules
               WHERE slot_date = {date}
                 AND status = 'kuliah'
                 AND start_time < {end}
                 AND end_time > {start}")
            .ToListAsync();
    }

    public async Task<RoomBlockInfo> GetBlockedRoomsAsync(DateOnly date, TimeOnly start, TimeOnly end)
    {
        var busy = await GetBusyRoomIdsAsync(date, start, end);
        var lecture = await GetLectureRoomIdsAsync(date, start, end);
        return new RoomBlockInfo(busy.ToHashSet(), lecture.ToHashSet());
    }

    public async Task<List<LectureSlotRow>> GetLectureSlotsAsync(Guid roomId, DateOnly fromDate, DateOnly toDate)
    {
        return await _db.Database.SqlQuery<LectureSlotRow>(
            $@"SELECT slot_date  AS ""SlotDate"",
                      start_time AS ""StartTime"",
                      end_time   AS ""EndTime"",
                      label      AS ""Label""
               FROM public.schedules
               WHERE room_id = {roomId}
                 AND status = 'kuliah'
                 AND slot_date >= {fromDate}
                 AND slot_date <= {toDate}
               ORDER BY slot_date, start_time")
            .ToListAsync();
    }

    // Approved = jumlah disetujui, Decided = disetujui + ditolak
    public async Task<Dictionary<Guid, (int Approved, int Decided)>> GetRoomApprovalStatsAsync()
    {
        var rows = await _db.Approvals
            .Where(a => a.Status == "disetujui" || a.Status == "ditolak")
            .GroupBy(a => a.Reservation.RoomId)
            .Select(g => new
            {
                RoomId = g.Key,
                Approved = g.Count(a => a.Status == "disetujui"),
                Decided = g.Count()
            })
            .ToListAsync();

        return rows.ToDictionary(x => x.RoomId, x => (x.Approved, x.Decided));
    }

    public async Task<List<Reservation>> GetReservationsForDateAsync(DateOnly date, Guid? roomId = null)
    {
        var query = ActiveReservations
            .Include(r => r.Room)
            .Where(r => r.ReservationDate == date);

        if (roomId.HasValue)
            query = query.Where(r => r.RoomId == roomId.Value);

        return await query
            .OrderBy(r => r.StartTime)
            .ThenBy(r => r.EndTime)
            .ToListAsync();
    }

    public async Task<List<Room>> GetAlternativeRoomsAsync(DateOnly date, TimeOnly start, TimeOnly end, int participantCount)
    {
        var busyRoomIds = await GetBusyRoomIdsAsync(date, start, end);

        return await _db.Rooms
            .Where(r => r.IsActive && !busyRoomIds.Contains(r.Id) && r.CapacityMax >= participantCount)
            .OrderBy(r => r.CapacityDefault)
            .Take(3)
            .ToListAsync();
    }

    public async Task<List<(Room Room, double Score)>> RecommendRoomsAsync(
        DateOnly date, TimeOnly start, TimeOnly end, int participantCount)
    {
        var activeRooms = await _db.Rooms
            .Where(r => r.IsActive && r.CapacityMax >= participantCount)
            .ToListAsync();

        if (!activeRooms.Any()) return [];

        var busyRoomIds = await GetBusyRoomIdsAsync(date, start, end);

        var maxCap = (double)activeRooms.Max(r => r.CapacityMax);

        var scores = activeRooms.Select(r =>
        {
            double capRaw = participantCount > 0
                ? 1.0 - Math.Abs(r.CapacityDefault - participantCount) / maxCap
                : r.CapacityDefault / maxCap;
            capRaw = Math.Max(0, capRaw);

            double availRaw = busyRoomIds.Contains(r.Id) ? 0.0 : 1.0;
            double facRaw = r.RequiresLabPermit ? 0.6 : 1.0;

            double score = (capRaw * 0.40) + (availRaw * 0.35) + (facRaw * 0.25);
            return (Room: r, Score: Math.Round(score * 100, 2));
        })
        .OrderByDescending(x => x.Score)
        .Take(3)
        .ToList();

        return scores;
    }

    //crud
    public async Task<List<Reservation>> GetByUserAsync(Guid userId) =>
        await _db.Reservations
            .Include(r => r.Room)
            .Include(r => r.Approvals)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

    public async Task<Reservation?> GetByIdAsync(Guid id) =>
        await _db.Reservations
            .Include(r => r.Room)
            .Include(r => r.User)
            .Include(r => r.Approvals).ThenInclude(a => a.Approver)
            .FirstOrDefaultAsync(r => r.Id == id);

    // Antrean verifikasi Staf Akademik: status terkini "diajukan" (atau belum punya riwayat).
    // Pengajuan "dikembalikan (revisi)" TIDAK masuk antrean sampai pemohon mengajukan ulang.
    // Urutan: prioritas (tanggal kegiatan + jenis pemohon), lihat PriorityPolicy.
    public async Task<List<Reservation>> GetPendingAsync()
    {
        var list = await _db.Reservations
            .Include(r => r.Room)
            .Include(r => r.User).ThenInclude(u => u.Role)
            .Include(r => r.Approvals)
            .Where(r =>
                !r.Approvals.Any() ||
                r.Approvals
                    .OrderByDescending(a => a.ActionDate)
                    .First().Status == "diajukan")
            .ToListAsync();

        return PriorityPolicy.Sort(list);
    }

    public async Task<List<Reservation>> GetAllAsync()
    {
        return await _db.Reservations
            .Include(r => r.Room)
            .Include(r => r.User).ThenInclude(u => u.Role)
            .Include(r => r.Approvals)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
    }

    public async Task<Reservation> SubmitAsync(Reservation reservation)
    {
        reservation.Id = Guid.NewGuid();
        reservation.CreatedAt = DateTime.UtcNow;
        reservation.UpdatedAt = DateTime.UtcNow;
        _db.Reservations.Add(reservation);

        _db.Schedules.Add(new Schedule
        {
            Id = Guid.NewGuid(),
            RoomId = reservation.RoomId,
            SlotDate = reservation.ReservationDate,
            StartTime = reservation.StartTime,
            EndTime = reservation.EndTime,
            Label = reservation.ActivityName,
            ReservationId = reservation.Id,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return reservation;
    }

    public async Task<bool> CancelAsync(Guid id)
    {
        var r = await _db.Reservations.FindAsync(id);
        if (r is null) return false;
        r.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return true;
    }

    // ===================== JADWAL KULIAH (dikelola Staf Akademik) =====================

    // Menambah jadwal kuliah mingguan (1 hari dalam seminggu) untuk rentang tanggal tertentu.
    // isoWeekday: 1=Senin ... 7=Minggu. Jadwal yang sama tidak diduplikasi.
    public async Task<int> AddWeeklyLectureAsync(
        Guid roomId, int isoWeekday, TimeOnly start, TimeOnly end,
        DateOnly fromDate, DateOnly toDate, string? label)
    {
        return await _db.Database.ExecuteSqlAsync(
            $@"INSERT INTO public.schedules (room_id, slot_date, start_time, end_time, status, label)
               SELECT {roomId}, d::date, {start}, {end}, 'kuliah'::slot_status, {label}
               FROM generate_series({fromDate}::timestamp, {toDate}::timestamp, INTERVAL '1 day') AS d
               WHERE EXTRACT(ISODOW FROM d) = {isoWeekday}
                 AND NOT EXISTS (
                     SELECT 1 FROM public.schedules s
                     WHERE s.room_id = {roomId}
                       AND s.slot_date = d::date
                       AND s.status = 'kuliah'
                       AND s.start_time = {start}
                       AND s.end_time = {end})");
    }

    // Ringkasan jadwal kuliah: dikelompokkan per ruang + hari + jam
    public async Task<List<LectureGroupRow>> GetLectureGroupsAsync()
    {
        return await _db.Database.SqlQuery<LectureGroupRow>(
            $@"SELECT s.room_id                          AS ""RoomId"",
                      r.room_name                        AS ""RoomName"",
                      EXTRACT(ISODOW FROM s.slot_date)::int AS ""Weekday"",
                      s.start_time                       AS ""StartTime"",
                      s.end_time                         AS ""EndTime"",
                      MIN(s.slot_date)                   AS ""FromDate"",
                      MAX(s.slot_date)                   AS ""ToDate"",
                      COUNT(*)::int                      AS ""Total"",
                      MAX(s.label)                       AS ""Label""
               FROM public.schedules s
               JOIN public.rooms r ON r.id = s.room_id
               WHERE s.status = 'kuliah'
               GROUP BY s.room_id, r.room_name, EXTRACT(ISODOW FROM s.slot_date), s.start_time, s.end_time
               ORDER BY 2, 3, 4")
            .ToListAsync();
    }

    public async Task<int> DeleteLectureGroupAsync(Guid roomId, int isoWeekday, TimeOnly start, TimeOnly end)
    {
        return await _db.Database.ExecuteSqlAsync(
            $@"DELETE FROM public.schedules
               WHERE room_id = {roomId}
                 AND status = 'kuliah'
                 AND EXTRACT(ISODOW FROM slot_date) = {isoWeekday}
                 AND start_time = {start}
                 AND end_time = {end}");
    }

}

/// <summary>Ruangan yang tidak boleh dipilih pada satu slot waktu.</summary>
public sealed record RoomBlockInfo(HashSet<Guid> Busy, HashSet<Guid> Lecture)
{
    public bool IsBlocked(Guid roomId) => Busy.Contains(roomId) || Lecture.Contains(roomId);
}

/// <summary>Satu baris jadwal kuliah (schedules.status = 'kuliah').</summary>
public sealed class LectureSlotRow
{
    public DateOnly SlotDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string? Label { get; set; }
}

/// <summary>Satu kelompok jadwal kuliah mingguan (ruang + hari + jam).</summary>
public sealed class LectureGroupRow
{
    public Guid RoomId { get; set; }
    public string RoomName { get; set; } = string.Empty;
    public int Weekday { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public int Total { get; set; }
    public string? Label { get; set; }
}