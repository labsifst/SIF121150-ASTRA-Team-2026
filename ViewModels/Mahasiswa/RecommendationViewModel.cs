namespace Astra.Mvc.ViewModels.Mahasiswa;

public class RecommendationViewModel
{
    public string Date { get; set; } = string.Empty;
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string Keyword { get; set; } = string.Empty;
    public List<string> SelectedFacilities { get; set; } = [];
    public List<string> FacilityOptions { get; set; } = [];

    public bool HasSearch { get; set; }
    public string Notice { get; set; } = string.Empty;
    public int HiddenBusyCount { get; set; }
    public int HiddenLectureCount { get; set; }
    public List<RecommendedRoomViewModel> Results { get; set; } = [];

    public double WeightAvailability { get; set; }
    public double WeightFeasibility { get; set; }
    public double WeightCapacity { get; set; }
    public double WeightHistory { get; set; }
}

public class RecommendedRoomViewModel
{
    public string RoomId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int CapacityMax { get; set; }
    public bool RequiresLabPermit { get; set; }

    public string Facilities { get; set; } = string.Empty;
    public List<FacilityItemViewModel> FacilityItems { get; set; } = [];

    public int Score { get; set; }

    public int AvailabilityValue { get; set; }
    public int FeasibilityValue { get; set; }
    public int CapacityValue { get; set; }
    public int HistoryValue { get; set; }
    public double AvailabilityPoints { get; set; }
    public double FeasibilityPoints { get; set; }
    public double CapacityPoints { get; set; }
    public double HistoryPoints { get; set; }

    public int ApprovedCount { get; set; }
    public int DecidedCount { get; set; }
}