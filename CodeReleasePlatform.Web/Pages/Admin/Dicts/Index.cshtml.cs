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

// TODO: 鏀规垚浣犵湡瀹?DbContext 鍛藉悕绌洪棿
// using CodeReleasePlatform.Web.Data;

namespace CodeReleasePlatform.Web.Pages.Admin.Dicts
{
    /// <summary>
    /// 瀛楀吀绫诲瀷鍒楄〃椤甸潰妯″瀷锛岃礋璐ｇ瓫閫変笌鍒嗛〉灞曠ず銆?    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly ReleaseDbContext _db; // TODO: 鏇挎崲鎴愪綘鐨?DbContext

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
        /// 鍔犺浇瀛楀吀绫诲瀷鍒楄〃鏁版嵁銆?        /// </summary>
        public async Task OnGetAsync()
        {
            PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize);

            var query = _db.Set<SysDictType>().AsNoTracking();

            if (!string.IsNullOrWhiteSpace(Q))
            {
                var q = Q.Trim();
                query = query.Where(x => x.Code.Contains(q) || x.Name.Contains(q));
            }

            TotalCount = await query.CountAsync();
            TotalPages = PagingHelper.CalculateTotalPages(TotalCount, PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, TotalPages);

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



