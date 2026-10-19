using System.Globalization;
using Astra.Mvc.Helpers;
using Astra.Mvc.ViewModels.Common;
using ASTRA.Services;

namespace Astra.Mvc.ViewModels.Wadek;

/// <summary>
/// Satu-satunya tempat memetakan ReportData -> ReportViewModel.
/// Dipakai bersama oleh Wadek3Controller dan KabagController (sebelumnya ditulis dobel).
/// </summary>
public static class ReportViewModelMapper
{
    private static readonly CultureInfo Id = CultureInfo.GetCultureInfo("id-ID");

    public static ReportViewModel Build(ReportData data)
    {
        var rejectionRate = data.TotalReservations == 0
            ? 0
            : (int)Math.Round(data.RejectedCount * 100d / data.TotalReservations);

        return new ReportViewModel
        {
            TotalReservations = data.TotalReservations,
            RejectedCount = data.RejectedCount,
            RejectionRatePercent = rejectionRate,
            Stats =
            [
                new StatCardViewModel
                {
                    Title = "Total pengajuan",
                    Value = data.TotalReservations.ToString("D2"),
                    Subtitle = data.TotalReservations == 0 ? "Belum ada reservasi" : $"{data.TotalReservations} reservasi tercatat",
                    Tone = "default"
                },
                new StatCardViewModel
                {
                    Title = "Tingkat persetujuan",
                    Value = $"{data.ApprovalRate}%",
                    Subtitle = $"{data.TotalReservations - data.RejectedCount} tanpa penolakan / {data.RejectedCount} ditolak",
                    Tone = data.ApprovalRate >= 70 ? "green" : "yellow"
                },
                new StatCardViewModel
                {
                    Title = "Ruang paling sering dipakai",
                    Value = data.BusiestRoomLabel,
                    Subtitle = data.BusiestRoomCount > 0 ? $"{data.BusiestRoomCount} kali pemakaian" : "Belum ada histori",
                    Tone = "blue"
                },
                new StatCardViewModel
                {
                    Title = "Rata-rata waktu disposisi",
                    Value = FormatDuration(data.AvgDispositionHours),
                    Subtitle = data.AvgDispositionHours is null
                        ? "Belum ada keputusan Wadek 3"
                        : "Dari diverifikasi staf hingga diputuskan",
                    Tone = "purple"
                }
            ],
            MonthlyUsage = data.MonthlyUsage
                .Select(m => new ChartItemViewModel { Label = m.Label, Value = m.Count })
                .ToList(),
            Rejections = data.RejectionSummary
                .Where(x => x.Value > 0)
                .Select(kvp => new ChartItemViewModel { Label = kvp.Key, Value = kvp.Value })
                .ToList(),
            HeatmapRows = data.HeatmapRows
                .Select(h => new HeatmapRowViewModel { Label = h.Label, Cells = h.Cells.ToList() })
                .ToList(),
            TopRooms = data.TopRooms.ToList(),
            TopRoomItems = data.TopRoomStats
                .Select(x => new ChartItemViewModel { Label = x.Label, Value = x.Count })
                .ToList(),
            TopOrganizations = data.TopOrganizations
                .Select(x => new ChartItemViewModel { Label = x.Label, Value = x.Count })
                .ToList(),
            RecentLog = data.RecentLog.Select(MapLog).ToList(),
            Insights = BuildInsights(data)
        };
    }

    private static ReportLogItemViewModel MapLog(ReportLogItem l)
    {
        var hasNote = !string.IsNullOrWhiteSpace(l.Note);
        var (label, tone) = l.Status switch
        {
            "disetujui" => ("Disetujui", "success"),
            "ditolak" => ("Ditolak", "danger"),
            "diverifikasi" => ("Menunggu Wadek 3", "info"),
            "dibatalkan" => ("Dibatalkan", "default"),
            "diajukan" when hasNote => ("Perlu Revisi", "warning"),
            _ => ("Menunggu Verifikasi", "default")
        };

        return new ReportLogItemViewModel
        {
            Code = l.Code,
            CreatedAt = WibDateTimeHelper.Format(l.CreatedAt),
            Organization = l.Organization,
            Activity = l.Activity,
            Room = l.Room,
            EventDate = l.EventDate.ToString("dd MMM yyyy", Id),
            TimeRange = $"{l.StartTime:HH\\:mm} - {l.EndTime:HH\\:mm}",
            StatusLabel = label,
            StatusTone = tone,
            Note = hasNote && (l.Status == "ditolak" || l.Status == "diajukan") ? l.Note! : string.Empty
        };
    }

    private static string FormatDuration(double? hours)
    {
        if (hours is null) return "-";
        var h = Math.Max(0, hours.Value);
        return h < 48
            ? $"{h.ToString("0.#", Id)} jam"
            : $"{(h / 24).ToString("0.#", Id)} hari";
    }

    private static List<InsightItemViewModel> BuildInsights(ReportData data) =>
    [
        new InsightItemViewModel
        {
            Title = data.TotalReservations == 0
                ? "Belum ada pengajuan masuk."
                : $"Total pengajuan saat ini mencapai {data.TotalReservations} reservasi.",
            Tone = "info"
        },
        new InsightItemViewModel
        {
            Title = data.ApprovalRate >= 70
                ? "Tingkat persetujuan masih tergolong baik dan stabil."
                : "Tingkat persetujuan perlu dipantau, masih di bawah target 70%.",
            Tone = data.ApprovalRate >= 70 ? "info" : "action"
        },
        new InsightItemViewModel
        {
            Title = data.TotalRooms == 0
                ? "Data ruangan belum tersedia di database."
                : $"Ruang dengan utilisasi tertinggi: {data.BusiestRoomLabel}.",
            Tone = "info"
        }
    ];
}
