using System;

namespace CodeReleasePlatform.Web.Models;

public partial class RelSqlPackage
{
    public long Id { get; set; }

    public string Name { get; set; } = null!;

    public string Version { get; set; } = null!;

    public string Edition { get; set; } = null!;

    public string PackagePath { get; set; } = null!;

    public string? PackageSha256 { get; set; }

    public long? PackageSize { get; set; }

    public bool IsEnabled { get; set; }

    public bool IsDeleted { get; set; }

    public string? UploadedBy { get; set; }

    public DateTime UploadedAt { get; set; }

    public byte[] Rv { get; set; } = null!;
}
