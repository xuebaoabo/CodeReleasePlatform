namespace CodeReleasePlatform.Web;

/// <summary>
/// 安装器构建配置项（运行时 EXE 与 manifest 模板路径）。
/// </summary>
public class InstallerBuildOptions
{
    public string? RuntimeExePath { get; set; }

    public string? ManifestTemplatePath { get; set; }
}
