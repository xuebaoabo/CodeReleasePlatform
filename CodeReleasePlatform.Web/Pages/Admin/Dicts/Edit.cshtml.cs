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

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts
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

            [Required, StringLength(64)]
            public string Code { get; set; } = "";

            [Required, StringLength(128)]
            public string Name { get; set; } = "";

            public bool IsEnabled { get; set; }

            [StringLength(512)]
            public string? Remark { get; set; }

            [Required]
            public byte[] Rv { get; set; } = Array.Empty<byte>();
        }

        public async Task<IActionResult> OnGetAsync(long id)
        {
            var type = await _db.Set<SysDictType>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (type == null) return NotFound();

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

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();

            var code = Input.Code.Trim();

            // 编码唯一性
            var exists = await _db.Set<SysDictType>().AnyAsync(x => x.Code == code && x.Id != Input.Id);
            if (exists)
            {
                ModelState.AddModelError("Input.Code", "该编码已存在");
                return Page();
            }

            var now = DateTime.Now;

            // 不先查再改，直接 Attach + 并发校验
            var entity = new SysDictType
            {
                Id = Input.Id,
                Code = code,
                Name = Input.Name.Trim(),
                IsEnabled = Input.IsEnabled,
                Remark = string.IsNullOrWhiteSpace(Input.Remark) ? null : Input.Remark.Trim(),
                UpdatedAt = now
            };

            _db.Attach(entity);
            _db.Entry(entity).Property(x => x.Code).IsModified = true;
            _db.Entry(entity).Property(x => x.Name).IsModified = true;
            _db.Entry(entity).Property(x => x.IsEnabled).IsModified = true;
            _db.Entry(entity).Property(x => x.Remark).IsModified = true;
            _db.Entry(entity).Property(x => x.UpdatedAt).IsModified = true;

            // 并发：告诉 EF 旧的 Rv 是什么
            _db.Entry(entity).Property(x => x.Rv).OriginalValue = Input.Rv;

            try
            {
                await _db.SaveChangesAsync();
                await _auditLog.WriteAsync(
                    action: "dict_type_edit",
                    targetType: "dict_type",
                    targetId: entity.Id,
                    httpContext: HttpContext,
                    detail: new { entity.Code, entity.Name, entity.IsEnabled });
                return RedirectToPage("./Index", new { flash = "保存成功" });
            }
            catch (DbUpdateConcurrencyException)
            {
                ModelState.AddModelError(string.Empty, "该记录已被其他人修改（Rv 不一致），请刷新后重试。");
                return Page();
            }
        }
    }
}
