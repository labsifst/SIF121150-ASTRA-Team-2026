using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.ViewModels.Wadek;

public class ReportViewModel
{
    public List<StatCardViewModel> Stats { get; set; } = [];
    public List<ChartItemViewModel> MonthlyUsage { get; set; } = [];
    public List<ChartItemViewModel> Rejections { get; set; } = [];
    public List<HeatmapRowViewModel> HeatmapRows { get; set; } = [];
    public List<string> TopRooms { get; set; } = [];
    public List<InsightItemViewModel> Insights { get; set; } = [];
}

public class ChartItemViewModel
{
    public string Label { get; set; } = string.Empty;
    public int Value { get; set; }
}

public class HeatmapRowViewModel
{
    public string Label { get; set; } = string.Empty;
    public List<int> Cells { get; set; } = [];
}

public class InsightItemViewModel
{
    public string Title { get; set; } = string.Empty;
    public string Tone { get; set; } = "info";
}