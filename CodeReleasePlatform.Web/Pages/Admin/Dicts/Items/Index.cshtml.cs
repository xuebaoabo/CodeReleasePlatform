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
    /// <summary>
    /// 字典项列表页面模型，负责筛选与分页展示。
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly ReleaseDbContext _db; // TODO
        public IndexModel(ReleaseDbContext db) => _db = db;

        [BindProperty(SupportsGet = true)]
        public long typeId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? flash { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? Q { get; set; }

        [BindProperty(SupportsGet = true)]
        public int PageNo { get; set; } = 1;

        [BindProperty(SupportsGet = true)]
        public int PageSize { get; set; } = 50;

        public int TotalCount { get; set; }

        public int TotalPages { get; set; }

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

        /// <summary>
        /// 加载字典项列表数据。
        /// </summary>
        public async Task<IActionResult> OnGetAsync()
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

            var type = await _db.Set<SysDictType>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == typeId);
            if (type == null) return NotFound();

            TypeCode = type.Code;
            TypeName = type.Name;

            var query = _db.Set<SysDictItem>()
                .AsNoTracking()
                .Where(x => x.TypeId == typeId)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(Q))
            {
                var q = Q.Trim();
                query = query.Where(x =>
                    x.Code.Contains(q) ||
                    x.Name.Contains(q) ||
                    x.Value.Contains(q));
            }

            TotalCount = await query.CountAsync();
            TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
            if (PageNo > TotalPages)
            {
                PageNo = TotalPages;
            }

            Items = await query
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
                .Skip((PageNo - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            return Page();
        }
    }
}
