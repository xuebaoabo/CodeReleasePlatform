using System.ComponentModel.DataAnnotations;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

/// <summary>
/// 应用新增/编辑页面模型，通过 Id 复用同一页面。
/// </summary>
public class EditModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化应用新增/编辑页面模型依赖。
    /// </summary>
    /// <param name="db">数据库上下文。</param>
    /// <param name="auditLog">审计日志服务。</param>
    public EditModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool IsCreate => Id <= 0;

    /// <summary>
    /// 应用新增/编辑输入模型。
    /// </summary>
    public class InputModel
    {
        [Required(ErrorMessage = "请输入 AppKey")]
        [StringLength(64)]
        public string AppKey { get; set; } = string.Empty;

        [Required(ErrorMessage = "请输入名称")]
        [StringLength(128)]
        public string Name { get; set; } = string.Empty;

        [StringLength(512)]
        public string? Description { get; set; }

        public bool IsEnabled { get; set; } = true;
    }

    /// <summary>
    /// 加载新增/编辑页面。
    /// </summary>
    public async Task<IActionResult> OnGetAsync()
    {
        if (IsCreate)
        {
            return Page();
        }

        var app = await _db.RelApps.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Id);
        if (app == null)
        {
            return RedirectToPage("./Index");
        }

        Input = new InputModel
        {
            AppKey = app.AppKey,
            Name = app.Name,
            Description = app.Description,
            IsEnabled = app.IsEnabled
        };
        return Page();
    }

    /// <summary>
    /// 提交新增或编辑应用。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var appKey = Input.AppKey.Trim();
        var name = Input.Name.Trim();

        if (IsCreate)
        {
            var exists = await _db.RelApps.AnyAsync(x => x.AppKey == appKey);
            if (exists)
            {
                ModelState.AddModelError("Input.AppKey", "AppKey 已存在");
                return Page();
            }

            var entity = new RelApp
            {
                AppKey = appKey,
                Name = name,
                Description = Input.Description,
                IsEnabled = Input.IsEnabled,
                CreatedAt = DateTime.Now
            };

            _db.RelApps.Add(entity);
            await _db.SaveChangesAsync();

            await _auditLog.WriteAsync(
                action: "app_create",
                targetType: "app",
                targetId: entity.Id,
                httpContext: HttpContext,
                detail: new { entity.AppKey, entity.Name, entity.IsEnabled });

            return RedirectToPage("./Index");
        }

        var dbEntity = await _db.RelApps.FirstOrDefaultAsync(x => x.Id == Id);
        if (dbEntity == null)
        {
            return RedirectToPage("./Index");
        }

        var keyExists = await _db.RelApps.AnyAsync(x => x.Id != dbEntity.Id && x.AppKey == appKey);
        if (keyExists)
        {
            ModelState.AddModelError("Input.AppKey", "AppKey 已存在");
            return Page();
        }

        dbEntity.AppKey = appKey;
        dbEntity.Name = name;
        dbEntity.Description = Input.Description;
        dbEntity.IsEnabled = Input.IsEnabled;
        dbEntity.UpdatedAt = DateTime.Now;

        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "app_edit",
            targetType: "app",
            targetId: dbEntity.Id,
            httpContext: HttpContext,
            detail: new { dbEntity.AppKey, dbEntity.Name, dbEntity.IsEnabled });

        return RedirectToPage("./Index");
    }
}
