using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts
{
    /// <summary>
    /// 兼容旧路由的字典类型创建页面模型，统一跳转到 Edit 页面处理。
    /// </summary>
    public class CreateModel : PageModel
    {
        private readonly ReleaseDbContext _db;
        private readonly AuditLogService _auditLog;

        /// <summary>
        /// 初始化字典类型旧创建入口依赖。
        /// </summary>
        public CreateModel(ReleaseDbContext db, AuditLogService auditLog)
        {
            _db = db;
            _auditLog = auditLog;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            [Required, StringLength(64)]
            public string Code { get; set; } = "";

            [Required, StringLength(128)]
            public string Name { get; set; } = "";

            public bool IsEnabled { get; set; } = true;

            [StringLength(512)]
            public string? Remark { get; set; }
        }

        /// <summary>
        /// 兼容旧新增路由，重定向到统一新增/编辑页。
        /// </summary>
        public IActionResult OnGet()
        {
            return RedirectToPage("./Edit");
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();

            var code = Input.Code.Trim();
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
                Name = Input.Name.Trim(),
                IsEnabled = Input.IsEnabled,
                Remark = string.IsNullOrWhiteSpace(Input.Remark) ? null : Input.Remark.Trim(),
                CreatedAt = now,
                UpdatedAt = null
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
    }
}
