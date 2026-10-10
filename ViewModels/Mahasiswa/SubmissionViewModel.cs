using Astra.Mvc.ViewModels.Common;
using Microsoft.AspNetCore.Mvc.Rendering;

public class SubmissionViewModel
{
    public string BorrowerName { get; set; } = string.Empty;
    public string BorrowerIdentifier { get; set; } = string.Empty;
    public string ActivityName { get; set; } = string.Empty;
    public string Organization { get; set; } = string.Empty;
    public string LetterNumber { get; set; } = string.Empty;
    public DateTime? EventDate { get; set; } = DateTime.Today;
    public TimeSpan? StartTime { get; set; }
    public TimeSpan? EndTime { get; set; }
    public int Participants { get; set; }
    public string Description { get; set; } = string.Empty;
    public string ActivityType { get; set; } = string.Empty;
    public string RequiredFacilities { get; set; } = string.Empty;
    public string? SelectedRoomId { get; set; }
    public string SelectedRoomName { get; set; } = string.Empty;
    public List<SelectListItem> RoomOptions { get; set; } = new();

    public List<RoomCardViewModel> Recommendations { get; set; } = [];
    public List<string> Attachments { get; set; } = [];
    public List<TimelineStepViewModel> SubmissionSteps { get; set; } = [];
}
