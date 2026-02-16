using System.ComponentModel.DataAnnotations;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts.Items;

/// <summary>
/// 字典项新增/编辑页面模型，通过 Id 复用同一页面。
/// </summary>
public class EditModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化字典项新增/编辑页面模型依赖。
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

    [BindProperty(SupportsGet = true)]
    public long TypeId { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool IsCreate => Id <= 0;

    /// <summary>
    /// 字典项新增/编辑输入模型。
    /// </summary>
    public class InputModel
    {
        public long Id { get; set; }
        public long TypeId { get; set; }

        [Required, StringLength(64)]
        public string Code { get; set; } = string.Empty;

        [Required, StringLength(128)]
        public string Name { get; set; } = string.Empty;

        [Required, StringLength(256)]
        public string Value { get; set; } = string.Empty;

        public int Sort { get; set; }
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
            if (TypeId <= 0)
            {
                return RedirectToPage("./Index");
            }

            var typeExists = await _db.Set<SysDictType>().AnyAsync(x => x.Id == TypeId);
            if (!typeExists)
            {
                return RedirectToPage("./Index");
            }

            Input.TypeId = TypeId;
            return Page();
        }

        var item = await _db.Set<SysDictItem>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == Id);
        if (item == null)
        {
            return RedirectToPage("./Index", new { typeId = TypeId });
        }

        TypeId = item.TypeId;
        Input = new InputModel
        {
            Id = item.Id,
            TypeId = item.TypeId,
            Code = item.Code,
            Name = item.Name,
            Value = item.Value,
            Sort = item.Sort,
            IsEnabled = item.IsEnabled,
            Remark = item.Remark,
            Rv = item.Rv
        };

        return Page();
    }

    /// <summary>
    /// 提交新增或编辑字典项。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var code = Input.Code.Trim();
        var name = Input.Name.Trim();
        var value = Input.Value.Trim();
        var remark = string.IsNullOrWhiteSpace(Input.Remark) ? null : Input.Remark.Trim();

        if (IsCreate)
        {
            var typeExists = await _db.Set<SysDictType>().AnyAsync(x => x.Id == Input.TypeId);
            if (!typeExists)
            {
                ModelState.AddModelError(string.Empty, "字典类型不存在。");
                return Page();
            }

            var exists = await _db.Set<SysDictItem>().AnyAsync(x => x.TypeId == Input.TypeId && x.Code == code);
            if (exists)
            {
                ModelState.AddModelError("Input.Code", "该字典项编码在当前类型下已存在");
                return Page();
            }

            var item = new SysDictItem
            {
                TypeId = Input.TypeId,
                Code = code,
                Name = name,
                Value = value,
                Sort = Input.Sort,
                IsEnabled = Input.IsEnabled,
                Remark = remark,
                CreatedAt = DateTime.Now
            };

            _db.Set<SysDictItem>().Add(item);
            await _db.SaveChangesAsync();

            await _auditLog.WriteAsync(
                action: "dict_item_create",
                targetType: "dict_item",
                targetId: item.Id,
                httpContext: HttpContext,
                detail: new { item.TypeId, item.Code, item.Name, item.IsEnabled });

            return RedirectToPage("./Index", new { typeId = Input.TypeId, flash = "新增成功" });
        }

        var entity = await _db.Set<SysDictItem>().FirstOrDefaultAsync(x => x.Id == Id);
        if (entity == null)
        {
            return RedirectToPage("./Index", new { typeId = Input.TypeId });
        }

        var duplicated = await _db.Set<SysDictItem>()
            .AnyAsync(x => x.TypeId == entity.TypeId && x.Code == code && x.Id != entity.Id);
        if (duplicated)
        {
            ModelState.AddModelError("Input.Code", "该编码在当前类型下已存在");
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
        entity.Value = value;
        entity.Sort = Input.Sort;
        entity.IsEnabled = Input.IsEnabled;
        entity.Remark = remark;
        entity.UpdatedAt = DateTime.Now;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError(string.Empty, "保存失败：记录已被其他人修改，请刷新后重试。");
            return Page();
        }

        await _auditLog.WriteAsync(
            action: "dict_item_edit",
            targetType: "dict_item",
            targetId: entity.Id,
            httpContext: HttpContext,
            detail: new { entity.TypeId, entity.Code, entity.Name, entity.IsEnabled });

        return RedirectToPage("./Index", new { typeId = entity.TypeId, flash = "保存成功" });
    }
}
