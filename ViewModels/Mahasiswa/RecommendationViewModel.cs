namespace Astra.Mvc.ViewModels.Mahasiswa;

public class RecommendationViewModel
{
    public string Date { get; set; } = string.Empty;
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string SelectedRoomId { get; set; } = string.Empty;
    public string SelectedRoomName { get; set; } = string.Empty;
    public string SelectedRoomLocation { get; set; } = string.Empty;
    public string SelectedRoomFacilities { get; set; } = string.Empty;
    public bool HasSearch { get; set; }
    public List<RecommendedRoomViewModel> Results { get; set; } = [];
}

public class RecommendedRoomViewModel
{
    public string RoomId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Facilities { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int Score { get; set; }
}
