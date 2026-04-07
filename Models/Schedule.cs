using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class Schedule
{
    public Guid Id { get; set; }

    public Guid RoomId { get; set; }

    public DateOnly SlotDate { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public string? Label { get; set; }

    public Guid? ReservationId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Reservation? Reservation { get; set; }

    public virtual Room Room { get; set; } = null!;
}
