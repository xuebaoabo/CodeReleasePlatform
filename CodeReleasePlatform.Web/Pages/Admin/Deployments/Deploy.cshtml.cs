using System.ComponentModel.DataAnnotations;
using System.IO;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Deployments;

// 新增部署环境并执行后端部署。
public class DeployModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly DeploymentService _deploymentService;

    public DeployModel(ReleaseDbContext db, DeploymentService deploymentService)
    {
        _db = db;
        _deploymentService = deploymentService;
    }

    [BindProperty(SupportsGet = true)]
    public long? AppId { get; set; }

    [BindProperty(SupportsGet = true)]
    public long? EnvId { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool Edit { get; set; }

    public SelectList AppOptions { get; set; } = default!;
    public SelectList ReleaseOptions { get; set; } = default!;
    public SelectList EnvOptions { get; set; } = default!;
    public string? ResultMessage { get; set; }

    [BindProperty]
    public long CurrentDeploymentId { get; set; }

    public bool IsEdit => Edit || (EnvId.HasValue && !AppId.HasValue);

    // 部署表单模型。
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

        public int? BackendPort { get; set; }

        [StringLength(128)]
        public string? BackendHost { get; set; }

        [StringLength(128)]
        public string? FrontendHost { get; set; }

        public int? FrontendPort { get; set; }

        [StringLength(512)]
        public string? NginxExePath { get; set; }

        public string? NginxConfText { get; set; }
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    // 加载下拉与默认值。
    public async Task OnGetAsync()
    {
        if (!Edit && EnvId.HasValue && !AppId.HasValue)
        {
            Edit = true;
        }
        await LoadOptionsAsync(hydrateDefaults: true);
    }

    // 执行部署。
    public async Task<IActionResult> OnPostAsync()
    {
        var isEdit = IsEdit;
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

        var deployRoot = string.IsNullOrWhiteSpace(Input.DeployRoot) ? env.DeployRoot : Input.DeployRoot?.Trim();
        var deployPath = string.IsNullOrWhiteSpace(Input.DeployPath)
            ? BuildDeployPath(deployRoot, release.App.AppKey, release.Version)
            : Input.DeployPath!.Trim();
        var startCommand = string.IsNullOrWhiteSpace(Input.StartCommand) ? env.StartCommand : Input.StartCommand?.Trim();

        if (string.IsNullOrWhiteSpace(deployPath))
        {
            ModelState.AddModelError("Input.DeployPath", "部署路径不能为空。");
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
            NginxExePath = Input.NginxExePath?.Trim(),
            NginxConfText = Input.NginxConfText,
            Operator = "admin",
            StartedAt = DateTime.Now
        };

        _db.RelDeployments.Add(deployment);
        await _db.SaveChangesAsync();

        try
        {
            if (release.PackageType == (int)ReleasePackageType.Frontend)
            {
                if (string.IsNullOrWhiteSpace(deployment.NginxExePath))
                {
                    ModelState.AddModelError("Input.NginxExePath", "nginx.exe 路径不能为空。");
                    return Page();
                }

                var result = await _deploymentService.DeployFrontendAsync(release, env, deployment, deployPath);
                ResultMessage = $"前端部署启动成功：{release.App.AppKey} {release.Version}。日志：{result.StdoutPath}";
            }
            else
            {
                if (string.IsNullOrWhiteSpace(startCommand))
                {
                    ModelState.AddModelError("Input.StartCommand", "启动命令不能为空。");
                    return Page();
                }

                deployment.StartCommand = startCommand;
                var result = await _deploymentService.DeployBackendAsync(release, env, deployment, deployPath, startCommand);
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

        return Page();
    }

    // 加载应用/版本/环境下拉。
    private async Task LoadOptionsAsync(bool hydrateDefaults)
    {
        if (hydrateDefaults && IsEdit)
        {
            await HydrateExistingAsync();
        }

        var apps = await _db.RelApps
            .AsNoTracking()
            .OrderBy(x => x.AppKey)
            .Select(x => new { x.Id, Display = x.AppKey + " - " + x.Name })
            .ToListAsync();
        var selectedAppId = AppId ?? (Input.AppId > 0 ? Input.AppId : (long?)null);
        AppOptions = new SelectList(apps, "Id", "Display", selectedAppId);

        if (selectedAppId.HasValue)
        {
            Input.AppId = selectedAppId.Value;
        }

        var appId = Input.AppId;
        if (appId > 0)
        {
            var releases = await _db.RelReleases
                .AsNoTracking()
                .Where(r => r.AppId == appId
                    && r.PackageType != (int)ReleasePackageType.Database)
                .OrderByDescending(r => r.Id)
                .Select(r => new
                {
                    r.Id,
                    Display = r.Version + " (" + ((ReleasePackageType)r.PackageType).ToString() + ")"
                })
                .ToListAsync();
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
                if (string.IsNullOrWhiteSpace(Input.DeployPath))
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

        if (string.IsNullOrWhiteSpace(Input.NginxConfText))
        {
            Input.NginxConfText = DefaultNginxTemplate();
        }
    }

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
        Input.NginxExePath = last.NginxExePath;
        Input.NginxConfText = last.NginxConfText;

        if (!string.IsNullOrWhiteSpace(last.StartCommand))
        {
            Input.StartCommand = last.StartCommand;
        }
    }

    private async Task<IActionResult> SaveEditAsync()
    {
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
            deployment.DeployPath = Input.DeployPath?.Trim();
            deployment.PublicUrl = Input.PublicUrl?.Trim();
            deployment.BackendHost = Input.BackendHost?.Trim();
            deployment.BackendPort = Input.BackendPort;
            deployment.FrontendHost = Input.FrontendHost?.Trim();
            deployment.FrontendPort = Input.FrontendPort;
            deployment.NginxExePath = Input.NginxExePath?.Trim();
            deployment.NginxConfText = Input.NginxConfText;
            deployment.StartCommand = Input.StartCommand?.Trim();
        }

        await _db.SaveChangesAsync();
        return RedirectToPage("/Admin/Deployments/Index");
    }

    // 解析环境：选择已有或创建新环境。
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
                ModelState.AddModelError("Input.EnvId", "环境与应用/类型不匹配。");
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

    // 构建默认部署路径。
    private static string BuildDeployPath(string? deployRoot, string appKey, string version)
    {
        if (string.IsNullOrWhiteSpace(deployRoot))
        {
            return string.Empty;
        }

        return Path.Combine(deployRoot, appKey, version);
    }

    // 根据版本包类型解析环境作用域。
    private static int ResolveEnvScope(int packageType)
    {
        return packageType == (int)ReleasePackageType.Frontend
            ? (int)EnvironmentScope.Frontend
            : (int)EnvironmentScope.Backend;
    }

    // 根据当前选择的版本获取环境作用域。
    private async Task<int?> ResolveEnvScopeAsync()
    {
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

    // 生成默认 nginx.conf 模板（带变量占位）。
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
}
