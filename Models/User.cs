using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class User
{
    public Guid Id { get; set; }
    public string Username { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public string Password { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string? PhoneNumber { get; set; }
    public string? ProfilePicturePath { get; set; }
    public int RoleId { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Nomor Induk Mahasiswa — diisi untuk role mahasiswa</summary>
    public string? Nim { get; set; }

    /// <summary>Nomor Induk Pegawai — diisi untuk role staf/kabag/wadek</summary>
    public string? Nip { get; set; }

    public virtual ICollection<Approval> Approvals { get; set; } = new List<Approval>();
    public virtual ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public virtual Role Role { get; set; } = null!;
    public virtual ICollection<Session> Sessions { get; set; } = new List<Session>();
}
