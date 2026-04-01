using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.ViewModels.Wadek;

public class WadekDashboardViewModel
{
    public List<StatCardViewModel> Stats { get; set; } = [];
    public List<ApprovalQueueItemViewModel> QueueItems { get; set; } = [];
}

public class ApprovalQueueItemViewModel
{
    public string Applicant { get; set; } = string.Empty;
    public string Activity { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
}