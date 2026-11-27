using System.Text.RegularExpressions;
using ASTRA.Models;

namespace Astra.Mvc.Helpers;

/// <summary>Jalur persetujuan akhir.</summary>
public enum ApprovalTrack
{
    /// <summary>Organisasi mahasiswa / perorangan  -> Wakil Dekan 3</summary>
    Wadek3,

    /// <summary>Program studi / dosen -> langsung ke Bagian Umum (Kabag)</summary>
    BagianUmum
}

public enum RequesterKind
{
    Prodi,      // program studi, dosen, kaprodi
    Sema,
    Dema,
    Hima,
    Ukm,
    Ukk,
    OrganisasiLain,
    Perorangan
}

/// <summary>
/// Menentukan JENIS PEMOHON dari sebuah pengajuan.
/// Aturan membaca pemohon:
///  1. Bila ada kata yang mengarah ke organisasi (himpunan, hima, dema, sema, ukm, ukk, ...)
///     -> pemohon = organisasi mahasiswa.
///  2. Bila TIDAK ada kata organisasi, coba baca sebagai program studi:
///     teks mengandung "program studi" / "prodi" / "jurusan", atau isinya "dosen"/"kaprodi",
///     atau kolom Prodi terisi, atau akun pengaju berperan dosen/kaprodi -> pemohon = prodi.
///  3. Selain itu -> perorangan.
/// </summary>
public static class RequesterPolicy
{
    private static readonly Regex OrgWord = new(
        @"\b(himpunan|hima|dema|sema|senat|ukm|ukk|unit\s+kegiatan|badan\s+eksekutif|komunitas|organisasi)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ProdiWord = new(
        @"\b(program\s+studi|prodi|jurusan|dosen|kaprodi|kepala\s+program)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Dipakai juga oleh OCR/form: apakah teks ini terbaca sebagai nama prodi?</summary>
    public static bool LooksLikeProdi(string? text) =>
        !string.IsNullOrWhiteSpace(text) && !OrgWord.IsMatch(text) && ProdiWord.IsMatch(text);

    public static bool LooksLikeOrganization(string? text) =>
        !string.IsNullOrWhiteSpace(text) && OrgWord.IsMatch(text);

    public static RequesterKind KindOf(Reservation r)
    {
        var org = r.Organization?.Trim() ?? string.Empty;
        var prodi = r.Prodi?.Trim() ?? string.Empty;

        if (LooksLikeOrganization(org))
        {
            var l = org.ToLowerInvariant();
            if (Regex.IsMatch(l, @"\b(sema|senat)\b")) return RequesterKind.Sema;
            if (Regex.IsMatch(l, @"\b(dema|badan\s+eksekutif)\b")) return RequesterKind.Dema;
            if (Regex.IsMatch(l, @"\b(hima|himpunan)\b")) return RequesterKind.Hima;
            if (Regex.IsMatch(l, @"\b(ukm|unit\s+kegiatan)\b")) return RequesterKind.Ukm;
            if (Regex.IsMatch(l, @"\bukk\b")) return RequesterKind.Ukk;
            return RequesterKind.OrganisasiLain;
        }

        if (LooksLikeProdi(org) || !string.IsNullOrWhiteSpace(prodi) || IsProdiRole(r))
            return RequesterKind.Prodi;

        return string.IsNullOrWhiteSpace(org) ? RequesterKind.Perorangan : RequesterKind.OrganisasiLain;
    }

    private static bool IsProdiRole(Reservation r)
    {
        var role = r.User?.Role?.RoleName;
        if (role is UserRole.dosen or UserRole.kaprodi)
            return true;

        return r.User?.RoleId is 5 or 6;
    }

    // Semua pengajuan diputuskan Wakil Dekan 3 (jalur prodi/Bagian Umum dinonaktifkan).
    public static ApprovalTrack TrackOf(Reservation r) => ApprovalTrack.Wadek3;

    public static string KindLabel(RequesterKind kind) => kind switch
    {
        RequesterKind.Prodi => "Program Studi / Dosen",
        RequesterKind.Sema => "SEMA",
        RequesterKind.Dema => "DEMA",
        RequesterKind.Hima => "Himpunan Mahasiswa",
        RequesterKind.Ukm => "UKM",
        RequesterKind.Ukk => "UKK",
        RequesterKind.OrganisasiLain => "Organisasi Mahasiswa",
        _ => "Perorangan"
    };

    public static string TrackLabel(ApprovalTrack track) =>
        track == ApprovalTrack.BagianUmum ? "Bagian Umum" : "Wakil Dekan 3";

    /// <summary>Nama unit yang ditampilkan: organisasi, kalau kosong prodi.</summary>
    public static string UnitName(Reservation r) =>
        !string.IsNullOrWhiteSpace(r.Organization) ? r.Organization!
        : !string.IsNullOrWhiteSpace(r.Prodi) ? r.Prodi!
        : "-";
}
