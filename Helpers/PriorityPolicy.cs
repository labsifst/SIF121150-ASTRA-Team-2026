using ASTRA.Models;

namespace Astra.Mvc.Helpers;

public sealed record PriorityInfo(int Score, string Level, string Reason)
{
    public string Badge => Level switch
    {
        "Tinggi" => "danger",
        "Sedang" => "warning",
        _ => "default"
    };
}

/// <summary>
/// ATURAN PRIORITAS PENGAJUAN (satu aturan untuk Staf Akademik, Wakil Dekan 3, dan Bagian Umum).
///
/// Skor 0-100 = Urgensi tanggal kegiatan (maks 60) + Jenis pemohon (maks 40).
///
/// 1) Urgensi tanggal kegiatan (semakin dekat semakin diprioritaskan)
///      sudah lewat / maks 3 hari lagi : 60
///      4 - 7 hari lagi                : 48
///      8 - 14 hari lagi               : 36
///      15 - 30 hari lagi              : 24
///      lebih dari 30 hari             : 12
///
/// 2) Jenis pemohon (kegiatan akademik resmi lebih diutamakan)
///      Program Studi / Dosen / Kaprodi : 40
///      SEMA / DEMA                     : 35
///      Himpunan Mahasiswa (HIMA)       : 30
///      UKM / UKK                       : 25
///      Organisasi mahasiswa lainnya    : 20
///      Perorangan                      : 10
///
/// Tingkat: Tinggi (skor >= 75), Sedang (50 - 74), Rendah (&lt; 50).
/// Urutan antrean: skor tertinggi dulu; bila sama, tanggal kegiatan terdekat; bila sama, yang masuk lebih dulu.
/// </summary>
public static class PriorityPolicy
{
    public static DateOnly TodayWib() =>
        DateOnly.FromDateTime(WibDateTimeHelper.ToWib(DateTime.UtcNow));

    public static PriorityInfo Evaluate(Reservation r, DateOnly? today = null)
    {
        var now = today ?? TodayWib();
        var days = r.ReservationDate.DayNumber - now.DayNumber;

        var urgency = days <= 3 ? 60
                    : days <= 7 ? 48
                    : days <= 14 ? 36
                    : days <= 30 ? 24
                    : 12;

        var kind = RequesterPolicy.KindOf(r);
        var kindScore = kind switch
        {
            RequesterKind.Prodi => 40,
            RequesterKind.Sema or RequesterKind.Dema => 35,
            RequesterKind.Hima => 30,
            RequesterKind.Ukm or RequesterKind.Ukk => 25,
            RequesterKind.OrganisasiLain => 20,
            _ => 10
        };

        var score = urgency + kindScore;
        var level = score >= 75 ? "Tinggi" : score >= 50 ? "Sedang" : "Rendah";

        var when = days < 0 ? $"Kegiatan sudah lewat {-days} hari"
                 : days == 0 ? "Kegiatan hari ini"
                 : $"Kegiatan {days} hari lagi";

        return new PriorityInfo(score, level, $"{when} \u2022 {RequesterPolicy.KindLabel(kind)}");
    }

    public static List<Reservation> Sort(IEnumerable<Reservation> items)
    {
        var today = TodayWib();
        return items
            .Select(r => (R: r, P: Evaluate(r, today)))
            .OrderByDescending(x => x.P.Score)
            .ThenBy(x => x.R.ReservationDate)
            .ThenBy(x => x.R.CreatedAt)
            .Select(x => x.R)
            .ToList();
    }
}
