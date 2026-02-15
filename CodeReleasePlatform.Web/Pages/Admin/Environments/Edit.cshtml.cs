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
/// 环境编辑页面模型，负责更新环境信息与并发校验。
/// </summary>
public class EditModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    public EditModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    public SelectList AppOptions { get; set; } = default!;
    public SelectList ScopeOptions { get; set; } = default!;

    /// <summary>
    /// 环境编辑表单输入模型。
    /// </summary>
    public class InputModel
    {
        public long Id { get; set; }

        [Range(1, long.MaxValue, ErrorMessage = "请选择应用")]
        public long AppId { get; set; }

        [Required, StringLength(32)]
        public string EnvKey { get; set; } = "";

        [Required, StringLength(64)]
        public string Name { get; set; } = "";

        [Required]
        [Range(1, 2)]
        public int EnvScope { get; set; }

        [StringLength(256)]
        public string? BaseUrl { get; set; }

        [StringLength(512)]
        public string? DeployRoot { get; set; }

        [StringLength(512)]
        public string? StartCommand { get; set; }

        public bool IsEnabled { get; set; }

        public byte[] Rv { get; set; } = Array.Empty<byte>();
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    /// <summary>
    /// 加载待编辑环境数据。
    /// </summary>
    public async Task<IActionResult> OnGetAsync(long id)
    {
        var entity = await _db.RelEnvironments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (entity == null)
        {
            return NotFound();
        }

        Input = new InputModel
        {
            Id = entity.Id,
            AppId = entity.AppId ?? 0,
            EnvKey = entity.EnvKey,
            Name = entity.Name,
            EnvScope = entity.EnvScope,
            BaseUrl = entity.BaseUrl,
            DeployRoot = entity.DeployRoot,
            StartCommand = entity.StartCommand,
            IsEnabled = entity.IsEnabled,
            Rv = entity.Rv
        };

        await LoadOptionsAsync();
        return Page();
    }

    /// <summary>
    /// 保存环境编辑结果并写入审计日志。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        await LoadOptionsAsync();

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var entity = await _db.RelEnvironments.FirstOrDefaultAsync(x => x.Id == Input.Id);
        if (entity == null)
        {
            return NotFound();
        }

        var appExists = await _db.RelApps.AsNoTracking().AnyAsync(x => x.Id == Input.AppId);
        if (!appExists)
        {
            ModelState.AddModelError("Input.AppId", "应用不存在。");
            return Page();
        }

        var key = Input.EnvKey.Trim();
        var exists = await _db.RelEnvironments.AsNoTracking().AnyAsync(x => x.EnvKey == key && x.Id != Input.Id);
        if (exists)
        {
            ModelState.AddModelError("Input.EnvKey", "环境键已存在。");
            return Page();
        }

        entity.AppId = Input.AppId;
        entity.EnvKey = key;
        entity.Name = Input.Name.Trim();
        entity.EnvScope = Input.EnvScope;
        entity.BaseUrl = Input.BaseUrl?.Trim();
        entity.DeployRoot = Input.DeployRoot?.Trim();
        entity.StartCommand = Input.StartCommand?.Trim();
        entity.IsEnabled = Input.IsEnabled;

        if (Input.Rv?.Length > 0)
        {
            _db.Entry(entity).Property(x => x.Rv).OriginalValue = Input.Rv;
        }

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError(string.Empty, "数据已被其他人修改，请刷新后重试。");
            return Page();
        }

        await _auditLog.WriteAsync(
            action: "environment_edit",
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
