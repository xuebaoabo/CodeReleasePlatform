using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.Deployments;

/// <summary>
/// 部署执行页面模型，负责环境配置与前后端发布动作。
/// </summary>
public class DeployModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly DeploymentService _deploymentService;
    private readonly ReleasePrepareService _releasePrepareService;
    private readonly AuditLogService _auditLog;
    private readonly StorageOptions _storage;
    private const string BackendStartCommandMessage = "当前平台后端部署统一使用 exe 启动，请填写发布包中的 exe 文件名，例如 Api.exe。";

    /// <summary>
    /// 初始化部署执行页面模型依赖。
    /// </summary>
    public DeployModel(ReleaseDbContext db, DeploymentService deploymentService, ReleasePrepareService releasePrepareService, AuditLogService auditLog, IOptions<StorageOptions> storage)
    {
        _db = db;
        _deploymentService = deploymentService;
        _releasePrepareService = releasePrepareService;
        _auditLog = auditLog;
        _storage = storage.Value;
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    [BindProperty(SupportsGet = true)]
    public long? EnvId { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? PackageType { get; set; }

    [BindProperty(SupportsGet = true)]
    public long? ReleaseId { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool Edit { get; set; }

    public SelectList AppOptions { get; set; } = default!;
    public SelectList ReleaseOptions { get; set; } = default!;
    public SelectList EnvOptions { get; set; } = default!;
    public SelectList PackageTypeOptions { get; set; } = default!;
    public SelectList NginxOptions { get; set; } = default!;
    public bool HasNginxOptions { get; set; }

    /// <summary>
    /// 当前服务器所有可用 IPv4 地址的下拉选项集合。
    /// </summary>
    public List<SelectListItem> ServerIpOptions { get; set; } = new();
    public string? ResultMessage { get; set; }
    public string? CurrentAppDisplay { get; set; }

    [BindProperty]
    public long CurrentDeploymentId { get; set; }

    public bool IsEdit => Edit || (EnvId.HasValue && !AppId.HasValue);
    public bool IsFrontendDeploy => NormalizePackageType(PackageType) == (int)ReleasePackageType.Frontend;
    public bool IsBackendDeploy => NormalizePackageType(PackageType) == (int)ReleasePackageType.Backend;
    public string PageTitle => IsEdit ? "编辑部署环境" : PackageTypeName(NormalizePackageType(PackageType), "新增部署");
    public string CurrentPackageTypeText => PackageTypeName(NormalizePackageType(PackageType), "未选择部署类型");

    /// <summary>
    /// 部署提交表单输入模型。
    /// </summary>
    public class InputModel
    {
        [Range(1, long.MaxValue)]
        public long AppId { get; set; }

        [Range(1, long.MaxValue)]
        public long ReleaseId { get; set; }

        public long? EnvId { get; set; }

        [StringLength(32)]
        public string? EnvKey { get; set; }

        [StringLength(64)]
        public string? EnvName { get; set; }

        [StringLength(256)]
        public string? BaseUrl { get; set; }

        [StringLength(512)]
        public string? DeployRoot { get; set; }

        [StringLength(512)]
        public string? StartCommand { get; set; }

        [StringLength(512)]
        public string? DeployPath { get; set; }

        [StringLength(512)]
        public string? PublicUrl { get; set; }

        [Range(1, 65535)]
        public int? BackendPort { get; set; }

        [StringLength(128)]
        public string? BackendHost { get; set; }

        [StringLength(128)]
        public string? FrontendHost { get; set; }

        [Range(1, 65535)]
        public int? FrontendPort { get; set; }

        public long? NginxInstanceId { get; set; }

        [StringLength(512)]
        public string? NginxExePath { get; set; }

        public string? NginxConfText { get; set; }
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    /// <summary>
    /// 加载页面初始数据与默认值。
    /// </summary>
    public async Task OnGetAsync()
    {
        BuildServerIpOptions();
        if (!Edit && EnvId.HasValue && !AppId.HasValue)
        {
            Edit = true;
        }
        await LoadOptionsAsync(hydrateDefaults: true);
    }

    /// <summary>
    /// 处理部署提交，创建部署记录并触发部署服务。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        BuildServerIpOptions();
        var isEdit = IsEdit;
        var op = User.Identity?.Name ?? "system";
        await LoadOptionsAsync(hydrateDefaults: false);

        if (isEdit)
        {
            return await SaveEditAsync();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var release = await _db.RelReleases
            .AsNoTracking()
            .Include(r => r.App)
            .FirstOrDefaultAsync(r => r.Id == Input.ReleaseId && r.AppId == Input.AppId);
        if (release == null)
        {
            ModelState.AddModelError("Input.ReleaseId", "版本不存在。");
            return Page();
        }

        if (release.PackageType == (int)ReleasePackageType.Database)
        {
            ModelState.AddModelError("Input.ReleaseId", "暂不支持数据库包部署。");
            return Page();
        }

        var selectedPackageType = NormalizePackageType(PackageType);
        if (selectedPackageType.HasValue && release.PackageType != selectedPackageType.Value)
        {
            ModelState.AddModelError("Input.ReleaseId", "所选版本与当前部署类型不一致。");
            return Page();
        }

        if (!System.IO.File.Exists(release.PackagePath))
        {
            ModelState.AddModelError("Input.ReleaseId", "包文件不存在。");
            return Page();
        }

        var scope = ResolveEnvScope(release.PackageType);
        var env = await ResolveEnvironmentAsync(scope);
        if (env == null)
        {
            return Page();
        }

        var startCommand = string.IsNullOrWhiteSpace(Input.StartCommand) ? env.StartCommand : Input.StartCommand?.Trim();

        RelNginxInstance? selectedNginx = null;
        if (release.PackageType == (int)ReleasePackageType.Frontend)
        {
            selectedNginx = await ValidateSelectedNginxAsync();
            if (selectedNginx == null)
            {
                return Page();
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(startCommand))
            {
                ModelState.AddModelError("Input.StartCommand", "启动命令不能为空。");
                return Page();
            }
            if (IsInvalidBackendStartCommand(startCommand))
            {
                ModelState.AddModelError("Input.StartCommand", BackendStartCommandMessage);
                return Page();
            }
        }

        string deployPath;
        try
        {
            deployPath = await EnsurePreparedReleaseAsync(release, op);
            Input.DeployPath = deployPath;
        }
        catch (Exception ex)
        {
            ModelState.AddModelError("Input.ReleaseId", ex.Message);
            return Page();
        }

        if (!await ValidateDeploymentPrecheckAsync(release, env, deployPath))
        {
            return Page();
        }

        var deployment = new RelDeployment
        {
            ReleaseId = release.Id,
            EnvId = env.Id,
            Status = (int)DeploymentStatus.Pending,
            DeployPath = deployPath,
            PublicUrl = Input.PublicUrl?.Trim(),
            BackendPort = Input.BackendPort,
            BackendHost = Input.BackendHost?.Trim(),
            FrontendHost = Input.FrontendHost?.Trim(),
            FrontendPort = Input.FrontendPort,
            NginxInstanceId = release.PackageType == (int)ReleasePackageType.Frontend ? selectedNginx?.Id : null,
            NginxExePath = null,
            NginxConfText = Input.NginxConfText,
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
                var result = await _deploymentService.StartExistingFrontendAsync(release, env, deployment, deployPath);
                ResultMessage = $"前端部署启动成功：{release.App.AppKey} {release.Version}。日志：{result.StdoutPath}";
            }
            else
            {
                var finalStartCommand = startCommand!;
                deployment.StartCommand = finalStartCommand;
                var result = await _deploymentService.StartExistingAsync(release, env, deployment, deployPath, finalStartCommand);
                ResultMessage = $"部署启动成功：{release.App.AppKey} {release.Version}。日志：{result.StdoutPath}";
            }
        }
        catch (Exception ex)
        {
            deployment.Status = (int)DeploymentStatus.Failed;
            deployment.ErrorMessage = ex.Message;
            deployment.FinishedAt = DateTime.Now;
            await _db.SaveChangesAsync();
            ResultMessage = $"部署失败：{ex.Message}";
        }

        await _auditLog.WriteAsync(
            action: "deployment_execute",
            targetType: "deployment",
            targetId: deployment.Id,
            httpContext: HttpContext,
            detail: new
            {
                deployment.ReleaseId,
                deployment.EnvId,
                deployment.Status,
                deployment.DeployPath,
                packageType = release.PackageType
            });

        return Page();
    }

    /// <summary>
    /// 确保新增部署选择的版本已添加到部署目录，并返回实际部署路径。
    /// </summary>
    private async Task<string> EnsurePreparedReleaseAsync(RelRelease release, string operatorName)
    {
        if (release.IsPrepared && !string.IsNullOrWhiteSpace(release.PreparedPath))
        {
            var preparedPath = release.PreparedPath.Trim();
            if (Directory.Exists(preparedPath))
            {
                return preparedPath;
            }
        }

        return await _releasePrepareService.PrepareReleaseAsync(release.Id, operatorName);
    }

    /// <summary>
    /// 加载应用、版本、环境等下拉选项，并回填默认值。
    /// </summary>
    private async Task LoadOptionsAsync(bool hydrateDefaults)
    {
        if (hydrateDefaults && IsEdit)
        {
            await HydrateExistingAsync();
        }

        if (ReleaseId.HasValue && ReleaseId.Value > 0)
        {
            Input.ReleaseId = ReleaseId.Value;
        }

        var selectedPackageType = NormalizePackageType(PackageType);
        if (!selectedPackageType.HasValue && Input.ReleaseId > 0)
        {
            var releasePackageType = await _db.RelReleases
                .AsNoTracking()
                .Where(r => r.Id == Input.ReleaseId)
                .Select(r => (int?)r.PackageType)
                .FirstOrDefaultAsync();
            selectedPackageType = NormalizePackageType(releasePackageType);
        }

        if (selectedPackageType.HasValue)
        {
            PackageType = selectedPackageType.Value;
        }

        PackageTypeOptions = new SelectList(BuildPackageTypeOptions(), "Value", "Text", selectedPackageType);

        var apps = await _db.RelApps
            .AsNoTracking()
            .OrderBy(x => x.AppKey)
            .Select(x => new { x.Id, Display = x.AppKey + " - " + x.Name })
            .ToListAsync();
        var selectedAppId = AppId ?? (Input.AppId > 0 ? Input.AppId : (long?)null);
        AppOptions = new SelectList(apps, "Id", "Display", selectedAppId);
        CurrentAppDisplay = selectedAppId.HasValue
            ? apps.FirstOrDefault(x => x.Id == selectedAppId.Value)?.Display
            : null;

        if (selectedAppId.HasValue)
        {
            Input.AppId = selectedAppId.Value;
        }

        var appId = Input.AppId;
        if (appId > 0)
        {
            var releaseQuery = _db.RelReleases
                .AsNoTracking()
                .Where(r => r.AppId == appId
                    && !r.IsDeleted
                    && r.PackageType != (int)ReleasePackageType.Database);
            if (selectedPackageType.HasValue)
            {
                releaseQuery = releaseQuery.Where(r => r.PackageType == selectedPackageType.Value);
            }

            var releaseRows = await releaseQuery
                .OrderByDescending(r => r.Id)
                .Select(r => new
                {
                    r.Id,
                    r.Version,
                    r.PackageType
                })
                .ToListAsync();
            var releases = releaseRows
                .Select(r => new
                {
                    r.Id,
                    Display = r.Version + " (" + PackageTypeName(r.PackageType, "未知类型") + ")"
                })
                .ToList();
            ReleaseOptions = new SelectList(releases, "Id", "Display", Input.ReleaseId);
        }
        else
        {
            ReleaseOptions = new SelectList(Enumerable.Empty<SelectListItem>(), "Value", "Text");
        }

        var scope = await ResolveEnvScopeAsync();
        var envQuery = _db.RelEnvironments.AsNoTracking();
        if (appId > 0)
        {
            envQuery = envQuery.Where(x => x.AppId == appId);
        }
        if (scope.HasValue)
        {
            envQuery = envQuery.Where(x => x.EnvScope == scope.Value);
        }

        var envs = await envQuery
            .OrderBy(x => x.EnvKey)
            .Select(x => new { x.Id, Display = x.EnvKey + " - " + x.Name })
            .ToListAsync();
        EnvOptions = new SelectList(envs, "Id", "Display", Input.EnvId ?? EnvId);

        Input.EnvId = EnvId ?? Input.EnvId;

        if (Input.EnvId.HasValue)
        {
            var env = await _db.RelEnvironments
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == Input.EnvId.Value);
            if (env != null)
            {
                if (Input.AppId > 0 && env.AppId != Input.AppId)
                {
                    Input.EnvId = null;
                }
                else
                {
                    Input.EnvKey = env.EnvKey;
                    Input.EnvName = env.Name;
                    Input.BaseUrl = env.BaseUrl;
                    Input.DeployRoot = env.DeployRoot;
                    if (string.IsNullOrWhiteSpace(Input.StartCommand))
                    {
                        Input.StartCommand = env.StartCommand;
                    }
                }
            }
        }

        if (Input.EnvId.HasValue)
        {
            var hasReleaseQuery = ReleaseId.HasValue && ReleaseId.Value > 0;
            var last = await _db.RelDeployments
                .AsNoTracking()
                .Include(d => d.Release)
                .Where(d => d.EnvId == Input.EnvId.Value)
                .OrderByDescending(d => d.Id)
                .FirstOrDefaultAsync();
            if (last != null && last.Release.AppId == Input.AppId)
            {
                if (Input.ReleaseId <= 0)
                {
                    Input.ReleaseId = last.ReleaseId;
                }
                if (!hasReleaseQuery && string.IsNullOrWhiteSpace(Input.DeployPath))
                {
                    Input.DeployPath = last.DeployPath;
                }
                if (string.IsNullOrWhiteSpace(Input.PublicUrl))
                {
                    Input.PublicUrl = last.PublicUrl;
                }
                if (string.IsNullOrWhiteSpace(Input.NginxExePath))
                {
                    Input.NginxExePath = last.NginxExePath;
                }
                if (!Input.NginxInstanceId.HasValue)
                {
                    Input.NginxInstanceId = last.NginxInstanceId;
                }
                if (string.IsNullOrWhiteSpace(Input.NginxConfText))
                {
                    Input.NginxConfText = last.NginxConfText;
                }
                if (string.IsNullOrWhiteSpace(Input.FrontendHost))
                {
                    Input.FrontendHost = last.FrontendHost;
                }
                if (!Input.FrontendPort.HasValue)
                {
                    Input.FrontendPort = last.FrontendPort;
                }
                if (string.IsNullOrWhiteSpace(Input.BackendHost))
                {
                    Input.BackendHost = last.BackendHost;
                }
                if (!Input.BackendPort.HasValue)
                {
                    Input.BackendPort = last.BackendPort;
                }
                if (string.IsNullOrWhiteSpace(Input.StartCommand))
                {
                    Input.StartCommand = last.StartCommand;
                }
            }
        }

        await ApplyDefaultValuesAsync(selectedPackageType);
        await LoadNginxOptionsAsync(selectedPackageType, hydrateDefaults);

        if (string.IsNullOrWhiteSpace(Input.NginxConfText))
        {
            Input.NginxConfText = DefaultNginxTemplate();
        }
    }

    /// <summary>
    /// 加载可用 NGINX 选项，并为前端部署补齐默认选择。
    /// </summary>
    private async Task LoadNginxOptionsAsync(int? selectedPackageType, bool applyDefaultSelection)
    {
        var rows = await _db.RelNginxInstances
            .AsNoTracking()
            .Where(x => x.IsEnabled && !x.IsDeleted)
            .OrderByDescending(x => x.IsDefault)
            .ThenBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.NginxExePath,
                Display = x.Name + " - " + x.NginxExePath
            })
            .ToListAsync();

        HasNginxOptions = rows.Count > 0;
        if (applyDefaultSelection && selectedPackageType == (int)ReleasePackageType.Frontend && rows.Count > 0)
        {
            if (!Input.NginxInstanceId.HasValue && !string.IsNullOrWhiteSpace(Input.NginxExePath))
            {
                var nginxExePath = Input.NginxExePath.Trim();
                var matched = rows.FirstOrDefault(x => string.Equals(x.NginxExePath, nginxExePath, StringComparison.OrdinalIgnoreCase));
                if (matched != null)
                {
                    Input.NginxInstanceId = matched.Id;
                }
            }

            if (!Input.NginxInstanceId.HasValue || rows.All(x => x.Id != Input.NginxInstanceId.Value))
            {
                Input.NginxInstanceId = rows.First().Id;
            }
        }

        NginxOptions = new SelectList(rows, "Id", "Display", Input.NginxInstanceId);
    }

    /// <summary>
    /// 新增部署时按应用、包类型和版本补齐常用默认参数。
    /// </summary>
    private async Task ApplyDefaultValuesAsync(int? selectedPackageType)
    {
        if (IsEdit || Input.AppId <= 0 || !selectedPackageType.HasValue)
        {
            return;
        }

        var app = await _db.RelApps
            .AsNoTracking()
            .Where(a => a.Id == Input.AppId)
            .Select(a => new { a.AppKey, a.Name })
            .FirstOrDefaultAsync();
        if (app == null)
        {
            return;
        }

        var deployRoot = string.IsNullOrWhiteSpace(_storage.DeployRoot)
            ? @"D:\Deploy\apps"
            : _storage.DeployRoot.Trim();
        if (string.IsNullOrWhiteSpace(Input.DeployRoot))
        {
            Input.DeployRoot = deployRoot;
        }

        string? releaseVersion = null;
        if (Input.ReleaseId > 0)
        {
            releaseVersion = await _db.RelReleases
                .AsNoTracking()
                .Where(r => r.Id == Input.ReleaseId
                    && r.AppId == Input.AppId
                    && r.PackageType == selectedPackageType.Value
                    && !r.IsDeleted)
                .Select(r => r.Version)
                .FirstOrDefaultAsync();
        }

        if (!string.IsNullOrWhiteSpace(releaseVersion) && string.IsNullOrWhiteSpace(Input.DeployPath))
        {
            Input.DeployPath = BuildDeployPath(Input.DeployRoot, app.AppKey, selectedPackageType.Value, releaseVersion);
        }

        if (selectedPackageType.Value == (int)ReleasePackageType.Backend)
        {
            if (string.IsNullOrWhiteSpace(Input.EnvKey))
            {
                Input.EnvKey = "backend";
            }
            if (string.IsNullOrWhiteSpace(Input.EnvName))
            {
                Input.EnvName = $"{app.Name}-后端";
            }
            if (!Input.BackendPort.HasValue)
            {
                Input.BackendPort = 5000;
            }
            var backendServerIp = GetFirstServerIp();
            var backendUrl = $"http://{backendServerIp}:{Input.BackendPort.Value}";
            if (string.IsNullOrWhiteSpace(Input.BaseUrl))
            {
                Input.BaseUrl = backendUrl;
            }
            if (string.IsNullOrWhiteSpace(Input.PublicUrl))
            {
                Input.PublicUrl = backendUrl;
            }
            if (string.IsNullOrWhiteSpace(Input.StartCommand))
            {
                Input.StartCommand = "Api.exe";
            }
            return;
        }

        if (string.IsNullOrWhiteSpace(Input.EnvKey))
        {
            Input.EnvKey = "frontend";
        }
        if (string.IsNullOrWhiteSpace(Input.EnvName))
        {
            Input.EnvName = $"{app.Name}-前端";
        }
        if (string.IsNullOrWhiteSpace(Input.FrontendHost))
        {
            Input.FrontendHost = "0.0.0.0";
        }
        if (!Input.FrontendPort.HasValue)
        {
            Input.FrontendPort = 8080;
        }
        await TryApplyBackendProxyDefaultsAsync();
        if (string.IsNullOrWhiteSpace(Input.BackendHost))
        {
            Input.BackendHost = "127.0.0.1";
        }
        if (!Input.BackendPort.HasValue)
        {
            Input.BackendPort = 5000;
        }
        var frontendServerIp = GetFirstServerIp();
        var frontendUrl = $"http://{frontendServerIp}:{Input.FrontendPort.Value}";
        if (string.IsNullOrWhiteSpace(Input.BaseUrl))
        {
            Input.BaseUrl = frontendUrl;
        }
        if (string.IsNullOrWhiteSpace(Input.PublicUrl))
        {
            Input.PublicUrl = frontendUrl;
        }
    }

    /// <summary>
    /// 新增前端部署时从同应用最新后端部署中补齐后端代理默认地址。
    /// </summary>
    private async Task TryApplyBackendProxyDefaultsAsync()
    {
        if (IsEdit || Input.AppId <= 0 || (!string.IsNullOrWhiteSpace(Input.BackendHost) && Input.BackendPort.HasValue))
        {
            return;
        }

        var query = _db.RelDeployments
            .AsNoTracking()
            .Where(d => d.Release.AppId == Input.AppId
                && d.Env.IsEnabled
                && d.Env.EnvScope == (int)EnvironmentScope.Backend
                && d.Release.PackageType == (int)ReleasePackageType.Backend);

        var latestBackend = await query
            .Where(d => d.Status == (int)DeploymentStatus.Running || d.Status == (int)DeploymentStatus.Success)
            .OrderByDescending(d => d.Id)
            .Select(d => new
            {
                d.BackendHost,
                d.BackendPort,
                d.PublicUrl,
                EnvBaseUrl = d.Env.BaseUrl
            })
            .FirstOrDefaultAsync();

        latestBackend ??= await query
            .OrderByDescending(d => d.Id)
            .Select(d => new
            {
                d.BackendHost,
                d.BackendPort,
                d.PublicUrl,
                EnvBaseUrl = d.Env.BaseUrl
            })
            .FirstOrDefaultAsync();

        if (latestBackend == null)
        {
            return;
        }

        TryParseHostAndPort(latestBackend.PublicUrl, out var publicHost, out var publicPort);
        TryParseHostAndPort(latestBackend.EnvBaseUrl, out var baseHost, out var basePort);

        if (string.IsNullOrWhiteSpace(Input.BackendHost))
        {
            Input.BackendHost = !string.IsNullOrWhiteSpace(latestBackend.BackendHost)
                ? latestBackend.BackendHost.Trim()
                : !string.IsNullOrWhiteSpace(publicHost)
                    ? publicHost
                    : baseHost;
        }

        if (!Input.BackendPort.HasValue)
        {
            Input.BackendPort = latestBackend.BackendPort ?? publicPort ?? basePort;
        }
    }

    /// <summary>
    /// 容错解析 URL 中的 host 和 port，无法解析时返回空值。
    /// </summary>
    private static void TryParseHostAndPort(string? url, out string? host, out int? port)
    {
        host = null;
        port = null;
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return;
        }

        host = uri.Host;
        if (!uri.IsDefaultPort)
        {
            port = uri.Port;
            return;
        }

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            port = 80;
        }
        else if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            port = 443;
        }
    }

    /// <summary>
    /// 编辑模式下回填已有环境和最新部署配置。
    /// </summary>
    private async Task HydrateExistingAsync()
    {
        if (!EnvId.HasValue)
        {
            return;
        }

        var env = await _db.RelEnvironments
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == EnvId.Value);
        if (env == null)
        {
            return;
        }

        AppId = env.AppId;
        Input.AppId = env.AppId ?? 0;
        Input.EnvId = env.Id;
        Input.EnvKey = env.EnvKey;
        Input.EnvName = env.Name;
        Input.BaseUrl = env.BaseUrl;
        Input.DeployRoot = env.DeployRoot;
        Input.StartCommand = env.StartCommand;
        PackageType = env.EnvScope == (int)EnvironmentScope.Frontend
            ? (int)ReleasePackageType.Frontend
            : (int)ReleasePackageType.Backend;

        var last = await _db.RelDeployments
            .AsNoTracking()
            .Where(d => d.EnvId == env.Id)
            .OrderByDescending(d => d.Id)
            .FirstOrDefaultAsync();
        if (last == null)
        {
            return;
        }

        CurrentDeploymentId = last.Id;
        Input.ReleaseId = last.ReleaseId;
        Input.DeployPath = last.DeployPath;
        Input.PublicUrl = last.PublicUrl;
        Input.BackendPort = last.BackendPort;
        Input.BackendHost = last.BackendHost;
        Input.FrontendHost = last.FrontendHost;
        Input.FrontendPort = last.FrontendPort;
        Input.NginxInstanceId = last.NginxInstanceId;
        Input.NginxExePath = last.NginxExePath;
        Input.NginxConfText = last.NginxConfText;

        if (!string.IsNullOrWhiteSpace(last.StartCommand))
        {
            Input.StartCommand = last.StartCommand;
        }
    }

    /// <summary>
    /// 保存环境和部署参数的编辑结果。
    /// </summary>
    private async Task<IActionResult> SaveEditAsync()
    {
        ModelState.Remove("Input.ReleaseId");
        var selectedPackageType = NormalizePackageType(PackageType);

        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (!Input.EnvId.HasValue)
        {
            ModelState.AddModelError("Input.EnvId", "环境不存在。");
            return Page();
        }

        if (Input.AppId <= 0)
        {
            ModelState.AddModelError("Input.AppId", "应用不能为空。");
            return Page();
        }

        if (string.IsNullOrWhiteSpace(Input.EnvKey) || string.IsNullOrWhiteSpace(Input.EnvName))
        {
            ModelState.AddModelError("Input.EnvKey", "请填写环境键与名称。");
            return Page();
        }

        var env = await _db.RelEnvironments.FirstOrDefaultAsync(x => x.Id == Input.EnvId.Value);
        if (env == null)
        {
            ModelState.AddModelError("Input.EnvId", "环境不存在。");
            return Page();
        }

        if (env.AppId != Input.AppId)
        {
            ModelState.AddModelError("Input.EnvId", "环境与应用不匹配。");
            return Page();
        }

        if (selectedPackageType == (int)ReleasePackageType.Backend && IsInvalidBackendStartCommand(Input.StartCommand))
        {
            ModelState.AddModelError("Input.StartCommand", BackendStartCommandMessage);
            return Page();
        }

        RelNginxInstance? selectedNginx = null;
        if (selectedPackageType == (int)ReleasePackageType.Frontend)
        {
            selectedNginx = await ValidateSelectedNginxAsync();
            if (selectedNginx == null)
            {
                return Page();
            }
        }

        env.EnvKey = Input.EnvKey.Trim();
        env.Name = Input.EnvName.Trim();
        env.BaseUrl = Input.BaseUrl?.Trim();
        env.DeployRoot = Input.DeployRoot?.Trim();
        env.StartCommand = Input.StartCommand?.Trim();

        RelDeployment? deployment = null;
        if (CurrentDeploymentId > 0)
        {
            deployment = await _db.RelDeployments.FirstOrDefaultAsync(d => d.Id == CurrentDeploymentId && d.EnvId == env.Id);
        }
        if (deployment == null)
        {
            deployment = await _db.RelDeployments
                .OrderByDescending(d => d.Id)
                .FirstOrDefaultAsync(d => d.EnvId == env.Id);
        }

        if (deployment != null)
        {
            var isFrontendDeployment = selectedPackageType == (int)ReleasePackageType.Frontend;
            var nginxChanged = isFrontendDeployment && deployment.NginxInstanceId != selectedNginx?.Id;
            deployment.DeployPath = Input.DeployPath?.Trim();
            deployment.PublicUrl = Input.PublicUrl?.Trim();
            deployment.BackendHost = Input.BackendHost?.Trim();
            deployment.BackendPort = Input.BackendPort;
            deployment.FrontendHost = Input.FrontendHost?.Trim();
            deployment.FrontendPort = Input.FrontendPort;
            deployment.NginxInstanceId = isFrontendDeployment ? selectedNginx?.Id : null;
            if (isFrontendDeployment && nginxChanged)
            {
                deployment.NginxExePath = null;
            }
            deployment.NginxConfText = Input.NginxConfText;
            deployment.StartCommand = Input.StartCommand?.Trim();
        }

        await _db.SaveChangesAsync();
        return RedirectToPage("/Admin/Deployments/Index");
    }

    /// <summary>
    /// 校验前端部署选中的系统 NGINX 是否可用。
    /// </summary>
    private async Task<RelNginxInstance?> ValidateSelectedNginxAsync()
    {
        if (!Input.NginxInstanceId.HasValue || Input.NginxInstanceId.Value <= 0)
        {
            ModelState.AddModelError("Input.NginxInstanceId", "请选择 NGINX。");
            return null;
        }

        var nginx = await _db.RelNginxInstances
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == Input.NginxInstanceId.Value && x.IsEnabled && !x.IsDeleted);
        if (nginx == null)
        {
            ModelState.AddModelError("Input.NginxInstanceId", "请选择可用的 NGINX。");
            return null;
        }

        var nginxExePath = nginx.NginxExePath?.Trim();
        if (string.IsNullOrWhiteSpace(nginxExePath) || !System.IO.File.Exists(nginxExePath))
        {
            ModelState.AddModelError("Input.NginxInstanceId", "系统 NGINX 的 nginx.exe 文件不存在。");
            return null;
        }

        var nginxRoot = string.IsNullOrWhiteSpace(nginx.NginxRoot)
            ? Path.GetDirectoryName(nginxExePath)
            : nginx.NginxRoot.Trim();
        if (string.IsNullOrWhiteSpace(nginxRoot) || !Directory.Exists(nginxRoot))
        {
            ModelState.AddModelError("Input.NginxInstanceId", "系统 NGINX 根目录不存在。");
            return null;
        }

        return nginx;
    }

    /// <summary>
    /// 执行部署前检查，避免参数或基础环境不满足时先写入脏部署记录。
    /// </summary>
    private async Task<bool> ValidateDeploymentPrecheckAsync(RelRelease release, RelEnvironment env, string deployPath)
    {
        if (!DeploymentPrecheckHelper.CanPrepareDeployDirectory(deployPath, out var directoryMessage))
        {
            ModelState.AddModelError("Input.DeployPath", directoryMessage);
        }

        var hasActiveSameScope = await _db.RelDeployments
            .AsNoTracking()
            .AnyAsync(d => d.Release.AppId == release.AppId
                && d.Env.EnvScope == env.EnvScope
                && (d.Status == (int)DeploymentStatus.Running || d.Status == (int)DeploymentStatus.Success));

        if (release.PackageType == (int)ReleasePackageType.Frontend)
        {
            if (!Input.NginxInstanceId.HasValue || Input.NginxInstanceId.Value <= 0)
            {
                ModelState.AddModelError("Input.NginxInstanceId", "请选择 NGINX。");
            }

            var frontendPort = Input.FrontendPort ?? 80;
            if (!hasActiveSameScope &&
                !DeploymentPrecheckHelper.IsTcpPortAvailable(Input.FrontendHost, frontendPort, out var frontendPortMessage))
            {
                ModelState.AddModelError("Input.FrontendPort", frontendPortMessage);
            }
        }
        else if (Input.BackendPort.HasValue &&
                 !hasActiveSameScope &&
                 !DeploymentPrecheckHelper.IsTcpPortAvailable(null, Input.BackendPort.Value, out var backendPortMessage))
        {
            ModelState.AddModelError("Input.BackendPort", backendPortMessage);
        }

        return ModelState.IsValid;
    }

    /// <summary>
    /// 解析目标环境：优先使用已有环境，否则新建环境。
    /// </summary>
    private async Task<RelEnvironment?> ResolveEnvironmentAsync(int scope)
    {
        if (Input.EnvId.HasValue)
        {
            var env = await _db.RelEnvironments.FirstOrDefaultAsync(x => x.Id == Input.EnvId.Value);
            if (env == null)
            {
                ModelState.AddModelError("Input.EnvId", "环境不存在。");
            }
            else if (env.AppId != Input.AppId || env.EnvScope != scope)
            {
                ModelState.AddModelError("Input.EnvId", "环境与应用或类型不匹配。");
                return null;
            }
            return env;
        }

        if (string.IsNullOrWhiteSpace(Input.EnvKey) || string.IsNullOrWhiteSpace(Input.EnvName))
        {
            ModelState.AddModelError("Input.EnvKey", "请填写环境键与名称。");
            return null;
        }

        var envExists = await _db.RelEnvironments
            .AnyAsync(x => x.AppId == Input.AppId && x.EnvScope == scope && x.EnvKey == Input.EnvKey);
        if (envExists)
        {
            ModelState.AddModelError("Input.EnvKey", "环境键已存在。");
            return null;
        }

        var envNew = new RelEnvironment
        {
            EnvKey = Input.EnvKey.Trim(),
            Name = Input.EnvName.Trim(),
            BaseUrl = Input.BaseUrl?.Trim(),
            DeployRoot = Input.DeployRoot?.Trim(),
            StartCommand = Input.StartCommand?.Trim(),
            AppId = Input.AppId,
            EnvScope = scope,
            IsEnabled = true
        };

        _db.RelEnvironments.Add(envNew);
        await _db.SaveChangesAsync();
        Input.EnvId = envNew.Id;
        return envNew;
    }

    /// <summary>
    /// 按规则构建默认部署路径。
    /// </summary>
    private static string BuildDeployPath(string? deployRoot, string appKey, int packageType, string version)
    {
        if (string.IsNullOrWhiteSpace(deployRoot))
        {
            return string.Empty;
        }

        var packageFolder = packageType == (int)ReleasePackageType.Frontend ? "frontend" : "backend";
        return Path.Combine(deployRoot, appKey, packageFolder, version);
    }

    /// <summary>
    /// 根据包类型映射环境作用域（前端/后端）。
    /// </summary>
    private static int ResolveEnvScope(int packageType)
    {
        return packageType == (int)ReleasePackageType.Frontend
            ? (int)EnvironmentScope.Frontend
            : (int)EnvironmentScope.Backend;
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
    /// 根据当前选择的版本推断环境作用域。
    /// </summary>
    private async Task<int?> ResolveEnvScopeAsync()
    {
        var selectedPackageType = NormalizePackageType(PackageType);
        if (selectedPackageType.HasValue)
        {
            return ResolveEnvScope(selectedPackageType.Value);
        }

        if (Input.ReleaseId <= 0)
        {
            return null;
        }

        var release = await _db.RelReleases
            .AsNoTracking()
            .Where(r => r.Id == Input.ReleaseId)
            .Select(r => r.PackageType)
            .FirstOrDefaultAsync();

        if (release == 0)
        {
            return null;
        }

        return ResolveEnvScope(release);
    }

    /// <summary>
    /// 归一化部署包类型，只接受前端包和后端包。
    /// </summary>
    private static int? NormalizePackageType(int? packageType)
    {
        return packageType == (int)ReleasePackageType.Frontend || packageType == (int)ReleasePackageType.Backend
            ? packageType
            : null;
    }

    /// <summary>
    /// 构建部署类型下拉选项。
    /// </summary>
    private static IEnumerable<SelectListItem> BuildPackageTypeOptions()
    {
        return new[]
        {
            new SelectListItem { Text = "前端包", Value = ((int)ReleasePackageType.Frontend).ToString() },
            new SelectListItem { Text = "后端包", Value = ((int)ReleasePackageType.Backend).ToString() }
        };
    }

    /// <summary>
    /// 返回部署包类型的中文名称。
    /// </summary>
    private static string PackageTypeName(int? packageType, string fallback)
    {
        return packageType switch
        {
            (int)ReleasePackageType.Frontend => "前端部署",
            (int)ReleasePackageType.Backend => "后端部署",
            _ => fallback
        };
    }

    /// <summary>
    /// 返回默认 nginx.conf 模板。
    /// </summary>
    private static string DefaultNginxTemplate()
    {
        return @"
worker_processes  1;

events {
    worker_connections  1024;
}

http {
    include       mime.types;
    default_type  application/octet-stream;
    sendfile      on;
    keepalive_timeout  65;

    server {
        listen       {{frontend_host}}:{{frontend_port}};
        server_name  {{frontend_host}};
        root         ""{{root}}"";
        index        index.html;

        location / {
            try_files $uri $uri/ /index.html;
        }

        location /api/ {
            proxy_pass http://{{backend_host}}:{{backend_port}};
            proxy_set_header Host $host;
            proxy_set_header X-Real-IP $remote_addr;
        }
    }
}
".Trim();
    }

    /// <summary>
    /// 获取当前服务器所有可用的 IPv4 网卡地址作为下拉选项。
    /// 排除回环地址、全零地址、未启用的网卡和 IPv6 地址，去重后排序。
    /// </summary>
    private void BuildServerIpOptions()
    {
        var ips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                foreach (var ip in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ip.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }

                    var addr = ip.Address.ToString();
                    if (addr == "127.0.0.1" || addr == "0.0.0.0")
                    {
                        continue;
                    }

                    ips.Add(addr);
                }
            }
        }
        catch
        {
            // 获取网卡信息失败时忽略，兜底使用 127.0.0.1。
        }

        if (ips.Count == 0)
        {
            ips.Add("127.0.0.1");
        }

        ServerIpOptions = ips.OrderBy(x => x, StringComparer.Ordinal)
            .Select(x => new SelectListItem(x, x))
            .ToList();
    }

    /// <summary>
    /// 获取第一个可用的服务器 IPv4 地址，无可用地址时返回 127.0.0.1。
    /// </summary>
    private string GetFirstServerIp()
    {
        return ServerIpOptions.FirstOrDefault()?.Value ?? "127.0.0.1";
    }
}


