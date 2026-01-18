using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

// TODO: 改成你真实 DbContext 命名空间
// using CodeReleasePlatform.Web.Data;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts
{
    public class IndexModel : PageModel
    {
        private readonly ReleaseDbContext _db; // TODO: 替换成你的 DbContext

        public IndexModel(ReleaseDbContext db)
        {
            _db = db;
        }

        [BindProperty(SupportsGet = true)]
        public string? Q { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? flash { get; set; }

        public string? Flash => flash;

        public List<TypeRow> Types { get; set; } = new();

        public async Task OnGetAsync()
        {
            var query = _db.Set<SysDictType>().AsNoTracking();

            if (!string.IsNullOrWhiteSpace(Q))
            {
                var q = Q.Trim();
                query = query.Where(x => x.Code.Contains(q) || x.Name.Contains(q));
            }

            Types = await query
                .Select(t => new TypeRow
                {
                    Id = t.Id,
                    Code = t.Code,
                    Name = t.Name,
                    IsEnabled = t.IsEnabled,
                    Remark = t.Remark,
                    CreatedAt = t.CreatedAt,
                    ItemCount = t.SysDictItems.Count()
                })
                .OrderBy(x => x.Code)
                .ToListAsync();
        }

        public class TypeRow
        {
            public long Id { get; set; }
            public string Code { get; set; } = "";
            public string Name { get; set; } = "";
            public bool IsEnabled { get; set; }
            public string? Remark { get; set; }
            public DateTime CreatedAt { get; set; }
            public int ItemCount { get; set; }
        }
    }
}
