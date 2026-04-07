using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class VAvailableRoom
{
    public Guid? Id { get; set; }

    public string? RoomName { get; set; }

    public string? RoomCode { get; set; }

    public int? Floor { get; set; }

    public string? Building { get; set; }

    public string? Location { get; set; }

    public int? CapacityMin { get; set; }

    public int? CapacityDefault { get; set; }

    public int? CapacityMax { get; set; }

    public bool? RequiresLabPermit { get; set; }

    public string? Notes { get; set; }

    public string? Description { get; set; }
}
