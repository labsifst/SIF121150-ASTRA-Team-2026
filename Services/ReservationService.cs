using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

public class ReservationService
{
    private readonly AstraDbContext _db;

    public ReservationService(AstraDbContext db) => _db = db;

    //collision detection
    public async Task<bool> HasCollisionAsync(Guid roomId, DateOnly date, TimeOnly start, TimeOnly end, Guid? excludeId = null)
    {
        var query = _db.Reservations
            .Where(r => r.RoomId == roomId
                     && r.ReservationDate == date
                     && r.StartTime < end
                     && r.EndTime > start);

        if (excludeId.HasValue)
            query = query.Where(r => r.Id != excludeId.Value);

        return await query.AnyAsync();
    }

    // Kembalikan daftar RoomId yang sudah terpakai pada slot waktu tertentu
    public async Task<List<Guid>> GetBusyRoomIdsAsync(DateOnly date, TimeOnly start, TimeOnly end)
    {
        return await _db.Reservations
            .Where(r => r.ReservationDate == date && r.StartTime < end && r.EndTime > start)
            .Select(r => r.RoomId)
            .Distinct()
            .ToListAsync();
    }

    public async Task<List<Reservation>> GetReservationsForDateAsync(DateOnly date, Guid? roomId = null)
    {
        var query = _db.Reservations
            .Include(r => r.Room)
            .Where(r => r.ReservationDate == date);

        if (roomId.HasValue)
            query = query.Where(r => r.RoomId == roomId.Value);

        return await query
            .OrderBy(r => r.StartTime)
            .ThenBy(r => r.EndTime)
            .ToListAsync();
    }

    // return slot/ruang alternatif
    public async Task<List<Room>> GetAlternativeRoomsAsync(DateOnly date, TimeOnly start, TimeOnly end, int participantCount)
    {
        var busyRoomIds = await _db.Reservations
            .Where(r => r.ReservationDate == date && r.StartTime < end && r.EndTime > start)
            .Select(r => r.RoomId)
            .Distinct()
            .ToListAsync();

        return await _db.Rooms
            .Where(r => r.IsActive && !busyRoomIds.Contains(r.Id) && r.CapacityMax >= participantCount)
            .OrderBy(r => r.CapacityDefault)
            .Take(3)
            .ToListAsync();
    }

    //saw recom
    //C1 (kapasitas) W=0.4, C2 (ketersediaan) W=0.35, C3 (fasilitas) W=0.25
    public async Task<List<(Room Room, double Score)>> RecommendRoomsAsync(
        DateOnly date, TimeOnly start, TimeOnly end, int participantCount)
    {
        var activeRooms = await _db.Rooms
            .Where(r => r.IsActive && r.CapacityMax >= participantCount)
            .ToListAsync();

        if (!activeRooms.Any()) return [];

        var busyRoomIds = await _db.Reservations
            .Where(r => r.ReservationDate == date && r.StartTime < end && r.EndTime > start)
            .Select(r => r.RoomId)
            .Distinct()
            .ToListAsync();

        //raw valuse
        var maxCap = (double)activeRooms.Max(r => r.CapacityMax);

        var scores = activeRooms.Select(r =>
        {
            double capRaw = participantCount > 0
                ? 1.0 - Math.Abs(r.CapacityDefault - participantCount) / maxCap
                : r.CapacityDefault / maxCap;
            capRaw = Math.Max(0, capRaw);

            //1 = tidak bentrok, 0 = bentrok
            double availRaw = busyRoomIds.Contains(r.Id) ? 0.0 : 1.0;

            double facRaw = r.RequiresLabPermit ? 0.6 : 1.0;

            //normalisasi weight score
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

    public async Task<List<Reservation>> GetPendingAsync()
    {
        return await _db.Reservations
            .Include(r => r.Room)
            .Include(r => r.User)
            .Include(r => r.Approvals)
            .Where(r =>
                !r.Approvals.Any() ||
                r.Approvals
                    .OrderByDescending(a => a.ActionDate)
                    .First().Status == "diajukan")
            .OrderBy(r => r.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<Reservation>> GetAllAsync()
    {
        return await _db.Reservations
            .Include(r => r.Room)
            .Include(r => r.User)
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
}