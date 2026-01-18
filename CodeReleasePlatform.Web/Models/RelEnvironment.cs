using System;
using System.Collections.Generic;

namespace CodeReleasePlatform.Web.Models;

public partial class RelEnvironment
{
    public long Id { get; set; }

    public string EnvKey { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? BaseUrl { get; set; }

    public bool IsEnabled { get; set; }

    public byte[] Rv { get; set; } = null!;

    public virtual ICollection<RelDeployment> RelDeployments { get; set; } = new List<RelDeployment>();
}
