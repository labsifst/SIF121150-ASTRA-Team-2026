using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class Approval
{
    public Guid Id { get; set; }

    public Guid ReservationId { get; set; }

    public Guid ApproverId { get; set; }

    public string Status { get; set; } = null!;

    public string? Notes { get; set; }

    public DateTime ActionDate { get; set; }

    public virtual User Approver { get; set; } = null!;

    public virtual Reservation Reservation { get; set; } = null!;
}
