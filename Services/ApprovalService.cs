using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

public class ApprovalService
{
    private readonly AstraDbContext _db;

    public ApprovalService(AstraDbContext db) => _db = db;

    public async Task<List<Reservation>> GetPendingVerificationAsync() =>
        await _db.Reservations
            .Include(r => r.Room)
            .Include(r => r.User)
            .OrderBy(r => r.CreatedAt)
            .ToListAsync();

    public async Task<List<Approval>> GetByReservationAsync(Guid reservationId) =>
        await _db.Approvals
            .Include(a => a.Approver)
            .Where(a => a.ReservationId == reservationId)
            .OrderBy(a => a.ActionDate)
            .ToListAsync();

    //verif dokumen
    public async Task<bool> VerifyAsync(Guid reservationId, Guid approverId, string? notes)
    {
        var reservation = await _db.Reservations.FindAsync(reservationId);
        if (reservation is null) return false;

        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Notes = notes,
            ActionDate = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return true;
    }

    //return untuk revisi
    public async Task<bool> RequestRevisionAsync(Guid reservationId, Guid approverId, string notes)
    {
        var reservation = await _db.Reservations.FindAsync(reservationId);
        if (reservation is null) return false;

        reservation.RejectionReason = notes;
        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Notes = notes,
            ActionDate = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return true;
    }

    //wadek 3 menyetujui pengajuan
    public async Task<bool> ApproveAsync(Guid reservationId, Guid approverId, string? notes)
    {
        var reservation = await _db.Reservations.FindAsync(reservationId);
        if (reservation is null) return false;

        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Notes = notes,
            ActionDate = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return true;
    }

    //wadek 3 menolak pengajuan
    public async Task<bool> RejectAsync(Guid reservationId, Guid approverId, string reason)
    {
        var reservation = await _db.Reservations.FindAsync(reservationId);
        if (reservation is null) return false;

        reservation.RejectionReason = reason;
        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Notes = reason,
            ActionDate = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return true;
    }
}