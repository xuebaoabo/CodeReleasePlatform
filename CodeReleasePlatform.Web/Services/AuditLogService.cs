using System.Text.Json;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;

namespace CodeReleasePlatform.Web.Services;

/// <summary>
/// 审计日志服务，统一写入 rel_audit_log。
/// </summary>
public class AuditLogService
{
    private readonly ReleaseDbContext _db;

    /// <summary>
    /// 初始化审计日志服务依赖。
    /// </summary>
    public AuditLogService(ReleaseDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// 写入一条审计日志记录。
    /// </summary>
    public async Task WriteAsync(
        string action,
        string targetType,
        long? targetId,
        HttpContext? httpContext,
        object? detail = null,
        string? explicitOperator = null,
        CancellationToken cancellationToken = default)
    {
        var op = explicitOperator;
        if (string.IsNullOrWhiteSpace(op))
        {
            op = httpContext?.User?.Identity?.Name;
        }

        var ip = ResolveIp(httpContext);

        var log = new RelAuditLog
        {
            Action = action,
            TargetType = targetType,
            TargetId = targetId,
            Operator = string.IsNullOrWhiteSpace(op) ? null : op,
            Ip = ip,
            DetailJson = detail == null ? null : JsonSerializer.Serialize(detail),
            CreatedAt = DateTime.Now
        };

        _db.RelAuditLogs.Add(log);
        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// 从请求上下文中解析客户端 IP（优先 X-Forwarded-For）。
    /// </summary>
    private static string? ResolveIp(HttpContext? httpContext)
    {
        if (httpContext == null)
        {
            return null;
        }

        if (httpContext.Request.Headers.TryGetValue("X-Forwarded-For", out var forwardedFor))
        {
            var raw = forwardedFor.ToString();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                var first = raw.Split(',')[0].Trim();
                if (!string.IsNullOrWhiteSpace(first))
                {
                    return first;
                }
            }
        }

        return httpContext.Connection.RemoteIpAddress?.ToString();
    }
}
