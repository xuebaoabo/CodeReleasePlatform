using System;
using System.Collections.Generic;

namespace CodeReleasePlatform.Web.Models;

public partial class RelRelease
{
    public long Id { get; set; }

    public long AppId { get; set; }

    public string Version { get; set; } = null!;

    public string? ManifestJson { get; set; }

    public string PackagePath { get; set; } = null!;

    public string? PackageSha256 { get; set; }

    public long? PackageSize { get; set; }

    public string? UploadedBy { get; set; }

    public DateTime UploadedAt { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] Rv { get; set; } = null!;

    public virtual RelApp App { get; set; } = null!;

    public virtual ICollection<RelDeployment> RelDeployments { get; set; } = new List<RelDeployment>();
}
