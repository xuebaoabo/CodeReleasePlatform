namespace CodeReleasePlatform.Web.Models;

// 部署状态枚举，用于跟踪部署进度与运行态。
public enum DeploymentStatus
{
    Pending = 0,
    Running = 1,
    Success = 2,
    Failed = 3,
    Stopped = 4
}
