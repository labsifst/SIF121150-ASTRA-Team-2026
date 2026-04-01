using Astra.Mvc.ViewModels.Common;

namespace Astra.Mvc.ViewModels.Public;

public class LandingPageViewModel
{
    public string AppName { get; set; } = "ASTRA";
    public string Title { get; set; } = "Allocator of Smart Space & Tech Resource Analysis";
    public string Description { get; set; } = string.Empty;
    public LoginViewModel Login { get; set; } = new();
    public List<FeatureCardViewModel> Features { get; set; } = [];
    public List<StatCardViewModel> Stats { get; set; } = [];
}