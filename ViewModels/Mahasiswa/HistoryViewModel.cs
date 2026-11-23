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
    public Guid ReservationId { get; set; }
    public string StatusBadge { get; set; } = "default";
    public string StatusDescription { get; set; } = string.Empty;
    /// <summary>True bila statusnya "Dikembalikan (Revisi)" -> tampilkan tombol Ajukan ulang.</summary>
    public bool CanResubmit { get; set; }
    public string Activity { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Actor { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public string NodinPath { get; set; } = string.Empty;
    public List<string> Attachments { get; set; } = [];
}