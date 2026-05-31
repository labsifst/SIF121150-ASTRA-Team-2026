using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.ViewModels.Staff;

public class StaffDashboardViewModel
{
    public List<StatCardViewModel> Stats { get; set; } = [];
    public List<VerificationQueueItemViewModel> QueueItems { get; set; } = [];
    public List<string> ApprovedAgenda { get; set; } = [];
    public List<string> Shortcuts { get; set; } = [];
}

public class VerificationQueueItemViewModel
{
    public string Applicant { get; set; } = string.Empty;
    public string Activity { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string TimeRange { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
}
