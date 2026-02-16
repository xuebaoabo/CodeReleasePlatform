using CodeReleasePlatform.Web.Infrastructure.Paging;

namespace CodeReleasePlatform.Web.Models.Paging;

/// <summary>
/// 每页条数下拉框视图模型。
/// </summary>
public class PageSizeSelectorModel
{
    /// <summary>
    /// 下拉框字段名，默认使用 PageSize。
    /// </summary>
    public string FieldName { get; set; } = "PageSize";

    /// <summary>
    /// 当前选中的每页条数。
    /// </summary>
    public int SelectedSize { get; set; }

    /// <summary>
    /// 可选的每页条数集合。
    /// </summary>
    public IReadOnlyList<int> AllowedSizes { get; set; } = PagingHelper.AllowedPageSizes;
}
