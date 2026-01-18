using System;
using System.Collections.Generic;

namespace CodeReleasePlatform.Web.Models;

public partial class RelDeployment
{
    public long Id { get; set; }

    public long ReleaseId { get; set; }

    public long EnvId { get; set; }

    public int Status { get; set; }

    public string? DeployPath { get; set; }

    public int? BackendPort { get; set; }

    public string? PublicUrl { get; set; }

    public DateTime? StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public string? ErrorMessage { get; set; }

    public string? Operator { get; set; }

    public byte[] Rv { get; set; } = null!;

    public virtual RelEnvironment Env { get; set; } = null!;

    public virtual RelRelease Release { get; set; } = null!;
}
