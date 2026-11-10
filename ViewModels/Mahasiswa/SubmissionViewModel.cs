using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;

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
    // ActivityType (jenis kegiatan) sudah dihapus
    public string RequiredFacilities { get; set; } = string.Empty;
    public string? SelectedRoomId { get; set; }
    public string SelectedRoomName { get; set; } = string.Empty;

    public List<RoomAvailabilityItemViewModel> RoomOptions { get; set; } = new();
    public string Notice { get; set; } = string.Empty;

    public List<RoomCardViewModel> Recommendations { get; set; } = [];
    public List<string> Attachments { get; set; } = [];
    public List<TimelineStepViewModel> SubmissionSteps { get; set; } = [];
}