using ASTRA.Models;

namespace Astra.Mvc.Helpers;

/// <summary>
/// Sumber tunggal untuk status pengajuan. Semua halaman (mahasiswa, staf, wadek 3, bagian umum),
/// notifikasi, dan laporan HARUS memakai kelas ini supaya istilah status selalu sama.
///
/// Status disimpan di tabel approvals (kolom status, enum reservation_status).
/// Status pengajuan saat ini = status pada baris approvals TERBARU.
/// Pengajuan yang belum punya baris approvals berstatus "diajukan".
///
/// Alur:
///   diajukan -> diverifikasi (Staf Akademik) -> disetujui | ditolak (Wadek 3 / Bagian Umum)
///   diajukan | diverifikasi -> dikembalikan (revisi) -> diajukan (pemohon mengajukan ulang)
/// </summary>
public static class ReservationStatus
{
    public const string Diajukan = "diajukan";
    public const string Diproses = "diproses";
    public const string Diverifikasi = "diverifikasi";
    public const string Disetujui = "disetujui";
    public const string Ditolak = "ditolak";
    public const string Dikembalikan = "dikembalikan";
    public const string Dibatalkan = "dibatalkan";

    /// <summary>Daftar status yang tampil di filter / legenda (urut sesuai alur).</summary>
    public static readonly string[] All =
    [
        Diajukan, Diverifikasi, Disetujui, Ditolak, Dikembalikan
    ];

    public static string Normalize(string? status) =>
        (status ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>Status terkini (nilai DB, huruf kecil).</summary>
    public static string Current(Reservation r) =>
        Normalize(r.Approvals
            .OrderByDescending(a => a.ActionDate)
            .FirstOrDefault()?.Status) is { Length: > 0 } s ? s : Diajukan;

    /// <summary>Teks yang dilihat pengguna. Dipakai di SEMUA tampilan.</summary>
    public static string Label(string? status) => Normalize(status) switch
    {
        Diajukan => "Diajukan",
        Diproses => "Diajukan",
        Diverifikasi => "Diverifikasi",
        Disetujui => "Disetujui",
        Ditolak => "Ditolak",
        Dikembalikan => "Dikembalikan (Revisi)",
        Dibatalkan => "Dibatalkan",
        _ => "Diajukan"
    };

    public static string LabelFor(Reservation r) => Label(Current(r));

    /// <summary>Kelas CSS badge (success / info / warning / danger / default).</summary>
    public static string Badge(string? status) => Normalize(status) switch
    {
        Disetujui => "success",
        Diverifikasi => "info",
        Dikembalikan => "warning",
        Ditolak => "danger",
        _ => "default"
    };

    /// <summary>Penjelasan singkat untuk pengguna (legenda / detail).</summary>
    public static string Description(string? status) => Normalize(status) switch
    {
        Diverifikasi => "Dokumen sudah diverifikasi Staf Akademik dan menunggu keputusan Wakil Dekan 3.",
        Disetujui => "Pengajuan disetujui. Nota Dinas dapat diunduh dari menu Riwayat.",
        Ditolak => "Pengajuan ditolak. Alasan penolakan ada pada kolom catatan.",
        Dikembalikan => "Pengajuan dikembalikan untuk diperbaiki. Perbaiki sesuai catatan lalu ajukan ulang.",
        Dibatalkan => "Pengajuan dibatalkan.",
        _ => "Pengajuan sudah masuk dan menunggu verifikasi Staf Akademik."
    };

    /// <summary>Catatan terakhir dari petugas (alasan tolak / catatan revisi / catatan setuju).</summary>
    public static string LatestNote(Reservation r)
    {
        var last = r.Approvals.OrderByDescending(a => a.ActionDate).FirstOrDefault();
        if (last is not null && !string.IsNullOrWhiteSpace(last.Notes)) return last.Notes!;
        return r.RejectionReason ?? string.Empty;
    }

    /// <summary>True bila pengajuan pernah lolos verifikasi staf (sudah masuk tahap keputusan).</summary>
    public static bool ReachedDecisionStage(Reservation r) =>
        r.Approvals.Any(a => Normalize(a.Status) == Diverifikasi);
}
