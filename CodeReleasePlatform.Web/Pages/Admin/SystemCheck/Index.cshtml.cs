using CodeReleasePlatform.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.SystemCheck;

/// <summary>
/// 系统检查页面模型，负责检查数据库结构与关键配置风险。
/// </summary>
public class IndexModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly IConfiguration _config;

    /// <summary>
    /// 初始化系统检查页面依赖。
    /// </summary>
    public IndexModel(ReleaseDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    public List<CheckRow> Items { get; set; } = new();

    /// <summary>
    /// 系统检查结果行。
    /// </summary>
    public class CheckRow
    {
        public string Name { get; set; } = string.Empty;
        public bool Passed { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// 执行系统检查并加载结果。
    /// </summary>
    public async Task OnGetAsync()
    {
        Items.Add(new CheckRow
        {
            Name = "连接串敏感信息",
            Passed = !HasUnsafeConnectionString(),
            Message = HasUnsafeConnectionString()
                ? "appsettings.json 中仍疑似包含默认 sa 密码，请改为环境变量或机密配置。"
                : "未发现默认弱口令连接串。"
        });

        Items.Add(await CheckTableAsync("rel_system_setting", "系统配置表"));
        Items.Add(await CheckTableAsync("rel_sql_package", "SQL 安装包表"));
        Items.Add(await CheckColumnAsync("rel_admin_user", "role_code", "后台用户角色字段"));
        Items.Add(await CheckColumnAsync("rel_installer_package", "install_sql_server", "安装器 SQL 开关字段"));
        Items.Add(await CheckColumnAsync("rel_installer_package", "sql_sa_password_protected", "安装器 SQL 密码保护字段"));
        Items.Add(await CheckIndexAsync("rel_release", "ux_rel_release_app_version_type", "版本唯一索引"));
        Items.Add(await CheckIndexAsync("rel_system_setting", "ux_rel_system_setting_key", "系统配置唯一索引"));
    }

    /// <summary>
    /// 检查连接串是否包含默认弱口令。
    /// </summary>
    private bool HasUnsafeConnectionString()
    {
        var value = _config.GetConnectionString("Default") ?? string.Empty;
        return value.Contains("Password=123456", StringComparison.OrdinalIgnoreCase)
            || value.Contains("Pwd=123456", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 检查指定表是否存在。
    /// </summary>
    private async Task<CheckRow> CheckTableAsync(string tableName, string displayName)
    {
        var exists = await ExecuteScalarIntAsync(
            "SELECT COUNT(1) FROM sys.tables WHERE name = @p0",
            tableName);
        return new CheckRow
        {
            Name = displayName,
            Passed = exists > 0,
            Message = exists > 0 ? $"表 {tableName} 已存在。" : $"缺少表 {tableName}。"
        };
    }

    /// <summary>
    /// 检查指定字段是否存在。
    /// </summary>
    private async Task<CheckRow> CheckColumnAsync(string tableName, string columnName, string displayName)
    {
        var exists = await ExecuteScalarIntAsync(
            "SELECT COUNT(1) FROM sys.columns c JOIN sys.tables t ON c.object_id = t.object_id WHERE t.name = @p0 AND c.name = @p1",
            tableName,
            columnName);
        return new CheckRow
        {
            Name = displayName,
            Passed = exists > 0,
            Message = exists > 0 ? $"字段 {tableName}.{columnName} 已存在。" : $"缺少字段 {tableName}.{columnName}。"
        };
    }

    /// <summary>
    /// 检查指定索引是否存在。
    /// </summary>
    private async Task<CheckRow> CheckIndexAsync(string tableName, string indexName, string displayName)
    {
        var exists = await ExecuteScalarIntAsync(
            "SELECT COUNT(1) FROM sys.indexes i JOIN sys.tables t ON i.object_id = t.object_id WHERE t.name = @p0 AND i.name = @p1",
            tableName,
            indexName);
        return new CheckRow
        {
            Name = displayName,
            Passed = exists > 0,
            Message = exists > 0 ? $"索引 {indexName} 已存在。" : $"缺少索引 {indexName}。"
        };
    }

    /// <summary>
    /// 执行返回单个整数的 SQL 检查。
    /// </summary>
    private async Task<int> ExecuteScalarIntAsync(string sql, params object[] args)
    {
        var connection = _db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        for (var i = 0; i < args.Length; i++)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = $"@p{i}";
            parameter.Value = args[i];
            command.Parameters.Add(parameter);
        }

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }
}
