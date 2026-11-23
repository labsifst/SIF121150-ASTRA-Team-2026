using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.ViewModels.Wadek;

public class WadekDashboardViewModel
{
    public List<StatCardViewModel> Stats { get; set; } = [];
    public List<ApprovalQueueItemViewModel> QueueItems { get; set; } = [];
    public List<ApprovalHistoryItemViewModel> ApprovalHistory { get; set; }
    = new();
}

public class ApprovalQueueItemViewModel
{
    public string Applicant { get; set; } = string.Empty;
    public string Activity { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusBadge { get; set; } = "info";
    public string EventDate { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string PriorityBadge { get; set; } = "default";
    public string PriorityReason { get; set; } = string.Empty;
    public Guid ReservationId { get; set; }
    public bool IsSelected { get; set; }
}

public class ApprovalHistoryItemViewModel
{
    public string Applicant { get; set; } = "";
    public string Activity { get; set; } = "";
    public string Room { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string TimeRange { get; set; } = string.Empty;

    public string Status { get; set; } = "";
    public string StatusBadge { get; set; } = "default";
    public string Note { get; set; } = "";
    public string Date { get; set; } = "";
}
