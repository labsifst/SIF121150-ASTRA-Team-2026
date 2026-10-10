using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class Reservation
{
    public Guid Id { get; set; }

    public Guid? GroupId { get; set; }

    public Guid UserId { get; set; }

    public Guid RoomId { get; set; }

    public string? Nim { get; set; }

    public int? Semester { get; set; }

    public string? Prodi { get; set; }

    public string? Organization { get; set; }

    public string ActivityName { get; set; } = null!;

    public int ParticipantCount { get; set; }

    public DateOnly ReservationDate { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public string? NoSurat { get; set; }

    public DateOnly? TanggalSurat { get; set; }

    public string? DocumentPath { get; set; }

    public string? ProposalPath { get; set; }

    public string? SignaturePath { get; set; }

    public decimal? SawScore { get; set; }

    public string? RejectionReason { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual ICollection<Approval> Approvals { get; set; } = new List<Approval>();

    public virtual Room Room { get; set; } = null!;

    public virtual ICollection<SawScore> SawScores { get; set; } = new List<SawScore>();

    public virtual ICollection<Schedule> Schedules { get; set; } = new List<Schedule>();

    public virtual User User { get; set; } = null!;
    public string? NodinNumber { get; set; }
    public string? NodinPath { get; set; }
}
