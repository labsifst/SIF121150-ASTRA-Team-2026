using Astra.Mvc.ViewModels.Common;
using Astra.Mvc.ViewModels.Mahasiswa;

namespace Astra.Mvc.ViewModels.Staff;

public class RoomManagementViewModel
{
    public List<StatCardViewModel> Stats { get; set; } = [];
    public List<RoomInventoryItemViewModel> Rooms { get; set; } = [];
    public RoomInventoryItemViewModel SelectedRoom { get; set; } = new();
}

public class RoomInventoryItemViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string Features { get; set; } = string.Empty;
    public List<FacilityItemViewModel> FacilityItems { get; set; } = [];
    public bool RequiresLabPermit { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public List<string> ImageUrls { get; set; } = new();
}

public class RoomFormViewModel
{
    public Guid? Id { get; set; }
    public string RoomName { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Facilities { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public bool RequiresLabPermit { get; set; }
    public string Status { get; set; } = "Layak";
    public string Description { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public List<string> ImageUrls { get; set; } = new();
}