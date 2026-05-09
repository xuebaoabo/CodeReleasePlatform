using System;

namespace CodeReleasePlatform.Web.Models;

/// <summary>
/// 系统可用 NGINX 实例配置。
/// </summary>
public partial class RelNginxInstance
{
    public long Id { get; set; }

    public string Name { get; set; } = null!;

    public string NginxExePath { get; set; } = null!;

    public string? NginxRoot { get; set; }

    public string? Version { get; set; }

    public string? Remark { get; set; }

    public bool IsDefault { get; set; }

    public bool IsEnabled { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public byte[] Rv { get; set; } = null!;
}
