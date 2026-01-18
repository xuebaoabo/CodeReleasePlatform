namespace CodeReleasePlatform.Web.Models;

public partial class RelRelease
{
    // 包类型（见 ReleasePackageType），用于驱动部署策略。
    public int PackageType { get; set; }
}
