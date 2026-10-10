namespace Astra.Mvc.ViewModels.Common;

public class ProfileViewModel
{
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? OldPassword { get; set; }
    public string? NewPassword { get; set; }
}