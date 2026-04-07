using System;
using System.Collections.Generic;

namespace ASTRA.Models;

public partial class Role
{
    public int Id { get; set; }

    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<User> Users { get; set; } = new List<User>();
}
