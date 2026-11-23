using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;

namespace Astra.Mvc.ViewModels.Wadek;

/// <summary>
/// Dipakai bersama oleh halaman Persetujuan Wakil Dekan 3 dan Bagian Umum
/// (partial /Views/Shared/Partials/_ApprovalWorkspace.cshtml).
/// </summary>
public class ApprovalViewModel
{
    /// <summary>Controller tujuan aksi: "Wadek3" atau "Kabag".</summary>
    public string Area { get; set; } = "Wadek3";
    public string ApproverLabel { get; set; } = "Wakil Dekan 3";

    public string ReservationId { get; set; } = string.Empty;
    public string Activity { get; set; } = string.Empty;
    public string Applicant { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string RequesterType { get; set; } = string.Empty;
    public string EventDate { get; set; } = string.Empty;
    public string TimeRange { get; set; } = string.Empty;
    public int Participants { get; set; }
    public string ProposedRoom { get; set; } = string.Empty;
    public string RoomCapacityText { get; set; } = string.Empty;
    public List<FacilityItemViewModel> RoomFacilities { get; set; } = [];
    public int MatchScore { get; set; }
    public int Conflicts { get; set; }
    public string DocumentStatus { get; set; } = string.Empty;

    public string StatusLabel { get; set; } = string.Empty;
    public string StatusBadge { get; set; } = "info";
    public string PriorityLevel { get; set; } = string.Empty;
    public string PriorityBadge { get; set; } = "default";
    public string PriorityReason { get; set; } = string.Empty;
    public string VerifierNote { get; set; } = string.Empty;

    public List<string> Documents { get; set; } = [];
    public List<ApprovalDocumentViewModel> DocumentItems { get; set; } = [];

    public List<ApprovalConsiderationItemViewModel> Considerations { get; set; } = [];
    public List<TimelineStepViewModel> Steps { get; set; } = [];

    /// <summary>Seluruh antrean keputusan (sama dengan daftar di dashboard).</summary>
    public List<ApprovalQueueItemViewModel> Queue { get; set; } = [];
}

public class ApprovalDocumentViewModel
{
    public string Label { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public bool IsImage { get; set; }
}

public class ApprovalConsiderationItemViewModel
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}
