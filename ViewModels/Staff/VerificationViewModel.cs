namespace Astra.Mvc.ViewModels.Staff;

public class VerificationViewModel
{
    public Guid? ReservationId { get; set; }
    public string Applicant { get; set; } = string.Empty;
    public string Activity { get; set; } = string.Empty;
    public string Organization { get; set; } = string.Empty;
    public string RequesterType { get; set; } = string.Empty;
    public string NextApprover { get; set; } = string.Empty;
    public string PriorityLevel { get; set; } = string.Empty;
    public string PriorityBadge { get; set; } = "default";
    public string PriorityReason { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public string Nim { get; set; } = string.Empty;
    public string Room { get; set; } = string.Empty;
    public string EventDate { get; set; } = string.Empty;
    public string TimeRange { get; set; } = string.Empty;
    public int Participants { get; set; }
    public List<VerificationCheckItemViewModel> Checks { get; set; } = [];
    public List<string> Documents { get; set; } = [];
    public List<VerificationDocumentViewModel> DocumentItems { get; set; } = [];
    public List<AuditTrailItemViewModel> AuditTrail { get; set; } = [];
}

public class VerificationCheckItemViewModel
{
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public class AuditTrailItemViewModel
{
    public string Activity { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
}

public class VerificationDocumentViewModel
{
    public string Label { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string FileName => System.IO.Path.GetFileName(Path);
    public bool IsImage =>
        FileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
        FileName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
        FileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
}
