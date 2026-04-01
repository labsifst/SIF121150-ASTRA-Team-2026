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
    public string Name { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
}

public class CalendarDayViewModel
{
    public string DayLabel { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
}