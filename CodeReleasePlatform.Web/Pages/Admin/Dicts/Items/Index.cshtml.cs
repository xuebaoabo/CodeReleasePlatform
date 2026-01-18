using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

// TODO: using ...Data;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts.Items
{
    public class IndexModel : PageModel
    {
        private readonly ReleaseDbContext _db; // TODO
        public IndexModel(ReleaseDbContext db) => _db = db;

        [BindProperty(SupportsGet = true)]
        public long typeId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? flash { get; set; }

        public string? Flash => flash;

        public long TypeId => typeId;
        public string TypeCode { get; set; } = "";
        public string TypeName { get; set; } = "";

        public List<ItemRow> Items { get; set; } = new();

        public class ItemRow
        {
            public long Id { get; set; }
            public string Code { get; set; } = "";
            public string Name { get; set; } = "";
            public string Value { get; set; } = "";
            public int Sort { get; set; }
            public bool IsEnabled { get; set; }
            public string? Remark { get; set; }
        }

        public async Task<IActionResult> OnGetAsync()
        {
            var type = await _db.Set<SysDictType>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == typeId);
            if (type == null) return NotFound();

            TypeCode = type.Code;
            TypeName = type.Name;

            Items = await _db.Set<SysDictItem>()
                .AsNoTracking()
                .Where(x => x.TypeId == typeId)
                .OrderBy(x => x.Sort)
                .ThenBy(x => x.Code)
                .Select(x => new ItemRow
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name,
                    Value = x.Value,
                    Sort = x.Sort,
                    IsEnabled = x.IsEnabled,
                    Remark = x.Remark
                })
                .ToListAsync();

            return Page();
        }
    }
}
