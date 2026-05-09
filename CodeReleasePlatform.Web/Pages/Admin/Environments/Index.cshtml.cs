using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure.Paging;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace CodeReleasePlatform.Web.Pages.Admin.Environments;

/// <summary>
/// 环境管理列表页面模型，负责筛选展示与启停操作。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;
    private readonly ILogger<IndexModel> _logger;

    /// <summary>
    /// 初始化环境管理列表页面模型依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db, AuditLogService auditLog, ILogger<IndexModel> logger)
    {
        _db = db;
        _auditLog = auditLog;
        _logger = logger;
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? EnvScope { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool ShowDisabled { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 50;

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public SelectList AppOptions { get; set; } = default!;
    public SelectList ScopeOptions { get; set; } = default!;

    public List<Row> Items { get; set; } = new();

    /// <summary>
    /// 环境列表行视图模型。
    /// </summary>
    public class Row
    {
        public long Id { get; set; }
        public long? AppId { get; set; }
        public string AppKey { get; set; } = "-";
        public string AppName { get; set; } = "-";
        public string EnvKey { get; set; } = "";
        public string Name { get; set; } = "";
        public int EnvScope { get; set; }
        public string? BaseUrl { get; set; }
        public string? DeployRoot { get; set; }
        public string? StartCommand { get; set; }
        public bool IsEnabled { get; set; }
    }

    /// <summary>
    /// 加载环境列表与筛选项。
    /// </summary>
    public async Task OnGetAsync()
    {
        PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize);

        await LoadFiltersAsync();

        var query =
            from e in _db.RelEnvironments.AsNoTracking()
            join a in _db.RelApps.AsNoTracking() on e.AppId equals a.Id into appJoin
            from a in appJoin.DefaultIfEmpty()
            select new Row
            {
                Id = e.Id,
                AppId = e.AppId,
                AppKey = a == null ? "-" : a.AppKey,
                AppName = a == null ? "-" : a.Name,
                EnvKey = e.EnvKey,
                Name = e.Name,
                EnvScope = e.EnvScope,
                BaseUrl = e.BaseUrl,
                DeployRoot = e.DeployRoot,
                StartCommand = e.StartCommand,
                IsEnabled = e.IsEnabled
            };

        if (AppId.HasValue)
        {
            query = query.Where(x => x.AppId == AppId.Value);
        }

        if (EnvScope.HasValue)
        {
            query = query.Where(x => x.EnvScope == EnvScope.Value);
        }

        if (!ShowDisabled)
        {
            query = query.Where(x => x.IsEnabled);
        }

        TotalCount = await query.CountAsync();
        TotalPages = PagingHelper.CalculateTotalPages(TotalCount, PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, TotalPages);

        Items = await query
            .OrderBy(x => x.AppKey)
            .ThenBy(x => x.EnvScope)
            .ThenBy(x => x.EnvKey)
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
    }

    /// <summary>
    /// 启用或停用指定环境。
    /// </summary>
    public async Task<IActionResult> OnPostToggleAsync(long id, bool enabled)
    {
        var env = await _db.RelEnvironments.FirstOrDefaultAsync(x => x.Id == id);
        if (env == null)
        {
            return RedirectToPage(new { AppId, EnvScope, ShowDisabled, PageNo, PageSize });
        }

        env.IsEnabled = enabled;
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: enabled ? "environment_enable" : "environment_disable",
            targetType: "environment",
            targetId: env.Id,
            httpContext: HttpContext,
            detail: new { env.EnvKey, env.Name, env.AppId, env.EnvScope });

        return RedirectToPage(new { AppId, EnvScope, ShowDisabled, PageNo, PageSize });
    }

    /// <summary>
    /// 永久删除指定环境及其部署记录。
    /// </summary>
    public async Task<IActionResult> OnPostDeleteAsync(long id)
    {
        var env = await _db.RelEnvironments.FirstOrDefaultAsync(x => x.Id == id);
        if (env == null)
        {
            return RedirectToPage(new { AppId, EnvScope, ShowDisabled, PageNo, PageSize });
        }

        var deployments = await _db.RelDeployments
            .Where(x => x.EnvId == env.Id)
            .ToListAsync();
        foreach (var deployment in deployments)
        {
            TryStopDeploymentProcess(deployment);
        }

        var detail = new
        {
            envKey = env.EnvKey,
            name = env.Name,
            appId = env.AppId,
            envScope = env.EnvScope,
            deploymentCount = deployments.Count
        };

        _db.RelDeployments.RemoveRange(deployments);
        _db.RelEnvironments.Remove(env);
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "environment_delete",
            targetType: "environment",
            targetId: env.Id,
            httpContext: HttpContext,
            detail: detail);

        return RedirectToPage(new { AppId, EnvScope, ShowDisabled, PageNo, PageSize });
    }

    /// <summary>
    /// 加载应用与作用域筛选下拉。
    /// </summary>
    private async Task LoadFiltersAsync()
    {
        var apps = await _db.RelApps
            .AsNoTracking()
            .OrderBy(x => x.AppKey)
            .Select(x => new { x.Id, Display = x.AppKey + " - " + x.Name })
            .ToListAsync();
        AppOptions = new SelectList(apps, "Id", "Display", AppId);

        var scopes = new[]
        {
            new { Value = (int)EnvironmentScope.Frontend, Text = "前端" },
            new { Value = (int)EnvironmentScope.Backend, Text = "后端" }
        };
        ScopeOptions = new SelectList(scopes, "Value", "Text", EnvScope);
    }

    /// <summary>
    /// 删除环境前尽量停止部署进程，失败只记录日志不阻断删除。
    /// </summary>
    private void TryStopDeploymentProcess(RelDeployment deployment)
    {
        if (!deployment.ProcessId.HasValue)
        {
            return;
        }

        try
        {
            var process = Process.GetProcessById(deployment.ProcessId.Value);
            process.Kill(entireProcessTree: true);
            process.WaitForExit(5000);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "删除环境时停止部署进程失败：DeploymentId={DeploymentId}, ProcessId={ProcessId}", deployment.Id, deployment.ProcessId);
        }
    }
}


