using System.ComponentModel.DataAnnotations;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Environments;

/// <summary>
/// 环境新增页面模型，负责创建 rel_environment 记录。
/// </summary>
public class CreateModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    public CreateModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    public SelectList AppOptions { get; set; } = default!;
    public SelectList ScopeOptions { get; set; } = default!;

    /// <summary>
    /// 环境新增表单输入模型。
    /// </summary>
    public class InputModel
    {
        [Range(1, long.MaxValue, ErrorMessage = "请选择应用")]
        public long AppId { get; set; }

        [Required, StringLength(32)]
        public string EnvKey { get; set; } = "";

        [Required, StringLength(64)]
        public string Name { get; set; } = "";

        [Required]
        [Range(1, 2)]
        public int EnvScope { get; set; } = (int)EnvironmentScope.Backend;

        [StringLength(256)]
        public string? BaseUrl { get; set; }

        [StringLength(512)]
        public string? DeployRoot { get; set; }

        [StringLength(512)]
        public string? StartCommand { get; set; }

        public bool IsEnabled { get; set; } = true;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    /// <summary>
    /// 渲染新增页面并加载下拉数据。
    /// </summary>
    public async Task OnGetAsync()
    {
        await LoadOptionsAsync();
    }

    /// <summary>
    /// 处理新增环境提交并写入审计日志。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        await LoadOptionsAsync();

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var appExists = await _db.RelApps.AsNoTracking().AnyAsync(x => x.Id == Input.AppId);
        if (!appExists)
        {
            ModelState.AddModelError("Input.AppId", "应用不存在。");
            return Page();
        }

        var key = Input.EnvKey.Trim();
        var name = Input.Name.Trim();

        var exists = await _db.RelEnvironments
            .AsNoTracking()
            .AnyAsync(x => x.EnvKey == key);
        if (exists)
        {
            ModelState.AddModelError("Input.EnvKey", "环境键已存在。");
            return Page();
        }

        var entity = new RelEnvironment
        {
            AppId = Input.AppId,
            EnvKey = key,
            Name = name,
            EnvScope = Input.EnvScope,
            BaseUrl = Input.BaseUrl?.Trim(),
            DeployRoot = Input.DeployRoot?.Trim(),
            StartCommand = Input.StartCommand?.Trim(),
            IsEnabled = Input.IsEnabled
        };

        _db.RelEnvironments.Add(entity);
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "environment_create",
            targetType: "environment",
            targetId: entity.Id,
            httpContext: HttpContext,
            detail: new { entity.AppId, entity.EnvKey, entity.Name, entity.EnvScope, entity.IsEnabled });

        return RedirectToPage("/Admin/Environments/Index");
    }

    /// <summary>
    /// 加载应用与作用域下拉选项。
    /// </summary>
    private async Task LoadOptionsAsync()
    {
        var apps = await _db.RelApps
            .AsNoTracking()
            .OrderBy(x => x.AppKey)
            .Select(x => new { x.Id, Display = x.AppKey + " - " + x.Name })
            .ToListAsync();
        AppOptions = new SelectList(apps, "Id", "Display", Input.AppId);

        var scopes = new[]
        {
            new { Value = (int)EnvironmentScope.Frontend, Text = "前端" },
            new { Value = (int)EnvironmentScope.Backend, Text = "后端" }
        };
        ScopeOptions = new SelectList(scopes, "Value", "Text", Input.EnvScope);
    }
}
