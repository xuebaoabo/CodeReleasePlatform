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
    /// <summary>
    /// 字典类型列表页面模型，负责筛选与分页展示。
    /// </summary>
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

        [BindProperty(SupportsGet = true)]
        public int PageNo { get; set; } = 1;

        [BindProperty(SupportsGet = true)]
        public int PageSize { get; set; } = 50;

        public int TotalCount { get; set; }

        public int TotalPages { get; set; }

        public string? Flash => flash;

        public List<TypeRow> Types { get; set; } = new();

        /// <summary>
        /// 加载字典类型列表数据。
        /// </summary>
        public async Task OnGetAsync()
        {
            if (PageNo <= 0)
            {
                PageNo = 1;
            }

            var allowedPageSizes = new[] { 20, 50, 100, 200 };
            if (!allowedPageSizes.Contains(PageSize))
            {
                PageSize = 50;
            }

            var query = _db.Set<SysDictType>().AsNoTracking();

            if (!string.IsNullOrWhiteSpace(Q))
            {
                var q = Q.Trim();
                query = query.Where(x => x.Code.Contains(q) || x.Name.Contains(q));
            }

            TotalCount = await query.CountAsync();
            TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
            if (PageNo > TotalPages)
            {
                PageNo = TotalPages;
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
                .Skip((PageNo - 1) * PageSize)
                .Take(PageSize)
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
