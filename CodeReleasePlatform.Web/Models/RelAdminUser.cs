using System;

namespace CodeReleasePlatform.Web.Models;

/// <summary>
/// 后台管理员用户实体，对应 rel_admin_user。
/// </summary>
public partial class RelAdminUser
{
    public long Id { get; set; }

    public string Username { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public string? DisplayName { get; set; }

    public string RoleCode { get; set; } = null!;

    public bool IsEnabled { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public byte[]? Rv { get; set; }
}
