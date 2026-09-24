using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class Room
{
    public Guid Id { get; set; }

    public string RoomName { get; set; } = null!;

    public string? RoomCode { get; set; }

    public int? Floor { get; set; }

    public string? Building { get; set; }

    public string? Location { get; set; }

    public int CapacityMin { get; set; }

    public int CapacityDefault { get; set; }

    public int CapacityMax { get; set; }

    public bool IsActive { get; set; }

    public bool RequiresLabPermit { get; set; }

    public string? Notes { get; set; }

    public string? Description { get; set; }
    public List<string> ImageUrls { get; set; } = new();

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();

    public virtual ICollection<SawScore> SawScores { get; set; } = new List<SawScore>();

    public virtual ICollection<Schedule> Schedules { get; set; } = new List<Schedule>();
}
