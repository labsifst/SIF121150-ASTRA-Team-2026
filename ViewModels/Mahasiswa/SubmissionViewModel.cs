using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.ViewModels.Mahasiswa;

public class SubmissionViewModel
{
    public string ActivityName { get; set; } = string.Empty;
    public string Organization { get; set; } = string.Empty;
    public string EventDate { get; set; } = string.Empty;
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int Participants { get; set; }
    public string Description { get; set; } = string.Empty;
    public string ActivityType { get; set; } = string.Empty;
    public string RequiredFacilities { get; set; } = string.Empty;
    public List<RoomCardViewModel> Recommendations { get; set; } = [];
    public List<string> Attachments { get; set; } = [];
    public List<TimelineStepViewModel> SubmissionSteps { get; set; } = [];
}