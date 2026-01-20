using System;

namespace CodeReleasePlatform.Web.Models;

public partial class RelInstallerPackage
{
    public long Id { get; set; }

    public long AppId { get; set; }

    public long FrontReleaseId { get; set; }

    public long BackReleaseId { get; set; }

    public long StartPackageId { get; set; }

    public string? ManifestJson { get; set; }

    public string PackagePath { get; set; } = null!;

    public string? PackageSha256 { get; set; }

    public long? PackageSize { get; set; }

    public string? GeneratedBy { get; set; }

    public DateTime GeneratedAt { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] Rv { get; set; } = null!;

    public virtual RelApp App { get; set; } = null!;

    public virtual RelRelease FrontRelease { get; set; } = null!;

    public virtual RelRelease BackRelease { get; set; } = null!;

    public virtual RelStarterPackage StartPackage { get; set; } = null!;
}
