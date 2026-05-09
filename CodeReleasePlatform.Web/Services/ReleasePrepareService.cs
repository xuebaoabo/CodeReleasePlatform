using System.Diagnostics;
using System.IO.Compression;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Services;

/// <summary>
/// 版本包预解压服务，负责添加到部署目录和移出部署目录。
/// </summary>
public class ReleasePrepareService
{
    private readonly ReleaseDbContext _db;
    private readonly StorageOptions _storage;
    private readonly AuditLogService _auditLog;
    private readonly ILogger<ReleasePrepareService> _logger;

    /// <summary>
    /// 初始化版本包预解压服务依赖。
    /// </summary>
    public ReleasePrepareService(
        ReleaseDbContext db,
        IOptions<StorageOptions> storage,
        AuditLogService auditLog,
        ILogger<ReleasePrepareService> logger)
    {
        _db = db;
        _storage = storage.Value;
        _auditLog = auditLog;
        _logger = logger;
    }

    /// <summary>
    /// 将指定版本包解压到部署目录，并回写预解压状态。
    /// </summary>
    public async Task<string> PrepareReleaseAsync(long releaseId, string operatorName)
    {
        var release = await _db.RelReleases
            .Include(r => r.App)
            .FirstOrDefaultAsync(r => r.Id == releaseId);
        if (release == null || release.IsDeleted)
        {
            throw new InvalidOperationException("版本包不存在或已删除。");
        }

        if (release.PackageType == (int)ReleasePackageType.Database)
        {
            throw new InvalidOperationException("数据库包不支持添加到部署目录。");
        }

        if (string.IsNullOrWhiteSpace(release.PackagePath) || !File.Exists(release.PackagePath))
        {
            throw new InvalidOperationException("版本包文件不存在。");
        }

        var preparedPath = BuildPreparedPath(release);
        if (Directory.Exists(preparedPath))
        {
            await EnsureReleaseNotRunningAsync(release.Id, "重新添加到部署目录");
            DeleteDirectoryWithRetry(preparedPath);
        }

        Directory.CreateDirectory(preparedPath);
        ZipFile.ExtractToDirectory(release.PackagePath, preparedPath, overwriteFiles: true);

        release.IsPrepared = true;
        release.PreparedPath = preparedPath;
        release.PreparedAt = DateTime.Now;
        release.PreparedBy = operatorName;
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "release_prepare",
            targetType: "release",
            targetId: release.Id,
            httpContext: null,
            detail: new
            {
                appId = release.AppId,
                appKey = release.App.AppKey,
                release.Version,
                release.PackageType,
                preparedPath
            },
            explicitOperator: operatorName);

        return preparedPath;
    }

    /// <summary>
    /// 删除指定版本的预解压目录，并清空预解压状态。
    /// </summary>
    public async Task<string> RemovePreparedReleaseAsync(long releaseId, string operatorName)
    {
        var release = await _db.RelReleases
            .Include(r => r.App)
            .FirstOrDefaultAsync(r => r.Id == releaseId);
        if (release == null || release.IsDeleted)
        {
            throw new InvalidOperationException("版本包不存在或已删除。");
        }

        if (!release.IsPrepared)
        {
            return "该版本未添加到部署目录。";
        }

        await EnsureReleaseNotRunningAsync(release.Id, "移出部署目录");

        var preparedPath = release.PreparedPath;
        if (!string.IsNullOrWhiteSpace(preparedPath) && Directory.Exists(preparedPath))
        {
            DeleteDirectoryWithRetry(preparedPath);
        }

        release.IsPrepared = false;
        release.PreparedPath = null;
        release.PreparedAt = null;
        release.PreparedBy = null;
        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: "release_unprepare",
            targetType: "release",
            targetId: release.Id,
            httpContext: null,
            detail: new
            {
                appId = release.AppId,
                appKey = release.App.AppKey,
                release.Version,
                release.PackageType,
                preparedPath
            },
            explicitOperator: operatorName);

        return "已移出部署目录。";
    }

    /// <summary>
    /// 按部署根目录、应用键、包类型和版本号构建预解压目录。
    /// </summary>
    public string BuildPreparedPath(RelRelease release)
    {
        if (string.IsNullOrWhiteSpace(_storage.DeployRoot))
        {
            throw new InvalidOperationException("Storage:DeployRoot 未配置。");
        }

        if (release.App == null)
        {
            throw new InvalidOperationException("版本所属应用未加载。");
        }

        var packageFolder = ResolvePackageFolder(release.PackageType);
        return Path.Combine(_storage.DeployRoot.Trim(), release.App.AppKey.Trim(), packageFolder, release.Version.Trim());
    }

    /// <summary>
    /// 校验指定版本没有运行中部署记录或存活进程。
    /// </summary>
    private async Task EnsureReleaseNotRunningAsync(long releaseId, string operationName)
    {
        var deployments = await _db.RelDeployments
            .AsNoTracking()
            .Where(d => d.ReleaseId == releaseId)
            .Select(d => new { d.Status, d.ProcessId })
            .ToListAsync();

        var hasRunningStatus = deployments.Any(d =>
            d.Status == (int)DeploymentStatus.Running || d.Status == (int)DeploymentStatus.Success);
        var hasRunningProcess = deployments.Any(d => d.ProcessId.HasValue && IsProcessRunning(d.ProcessId.Value));
        if (hasRunningStatus || hasRunningProcess)
        {
            throw new InvalidOperationException($"该版本存在运行中的部署记录，不能{operationName}。请先停止或切换到其他版本。");
        }
    }

    /// <summary>
    /// 将包类型转换为部署目录分段名称。
    /// </summary>
    private static string ResolvePackageFolder(int packageType)
    {
        return packageType switch
        {
            (int)ReleasePackageType.Backend => "backend",
            (int)ReleasePackageType.Frontend => "frontend",
            _ => throw new InvalidOperationException("该包类型不支持添加到部署目录。")
        };
    }

    /// <summary>
    /// 带简单重试地删除目录，降低进程刚退出时文件仍被占用的失败概率。
    /// </summary>
    private void DeleteDirectoryWithRetry(string path)
    {
        const int maxRetries = 5;
        for (var i = 0; i < maxRetries; i++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (DirectoryNotFoundException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (i == maxRetries - 1)
                {
                    _logger.LogWarning(ex, "删除版本预解压目录失败：{PreparedPath}", path);
                    throw new InvalidOperationException($"删除预解压目录失败：{path}", ex);
                }

                Thread.Sleep(500);
            }
        }
    }

    /// <summary>
    /// 判断指定进程号是否仍有存活进程。
    /// </summary>
    private static bool IsProcessRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }
}
