using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class SawScore
{
    public Guid RoomId { get; set; }

    public int CriteriaId { get; set; }

    public int? ParticipantCountRef { get; set; }

    public Guid? ReservationId { get; set; }

    public decimal RawValue { get; set; }

    public decimal? NormalizedValue { get; set; }

    public decimal? WeightedScore { get; set; }

    public DateTime CalculatedAt { get; set; }

    public virtual SawCriterion Criteria { get; set; } = null!;

    public virtual Reservation? Reservation { get; set; }

    public virtual Room Room { get; set; } = null!;
}
