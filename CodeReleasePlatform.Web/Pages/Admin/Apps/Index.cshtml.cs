using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Infrastructure.Paging;
using CodeReleasePlatform.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Apps;

/// <summary>
/// 应用列表页面模型，负责筛选与分页查询。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;

    /// <summary>
    /// 初始化应用列表页面模型依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNo { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int PageSize { get; set; } = 50;

    public int TotalCount { get; set; }

    public int TotalPages { get; set; }

    public List<RelApp> Items { get; set; } = new();

    /// <summary>
    /// 应用对应的浏览器访问地址（已规范化），Key 为应用 Id。
    /// </summary>
    public Dictionary<long, string> AppAccessUrls { get; set; } = new();

    /// <summary>
    /// 加载应用列表数据。
    /// </summary>
    public async Task OnGetAsync()
    {
        PageNo = PagingHelper.NormalizePageNo(PageNo);
        PageSize = PagingHelper.NormalizePageSize(PageSize);

        var query = _db.RelApps.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(Q))
        {
            var q = Q.Trim();
            query = query.Where(x => x.AppKey.Contains(q) || x.Name.Contains(q));
        }

        TotalCount = await query.CountAsync();
        TotalPages = PagingHelper.CalculateTotalPages(TotalCount, PageSize);
        PageNo = PagingHelper.ClampPageNo(PageNo, TotalPages);

        Items = await query
            .OrderBy(x => x.AppKey)
            .Skip((PageNo - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        await LoadAppAccessUrlsAsync();
    }

    /// <summary>
    /// 加载每个应用的浏览器访问地址。
    /// 优先级：最新前端部署 PublicUrl → 前端环境 BaseUrl → 最新后端部署 PublicUrl → 后端环境 BaseUrl。
    /// </summary>
    private async Task LoadAppAccessUrlsAsync()
    {
        AppAccessUrls = new Dictionary<long, string>();
        if (Items.Count == 0)
        {
            return;
        }

        var appIds = Items.Select(a => a.Id).ToList();

        // 查询每个应用最新前端部署的 (AppId, PublicUrl)
        var frontendDeploymentUrls = await _db.RelDeployments
            .AsNoTracking()
            .Where(d => appIds.Contains(d.Release.AppId) && d.Env.EnvScope == (int)EnvironmentScope.Frontend)
            .GroupBy(d => d.Release.AppId)
            .Select(g => new { AppId = g.Key, MaxId = g.Max(d => d.Id) })
            .Join(_db.RelDeployments,
                g => g.MaxId,
                d => d.Id,
                (g, d) => new { g.AppId, d.PublicUrl })
            .Where(x => !string.IsNullOrWhiteSpace(x.PublicUrl))
            .ToDictionaryAsync(x => x.AppId, x => x.PublicUrl);

        // 查询前端环境的 BaseUrl（取每个应用最新启用的前端环境）
        var frontendEnvUrls = await _db.RelEnvironments
            .AsNoTracking()
            .Where(e => appIds.Contains(e.AppId!.Value) && e.EnvScope == (int)EnvironmentScope.Frontend && e.IsEnabled)
            .Select(e => new { AppId = e.AppId!.Value, e.BaseUrl })
            .Where(e => !string.IsNullOrWhiteSpace(e.BaseUrl))
            .GroupBy(e => e.AppId)
            .ToDictionaryAsync(g => g.Key, g => g.OrderByDescending(e => e.BaseUrl).First().BaseUrl);

        // 查询每个应用最新后端部署的 (AppId, PublicUrl)
        var backendDeploymentUrls = await _db.RelDeployments
            .AsNoTracking()
            .Where(d => appIds.Contains(d.Release.AppId) && d.Env.EnvScope == (int)EnvironmentScope.Backend)
            .GroupBy(d => d.Release.AppId)
            .Select(g => new { AppId = g.Key, MaxId = g.Max(d => d.Id) })
            .Join(_db.RelDeployments,
                g => g.MaxId,
                d => d.Id,
                (g, d) => new { g.AppId, d.PublicUrl })
            .Where(x => !string.IsNullOrWhiteSpace(x.PublicUrl))
            .ToDictionaryAsync(x => x.AppId, x => x.PublicUrl);

        // 查询后端环境的 BaseUrl（取每个应用最新启用的后端环境）
        var backendEnvUrls = await _db.RelEnvironments
            .AsNoTracking()
            .Where(e => appIds.Contains(e.AppId!.Value) && e.EnvScope == (int)EnvironmentScope.Backend && e.IsEnabled)
            .Select(e => new { AppId = e.AppId!.Value, e.BaseUrl })
            .Where(e => !string.IsNullOrWhiteSpace(e.BaseUrl))
            .GroupBy(e => e.AppId)
            .ToDictionaryAsync(g => g.Key, g => g.OrderByDescending(e => e.BaseUrl).First().BaseUrl);

        foreach (var appId in appIds)
        {
            string? url = null;

            // 优先取最新前端部署 PublicUrl
            if (frontendDeploymentUrls.TryGetValue(appId, out var fePubUrl))
            {
                url = fePubUrl;
            }

            // 其次取前端环境 BaseUrl
            if (string.IsNullOrWhiteSpace(url) && frontendEnvUrls.TryGetValue(appId, out var feEnvUrl))
            {
                url = feEnvUrl;
            }

            // 再次取最新后端部署 PublicUrl
            if (string.IsNullOrWhiteSpace(url) && backendDeploymentUrls.TryGetValue(appId, out var bePubUrl))
            {
                url = bePubUrl;
            }

            // 最后取后端环境 BaseUrl
            if (string.IsNullOrWhiteSpace(url) && backendEnvUrls.TryGetValue(appId, out var beEnvUrl))
            {
                url = beEnvUrl;
            }

            // 规范化地址
            var normalized = NormalizeAccessUrl(url);
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                AppAccessUrls[appId] = normalized;
            }
        }
    }

    /// <summary>
    /// 规范化访问地址：去除前后空格，非 http/https 开头则自动补 http://。
    /// </summary>
    private static string? NormalizeAccessUrl(string? url)
    {
        url = url?.Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            url = "http://" + url;
        }

        return url;
    }
}


