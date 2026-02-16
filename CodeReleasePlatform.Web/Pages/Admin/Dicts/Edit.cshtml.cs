using System.ComponentModel.DataAnnotations;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts;

/// <summary>
/// 字典类型新增/编辑页面模型，通过 Id 复用同一页面。
/// </summary>
public class EditModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化字典类型新增/编辑页面模型依赖。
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
    /// 字典类型新增/编辑输入模型。
    /// </summary>
    public class InputModel
    {
        public long Id { get; set; }

        [Required, StringLength(64)]
        public string Code { get; set; } = string.Empty;

        [Required, StringLength(128)]
        public string Name { get; set; } = string.Empty;

        public bool IsEnabled { get; set; } = true;

        [StringLength(512)]
        public string? Remark { get; set; }

        public byte[]? Rv { get; set; }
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

        var type = await _db.Set<SysDictType>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == Id);
        if (type == null)
        {
            return RedirectToPage("./Index");
        }

        Input = new InputModel
        {
            Id = type.Id,
            Code = type.Code,
            Name = type.Name,
            IsEnabled = type.IsEnabled,
            Remark = type.Remark,
            Rv = type.Rv
        };
        return Page();
    }

    /// <summary>
    /// 提交新增或编辑字典类型。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var code = Input.Code.Trim();
        var name = Input.Name.Trim();
        var remark = string.IsNullOrWhiteSpace(Input.Remark) ? null : Input.Remark.Trim();

        if (IsCreate)
        {
            var exists = await _db.Set<SysDictType>().AnyAsync(x => x.Code == code);
            if (exists)
            {
                ModelState.AddModelError("Input.Code", "该编码已存在");
                return Page();
            }

            var now = DateTime.Now;
            var type = new SysDictType
            {
                Code = code,
                Name = name,
                IsEnabled = Input.IsEnabled,
                Remark = remark,
                CreatedAt = now
            };

            _db.Set<SysDictType>().Add(type);
            await _db.SaveChangesAsync();

            await _auditLog.WriteAsync(
                action: "dict_type_create",
                targetType: "dict_type",
                targetId: type.Id,
                httpContext: HttpContext,
                detail: new { type.Code, type.Name, type.IsEnabled });

            return RedirectToPage("./Index", new { flash = "新增成功" });
        }

        var entity = await _db.Set<SysDictType>().FirstOrDefaultAsync(x => x.Id == Id);
        if (entity == null)
        {
            return RedirectToPage("./Index");
        }

        var duplicated = await _db.Set<SysDictType>().AnyAsync(x => x.Code == code && x.Id != entity.Id);
        if (duplicated)
        {
            ModelState.AddModelError("Input.Code", "该编码已存在");
            return Page();
        }

        if (Input.Rv == null || Input.Rv.Length == 0)
        {
            ModelState.AddModelError(string.Empty, "并发校验失败，请刷新后重试。");
            return Page();
        }

        _db.Entry(entity).Property(x => x.Rv).OriginalValue = Input.Rv;

        entity.Code = code;
        entity.Name = name;
        entity.IsEnabled = Input.IsEnabled;
        entity.Remark = remark;
        entity.UpdatedAt = DateTime.Now;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError(string.Empty, "该记录已被其他人修改，请刷新后重试。");
            return Page();
        }

        await _auditLog.WriteAsync(
            action: "dict_type_edit",
            targetType: "dict_type",
            targetId: entity.Id,
            httpContext: HttpContext,
            detail: new { entity.Code, entity.Name, entity.IsEnabled });

        return RedirectToPage("./Index", new { flash = "保存成功" });
    }
}
