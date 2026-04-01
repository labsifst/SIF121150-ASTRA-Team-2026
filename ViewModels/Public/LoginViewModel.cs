using System.ComponentModel.DataAnnotations;

namespace Astra.Mvc.ViewModels.Public;

public class LoginViewModel
{
    [Required(ErrorMessage = "NIM / NIP wajib diisi")]
    [Display(Name = "NIM / NIP")]
    public string CampusId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password wajib diisi")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Pilih peran untuk demo tampilan")]
    public string Role { get; set; } = string.Empty;
}