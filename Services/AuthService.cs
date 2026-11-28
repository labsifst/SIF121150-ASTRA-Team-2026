using ASTRA.Models;
using Microsoft.EntityFrameworkCore;

namespace ASTRA.Services;

public class AuthService
{
    public const string SessionTokenKey = "Auth.Token";
    public const string SessionUserIdKey = "Auth.UserId";
    public const string SessionRoleKey = "Auth.RoleKey";
    public const string SessionRoleNameKey = "Auth.RoleName";      // nilai enum asli: mahasiswa | dosen | kaprodi | dst
    public const string SessionRoleDisplayKey = "Auth.RoleDisplayName";
    public const string SessionUnitNameKey = "Auth.UnitName";
    public const string SessionAvatarTextKey = "Auth.AvatarText";
    public const string SessionFullNameKey = "Auth.FullName";
    public const string SessionUsernameKey = "Auth.Username";
    public const string SessionEmailKey = "Auth.Email";
    public const string SessionPhoneKey = "Auth.PhoneNumber";
    public const string SessionNimKey = "Auth.Nim";

    private readonly AstraDbContext _db;

    public AuthService(AstraDbContext db) => _db = db;

    public async Task<AuthLoginResult> LoginAsync(string campusId, string password)
    {
        campusId = (campusId ?? string.Empty).Trim();
        password = (password ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(campusId) || string.IsNullOrWhiteSpace(password))
            return AuthLoginResult.Fail("NIM / NIP dan password wajib diisi.");

        try
        {
            var user = await _db.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.IsActive &&
                    (u.Username == campusId ||
                     u.Email == campusId ||
                     u.Nim == campusId ||
                     u.Nip == campusId));

            if (user is null)
                return AuthLoginResult.Fail("Akun tidak ditemukan. Periksa kembali NIM / NIP Anda.");

            if (!VerifyPassword(user, password))
                return AuthLoginResult.Fail("Password yang Anda masukkan tidak sesuai.");

            var roleKey = ResolveRoleKey(user);
            var token = Guid.NewGuid().ToString("N");

            _db.Sessions.Add(new Session
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Token = token,
                ExpiresAt = DateTime.UtcNow.AddHours(8),
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            return AuthLoginResult.Success(token, BuildAuthenticatedUser(user, roleKey));
        }
        catch (Exception ex)
        {
            // Tampilkan pesan error lengkap langsung ke user (SEMENTARA untuk debug)
            var detail = ex.InnerException is not null
                ? $"{ex.GetType().Name}: {ex.Message} | Inner: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}"
                : $"{ex.GetType().Name}: {ex.Message}";
            return AuthLoginResult.Fail($"[DEBUG] {detail}");
        }
    }

    public async Task LogoutAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;

        try
        {
            var session = await _db.Sessions.FirstOrDefaultAsync(s => s.Token == token);
            if (session is null) return;
            _db.Sessions.Remove(session);
            await _db.SaveChangesAsync();
        }
        catch { /* session cleanup gagal — tidak perlu throw */ }
    }

    public async Task<(bool IsSuccess, string Message)> RegisterAsync(
        string fullName,
        string username,
        string email,
        string? phoneNumber,
        string password)
    {
        username = (username ?? string.Empty).Trim();
        email = (email ?? string.Empty).Trim();
        password = (password ?? string.Empty).Trim();

        try
        {
            var isExist = await _db.Users.AnyAsync(u =>
                u.Username == username || u.Email == email || u.Nim == username);

            if (isExist)
                return (false, "NIM / NIP atau Email sudah terdaftar.");

            var studentRole = await _db.Roles
                .FirstOrDefaultAsync(r => r.RoleName == UserRole.mahasiswa);

            var now = DateTime.UtcNow;
            var newUser = new User
            {
                Id = Guid.NewGuid(),
                FullName = fullName.Trim(),
                Username = username,
                Nim = username,
                Email = email,
                PhoneNumber = phoneNumber?.Trim(),
                Password = password,
                RoleId = studentRole?.Id ?? 1,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            _db.Users.Add(newUser);
            await _db.SaveChangesAsync();

            return (true, "Registrasi berhasil! Silakan login menggunakan akun Anda.");
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException is not null
                ? $"{ex.Message} | {ex.InnerException.Message}"
                : ex.Message;
            return (false, $"Gagal menyimpan akun: {detail}");
        }
    }

    public async Task<AuthenticatedUser?> GetAuthenticatedUserAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;

        try
        {
            var session = await _db.Sessions
                .Include(s => s.User).ThenInclude(u => u.Role)
                .FirstOrDefaultAsync(s => s.Token == token && s.ExpiresAt > DateTime.UtcNow);

            if (session?.User is null) return null;

            var roleKey = ResolveRoleKey(session.User);
            return BuildAuthenticatedUser(session.User, roleKey);
        }
        catch { return null; }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static bool VerifyPassword(User user, string password) =>
        string.Equals(user.Password, password, StringComparison.Ordinal);

    private static AuthenticatedUser BuildAuthenticatedUser(User user, string roleKey)
    {
        var roleName = user.Role?.RoleName.ToString() ?? string.Empty;
        var rp = GetRoleProfile(user, roleKey);
        var identityNumber = !string.IsNullOrWhiteSpace(user.Nim) ? user.Nim : user.Nip;

        return new AuthenticatedUser(
            user.Id, roleKey, roleName, rp.DisplayName, rp.UnitName, rp.AvatarText,
            user.FullName, user.Username, user.Email, user.PhoneNumber, identityNumber);
    }

    /// <summary>
    /// Tentukan roleKey dari role_name enum (primary) → RoleId (secondary) → Description (fallback).
    /// role_name dari DB: mahasiswa, staf_akademik, kepala_bagian, wakil_dekan
    /// </summary>
    private static string ResolveRoleKey(User user)
    {
        // Primary: pakai UserRole enum — langsung match dengan nilai PostgreSQL enum
        if (user.Role is not null)
        {
            return user.Role.RoleName switch
            {
                UserRole.mahasiswa => "Mahasiswa",
                UserRole.staf_akademik => "StaffAkademik",
                UserRole.kepala_bagian => "Kabag",
                UserRole.wakil_dekan => "Wadek3",
                UserRole.dosen => "Mahasiswa",
                UserRole.kaprodi => "Mahasiswa",
                _ => string.Empty
            };
        }

        // Fallback: pakai RoleId jika Role tidak ter-include
        return user.RoleId switch
        {
            1 => "Mahasiswa",
            2 => "StaffAkademik",
            3 => "Kabag",
            4 => "Wadek3",
            _ => "Mahasiswa"
        };
    }

    private static RoleProfile GetRoleProfile(User user, string roleKey)
    {
        // Prioritas 1: baca dari enum RoleName asli di database
        if (user.Role is not null)
        {
            return user.Role.RoleName switch
            {
                UserRole.mahasiswa     => new("Mahasiswa", "FST UIN Sunan Ampel Surabaya", "M", "Mahasiswa"),
                UserRole.dosen         => new("Dosen", "FST UIN Sunan Ampel Surabaya", "D", "Dosen"),
                UserRole.kaprodi       => new("Kaprodi", "FST UIN Sunan Ampel Surabaya", "KP", "Kaprodi"),
                UserRole.staf_akademik => new("Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", "Staf Akademik"),
                UserRole.kepala_bagian => new("Kepala Bagian", "FST UIN Sunan Ampel Surabaya", "K", "Kepala Bagian"),
                UserRole.wakil_dekan   => new("Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", "Wakil Dekan 3"),
                _                      => new("Pengguna", "FST UIN Sunan Ampel Surabaya", "A", "Pengguna")
            };
        }

        // Prioritas 2: fallback berdasarkan RoleId di tabel users
        return user.RoleId switch
        {
            1 => new("Mahasiswa", "FST UIN Sunan Ampel Surabaya", "M", "Mahasiswa"),
            2 => new("Staf Akademik", "FST UIN Sunan Ampel Surabaya", "SA", "Staf Akademik"),
            3 => new("Kepala Bagian", "FST UIN Sunan Ampel Surabaya", "K", "Kepala Bagian"),
            4 => new("Wakil Dekan 3", "FST UIN Sunan Ampel Surabaya", "W3", "Wakil Dekan 3"),
            5 => new("Dosen", "FST UIN Sunan Ampel Surabaya", "D", "Dosen"),
            6 => new("Kaprodi", "FST UIN Sunan Ampel Surabaya", "KP", "Kaprodi"),
            _ => new("Pengguna", "FST UIN Sunan Ampel Surabaya", "A", "Pengguna")
        };
    }

    private sealed record RoleProfile(
        string DisplayName, string UnitName, string AvatarText, string DefaultFullName);
}

// ── Value objects ─────────────────────────────────────────────────────────────

public sealed record AuthenticatedUser(
    Guid? UserId,
    string RoleKey,
    string RoleName,
    string RoleDisplayName,
    string UnitName,
    string AvatarText,
    string FullName,
    string Username,
    string Email,
    string? PhoneNumber,
    string? Nim
);

public sealed record AuthLoginResult(bool IsSuccess, string Message, string Token, AuthenticatedUser? User)
{
    public static AuthLoginResult Success(string token, AuthenticatedUser user, string message = "Login berhasil.") =>
        new(true, message, token, user);

    public static AuthLoginResult Fail(string message) =>
        new(false, message, string.Empty, null);
}
