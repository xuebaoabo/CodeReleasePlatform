using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace CodeReleasePlatform.Web.Pages.Admin.Deployments;

// 部署管理首页：展示启用应用与前后端部署入口。
/// <summary>
/// 部署管理首页模型，负责应用部署概览、前后端卡片展示与运行控制。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly DeploymentService _deploymentService;
    private readonly AuditLogService _auditLog;
    private readonly ILogger<IndexModel> _logger;
    private const string BackendStartCommandMessage = "当前平台后端部署统一使用 exe 启动，请填写发布包中的 exe 文件名，例如 Api.exe。";

    /// <summary>
    /// 初始化部署管理首页模型依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db, DeploymentService deploymentService, AuditLogService auditLog, ILogger<IndexModel> logger)
    {
        _db = db;
        _deploymentService = deploymentService;
        _auditLog = auditLog;
        _logger = logger;
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    public string? AppTitle { get; set; }

    public List<AppCard> Apps { get; set; } = new();
    public DeploymentAreaCard? BackendCard { get; set; }
    public DeploymentAreaCard? FrontendCard { get; set; }

    /// <summary>
    /// 应用卡片视图模型。
    /// </summary>
    public class AppCard
    {
        public long AppId { get; set; }
        public string AppKey { get; set; } = "";
        public string AppName { get; set; } = "";
        public string? FrontendVersion { get; set; }
        public string? BackendVersion { get; set; }
        public long? FrontendDeploymentId { get; set; }
        public long? BackendDeploymentId { get; set; }
        public int? FrontendStatus { get; set; }
        public int? BackendStatus { get; set; }
        public string FrontendStatusBadge { get; set; } = "";
        public string BackendStatusBadge { get; set; } = "";
        /// <summary>前端浏览器访问地址（已规范化）。</summary>
        public string? FrontendPublicUrl { get; set; }
        /// <summary>后端浏览器访问地址（已规范化）。</summary>
        public string? BackendPublicUrl { get; set; }
    }

    /// <summary>
    /// 应用详情页的前端或后端部署卡片视图模型。
    /// </summary>
    public class DeploymentAreaCard
    {
        public long AppId { get; set; }
        public int PackageType { get; set; }
        public int EnvScope { get; set; }
        public string Title { get; set; } = "";
        public string DeployButtonText { get; set; } = "";
        public long? EnvId { get; set; }
        public string? EnvKey { get; set; }
        public string? EnvName { get; set; }
        public string? DeployRoot { get; set; }
        public string? BaseUrl { get; set; }
        public string? PublicUrl { get; set; }
        public string? LastVersion { get; set; }
        public string? LastDeployPath { get; set; }
        public string? StartCommand { get; set; }
        public string? StdoutLogText { get; set; }
        public string? StderrLogText { get; set; }
        public bool HasLogWindow { get; set; }
        public long? LastDeploymentId { get; set; }
        public long? LastReleaseId { get; set; }
        public int? LastStatus { get; set; }
        public long? SelectedPreparedReleaseId { get; set; }
        public List<PreparedReleaseOption> PreparedReleaseOptions { get; set; } = new();
        public string StatusBadge { get; set; } = "";
        public bool HasDeployment => LastDeploymentId.HasValue;
    }

    /// <summary>
    /// 已添加到部署目录的版本下拉选项。
    /// </summary>
    public class PreparedReleaseOption
    {
        public long Id { get; set; }
        public string Version { get; set; } = "";
        public string PreparedPath { get; set; } = "";
        public bool IsCurrentRunning { get; set; }
    }

    [BindProperty]
    public long StopDeploymentId { get; set; }

    [BindProperty]
    public long RunDeploymentId { get; set; }

    [BindProperty]
    public long RollbackDeploymentId { get; set; }

    [BindProperty]
    public long RunAppId { get; set; }

    [BindProperty]
    public long DeleteEnvId { get; set; }

    [BindProperty]
    public long EnvId { get; set; }

    [BindProperty]
    public long SelectedReleaseId { get; set; }

    [BindProperty]
    public int PackageType { get; set; }

    // 加载应用列表或指定应用的前后端部署卡片。
    /// <summary>
    /// 加载部署管理首页数据。
    /// </summary>
    public async Task OnGetAsync()
    {
        if (!AppId.HasValue || AppId.Value <= 0)
        {
            await LoadAppCardsAsync();
            return;
        }

        var app = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == AppId.Value);
        AppTitle = app == null ? null : $"{app.AppKey} - {app.Name}";
        if (app != null)
        {
            await LoadDeploymentTargetCardsAsync(app);
        }
    }

    /// <summary>
    /// AJAX 读取后端部署程序 stdout/stderr 控制台输出。
    /// </summary>
    public async Task<JsonResult> OnGetBackendConsoleLogAsync(long deploymentId)
    {
        var refreshedAt = DateTime.Now.ToString("HH:mm:ss");
        if (deploymentId <= 0)
        {
            return new JsonResult(new { success = false, message = "部署记录不存在。", stdout = "", stderr = "", refreshedAt });
        }

        var deployment = await _db.RelDeployments
            .AsNoTracking()
            .Where(d => d.Id == deploymentId)
            .Select(d => new
            {
                d.DeployPath,
                d.Release.PackageType,
                d.Env.EnvScope
            })
            .FirstOrDefaultAsync();
        if (deployment == null)
        {
            return new JsonResult(new { success = false, message = "部署记录不存在。", stdout = "", stderr = "", refreshedAt });
        }

        if (deployment.PackageType != (int)ReleasePackageType.Backend || deployment.EnvScope != (int)EnvironmentScope.Backend)
        {
            return new JsonResult(new { success = false, message = "当前部署记录不是后端部署。", stdout = "", stderr = "", refreshedAt });
        }

        if (string.IsNullOrWhiteSpace(deployment.DeployPath))
        {
            return new JsonResult(new { success = false, message = "部署路径为空。", stdout = "", stderr = "", refreshedAt });
        }

        if (!Directory.Exists(deployment.DeployPath))
        {
            return new JsonResult(new { success = false, message = "部署目录不存在，暂无日志。", stdout = "", stderr = "", refreshedAt });
        }

        try
        {
            var logRoot = Path.Combine(deployment.DeployPath, "_logs");
            var stdout = ReadLastLines(Path.Combine(logRoot, "deploy_stdout.log"), 300, "暂无标准输出日志。");
            var stderr = ReadLastLines(Path.Combine(logRoot, "deploy_stderr.log"), 300, "暂无错误输出日志。");
            return new JsonResult(new { success = true, stdout, stderr, refreshedAt });
        }
        catch (Exception ex)
        {
            return new JsonResult(new { success = false, message = $"日志读取失败：{ex.Message}", stdout = "", stderr = "", refreshedAt });
        }
    }

    // 手动停止运行中部署。
    /// <summary>
    /// 停止指定部署。
    /// </summary>
    public async Task<IActionResult> OnPostStopAsync()
    {
        if (StopDeploymentId <= 0)
        {
            return RedirectToIndex();
        }

        await _deploymentService.StopDeploymentAsync(StopDeploymentId);
        await _auditLog.WriteAsync(
            action: "deployment_stop",
            targetType: "deployment",
            targetId: StopDeploymentId,
            httpContext: HttpContext);
        return RedirectToIndex();
    }

    /// <summary>
    /// 批量停用应用下的所有环境。
    /// </summary>
    public async Task<IActionResult> OnPostDeleteAppEnvsAsync()
    {
        if (RunAppId <= 0)
        {
            return RedirectToIndex();
        }

        var envs = await _db.RelEnvironments
            .Where(x => x.AppId == RunAppId)
            .ToListAsync();

        if (envs.Count == 0)
        {
            return RedirectToIndex();
        }

        var envIds = envs.Select(x => x.Id).ToList();
        var deployments = await _db.RelDeployments
            .Where(x => envIds.Contains(x.EnvId))
            .ToListAsync();

        foreach (var deployment in deployments)
        {
            TryStopDeploymentProcess(deployment);
        }

        _db.RelDeployments.RemoveRange(deployments);
        _db.RelEnvironments.RemoveRange(envs);
        await _db.SaveChangesAsync();
        await _auditLog.WriteAsync(
            action: "environment_batch_delete",
            targetType: "app",
            targetId: RunAppId,
            httpContext: HttpContext,
            detail: new { envCount = envs.Count, deploymentCount = deployments.Count });
        return RedirectToIndex();
    }

    /// <summary>
    /// 按当前筛选条件返回列表页。
    /// </summary>
    private IActionResult RedirectToIndex()
    {
        return AppId.HasValue && AppId.Value > 0
            ? RedirectToPage(new { AppId })
            : RedirectToPage();
    }

    /// <summary>
    /// 按部署记录启动前端或后端进程。
    /// </summary>
    private async Task StartDeploymentAsync(RelDeployment deployment)
    {
        var deployPath = deployment.DeployPath;
        if (string.IsNullOrWhiteSpace(deployPath))
        {
            throw new InvalidOperationException("部署路径为空，无法启动。");
        }

        if (!Directory.Exists(deployPath))
        {
            throw new InvalidOperationException($"部署目录不存在：{deployPath}");
        }

        if (deployment.Release.PackageType == (int)ReleasePackageType.Frontend)
        {
            if (string.IsNullOrWhiteSpace(deployment.NginxExePath) && !deployment.NginxInstanceId.HasValue)
            {
                throw new InvalidOperationException("请选择可用的系统 NGINX。");
            }

            await _deploymentService.StartExistingFrontendAsync(deployment.Release, deployment.Env, deployment, deployPath);
            return;
        }

        var startCommand = string.IsNullOrWhiteSpace(deployment.StartCommand)
            ? deployment.Env.StartCommand
            : deployment.StartCommand;

        if (string.IsNullOrWhiteSpace(startCommand))
        {
            throw new InvalidOperationException("启动命令为空，无法启动后端。");
        }
        if (IsInvalidBackendStartCommand(startCommand))
        {
            throw new InvalidOperationException(BackendStartCommandMessage);
        }

        await _deploymentService.StartExistingAsync(deployment.Release, deployment.Env, deployment, deployPath, startCommand);
    }

    /// <summary>
    /// 判断后端启动命令是否仍使用 dotnet 或 dll 方式。
    /// </summary>
    private static bool IsInvalidBackendStartCommand(string? startCommand)
    {
        var command = startCommand?.Trim();
        return !string.IsNullOrWhiteSpace(command)
            && (command.StartsWith("dotnet", StringComparison.OrdinalIgnoreCase)
                || command.Contains(".dll", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 加载应用维度的部署概览卡片。
    /// </summary>
    private async Task LoadAppCardsAsync()
    {
        var apps = await _db.RelApps
            .AsNoTracking()
            .Where(a => a.IsEnabled)
            .OrderBy(a => a.AppKey)
            .Select(a => new AppCard
            {
                AppId = a.Id,
                AppKey = a.AppKey,
                AppName = a.Name,
                FrontendStatusBadge = BuildUndeployedBadge(),
                BackendStatusBadge = BuildUndeployedBadge()
            })
            .ToListAsync();

        var appIds = apps.Select(a => a.AppId).ToList();
        if (appIds.Count == 0)
        {
            Apps = apps;
            return;
        }

        var latestIds = await _db.RelDeployments
            .AsNoTracking()
            .Include(d => d.Release)
            .Include(d => d.Env)
            .Where(d => appIds.Contains(d.Release.AppId) && d.Env.IsEnabled)
            .GroupBy(d => new { d.Release.AppId, d.Env.EnvScope })
            .Select(g => new { g.Key.AppId, g.Key.EnvScope, DeploymentId = g.Max(x => x.Id) })
            .ToListAsync();

        var idList = latestIds.Select(x => x.DeploymentId).ToList();
        var latestDeployments = await _db.RelDeployments
            .AsNoTracking()
            .Where(d => idList.Contains(d.Id))
            .Select(d => new
            {
                d.Id,
                AppId = d.Release.AppId,
                EnvScope = d.Env.EnvScope,
                d.Status,
                d.Release.Version,
                d.PublicUrl,
                BaseUrl = d.Env.BaseUrl
            })
            .ToListAsync();

        var latest = latestDeployments.ToDictionary(
            x => (x.AppId, x.EnvScope),
            x => new LatestDeploymentInfo(x.Status, x.Version, x.Id, NormalizeAccessUrl(x.PublicUrl, x.BaseUrl)));

        foreach (var app in apps)
        {
            if (latest.TryGetValue((app.AppId, (int)EnvironmentScope.Frontend), out var frontend))
            {
                app.FrontendVersion = frontend.Version;
                app.FrontendDeploymentId = frontend.Id;
                app.FrontendStatus = frontend.Status;
                app.FrontendStatusBadge = BuildStatusBadge(frontend.Status);
                app.FrontendPublicUrl = frontend.AccessUrl;
            }

            if (latest.TryGetValue((app.AppId, (int)EnvironmentScope.Backend), out var backend))
            {
                app.BackendVersion = backend.Version;
                app.BackendDeploymentId = backend.Id;
                app.BackendStatus = backend.Status;
                app.BackendStatusBadge = BuildStatusBadge(backend.Status);
                app.BackendPublicUrl = backend.AccessUrl;
            }
        }

        Apps = apps;
    }

    /// <summary>
    /// 加载指定应用的前端和后端部署详情卡片。
    /// </summary>
    private async Task LoadDeploymentTargetCardsAsync(RelApp app)
    {
        BackendCard = new DeploymentAreaCard
        {
            AppId = app.Id,
            PackageType = (int)ReleasePackageType.Backend,
            EnvScope = (int)EnvironmentScope.Backend,
            Title = "后端服务",
            DeployButtonText = "部署后端版本",
            StatusBadge = BuildUndeployedBadge()
        };
        FrontendCard = new DeploymentAreaCard
        {
            AppId = app.Id,
            PackageType = (int)ReleasePackageType.Frontend,
            EnvScope = (int)EnvironmentScope.Frontend,
            Title = "前端站点",
            DeployButtonText = "部署前端版本",
            StatusBadge = BuildUndeployedBadge()
        };

        var cards = new Dictionary<int, DeploymentAreaCard>
        {
            [BackendCard.EnvScope] = BackendCard,
            [FrontendCard.EnvScope] = FrontendCard
        };

        var envs = await _db.RelEnvironments
            .AsNoTracking()
            .Where(e => e.AppId == app.Id
                && e.IsEnabled
                && (e.EnvScope == (int)EnvironmentScope.Backend || e.EnvScope == (int)EnvironmentScope.Frontend))
            .OrderByDescending(e => e.Id)
            .Select(e => new
            {
                e.Id,
                e.EnvKey,
                e.Name,
                e.EnvScope,
                e.DeployRoot,
                e.BaseUrl
            })
            .ToListAsync();

        foreach (var env in envs)
        {
            if (!cards.TryGetValue(env.EnvScope, out var card) || card.EnvId.HasValue)
            {
                continue;
            }

            card.EnvId = env.Id;
            card.EnvKey = env.EnvKey;
            card.EnvName = env.Name;
            card.DeployRoot = env.DeployRoot;
            card.BaseUrl = env.BaseUrl;
        }

        var latestIds = await _db.RelDeployments
            .AsNoTracking()
            .Include(d => d.Release)
            .Include(d => d.Env)
            .Where(d => d.Release.AppId == app.Id
                && d.Env.IsEnabled
                && (d.Env.EnvScope == (int)EnvironmentScope.Backend || d.Env.EnvScope == (int)EnvironmentScope.Frontend))
            .GroupBy(d => d.Env.EnvScope)
            .Select(g => new { EnvScope = g.Key, DeploymentId = g.Max(x => x.Id) })
            .ToListAsync();

        var idList = latestIds.Select(x => x.DeploymentId).ToList();
        if (idList.Count == 0)
        {
            await LoadPreparedReleaseOptionsAsync(app, cards);
            return;
        }

        var latestDeployments = await _db.RelDeployments
            .AsNoTracking()
            .Include(d => d.Release)
            .Include(d => d.Env)
            .Where(d => idList.Contains(d.Id))
            .Select(d => new
            {
                d.Id,
                d.ReleaseId,
                d.Status,
                d.DeployPath,
                d.PublicUrl,
                d.StartCommand,
                d.Release.Version,
                d.Env.EnvScope,
                d.EnvId,
                d.Env.EnvKey,
                EnvName = d.Env.Name,
                d.Env.DeployRoot,
                d.Env.BaseUrl
            })
            .ToListAsync();

        foreach (var deployment in latestDeployments)
        {
            if (!cards.TryGetValue(deployment.EnvScope, out var card))
            {
                continue;
            }

            card.EnvId = deployment.EnvId;
            card.EnvKey = deployment.EnvKey;
            card.EnvName = deployment.EnvName;
            card.DeployRoot = deployment.DeployRoot;
            card.BaseUrl = deployment.BaseUrl;
            card.PublicUrl = deployment.PublicUrl;
            card.LastVersion = deployment.Version;
            card.LastReleaseId = deployment.ReleaseId;
            card.LastDeployPath = deployment.DeployPath;
            card.StartCommand = deployment.StartCommand;
            card.LastDeploymentId = deployment.Id;
            card.LastStatus = deployment.Status;
            card.StatusBadge = BuildStatusBadge(deployment.Status);
            card.HasLogWindow = card.PackageType == (int)ReleasePackageType.Backend;
        }

        await LoadPreparedReleaseOptionsAsync(app, cards);
    }

    /// <summary>
    /// 加载前端和后端卡片可切换的已预解压版本。
    /// </summary>
    private async Task LoadPreparedReleaseOptionsAsync(RelApp app, Dictionary<int, DeploymentAreaCard> cards)
    {
        var activeDeployments = await _db.RelDeployments
            .AsNoTracking()
            .Include(d => d.Release)
            .Include(d => d.Env)
            .Where(d => d.Release.AppId == app.Id
                && (d.Status == (int)DeploymentStatus.Running || d.Status == (int)DeploymentStatus.Success)
                && (d.Env.EnvScope == (int)EnvironmentScope.Backend || d.Env.EnvScope == (int)EnvironmentScope.Frontend))
            .OrderByDescending(d => d.Id)
            .Select(d => new
            {
                d.ReleaseId,
                d.Env.EnvScope
            })
            .ToListAsync();

        var activeReleaseIds = activeDeployments
            .GroupBy(d => d.EnvScope)
            .ToDictionary(g => g.Key, g => g.First().ReleaseId);

        var preparedReleases = await _db.RelReleases
            .AsNoTracking()
            .Where(r => r.AppId == app.Id
                && !r.IsDeleted
                && r.IsPrepared
                && r.PreparedPath != null
                && r.PreparedPath != ""
                && (r.PackageType == (int)ReleasePackageType.Backend || r.PackageType == (int)ReleasePackageType.Frontend))
            .OrderByDescending(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.Version,
                r.PackageType,
                PreparedPath = r.PreparedPath!
            })
            .ToListAsync();

        foreach (var card in cards.Values)
        {
            var options = preparedReleases
                .Where(r => r.PackageType == card.PackageType)
                .Select(r => new PreparedReleaseOption
                {
                    Id = r.Id,
                    Version = r.Version,
                    PreparedPath = r.PreparedPath,
                    IsCurrentRunning = activeReleaseIds.TryGetValue(card.EnvScope, out var activeReleaseId) && activeReleaseId == r.Id
                })
                .ToList();

            card.PreparedReleaseOptions = options;
            var currentRunning = options.FirstOrDefault(x => x.IsCurrentRunning);
            card.SelectedPreparedReleaseId = currentRunning?.Id ?? options.FirstOrDefault()?.Id;
        }
    }

    /// <summary>
    /// 使用共享读写方式读取指定日志文件最后若干行。
    /// </summary>
    private static string ReadLastLines(string path, int maxLines, string emptyText)
    {
        if (!System.IO.File.Exists(path))
        {
            return emptyText;
        }

        maxLines = Math.Max(1, maxLines);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (stream.Length == 0)
        {
            return emptyText;
        }

        const int BufferSize = 4096;
        var buffer = new byte[BufferSize];
        var tailBytes = new List<byte>();
        var position = stream.Length;
        var newlineCount = 0;

        while (position > 0 && newlineCount <= maxLines)
        {
            var bytesToRead = (int)Math.Min(BufferSize, position);
            position -= bytesToRead;
            stream.Seek(position, SeekOrigin.Begin);
            var bytesRead = stream.Read(buffer, 0, bytesToRead);

            for (var i = bytesRead - 1; i >= 0; i--)
            {
                tailBytes.Add(buffer[i]);
                if (buffer[i] == '\n')
                {
                    newlineCount++;
                    if (newlineCount > maxLines)
                    {
                        break;
                    }
                }
            }
        }

        tailBytes.Reverse();
        var text = Encoding.UTF8.GetString(tailBytes.ToArray()).TrimStart('\r', '\n');
        if (string.IsNullOrWhiteSpace(text))
        {
            return emptyText;
        }

        var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        if (lines.Length > maxLines)
        {
            lines = lines.Skip(lines.Length - maxLines).ToArray();
        }

        return string.Join(Environment.NewLine, lines).TrimEnd();
    }

    // 手动启动最新部署版本。
    /// <summary>
    /// 手动启动指定部署。
    /// </summary>
    public async Task<IActionResult> OnPostRunAsync()
    {
        if (RunDeploymentId <= 0)
        {
            return RedirectToIndex();
        }

        var deployment = await _db.RelDeployments
            .Include(d => d.Release)
            .ThenInclude(r => r.App)
            .Include(d => d.Env)
            .FirstOrDefaultAsync(d => d.Id == RunDeploymentId);
        if (deployment == null)
        {
            return RedirectToIndex();
        }

        try
        {
            await StartDeploymentAsync(deployment);
            TempData["DeploymentMessage"] = "启动成功。";
            await _auditLog.WriteAsync(
                action: "deployment_run",
                targetType: "deployment",
                targetId: deployment.Id,
                httpContext: HttpContext);
        }
        catch (Exception ex)
        {
            TempData["DeploymentError"] = $"启动失败：{ex.Message}";
            await _auditLog.WriteAsync(
                action: "deployment_run",
                targetType: "deployment",
                targetId: deployment.Id,
                httpContext: HttpContext,
                detail: new { errorMessage = ex.Message });
        }

        return RedirectToIndex();
    }

    /// <summary>
    /// 将部署卡片切换到已添加到部署目录的指定版本。
    /// </summary>
    public async Task<IActionResult> OnPostSwitchPreparedReleaseAsync()
    {
        var appId = AppId ?? 0;
        if (appId <= 0 || EnvId <= 0 || SelectedReleaseId <= 0)
        {
            TempData["DeploymentError"] = "切换版本参数不完整。";
            return appId > 0
                ? RedirectToPage("/Admin/Deployments/Index", new { AppId = appId })
                : RedirectToPage("/Admin/Deployments/Index");
        }

        if (PackageType != (int)ReleasePackageType.Backend && PackageType != (int)ReleasePackageType.Frontend)
        {
            TempData["DeploymentError"] = "部署包类型不正确。";
            return RedirectToPage("/Admin/Deployments/Index", new { AppId = appId });
        }

        var env = await _db.RelEnvironments.FirstOrDefaultAsync(e => e.Id == EnvId);
        if (env == null)
        {
            TempData["DeploymentError"] = "环境不存在。";
            return RedirectToPage("/Admin/Deployments/Index", new { AppId = appId });
        }

        var expectedScope = PackageType == (int)ReleasePackageType.Frontend
            ? (int)EnvironmentScope.Frontend
            : (int)EnvironmentScope.Backend;
        if (env.AppId != appId || env.EnvScope != expectedScope)
        {
            TempData["DeploymentError"] = "环境与应用或部署类型不匹配。";
            return RedirectToPage("/Admin/Deployments/Index", new { AppId = appId });
        }

        var release = await _db.RelReleases
            .Include(r => r.App)
            .FirstOrDefaultAsync(r => r.Id == SelectedReleaseId);
        if (release == null || release.IsDeleted)
        {
            TempData["DeploymentError"] = "版本不存在或已删除。";
            return RedirectToPage("/Admin/Deployments/Index", new { AppId = appId });
        }

        if (release.AppId != appId)
        {
            TempData["DeploymentError"] = "版本与应用不匹配。";
            return RedirectToPage("/Admin/Deployments/Index", new { AppId = appId });
        }

        if (release.PackageType != PackageType)
        {
            TempData["DeploymentError"] = "版本包类型与部署卡片不一致。";
            return RedirectToPage("/Admin/Deployments/Index", new { AppId = appId });
        }

        if (!release.IsPrepared || string.IsNullOrWhiteSpace(release.PreparedPath))
        {
            TempData["DeploymentError"] = "该版本尚未添加到部署目录。";
            return RedirectToPage("/Admin/Deployments/Index", new { AppId = appId });
        }

        var preparedPath = release.PreparedPath.Trim();
        if (!Directory.Exists(preparedPath))
        {
            TempData["DeploymentError"] = $"预解压目录不存在：{preparedPath}";
            return RedirectToPage("/Admin/Deployments/Index", new { AppId = appId });
        }

        var latest = await _db.RelDeployments
            .AsNoTracking()
            .Where(d => d.EnvId == env.Id)
            .OrderByDescending(d => d.Id)
            .FirstOrDefaultAsync();
        var startCommand = string.IsNullOrWhiteSpace(latest?.StartCommand)
            ? env.StartCommand
            : latest.StartCommand;
        var op = User.Identity?.Name ?? "system";
        var isFrontendRelease = release.PackageType == (int)ReleasePackageType.Frontend;
        var inheritedNginxInstanceId = isFrontendRelease ? latest?.NginxInstanceId : null;
        var inheritedNginxExePath = isFrontendRelease && !inheritedNginxInstanceId.HasValue ? latest?.NginxExePath : null;
        var deployment = new RelDeployment
        {
            ReleaseId = release.Id,
            EnvId = env.Id,
            Status = (int)DeploymentStatus.Pending,
            DeployPath = preparedPath,
            PublicUrl = string.IsNullOrWhiteSpace(latest?.PublicUrl) ? env.BaseUrl : latest.PublicUrl,
            BackendPort = latest?.BackendPort,
            BackendHost = latest?.BackendHost,
            FrontendHost = latest?.FrontendHost,
            FrontendPort = latest?.FrontendPort,
            NginxInstanceId = inheritedNginxInstanceId,
            NginxExePath = inheritedNginxExePath,
            NginxConfText = latest?.NginxConfText,
            StartCommand = release.PackageType == (int)ReleasePackageType.Backend ? startCommand : null,
            Operator = op,
            StartedAt = DateTime.Now
        };

        _db.RelDeployments.Add(deployment);
        await _db.SaveChangesAsync();

        try
        {
            if (release.PackageType == (int)ReleasePackageType.Frontend)
            {
                if (string.IsNullOrWhiteSpace(deployment.NginxExePath) && !deployment.NginxInstanceId.HasValue)
                {
                    throw new InvalidOperationException("请选择可用的系统 NGINX。");
                }

                await _deploymentService.StartExistingFrontendAsync(release, env, deployment, preparedPath);
            }
            else
            {
                if (string.IsNullOrWhiteSpace(startCommand))
                {
                    throw new InvalidOperationException("启动命令为空，无法启动后端。");
                }

                if (IsInvalidBackendStartCommand(startCommand))
                {
                    throw new InvalidOperationException(BackendStartCommandMessage);
                }

                deployment.StartCommand = startCommand;
                await _deploymentService.StartExistingAsync(release, env, deployment, preparedPath, startCommand);
            }

            await _auditLog.WriteAsync(
                action: "deployment_switch_prepared_release",
                targetType: "deployment",
                targetId: deployment.Id,
                httpContext: HttpContext,
                detail: new
                {
                    appId,
                    envId = env.Id,
                    releaseId = release.Id,
                    release.Version,
                    preparedPath,
                    release.PackageType
                });

            TempData["DeploymentMessage"] = $"已切换到版本 {release.Version}。";
        }
        catch (Exception ex)
        {
            deployment.Status = (int)DeploymentStatus.Failed;
            deployment.ErrorMessage = ex.Message;
            deployment.FinishedAt = DateTime.Now;
            await _db.SaveChangesAsync();
            await _auditLog.WriteAsync(
                action: "deployment_switch_prepared_release",
                targetType: "deployment",
                targetId: deployment.Id,
                httpContext: HttpContext,
                detail: new
                {
                    appId,
                    envId = env.Id,
                    releaseId = release.Id,
                    release.Version,
                    preparedPath,
                    release.PackageType,
                    status = "failed",
                    errorMessage = ex.Message
                });
            TempData["DeploymentError"] = $"切换版本失败：{ex.Message}";
        }

        return RedirectToPage("/Admin/Deployments/Index", new { AppId = appId });
    }

    /// <summary>
    /// 将当前环境回滚到上一条可复用的部署记录。
    /// </summary>
    public async Task<IActionResult> OnPostRollbackAsync()
    {
        if (RollbackDeploymentId <= 0)
        {
            return RedirectToIndex();
        }

        var current = await _db.RelDeployments
            .Include(d => d.Release)
            .ThenInclude(r => r.App)
            .Include(d => d.Env)
            .FirstOrDefaultAsync(d => d.Id == RollbackDeploymentId);
        if (current == null)
        {
            return RedirectToIndex();
        }

        var reusableStatuses = new[]
        {
            (int)DeploymentStatus.Success,
            (int)DeploymentStatus.Running,
            (int)DeploymentStatus.Stopped
        };
        var previous = await _db.RelDeployments
            .Include(d => d.Release)
            .ThenInclude(r => r.App)
            .Include(d => d.Env)
            .Where(d => d.EnvId == current.EnvId
                && d.Id < current.Id
                && reusableStatuses.Contains(d.Status)
                && !string.IsNullOrWhiteSpace(d.DeployPath))
            .OrderByDescending(d => d.Id)
            .FirstOrDefaultAsync();
        if (previous == null)
        {
            TempData["DeploymentError"] = "未找到可回滚的上一版部署记录。";
            return RedirectToIndex();
        }

        if (string.IsNullOrWhiteSpace(previous.DeployPath) || !Directory.Exists(previous.DeployPath))
        {
            TempData["DeploymentError"] = "上一版部署目录不存在，无法回滚。";
            return RedirectToIndex();
        }

        try
        {
            await StartDeploymentAsync(previous);
            await _auditLog.WriteAsync(
                action: "deployment_rollback",
                targetType: "deployment",
                targetId: previous.Id,
                httpContext: HttpContext,
                detail: new
                {
                    fromDeploymentId = current.Id,
                    toDeploymentId = previous.Id,
                    currentVersion = current.Release.Version,
                    rollbackVersion = previous.Release.Version
                });

            TempData["DeploymentMessage"] = $"已回滚到版本 {previous.Release.Version}。";
        }
        catch (Exception ex)
        {
            TempData["DeploymentError"] = $"回滚失败：{ex.Message}";
        }

        return RedirectToIndex();
    }


    /// <summary>
    /// 手动启动指定应用的最新前后端部署。
    /// </summary>
    public async Task<IActionResult> OnPostRunAppAsync()
    {
        if (RunAppId <= 0)
        {
            return RedirectToIndex();
        }

        var latestIds = await _db.RelDeployments
            .AsNoTracking()
            .Include(d => d.Release)
            .Include(d => d.Env)
            .Where(d => d.Release.AppId == RunAppId)
            .GroupBy(d => d.Env.EnvScope)
            .Select(g => g.Max(x => x.Id))
            .ToListAsync();

        if (latestIds.Count == 0)
        {
            return RedirectToIndex();
        }

        var deployments = await _db.RelDeployments
            .Include(d => d.Release)
            .ThenInclude(r => r.App)
            .Include(d => d.Env)
            .Where(d => latestIds.Contains(d.Id))
            .ToListAsync();

        var backend = deployments.FirstOrDefault(d => d.Env.EnvScope == (int)EnvironmentScope.Backend);
        var frontend = deployments.FirstOrDefault(d => d.Env.EnvScope == (int)EnvironmentScope.Frontend);

        try
        {
            if (backend != null)
            {
                await StartDeploymentAsync(backend);
            }

            if (frontend != null)
            {
                await StartDeploymentAsync(frontend);
            }

            TempData["DeploymentMessage"] = "应用启动成功。";
            await _auditLog.WriteAsync(
                action: "deployment_run_app",
                targetType: "app",
                targetId: RunAppId,
                httpContext: HttpContext,
                detail: new
                {
                    backendDeploymentId = backend?.Id,
                    frontendDeploymentId = frontend?.Id
                });
        }
        catch (Exception ex)
        {
            TempData["DeploymentError"] = $"应用启动失败：{ex.Message}";
            await _auditLog.WriteAsync(
                action: "deployment_run_app",
                targetType: "app",
                targetId: RunAppId,
                httpContext: HttpContext,
                detail: new
                {
                    backendDeploymentId = backend?.Id,
                    frontendDeploymentId = frontend?.Id,
                    errorMessage = ex.Message
                });
        }

        return RedirectToIndex();
    }


    /// <summary>
    /// 永久删除指定环境及其部署记录。
    /// </summary>
    public async Task<IActionResult> OnPostDeleteEnvAsync()
    {
        if (DeleteEnvId <= 0)
        {
            return RedirectToIndex();
        }

        var env = await _db.RelEnvironments.FirstOrDefaultAsync(x => x.Id == DeleteEnvId);
        if (env == null)
        {
            return RedirectToIndex();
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

        return RedirectToIndex();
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


    // 生成状态徽章 HTML。
    /// <summary>
    /// 根据部署状态生成徽章 HTML。
    /// </summary>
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

    /// <summary>
    /// 生成未部署状态徽章 HTML。
    /// </summary>
    private static string BuildUndeployedBadge()
    {
        return "<span class=\"badge bg-secondary\">未部署</span>";
    }

    /// <summary>
    /// 规范化访问地址：优先取 PublicUrl，为空则取 BaseUrl，去除前后空格，非 http/https 开头则自动补 http://。
    /// </summary>
    private static string? NormalizeAccessUrl(string? publicUrl, string? baseUrl)
    {
        var url = (publicUrl ?? baseUrl)?.Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            url = "http://" + url;
        }

        return url;
    }

    /// <summary>
    /// 获取部署卡片的规范化访问地址，供视图调用。
    /// </summary>
    public static string? GetCardAccessUrl(string? publicUrl, string? baseUrl)
    {
        return NormalizeAccessUrl(publicUrl, baseUrl);
    }

    /// <summary>
    /// 最新部署摘要信息，用于应用卡片 URL 回传。
    /// </summary>
    private sealed record LatestDeploymentInfo(int Status, string Version, long Id, string? AccessUrl);
}


