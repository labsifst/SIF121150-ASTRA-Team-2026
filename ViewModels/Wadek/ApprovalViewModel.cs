using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;

namespace Astra.Mvc.ViewModels.Wadek;

public class ApprovalViewModel
{
    public string ReservationId { get; set; } = string.Empty;
    public string Activity { get; set; } = string.Empty;
    public string Applicant { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string EventDate { get; set; } = string.Empty;
    public string TimeRange { get; set; } = string.Empty;
    public string ProposedRoom { get; set; } = string.Empty;
    public string RoomCapacityText { get; set; } = string.Empty;
    public List<FacilityItemViewModel> RoomFacilities { get; set; } = [];
    public int MatchScore { get; set; }
    public int Conflicts { get; set; }
    public string DocumentStatus { get; set; } = string.Empty;

    public List<string> Documents { get; set; } = [];

    public List<ApprovalConsiderationItemViewModel> Considerations { get; set; } = [];
    public List<TimelineStepViewModel> Steps { get; set; } = [];
}

public class ApprovalConsiderationItemViewModel
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}