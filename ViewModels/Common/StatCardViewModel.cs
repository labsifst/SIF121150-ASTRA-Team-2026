namespace Astra.Mvc.ViewModels.Common;

public class StatCardViewModel
{
    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string Tone { get; set; } = "default";
    /// <summary>Nama ikon (lihat UiIcons). Kosong = tanpa ikon.</summary>
    public string Icon { get; set; } = string.Empty;
}