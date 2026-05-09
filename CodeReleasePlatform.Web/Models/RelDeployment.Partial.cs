namespace CodeReleasePlatform.Web.Models;

/// <summary>
/// 部署记录的自定义扩展字段。
/// </summary>
public partial class RelDeployment
{
    // 启动命令（可覆盖环境默认值）。
    public string? StartCommand { get; set; }

    // 启动后的进程号，便于停止旧版本。
    public int? ProcessId { get; set; }

    // 前端部署：nginx 可执行文件路径。
    public string? NginxExePath { get; set; }

    /// <summary>
    /// 前端部署选用的系统 NGINX 配置来源。
    /// </summary>
    public long? NginxInstanceId { get; set; }

    // 前端部署：nginx.conf 内容（可在页面编辑）。
    public string? NginxConfText { get; set; }

    // 前端部署：对外服务地址。
    public string? FrontendHost { get; set; }

    public int? FrontendPort { get; set; }

    // 前端部署：后端 API 代理地址。
    public string? BackendHost { get; set; }
}
