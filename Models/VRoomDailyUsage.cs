using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class VRoomDailyUsage
{
    public Guid? RoomId { get; set; }

    public DateOnly? ReservationDate { get; set; }

    public decimal? TotalHoursUsed { get; set; }

    public decimal? FreeHours { get; set; }
}
