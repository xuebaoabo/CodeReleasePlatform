using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading.Tasks;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts.Items
{
    /// <summary>
    /// 字典项删除确认页面模型，负责删除单个字典项。
    /// </summary>
    public class DeleteModel : PageModel
    {
        private readonly ReleaseDbContext _db;
        private readonly AuditLogService _auditLog;

        /// <summary>
        /// 初始化字典项删除页面依赖。
        /// </summary>
        public DeleteModel(ReleaseDbContext db, AuditLogService auditLog)
        {
            _db = db;
            _auditLog = auditLog;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string Value { get; set; } = "";

        public class InputModel
        {
            public long Id { get; set; }
            public long TypeId { get; set; }
            public byte[] Rv { get; set; } = Array.Empty<byte>();
        }

        public async Task<IActionResult> OnGetAsync(long id)
        {
            var item = await _db.Set<SysDictItem>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (item == null) return NotFound();

            Input = new InputModel { Id = item.Id, TypeId = item.TypeId, Rv = item.Rv };
            Code = item.Code;
            Name = item.Name;
            Value = item.Value;

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var entity = new SysDictItem { Id = Input.Id, TypeId = Input.TypeId };
            _db.Attach(entity);
            _db.Entry(entity).Property(x => x.Rv).OriginalValue = Input.Rv;

            try
            {
                _db.Remove(entity);
                await _db.SaveChangesAsync();
                await _auditLog.WriteAsync(
                    action: "dict_item_delete",
                    targetType: "dict_item",
                    targetId: entity.Id,
                    httpContext: HttpContext,
                    detail: new { entity.TypeId });
                return RedirectToPage("./Index", new { typeId = Input.TypeId, flash = "删除成功" });
            }
            catch (DbUpdateConcurrencyException)
            {
                ModelState.AddModelError(string.Empty, "删除失败：该记录已被其他人修改（Rv 不一致），请刷新后重试。");
                return Page();
            }
        }
    }
}
