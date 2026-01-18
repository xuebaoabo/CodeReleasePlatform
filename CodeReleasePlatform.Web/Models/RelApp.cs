using System;
using System.Collections.Generic;

namespace CodeReleasePlatform.Web.Models;

public partial class RelApp
{
    public long Id { get; set; }

    public string AppKey { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsEnabled { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public byte[] Rv { get; set; } = null!;

    public virtual ICollection<RelRelease> RelReleases { get; set; } = new List<RelRelease>();
}
