namespace Astra.Mvc.ViewModels.Mahasiswa;

public class CalendarViewModel
{
    public string MonthLabel { get; set; } = string.Empty;
    public string RoomType { get; set; } = string.Empty;
    public string Building { get; set; } = string.Empty;
    public string SearchKeyword { get; set; } = string.Empty;
    public string SelectedRoom { get; set; } = string.Empty;
    public int SelectedCapacity { get; set; }
    public string SelectedFacilities { get; set; } = string.Empty;
    public string SelectedLocation { get; set; } = string.Empty;
    public List<RoomAvailabilityItemViewModel> Rooms { get; set; } = [];
    public List<CalendarDayViewModel> Days { get; set; } = [];
}

public class RoomAvailabilityItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Building { get; set; } = string.Empty;
    public int? Floor { get; set; }

    public string Facilities { get; set; } = string.Empty;
    public List<FacilityItemViewModel> FacilityItems { get; set; } = [];

    public string Description { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int CapacityMin { get; set; }
    public int CapacityMax { get; set; }
    public bool RequiresLabPermit { get; set; }
    public bool IsAvailable { get; set; }
    public List<string> ImageUrls { get; set; } = new();
}

public class FacilityItemViewModel
{
    public string Name { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-check2-circle";
    public string Tag { get; set; } = string.Empty;
}

public class CalendarDayViewModel
{
    public string DayLabel { get; set; } = string.Empty;
    public string DateValue { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
}