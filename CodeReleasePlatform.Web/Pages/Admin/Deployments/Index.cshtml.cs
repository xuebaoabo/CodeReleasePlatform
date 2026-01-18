using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace CodeReleasePlatform.Web.Pages.Admin.Deployments;

// 部署管理首页：展示已部署环境卡片。
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly DeploymentService _deploymentService;

    public IndexModel(ReleaseDbContext db, DeploymentService deploymentService)
    {
        _db = db;
        _deploymentService = deploymentService;
    }

    public List<EnvironmentCard> Environments { get; set; } = new();

    // 环境卡片视图模型。
    public class EnvironmentCard
    {
        public long EnvId { get; set; }
        public string EnvKey { get; set; } = "";
        public string EnvName { get; set; } = "";
        public string? BaseUrl { get; set; }
        public string? DeployRoot { get; set; }
        public string? LastVersion { get; set; }
        public long? LastDeploymentId { get; set; }
        public int LastStatus { get; set; }
        public int EnvScope { get; set; }
        public string ScopeBadge { get; set; } = "";
        public string StatusBadge { get; set; } = "";
    }

    [BindProperty]
    public long StopDeploymentId { get; set; }

    [BindProperty]
    public long RunDeploymentId { get; set; }

    // 加载已部署环境列表。
    public async Task OnGetAsync()
    {
        var envs = await _db.RelEnvironments
            .AsNoTracking()
            .Where(e => e.RelDeployments.Any())
            .Select(e => new EnvironmentCard
            {
                EnvId = e.Id,
                EnvKey = e.EnvKey,
                EnvName = e.Name,
                BaseUrl = e.BaseUrl,
                DeployRoot = e.DeployRoot,
                EnvScope = e.EnvScope
            })
            .ToListAsync();

        var envIds = envs.Select(e => e.EnvId).ToList();
        if (envIds.Count == 0)
        {
            Environments = envs;
            return;
        }

        // 先取各环境最新部署 ID，再取详情，避免最新记录缺失。
        var latestIds = await _db.RelDeployments
            .AsNoTracking()
            .Where(d => envIds.Contains(d.EnvId))
            .GroupBy(d => d.EnvId)
            .Select(g => new { EnvId = g.Key, DeploymentId = g.Max(x => x.Id) })
            .ToListAsync();

        var idList = latestIds.Select(x => x.DeploymentId).ToList();
        var latestDeployments = await _db.RelDeployments
            .AsNoTracking()
            .Where(d => idList.Contains(d.Id))
            .Select(d => new { d.Id, d.EnvId, d.Status, d.Release.Version })
            .ToListAsync();

        var latest = latestDeployments.ToDictionary(
            x => x.EnvId,
            x => (x.Status, x.Version, x.Id));

        foreach (var env in envs)
        {
            if (latest.TryGetValue(env.EnvId, out var info))
            {
                env.LastVersion = info.Version;
                env.LastDeploymentId = info.Id;
                env.LastStatus = info.Status;
                env.StatusBadge = BuildStatusBadge(info.Status);
            }

            env.ScopeBadge = BuildScopeBadge(env.EnvScope);
        }

        Environments = envs;
    }

    // 手动停止运行中部署。
    public async Task<IActionResult> OnPostStopAsync()
    {
        if (StopDeploymentId <= 0)
        {
            return RedirectToPage();
        }

        await _deploymentService.StopDeploymentAsync(StopDeploymentId);
        return RedirectToPage();
    }

    // 手动启动最新部署版本。
    public async Task<IActionResult> OnPostRunAsync()
    {
        if (RunDeploymentId <= 0)
        {
            return RedirectToPage();
        }

        var deployment = await _db.RelDeployments
            .Include(d => d.Release)
            .ThenInclude(r => r.App)
            .Include(d => d.Env)
            .FirstOrDefaultAsync(d => d.Id == RunDeploymentId);
        if (deployment == null)
        {
            return RedirectToPage();
        }

        var deployPath = deployment.DeployPath;
        if (string.IsNullOrWhiteSpace(deployPath) || !Directory.Exists(deployPath))
        {
            return RedirectToPage();
        }

        if (deployment.Release.PackageType == (int)ReleasePackageType.Frontend)
        {
            if (string.IsNullOrWhiteSpace(deployment.NginxExePath))
            {
                return RedirectToPage();
            }

            await _deploymentService.StartExistingFrontendAsync(deployment.Release, deployment.Env, deployment, deployPath);
        }
        else
        {
            var startCommand = string.IsNullOrWhiteSpace(deployment.StartCommand)
                ? deployment.Env.StartCommand
                : deployment.StartCommand;

            if (string.IsNullOrWhiteSpace(startCommand))
            {
                return RedirectToPage();
            }

            await _deploymentService.StartExistingAsync(deployment.Release, deployment.Env, deployment, deployPath, startCommand);
        }
        return RedirectToPage();
    }

    // 生成状态徽章 HTML。
    private static string BuildStatusBadge(int status)
    {
        var state = (DeploymentStatus)status;
        return state switch
        {
            DeploymentStatus.Pending => "<span class=\"badge bg-secondary\">待部署</span>",
            DeploymentStatus.Running => "<span class=\"badge bg-success\">运行中</span>",
            DeploymentStatus.Success => "<span class=\"badge bg-primary\">已完成</span>",
            DeploymentStatus.Failed => "<span class=\"badge bg-danger\">失败</span>",
            DeploymentStatus.Stopped => "<span class=\"badge bg-warning\">已停止</span>",
            _ => "<span class=\"badge bg-secondary\">未知</span>"
        };
    }

    // 生成环境作用域徽章。
    private static string BuildScopeBadge(int scope)
    {
        return scope == (int)EnvironmentScope.Frontend
            ? "<span class=\"badge bg-info\">前端</span>"
            : "<span class=\"badge bg-dark\">后端</span>";
    }
}
