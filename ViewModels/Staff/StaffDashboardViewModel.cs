using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.ViewModels.Staff;

public class StaffDashboardViewModel
{
    public List<StatCardViewModel> Stats { get; set; } = [];
    public List<VerificationQueueItemViewModel> QueueItems { get; set; } = [];
    public List<string> ApprovedAgenda { get; set; } = [];
    public List<VerificationHistoryItemViewModel> VerificationHistory { get; set; } = [];
    public List<string> Shortcuts { get; set; } = [];
    public List<NodinQueueItemViewModel> NodinQueue { get; set; } = [];
}

public class VerificationQueueItemViewModel
{
    public Guid ReservationId { get; set; }
    public string Applicant { get; set; } = string.Empty;
    public string Activity { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusBadge { get; set; } = "default";
    public string Priority { get; set; } = string.Empty;
    public string PriorityBadge { get; set; } = "default";
    public string PriorityReason { get; set; } = string.Empty;
    public string TimeRange { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    /// <summary>Tanggal kegiatan, mis. "25 Apr 2026".</summary>
    public string EventDate { get; set; } = string.Empty;
    /// <summary>Kunci urut tanggal kegiatan (yyyyMMdd).</summary>
    public string EventDateSort { get; set; } = string.Empty;
    /// <summary>Kunci urut waktu pengajuan (yyyyMMddHHmmss).</summary>
    public string SubmittedSort { get; set; } = string.Empty;
}

public class VerificationHistoryItemViewModel
{
    public string Applicant { get; set; } = string.Empty;
    public string Activity { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string TimeRange { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusBadge { get; set; } = "default";
    public string Date { get; set; } = string.Empty;
}

public class NodinQueueItemViewModel
{
    public Guid ReservationId { get; set; }
    public string Applicant { get; set; } = string.Empty;
    public string Activity { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string EventDate { get; set; } = string.Empty;
}
