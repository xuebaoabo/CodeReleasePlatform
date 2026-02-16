using System.Globalization;

namespace CodeReleasePlatform.Web.Infrastructure.Paging;

/// <summary>
/// 提供列表分页参数校验与计算的公共方法。
/// </summary>
public static class PagingHelper
{
    /// <summary>
    /// 列表页统一支持的每页条数选项。
    /// </summary>
    public static readonly int[] AllowedPageSizes = { 20, 50, 100, 200 };

    /// <summary>
    /// 归一化页码，保证页码从 1 开始。
    /// </summary>
    public static int NormalizePageNo(int pageNo)
    {
        return pageNo <= 0 ? 1 : pageNo;
    }

    /// <summary>
    /// 归一化每页条数，非法值回退到默认值。
    /// </summary>
    public static int NormalizePageSize(int pageSize, int defaultPageSize = 50)
    {
        return AllowedPageSizes.Contains(pageSize) ? pageSize : defaultPageSize;
    }

    /// <summary>
    /// 根据总数与每页条数计算总页数，最小返回 1。
    /// </summary>
    public static int CalculateTotalPages(int totalCount, int pageSize)
    {
        return Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
    }

    /// <summary>
    /// 将当前页限制在有效范围内。
    /// </summary>
    public static int ClampPageNo(int pageNo, int totalPages)
    {
        return Math.Min(Math.Max(1, pageNo), Math.Max(1, totalPages));
    }

    /// <summary>
    /// 将分页参数转换为字符串，便于拼接查询参数。
    /// </summary>
    public static string ToInvariantString(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}
