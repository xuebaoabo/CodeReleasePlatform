using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts
{
    /// <summary>
    /// 字典类型删除确认页面模型，负责删除类型及其字典项。
    /// </summary>
    public class DeleteModel : PageModel
    {
        private readonly ReleaseDbContext _db;
        private readonly AuditLogService _auditLog;

        /// <summary>
        /// 初始化字典类型删除页面依赖。
        /// </summary>
        public DeleteModel(ReleaseDbContext db, AuditLogService auditLog)
        {
            _db = db;
            _auditLog = auditLog;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public string TypeCode { get; set; } = "";
        public string TypeName { get; set; } = "";
        public int ItemCount { get; set; }

        public class InputModel
        {
            public long Id { get; set; }
            public byte[] Rv { get; set; } = Array.Empty<byte>();
        }

        public async Task<IActionResult> OnGetAsync(long id)
        {
            var type = await _db.Set<SysDictType>()
                .AsNoTracking()
                .Include(x => x.SysDictItems)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (type == null) return NotFound();

            Input = new InputModel { Id = type.Id, Rv = type.Rv };
            TypeCode = type.Code;
            TypeName = type.Name;
            ItemCount = type.SysDictItems.Count;

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            // 先删子项，再删类型（更稳，避免 FK 限制）
            await using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                var items = _db.Set<SysDictItem>().Where(x => x.TypeId == Input.Id);
                _db.RemoveRange(items);
                await _db.SaveChangesAsync();

                var type = new SysDictType { Id = Input.Id };
                _db.Attach(type);
                _db.Entry(type).Property(x => x.Rv).OriginalValue = Input.Rv;
                _db.Remove(type);

                await _db.SaveChangesAsync();
                await tx.CommitAsync();

                await _auditLog.WriteAsync(
                    action: "dict_type_delete",
                    targetType: "dict_type",
                    targetId: Input.Id,
                    httpContext: HttpContext,
                    detail: new { itemCount = items.Count() });

                return RedirectToPage("./Index", new { flash = "删除成功" });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                ModelState.AddModelError(string.Empty, "删除失败：该记录已被其他人修改（Rv 不一致），请刷新后重试。");
                return Page();
            }
        }
    }
}
