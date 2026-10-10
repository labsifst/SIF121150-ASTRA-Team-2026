using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

public class ApprovalService
{
    private readonly AstraDbContext _db;
    private readonly EmailService _emailService;
    private readonly PdfService _pdfService;

    public ApprovalService(
        AstraDbContext db,
        EmailService emailService,
        PdfService pdfService)
    {
        _db = db;
        _emailService = emailService;
        _pdfService = pdfService;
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
            .Include(r => r.Room)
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

        var bulan = DateTime.Now.Month.ToString("D2");
        var tahun = DateTime.Now.Year;                

        var lastReservation = await _db.Reservations
            .Where(r => r.NodinNumber != null && r.NodinNumber.Contains($"/{bulan}/{tahun}"))
            .OrderByDescending(r => r.NodinNumber)
            .FirstOrDefaultAsync();

        int urutanBaru = 3400; 
        if (lastReservation != null && !string.IsNullOrEmpty(lastReservation.NodinNumber))
        {
            var parts = lastReservation.NodinNumber.Split('/');
            if (parts.Length > 0)
            {
                var angkaString = parts[0].Replace("B-", "");
                if (int.TryParse(angkaString, out int urutanLama))
                {
                    urutanBaru = urutanLama + 1; 
                }
            }
        }

        var newNodinNumber = $"B-{urutanBaru}/Un.07/07/D/PP.00.9/{bulan}/{tahun}";

        reservation.NodinNumber = newNodinNumber;

        reservation.NodinPath = _pdfService.GenerateNodinPdf(reservation, newNodinNumber);

        reservation.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(); 

        _ = Task.Run(async () =>
        {
            try
            {
                await _emailService.SendAsync(
                    reservation.User!.Email,
                    "Pengajuan Peminjaman Ruangan Disetujui",
                    $@"Halo {reservation.User.FullName},

        Pengajuan peminjaman ruangan untuk kegiatan {reservation.ActivityName} telah DISETUJUI oleh Wakil Dekan 3.

        Nota Dinas untuk kegiatan Anda telah diterbitkan dengan Nomor: {newNodinNumber}.
        Silakan login ke sistem ASTRA dan buka menu 'Riwayat' untuk mengunduh Nota Dinas (PDF) tersebut.

        Terima kasih."
                );
            }
            catch (Exception ex) { Console.WriteLine(ex.Message); }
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