using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

// TODO: using ...Data;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts
{
    public class CreateModel : PageModel
    {
        private readonly ReleaseDbContext _db; // TODO

        public CreateModel(ReleaseDbContext db) => _db = db;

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

        public void OnGet() { }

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

            return RedirectToPage("./Index", new { flash = "新增成功" });
        }
    }
}
