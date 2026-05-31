using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.ViewModels.Mahasiswa;

public class StudentDashboardViewModel
{
    public string HeroTitle { get; set; } = string.Empty;
    public string HeroSubtitle { get; set; } = string.Empty;
    public List<StatCardViewModel> Stats { get; set; } = [];
    public List<RoomCardViewModel> RecommendedRooms { get; set; } = [];
    public List<RoomAvailabilityItemViewModel> Rooms { get; set; } = [];
    public List<TimelineStepViewModel> SubmissionSteps { get; set; } = [];
    public List<string> QuickRecommendations { get; set; } = [];
}
