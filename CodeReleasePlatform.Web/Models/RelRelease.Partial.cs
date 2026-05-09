namespace CodeReleasePlatform.Web.Models;

/// <summary>
/// 版本包实体扩展字段，承载包类型与预解压部署目录状态。
/// </summary>
public partial class RelRelease
{
    /// <summary>
    /// 包类型（见 ReleasePackageType），用于驱动部署策略。
    /// </summary>
    public int PackageType { get; set; }

    /// <summary>
    /// 是否已经预解压到部署目录。
    /// </summary>
    public bool IsPrepared { get; set; }

    /// <summary>
    /// 版本包预解压后的部署目录。
    /// </summary>
    public string? PreparedPath { get; set; }

    /// <summary>
    /// 添加到部署目录的时间。
    /// </summary>
    public DateTime? PreparedAt { get; set; }

    /// <summary>
    /// 添加到部署目录的操作人。
    /// </summary>
    public string? PreparedBy { get; set; }
}
