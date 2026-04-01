namespace Astra.Mvc.ViewModels.Common;

public class SidebarItemViewModel
{
    public string Icon { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string Controller { get; set; } = "Dashboard";
    public string Action { get; set; } = "Index";
    public bool IsActive { get; set; }
}