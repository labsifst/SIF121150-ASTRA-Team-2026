using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class SawCriterion
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public decimal Weight { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public DateTime UpdatedAt { get; set; }

    public virtual ICollection<SawScore> SawScores { get; set; } = new List<SawScore>();
}
