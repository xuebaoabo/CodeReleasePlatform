using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace CodeReleasePlatform.Web.Models.Paging;

/// <summary>
/// 分页汇总信息视图模型。
/// </summary>
public class PagingSummaryModel
{
    /// <summary>
    /// 列表总条数。
    /// </summary>
    public int TotalCount { get; set; }

    /// <summary>
    /// 当前页码。
    /// </summary>
    public int PageNo { get; set; }

    /// <summary>
    /// 总页数。
    /// </summary>
    public int TotalPages { get; set; }
}

/// <summary>
/// 分页导航栏视图模型。
/// </summary>
public class PaginationBarModel
{
    /// <summary>
    /// 当前页面基础路径。
    /// </summary>
    public string BasePath { get; set; } = string.Empty;

    /// <summary>
    /// 当前页码。
    /// </summary>
    public int PageNo { get; set; }

    /// <summary>
    /// 总页数。
    /// </summary>
    public int TotalPages { get; set; }

    /// <summary>
    /// 当前请求查询参数集合。
    /// </summary>
    public IQueryCollection Query { get; set; } = new QueryCollection();

    /// <summary>
    /// 构造指定页码的跳转链接。
    /// </summary>
    public string BuildPageUrl(int pageNo)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var pair in Query)
        {
            values[pair.Key] = pair.Value.ToString();
        }

        values["PageNo"] = pageNo.ToString(CultureInfo.InvariantCulture);
        return QueryHelpers.AddQueryString(BasePath, values!);
    }

    /// <summary>
    /// 获取当前页附近的页码窗口。
    /// </summary>
    public IReadOnlyList<int> BuildWindowPages()
    {
        var start = Math.Max(1, PageNo - 2);
        var end = Math.Min(TotalPages, PageNo + 2);

        var pages = new List<int>();
        for (var page = start; page <= end; page++)
        {
            pages.Add(page);
        }

        return pages;
    }
}
