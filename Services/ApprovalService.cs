using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

public class ApprovalService
{
    private readonly AstraDbContext _db;
    private readonly EmailService _emailService;

    public ApprovalService(
        AstraDbContext db,
        EmailService emailService)
    {
        _db = db;
        _emailService = emailService;
    }

    public async Task<List<Reservation>> GetPendingVerificationAsync()
    {
        return await _db.Reservations
            .Include(r => r.User)
            .Include(r => r.Room)
            .Include(r => r.Approvals)
            .Where(r =>
                r.Approvals.Any(a => a.Status == "diverifikasi")
                &&
                !r.Approvals.Any(a => a.Status == "disetujui")
                &&
                !r.Approvals.Any(a => a.Status == "ditolak")
            )
            .ToListAsync();
    }

    public async Task<List<Approval>> GetByReservationAsync(Guid reservationId) =>
        await _db.Approvals
            .Include(a => a.Approver)
            .Where(a => a.ReservationId == reservationId)
            .OrderBy(a => a.ActionDate)
            .ToListAsync();

    public async Task<bool> VerifyAsync(Guid reservationId, Guid approverId, string? notes)
    {
        var reservation = await _db.Reservations
            .Include(r => r.User)
            .Include(r => r.Room)
            .FirstOrDefaultAsync(r => r.Id == reservationId);

        if (reservation is null)
            return false;

        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Status = "diverifikasi",
            Notes = notes,
            ActionDate = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        return true;
    }

    //return untuk revisi
    public async Task<bool> RequestRevisionAsync(Guid reservationId, Guid approverId, string notes)
    {
        var reservation = await _db.Reservations
            .Include(r => r.User)
            .Include(r => r.Room)
            .FirstOrDefaultAsync(r => r.Id == reservationId);
        if (reservation is null) return false;

        reservation.RejectionReason = notes;
        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Status = "diajukan",
            Notes = notes,
            ActionDate = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        if (!string.IsNullOrWhiteSpace(reservation.User?.Email))
        {
            var subject =
                "Perbaikan Dokumen Pengajuan Ruangan";

            var body = $@"
        Halo {reservation.User.FullName},

        Pengajuan peminjaman ruangan Anda perlu diperbaiki sebelum dapat diteruskan ke Wakil Dekan 3.

        Detail kegiatan:

        Nama Kegiatan : {reservation.ActivityName}

        Catatan Staff Akademik:

        {notes}

        Silakan memperbaiki dokumen sesuai catatan di atas dan mengajukan kembali melalui sistem ASTRA.

        Terima kasih.

        Sistem ASTRA
        ";

            await _emailService.SendAsync(
                reservation.User.Email,
                subject,
                body);
        }
        return true;
    }

    //wadek 3 menyetujui pengajuan
    public async Task<bool> ApproveAsync(Guid reservationId, Guid approverId, string? notes)
    {
        Console.WriteLine(approverId);
        var reservation = await _db.Reservations
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == reservationId);
        if (reservation is null) return false;

        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Status = "disetujui",
            Notes = notes,
            ActionDate = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        _ = Task.Run(async () =>
        {
            try
            {
                Console.WriteLine($"Mengirim email ke {reservation.User?.Email}");

                await _emailService.SendAsync(
                    reservation.User!.Email,
                    "Pengajuan Peminjaman Ruangan Disetujui",
                    $@"Halo {reservation.User.FullName},

        Pengajuan peminjaman ruangan untuk kegiatan
        {reservation.ActivityName}

        telah DISETUJUI oleh Wakil Dekan 3.

        Silakan melihat detail pengajuan pada sistem ASTRA.

        Terima kasih."
                );

                Console.WriteLine("Email berhasil dikirim");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Gagal kirim email: {ex.Message}");
            }
        });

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
            Status = "ditolak",
            Notes = reason,
            ActionDate = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return true;
    }
}