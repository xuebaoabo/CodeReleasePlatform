namespace CodeReleasePlatform.Web.Models;

public partial class RelDeployment
{
    // 启动命令（可覆盖环境默认值）。
    public string? StartCommand { get; set; }

    // 启动后的进程号，便于停止旧版本。
    public int? ProcessId { get; set; }

    // 前端部署：nginx 可执行文件路径。
    public string? NginxExePath { get; set; }

    // 前端部署：nginx.conf 内容（可在页面编辑）。
    public string? NginxConfText { get; set; }

    // 前端部署：对外服务地址。
    public string? FrontendHost { get; set; }

    public int? FrontendPort { get; set; }

    // 前端部署：后端 API 代理地址。
    public string? BackendHost { get; set; }
}
