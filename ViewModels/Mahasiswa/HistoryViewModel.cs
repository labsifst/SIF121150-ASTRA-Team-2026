using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.ViewModels.Mahasiswa;

public class HistoryViewModel
{
    public List<StatCardViewModel> Stats { get; set; } = [];
    public List<HistoryItemViewModel> Items { get; set; } = [];
    public HistoryItemViewModel SelectedItem { get; set; } = new();
}

public class HistoryItemViewModel
{
    public string Activity { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Actor { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public string NodinPath { get; set; } = string.Empty;
    public List<string> Attachments { get; set; } = [];
}