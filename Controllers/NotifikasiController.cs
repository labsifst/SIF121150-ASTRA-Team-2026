using System.Globalization;
using Astra.Mvc.Helpers;
using ASTRA.Models;
using ASTRA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Astra.Mvc.Controllers;

/// <summary>
/// Sumber data pop up notifikasi (dipanggil berkala oleh _NotificationPopup.cshtml).
/// Jenis notifikasi:
///   masuk        -> Staf Akademik: pengajuan baru / diajukan ulang.
///                   Wadek 3 / Bagian Umum: pengajuan sudah diverifikasi dan menunggu keputusan.
///   disetujui    -> pemohon
///   ditolak      -> pemohon
///   dikembalikan -> pemohon (perlu revisi)
/// Tidak butuh tabel baru: penanda "sudah dilihat" disimpan di browser pengguna (waktu terakhir).
/// </summary>
public class NotifikasiController : Controller
{
    private readonly AstraDbContext _db;

    public NotifikasiController(AstraDbContext db) => _db = db;

    private sealed record RawEvent(
        string Type, DateTime Time, Guid ReservationId, Guid OwnerId,
        string Activity, DateOnly EventDate, TimeOnly Start, TimeOnly End,
        string Room, string Applicant, string Note);

    [HttpGet]
    public async Task<IActionResult> Poll(string? since)
    {
        var roleKey = HttpContext.Session.GetString(AuthService.SessionRoleKey);
        var userIdText = HttpContext.Session.GetString(AuthService.SessionUserIdKey);
        if (string.IsNullOrWhiteSpace(roleKey) || !Guid.TryParse(userIdText, out var userId))
            return Json(new { success = false, items = Array.Empty<object>() });

        var serverTime = DateTime.UtcNow; // dicatat SEBELUM query agar tidak ada event yang terlewat

        var from = serverTime.AddDays(-1);
        if (!string.IsNullOrWhiteSpace(since) &&
            DateTime.TryParse(since, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
        {
            from = parsed < serverTime.AddDays(-7) ? serverTime.AddDays(-7) : parsed;
        }

        var raw = new List<RawEvent>();

        if (string.Equals(roleKey, "Mahasiswa", StringComparison.OrdinalIgnoreCase))
        {
            var rows = await _db.Approvals
                .Include(a => a.Reservation).ThenInclude(r => r.Room)
                .Include(a => a.Reservation).ThenInclude(r => r.User)
                .Where(a => a.Reservation.UserId == userId
                            && a.ActionDate > from
                            && (a.Status == ReservationStatus.Disetujui
                                || a.Status == ReservationStatus.Ditolak
                                || a.Status == ReservationStatus.Dikembalikan))
                .ToListAsync();

            raw.AddRange(rows.Select(a => ToRaw(a.Status, a.ActionDate, a.Reservation, a.Notes)));
        }
        else if (string.Equals(roleKey, "StaffAkademik", StringComparison.OrdinalIgnoreCase))
        {
            // pengajuan baru (belum pernah punya riwayat)
            var fresh = await _db.Reservations
                .Include(r => r.Room).Include(r => r.User)
                .Where(r => r.CreatedAt > from && !r.Approvals.Any())
                .ToListAsync();
            raw.AddRange(fresh.Select(r => ToRaw("masuk", r.CreatedAt, r, null)));

            // diajukan ulang setelah revisi
            var again = await _db.Approvals
                .Include(a => a.Reservation).ThenInclude(r => r.Room)
                .Include(a => a.Reservation).ThenInclude(r => r.User)
                .Where(a => a.Status == ReservationStatus.Diajukan && a.ActionDate > from)
                .ToListAsync();
            raw.AddRange(again.Select(a => ToRaw("masuk", a.ActionDate, a.Reservation, "Diajukan ulang setelah revisi")));
        }
        else if (string.Equals(roleKey, "Wadek3", StringComparison.OrdinalIgnoreCase)
              || string.Equals(roleKey, "Kabag", StringComparison.OrdinalIgnoreCase))
        {
            var track = string.Equals(roleKey, "Kabag", StringComparison.OrdinalIgnoreCase)
                ? ApprovalTrack.BagianUmum
                : ApprovalTrack.Wadek3;

            var rows = await _db.Approvals
                .Include(a => a.Reservation).ThenInclude(r => r.Room)
                .Include(a => a.Reservation).ThenInclude(r => r.User).ThenInclude(u => u.Role)
                .Where(a => a.Status == ReservationStatus.Diverifikasi && a.ActionDate > from)
                .ToListAsync();

            raw.AddRange(rows
                .Where(a => RequesterPolicy.TrackOf(a.Reservation) == track)
                .Select(a => ToRaw("masuk", a.ActionDate, a.Reservation, a.Notes)));
        }

        // Pengajuan multi-ruang dijadikan satu notifikasi
        var items = raw
            .GroupBy(e => $"{e.Type}|{e.OwnerId}|{e.Activity}|{e.EventDate}|{e.Start}|{e.End}")
            .Select(g => BuildItem(g.OrderBy(x => x.Time).ToList(), roleKey))
            .OrderBy(x => x.time)
            .Take(10)
            .ToList();

        return Json(new { success = true, serverTime = serverTime.ToString("o"), items });
    }

    private static RawEvent ToRaw(string type, DateTime time, Reservation r, string? note) =>
        new(ReservationStatus.Normalize(type), time, r.Id, r.UserId, r.ActivityName,
            r.ReservationDate, r.StartTime, r.EndTime,
            r.Room?.RoomName ?? "-", r.User?.FullName ?? "-", note ?? string.Empty);

    private sealed record NotifItem(string id, string type, string title, string message, string note, string url, string time);

    private NotifItem BuildItem(List<RawEvent> group, string roleKey)
    {
        var first = group[0];
        var rooms = string.Join(", ", group.Select(g => g.Room).Distinct());
        var activity = first.Activity;

        var isPemohon = string.Equals(roleKey, "Mahasiswa", StringComparison.OrdinalIgnoreCase);

        string title, message;
        switch (first.Type)
        {
            case "masuk" when roleKey.Equals("StaffAkademik", StringComparison.OrdinalIgnoreCase):
                title = "Pengajuan Masuk";
                message = $"Pengajuan \"{activity}\" dari {first.Applicant} (ruang {rooms}) menunggu verifikasi Anda.";
                break;
            case "masuk":
                title = "Pengajuan Menunggu Keputusan";
                message = $"Pengajuan \"{activity}\" dari {first.Applicant} (ruang {rooms}) sudah diverifikasi dan menunggu keputusan Anda.";
                break;
            case ReservationStatus.Disetujui:
                title = "Pengajuan Disetujui";
                message = $"Pengajuan \"{activity}\" (ruang {rooms}) telah disetujui. Nota Dinas dapat diunduh di menu Riwayat.";
                break;
            case ReservationStatus.Ditolak:
                title = "Pengajuan Ditolak";
                message = $"Pengajuan \"{activity}\" (ruang {rooms}) ditolak.";
                break;
            default:
                title = "Pengajuan Dikembalikan (Revisi)";
                message = $"Pengajuan \"{activity}\" (ruang {rooms}) dikembalikan untuk diperbaiki. Perbaiki lalu ajukan ulang di menu Riwayat.";
                break;
        }

        string url;
        if (isPemohon) url = Url.Action("History", "Mahasiswa") ?? "#";
        else if (roleKey.Equals("StaffAkademik", StringComparison.OrdinalIgnoreCase))
            url = Url.Action("Verification", "StaffAkademik", new { reservationId = first.ReservationId }) ?? "#";
        else if (roleKey.Equals("Kabag", StringComparison.OrdinalIgnoreCase))
            url = Url.Action("Approval", "Kabag", new { reservationId = first.ReservationId }) ?? "#";
        else
            url = Url.Action("Approval", "Wadek3", new { reservationId = first.ReservationId }) ?? "#";

        // jenis "masuk" memakai catatan hanya bila ada; status lain memakai catatan petugas
        var note = first.Note;

        return new NotifItem(
            id: $"{first.Type}-{first.ReservationId}-{first.Time.Ticks}",
            type: first.Type,
            title: title,
            message: message,
            note: note,
            url: url,
            time: first.Time.ToString("o"));
    }
}
