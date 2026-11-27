using System.ComponentModel.DataAnnotations;

namespace Astra.Mvc.ViewModels.Common;

public class RegisterViewModel
{
    [Required(ErrorMessage = "Nama lengkap wajib diisi.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "NIM / NIP wajib diisi.")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email wajib diisi.")]
    [EmailAddress(ErrorMessage = "Format email tidak valid.")]
    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    [Required(ErrorMessage = "Kata sandi wajib diisi.")]
    [MinLength(6, ErrorMessage = "Kata sandi minimal 6 karakter.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Konfirmasi kata sandi wajib diisi.")]
    [Compare("Password", ErrorMessage = "Konfirmasi kata sandi tidak cocok.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}