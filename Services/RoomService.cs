using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

public class RoomService
{
    private readonly AstraDbContext _db;

    public RoomService(AstraDbContext db) => _db = db;

    public async Task<List<Room>> GetAllAsync() =>
        await _db.Rooms.OrderBy(r => r.RoomName).ToListAsync();

    public async Task<Room?> GetByIdAsync(Guid id) =>
        await _db.Rooms.FindAsync(id);

    public async Task<Room> CreateAsync(Room room)
    {
        room.Id = Guid.NewGuid();
        room.CreatedAt = DateTime.UtcNow;
        room.UpdatedAt = DateTime.UtcNow;
        _db.Rooms.Add(room);
        await _db.SaveChangesAsync();
        return room;
    }

    public async Task<Room?> UpdateAsync(Guid id, Room updated)
    {
        var room = await _db.Rooms.FindAsync(id);
        if (room is null) return null;

        room.RoomName = updated.RoomName;
        room.RoomCode = updated.RoomCode;
        room.Floor = updated.Floor;
        room.Building = updated.Building;
        room.Location = updated.Location;
        room.CapacityMin = updated.CapacityMin;
        room.CapacityDefault = updated.CapacityDefault;
        room.CapacityMax = updated.CapacityMax;
        room.Description = updated.Description;
        room.Notes = updated.Notes;
        room.RequiresLabPermit = updated.RequiresLabPermit;
        room.ImageUrls = updated.ImageUrls;
        room.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return room;
    }

    public async Task<bool> SetActiveAsync(Guid id, bool isActive)
    {
        var room = await _db.Rooms.FindAsync(id);
        if (room is null) return false;
        room.IsActive = isActive;
        room.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return true;
    }
}