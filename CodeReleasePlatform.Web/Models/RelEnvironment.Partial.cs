namespace CodeReleasePlatform.Web.Models;

public partial class RelEnvironment
{
    // 环境部署根目录。
    public string? DeployRoot { get; set; }

    // 环境默认启动命令。
    public string? StartCommand { get; set; }

    // 归属应用 ID。
    public long? AppId { get; set; }

    // 环境作用域（前端/后端）。
    public int EnvScope { get; set; }
}
