using Astra.Mvc.Helpers;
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

        var approverLabel = RequesterPolicy.TrackLabel(track);
        var email = reservation.User?.Email;
        var fullName = reservation.User?.FullName;
        var activity = reservation.ActivityName;
        var nodinPath = reservation.NodinPath;

        string? physicalNodinPath = null;
        if (!string.IsNullOrWhiteSpace(nodinPath))
        {
            if (Path.IsPathRooted(nodinPath) && File.Exists(nodinPath))
            {
                physicalNodinPath = nodinPath;
            }
            else
            {
                var cleanPath = nodinPath.TrimStart('/', '\\')
                    .Replace('/', Path.DirectorySeparatorChar);
                physicalNodinPath = Path.Combine(
                    Directory.GetCurrentDirectory(), "wwwroot", cleanPath);
            }
        }

        if (!string.IsNullOrWhiteSpace(email))
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await _emailService.SendAsync(
                        email,
                        "Pengajuan Peminjaman Ruangan Disetujui",
                        $@"Halo {fullName},

Pengajuan peminjaman ruangan untuk kegiatan {activity} telah DISETUJUI oleh {approverLabel}.

Nota Dinas untuk kegiatan Anda telah diterbitkan dengan Nomor: {newNodinNumber}.
File Nota Dinas (PDF) sudah terlampir pada email ini dan dapat langsung Anda unduh. Anda juga dapat melihat detailnya melalui menu 'Riwayat' pada sistem ASTRA.

Terima kasih.",
                        physicalNodinPath);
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
