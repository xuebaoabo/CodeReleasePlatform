using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure.Paging;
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
    /// 瀛楀吀椤瑰垪琛ㄩ〉闈㈡ā鍨嬶紝璐熻矗绛涢€変笌鍒嗛〉灞曠ず銆?    /// </summary>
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
        /// 鍔犺浇瀛楀吀椤瑰垪琛ㄦ暟鎹€?        /// </summary>
        public async Task<IActionResult> OnGetAsync()
        {
            PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize);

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
            TotalPages = PagingHelper.CalculateTotalPages(TotalCount, PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, TotalPages);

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


