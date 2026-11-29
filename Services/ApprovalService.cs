using Astra.Mvc.Helpers;
using Astra.Mvc.Controllers;
using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

/// <summary>Hasil sebuah aksi persetujuan (berhasil / gagal beserta alasannya).</summary>
public sealed record ApprovalResult(bool Ok, string? Error = null)
{
    public static ApprovalResult Success() => new(true);
    public static ApprovalResult Fail(string error) => new(false, error);
}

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

    private IQueryable<Reservation> WithDetails() =>
        _db.Reservations
            .Include(r => r.User).ThenInclude(u => u.Role)
            .Include(r => r.Room)
            .Include(r => r.Approvals);

    /// <summary>
    /// Antrean keputusan akhir: pengajuan yang status terkininya "diverifikasi",
    /// khusus untuk jalur tertentu (Wadek 3 atau Bagian Umum), urut berdasarkan prioritas.
    /// </summary>
    public async Task<List<Reservation>> GetPendingDecisionAsync(ApprovalTrack track)
    {
        var verified = await WithDetails()
            .Where(r => r.Approvals
                .OrderByDescending(a => a.ActionDate)
                .First().Status == ReservationStatus.Diverifikasi)
            .ToListAsync();

        return PriorityPolicy.Sort(verified.Where(r => RequesterPolicy.TrackOf(r) == track));
    }

    /// <summary>Riwayat keputusan (disetujui / ditolak / dikembalikan) untuk satu jalur.</summary>
    public async Task<List<Reservation>> GetDecisionHistoryAsync(ApprovalTrack track, int take = 10)
    {
        var all = await WithDetails().ToListAsync();

        return all
            .Where(r => RequesterPolicy.TrackOf(r) == track
                        && ReservationStatus.ReachedDecisionStage(r)
                        && ReservationStatus.Current(r) is
                            ReservationStatus.Disetujui or ReservationStatus.Ditolak or ReservationStatus.Dikembalikan)
            .OrderByDescending(r => r.Approvals.Max(a => a.ActionDate))
            .Take(take)
            .ToList();
    }

    public async Task<Reservation?> GetForDecisionAsync(Guid reservationId) =>
        await WithDetails().FirstOrDefaultAsync(r => r.Id == reservationId);

    public async Task<List<Approval>> GetByReservationAsync(Guid reservationId) =>
        await _db.Approvals
            .Include(a => a.Approver)
            .Where(a => a.ReservationId == reservationId)
            .OrderBy(a => a.ActionDate)
            .ToListAsync();

    // ───────────────────────── STAF AKADEMIK ─────────────────────────

    /// <summary>Staf Akademik: dokumen lengkap -> diverifikasi, diteruskan ke Wadek 3 / Bagian Umum.</summary>
    public async Task<ApprovalResult> VerifyAsync(Guid reservationId, Guid approverId, string? notes)
    {
        var reservation = await WithDetails().FirstOrDefaultAsync(r => r.Id == reservationId);
        if (reservation is null) return ApprovalResult.Fail("Pengajuan tidak ditemukan.");

        var current = ReservationStatus.Current(reservation);
        if (current is not (ReservationStatus.Diajukan or ReservationStatus.Diproses))
            return ApprovalResult.Fail($"Pengajuan berstatus {ReservationStatus.Label(current)} dan tidak bisa diverifikasi.");

        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Status = ReservationStatus.Diverifikasi,
            Notes = notes,
            ActionDate = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return ApprovalResult.Success();
    }

    // ───────────────────────── PENGEMBALIAN (REVISI) ─────────────────────────

    /// <summary>
    /// Mengembalikan pengajuan ke pemohon untuk diperbaiki (status "dikembalikan").
    /// Bisa dilakukan Staf Akademik (saat verifikasi) atau Wadek 3 / Bagian Umum (saat keputusan).
    /// Pengajuan keluar dari antrean sampai pemohon mengajukan ulang.
    /// </summary>
    public async Task<ApprovalResult> RequestRevisionAsync(
        Guid reservationId, Guid approverId, string notes, string approverLabel = "Staf Akademik")
    {
        if (string.IsNullOrWhiteSpace(notes))
            return ApprovalResult.Fail("Catatan revisi wajib diisi.");

        var reservation = await WithDetails().FirstOrDefaultAsync(r => r.Id == reservationId);
        if (reservation is null) return ApprovalResult.Fail("Pengajuan tidak ditemukan.");

        var current = ReservationStatus.Current(reservation);
        if (current is not (ReservationStatus.Diajukan or ReservationStatus.Diproses or ReservationStatus.Diverifikasi))
            return ApprovalResult.Fail($"Pengajuan berstatus {ReservationStatus.Label(current)} dan tidak bisa dikembalikan.");

        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Status = ReservationStatus.Dikembalikan,
            Notes = notes,
            ActionDate = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        var email = reservation.User?.Email;
        if (!string.IsNullOrWhiteSpace(email))
        {
            var fullName = reservation.User!.FullName;
            var activity = reservation.ActivityName;
            _ = Task.Run(async () =>
            {
                try
                {
                    await _emailService.SendAsync(
                        email,
                        "Pengajuan Ruangan Dikembalikan (Revisi)",
                        $@"Halo {fullName},

Pengajuan peminjaman ruangan Anda DIKEMBALIKAN untuk diperbaiki oleh {approverLabel}.

Nama kegiatan : {activity}

Catatan:
{notes}

Silakan perbaiki dokumen sesuai catatan, lalu ajukan ulang melalui menu Riwayat pada sistem ASTRA.

Terima kasih.
Sistem ASTRA");
                }
                catch (Exception ex) { Console.WriteLine(ex.Message); }
            });
        }

        return ApprovalResult.Success();
    }

    // ───────────────────────── PEMOHON ─────────────────────────

    /// <summary>Pemohon mengajukan ulang pengajuan yang dikembalikan (kembali ke antrean Staf Akademik).</summary>
    public async Task<ApprovalResult> ResubmitAsync(
        Guid reservationId, Guid userId, string? letterPath, string? proposalPath, string? signaturePath)
    {
        var reservation = await WithDetails().FirstOrDefaultAsync(r => r.Id == reservationId);
        if (reservation is null || reservation.UserId != userId)
            return ApprovalResult.Fail("Pengajuan tidak ditemukan.");

        if (ReservationStatus.Current(reservation) != ReservationStatus.Dikembalikan)
            return ApprovalResult.Fail("Hanya pengajuan berstatus Dikembalikan (Revisi) yang bisa diajukan ulang.");

        if (!string.IsNullOrWhiteSpace(letterPath)) reservation.DocumentPath = letterPath;
        if (!string.IsNullOrWhiteSpace(proposalPath)) reservation.ProposalPath = proposalPath;
        if (!string.IsNullOrWhiteSpace(signaturePath)) reservation.SignaturePath = signaturePath;
        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = userId,
            Status = ReservationStatus.Diajukan,
            Notes = "Diajukan ulang setelah revisi.",
            ActionDate = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return ApprovalResult.Success();
    }

    // ───────────────────────── KEPUTUSAN AKHIR ─────────────────────────

    private async Task<(Reservation? Reservation, ApprovalResult? Error)> LoadForDecisionAsync(
        Guid reservationId, ApprovalTrack track)
    {
        var reservation = await WithDetails().FirstOrDefaultAsync(r => r.Id == reservationId);
        if (reservation is null)
            return (null, ApprovalResult.Fail("Pengajuan tidak ditemukan."));

        var current = ReservationStatus.Current(reservation);
        if (current != ReservationStatus.Diverifikasi)
            return (null, ApprovalResult.Fail(
                $"Pengajuan berstatus {ReservationStatus.Label(current)} dan tidak sedang menunggu keputusan."));

        if (RequesterPolicy.TrackOf(reservation) != track)
            return (null, ApprovalResult.Fail(
                $"Pengajuan ini diputuskan oleh {RequesterPolicy.TrackLabel(RequesterPolicy.TrackOf(reservation))}."));

        return (reservation, null);
    }

    /// <summary>Wadek 3 / Bagian Umum menyetujui pengajuan dan menerbitkan Nota Dinas.</summary>
    public async Task<ApprovalResult> ApproveAsync(
        Guid reservationId, Guid approverId, string? notes, ApprovalTrack track)
    {
        var (reservation, error) = await LoadForDecisionAsync(reservationId, track);
        if (reservation is null) return error!;

        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Status = ReservationStatus.Disetujui,
            Notes = notes,
            ActionDate = DateTime.UtcNow
        });

        // Nota Dinas diterbitkan terpisah oleh Staf Akademik setelah nomor surat diinput manual.
        await _db.SaveChangesAsync();

        return ApprovalResult.Success();
    }

    public async Task<List<Reservation>> GetApprovedWithoutNodinAsync()
    {
        var candidates = await WithDetails()
            .Where(r => r.NodinNumber == null && r.Approvals.Any(a => a.Status == ReservationStatus.Disetujui))
            .OrderBy(r => r.ReservationDate)
            .ToListAsync();
        return candidates.Where(r => ReservationStatus.Current(r) == ReservationStatus.Disetujui).ToList();
    }

    public async Task<ApprovalResult> IssueNodinAsync(Guid reservationId, string nodinNumber)
    {
        if (string.IsNullOrWhiteSpace(nodinNumber))
            return ApprovalResult.Fail("Nomor Nota Dinas wajib diisi.");
        var reservation = await WithDetails().FirstOrDefaultAsync(r => r.Id == reservationId);
        if (reservation == null) return ApprovalResult.Fail("Pengajuan tidak ditemukan.");
        if (!reservation.Approvals.Any(a => a.Status == ReservationStatus.Disetujui))
            return ApprovalResult.Fail("Pengajuan belum disetujui Wakil Dekan.");
        if (!string.IsNullOrWhiteSpace(reservation.NodinNumber))
            return ApprovalResult.Fail("Nota Dinas untuk pengajuan ini sudah diterbitkan.");

        reservation.NodinNumber = nodinNumber.Trim();
        reservation.NodinPath = _pdfService.GenerateNodinPdf(reservation, reservation.NodinNumber);
        reservation.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var email = reservation.User?.Email;
        if (!string.IsNullOrWhiteSpace(email))
        {
            var path = reservation.NodinPath;
            string? physicalPath = path;
            if (!string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path))
                physicalPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", path.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar));
            _ = Task.Run(async () =>
            {
                try
                {
                    await _emailService.SendAsync(email, "Pengajuan Peminjaman Ruangan Disetujui",
                        $"Halo {reservation.User?.FullName},\n\nPengajuan peminjaman ruangan untuk kegiatan {reservation.ActivityName} telah disetujui.\n\nNota Dinas telah diterbitkan dengan Nomor: {reservation.NodinNumber}. PDF terlampir.\n\nTerima kasih.", physicalPath);
                }
                catch (Exception ex) { Console.WriteLine($"[EMAIL ERROR] {ex}"); }
            });
        }
        return ApprovalResult.Success();
    }

    /// <summary>Wadek 3 / Bagian Umum menolak pengajuan (alasan wajib). Ruangan kembali tersedia.</summary>
    public async Task<ApprovalResult> RejectAsync(
        Guid reservationId, Guid approverId, string reason, ApprovalTrack track)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return ApprovalResult.Fail("Alasan penolakan wajib diisi.");

        var (reservation, error) = await LoadForDecisionAsync(reservationId, track);
        if (reservation is null) return error!;

        reservation.RejectionReason = reason;
        reservation.UpdatedAt = DateTime.UtcNow;

        _db.Approvals.Add(new Approval
        {
            Id = Guid.NewGuid(),
            ReservationId = reservationId,
            ApproverId = approverId,
            Status = ReservationStatus.Ditolak,
            Notes = reason,
            ActionDate = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        var email = reservation.User?.Email;
        if (!string.IsNullOrWhiteSpace(email))
        {
            var fullName = reservation.User!.FullName;
            var activity = reservation.ActivityName;
            var approverLabel = RequesterPolicy.TrackLabel(track);
            _ = Task.Run(async () =>
            {
                try
                {
                    await _emailService.SendAsync(
                        email,
                        "Pengajuan Peminjaman Ruangan Ditolak",
                        $@"Halo {fullName},

Pengajuan peminjaman ruangan untuk kegiatan {activity} DITOLAK oleh {approverLabel}.

Alasan:
{reason}

Terima kasih.
Sistem ASTRA");
                }
                catch (Exception ex) { Console.WriteLine(ex.Message); }
            });
        }

        return ApprovalResult.Success();
    }
}
