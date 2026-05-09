using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure.Paging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CodeReleasePlatform.Web.Pages.Admin.AuditLogs;

/// <summary>
/// 审计日志列表页面模型，支持动作/操作人/时间范围筛选与分页。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;

    /// <summary>
    /// 初始化审计日志列表页面模型依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public string? Action { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Operator { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? StartAt { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? EndAt { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 50;

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    /// <summary>
    /// 审计日志列表行视图模型。
    /// </summary>
    public class Row
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Action { get; set; } = string.Empty;
        public string? TargetType { get; set; }
        public long? TargetId { get; set; }
        public string? Operator { get; set; }
        public string? Ip { get; set; }
        public string? DetailJson { get; set; }
        public string DetailSummary { get; set; } = "-";
    }

    public List<Row> Items { get; set; } = new();

    /// <summary>
    /// 加载审计日志列表数据并计算分页信息。
    /// </summary>
    public async Task OnGetAsync()
    {
        PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize);

        var query = _db.RelAuditLogs
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(Action))
        {
            query = query.Where(x => x.Action.Contains(Action));
        }

        if (!string.IsNullOrWhiteSpace(Operator))
        {
            query = query.Where(x => x.Operator != null && x.Operator.Contains(Operator));
        }

        if (StartAt.HasValue)
        {
            query = query.Where(x => x.CreatedAt >= StartAt.Value);
        }

        if (EndAt.HasValue)
        {
            query = query.Where(x => x.CreatedAt <= EndAt.Value);
        }

        TotalCount = await query.CountAsync();
        TotalPages = PagingHelper.CalculateTotalPages(TotalCount, PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, TotalPages);

        var logs = await query
            .OrderByDescending(x => x.Id)
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        Items = logs.Select(log => new Row
        {
            Id = log.Id,
            CreatedAt = log.CreatedAt,
            Action = log.Action,
            TargetType = log.TargetType,
            TargetId = log.TargetId,
            Operator = log.Operator,
            Ip = log.Ip,
            DetailJson = log.DetailJson,
            DetailSummary = BuildDetailSummary(log.Action, log.DetailJson)
        }).ToList();
    }

    /// <summary>
    /// 生成审计详情结构化摘要，优先按 action 识别关键字段。
    /// </summary>
    private static string BuildDetailSummary(string action, string? detailJson)
    {
        if (string.IsNullOrWhiteSpace(detailJson))
        {
            return "-";
        }

        try
        {
            using var doc = JsonDocument.Parse(detailJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return detailJson;
            }

            var keys = action switch
            {
                "release_upload" or "release_delete" or "release_download" =>
                    new[] { "appId", "version", "packageType", "packagePath" },
                "deployment_execute" =>
                    new[] { "releaseId", "envId", "status", "deployPath", "packageType" },
                "deployment_run_app" =>
                    new[] { "deploymentCount" },
                "environment_batch_disable" =>
                    new[] { "envCount" },
                "environment_create" or "environment_edit" or "environment_enable" or "environment_disable" =>
                    new[] { "envKey", "name", "appId", "scope" },
                "sql_package_upload" or "sql_package_edit" or "sql_package_delete" =>
                    new[] { "name", "version", "edition", "packagePath" },
                "app_create" or "app_edit" or "app_disable" or "app_delete" =>
                    new[] { "appKey", "name", "isEnabled", "releaseCount", "envCount", "deploymentCount", "installerCount" },
                "dict_type_create" or "dict_type_edit" or "dict_type_delete" =>
                    new[] { "code", "name", "isEnabled", "itemCount" },
                "dict_item_create" or "dict_item_edit" or "dict_item_delete" =>
                    new[] { "typeId", "code", "name", "isEnabled" },
                "installer_create" or "installer_regenerate" or "installer_download" or "installer_delete" =>
                    new[] { "sourceInstallerId", "appId", "frontReleaseId", "backReleaseId", "startPackageId", "packagePath" },
                "starter_upload" or "starter_edit" or "starter_delete" =>
                    new[] { "name", "packagePath", "packageSize", "replacedPackage" },
                _ => new[] { "appId", "appKey", "envId", "envKey", "releaseId", "version", "code", "name", "packagePath" }
            };

            var parts = new List<string>();
            foreach (var key in keys)
            {
                if (!doc.RootElement.TryGetProperty(key, out var value))
                {
                    continue;
                }

                if (!TryReadSimpleValue(value, out var text))
                {
                    continue;
                }

                parts.Add($"{key}={text}");
                if (parts.Count >= 6)
                {
                    break;
                }
            }

            if (parts.Count > 0)
            {
                return string.Join(" | ", parts);
            }

            return BuildFallbackSummary(doc.RootElement);
        }
        catch
        {
            return detailJson;
        }
    }

    /// <summary>
    /// 从 JSON 元素读取可展示的简单值。
    /// </summary>
    private static bool TryReadSimpleValue(JsonElement element, out string text)
    {
        text = string.Empty;
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                text = element.GetString() ?? string.Empty;
                return !string.IsNullOrWhiteSpace(text);
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                text = element.ToString();
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// 未命中 action 规则时，按对象前几个简单字段构造摘要。
    /// </summary>
    private static string BuildFallbackSummary(JsonElement root)
    {
        var parts = new List<string>();
        foreach (var property in root.EnumerateObject())
        {
            if (!TryReadSimpleValue(property.Value, out var text))
            {
                continue;
            }

            parts.Add($"{property.Name}={text}");
            if (parts.Count >= 6)
            {
                break;
            }
        }

        return parts.Count > 0 ? string.Join(" | ", parts) : "-";
    }
}


