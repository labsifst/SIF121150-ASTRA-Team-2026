using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class VActiveReservation
{
    public Guid? Id { get; set; }

    public Guid? GroupId { get; set; }

    public Guid? RoomId { get; set; }

    public string? RoomName { get; set; }

    public string? RoomCode { get; set; }

    public DateOnly? ReservationDate { get; set; }

    public TimeOnly? StartTime { get; set; }

    public TimeOnly? EndTime { get; set; }

    public string? ActivityName { get; set; }

    public string? Organization { get; set; }

    public int? ParticipantCount { get; set; }
}
