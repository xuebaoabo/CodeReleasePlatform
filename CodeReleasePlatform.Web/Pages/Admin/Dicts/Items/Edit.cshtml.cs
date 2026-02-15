using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

// TODO: using ...Data;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts.Items
{
    public class EditModel : PageModel
    {
        private readonly ReleaseDbContext _db; // TODO
        private readonly AuditLogService _auditLog;
        public EditModel(ReleaseDbContext db, AuditLogService auditLog)
        {
            _db = db;
            _auditLog = auditLog;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            public long Id { get; set; }
            public long TypeId { get; set; }

            [Required, StringLength(64)]
            public string Code { get; set; } = "";

            [Required, StringLength(128)]
            public string Name { get; set; } = "";

            [Required, StringLength(256)]
            public string Value { get; set; } = "";

            public int Sort { get; set; }
            public bool IsEnabled { get; set; }
            public string? Remark { get; set; }

            [Required]
            public byte[] Rv { get; set; } = Array.Empty<byte>();
        }

        public async Task<IActionResult> OnGetAsync(long id)
        {
            var item = await _db.Set<SysDictItem>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (item == null) return NotFound();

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

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();

            var code = Input.Code.Trim();

            // 同一类型下 Code 唯一（排除自己）
            var exists = await _db.Set<SysDictItem>()
                .AnyAsync(x => x.TypeId == Input.TypeId && x.Code == code && x.Id != Input.Id);
            if (exists)
            {
                ModelState.AddModelError("Input.Code", "该编码在当前类型下已存在");
                return Page();
            }

            var now = DateTime.Now;

            var entity = new SysDictItem
            {
                Id = Input.Id,
                TypeId = Input.TypeId,
                Code = code,
                Name = Input.Name.Trim(),
                Value = Input.Value.Trim(),
                Sort = Input.Sort,
                IsEnabled = Input.IsEnabled,
                Remark = string.IsNullOrWhiteSpace(Input.Remark) ? null : Input.Remark.Trim(),
                UpdatedAt = now
            };

            _db.Attach(entity);
            _db.Entry(entity).Property(x => x.Code).IsModified = true;
            _db.Entry(entity).Property(x => x.Name).IsModified = true;
            _db.Entry(entity).Property(x => x.Value).IsModified = true;
            _db.Entry(entity).Property(x => x.Sort).IsModified = true;
            _db.Entry(entity).Property(x => x.IsEnabled).IsModified = true;
            _db.Entry(entity).Property(x => x.Remark).IsModified = true;
            _db.Entry(entity).Property(x => x.UpdatedAt).IsModified = true;

            _db.Entry(entity).Property(x => x.Rv).OriginalValue = Input.Rv;

            try
            {
                await _db.SaveChangesAsync();
                await _auditLog.WriteAsync(
                    action: "dict_item_edit",
                    targetType: "dict_item",
                    targetId: entity.Id,
                    httpContext: HttpContext,
                    detail: new { entity.TypeId, entity.Code, entity.Name, entity.IsEnabled });
                return RedirectToPage("./Index", new { typeId = Input.TypeId, flash = "保存成功" });
            }
            catch (DbUpdateConcurrencyException)
            {
                ModelState.AddModelError(string.Empty, "保存失败：该记录已被其他人修改（Rv 不一致），请刷新后重试。");
                return Page();
            }
        }
    }
}
