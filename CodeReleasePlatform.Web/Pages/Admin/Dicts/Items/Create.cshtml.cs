using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts.Items
{
    /// <summary>
    /// 兼容旧路由的字典项创建页面模型，统一跳转到 Edit 页面处理。
    /// </summary>
    public class CreateModel : PageModel
    {
        private readonly ReleaseDbContext _db;
        private readonly AuditLogService _auditLog;

        /// <summary>
        /// 初始化字典项旧创建入口依赖。
        /// </summary>
        public CreateModel(ReleaseDbContext db, AuditLogService auditLog)
        {
            _db = db;
            _auditLog = auditLog;
        }

        [BindProperty(SupportsGet = true)]
        public long typeId { get; set; }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            public long TypeId { get; set; }

            [Required, StringLength(64)]
            public string Code { get; set; } = "";

            [Required, StringLength(128)]
            public string Name { get; set; } = "";

            [Required, StringLength(256)]
            public string Value { get; set; } = "";

            public int Sort { get; set; } = 0;
            public bool IsEnabled { get; set; } = true;

            [StringLength(512)]
            public string? Remark { get; set; }
        }

        /// <summary>
        /// 兼容旧新增路由，重定向到统一新增/编辑页。
        /// </summary>
        public IActionResult OnGet()
        {
            return RedirectToPage("./Edit", new { typeId });
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();

            var code = Input.Code.Trim();

            // 同一 TypeId 下编码唯一
            var exists = await _db.Set<SysDictItem>()
                .AnyAsync(x => x.TypeId == Input.TypeId && x.Code == code);
            if (exists)
            {
                ModelState.AddModelError("Input.Code", "该字典项编码在当前类型下已存在");
                return Page();
            }

            var now = DateTime.Now;
            var item = new SysDictItem
            {
                TypeId = Input.TypeId,
                Code = code,
                Name = Input.Name.Trim(),
                Value = Input.Value.Trim(),
                Sort = Input.Sort,
                IsEnabled = Input.IsEnabled,
                Remark = string.IsNullOrWhiteSpace(Input.Remark) ? null : Input.Remark.Trim(),
                CreatedAt = now,
                UpdatedAt = null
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
    }
}
