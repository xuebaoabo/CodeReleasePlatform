using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeReleasePlatform.Web.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Services;

/// <summary>
/// 安装器打包服务：组装资源、生成 manifest，并把 payload 附加到运行时 EXE。
/// </summary>
public class InstallerPackageService
{
    private const string PayloadMagic = "CRPZP001";
    private const int PayloadTrailerSize = 16;
    private static readonly SemaphoreSlim BuildLock = new(1, 1);
    private readonly StorageOptions _storage;
    private readonly IOptionsMonitor<InstallerBuildOptions> _optionsMonitor;
    private readonly IWebHostEnvironment _env;
    private readonly SystemSettingService _settings;

    /// <summary>
    /// 初始化安装器打包服务所需的配置与运行环境。
    /// </summary>
    public InstallerPackageService(
        IOptions<StorageOptions> storage,
        IOptionsMonitor<InstallerBuildOptions> options,
        IWebHostEnvironment env,
        SystemSettingService settings)
    {
        _storage = storage.Value;
        _optionsMonitor = options;
        _env = env;
        _settings = settings;
    }

    /// <summary>
    /// 对外打包入口，串行执行避免并发构建互相干扰。
    /// </summary>
    public async Task<InstallerBuildResult> BuildAsync(InstallerBuildRequest request, CancellationToken cancellationToken)
    {
        await BuildLock.WaitAsync(cancellationToken);
        try
        {
            return await BuildInternalAsync(request, cancellationToken);
        }
        finally
        {
            BuildLock.Release();
        }
    }

    /// <summary>
    /// 执行一次完整打包流程并返回产物信息。
    /// </summary>
    private async Task<InstallerBuildResult> BuildInternalAsync(InstallerBuildRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_storage.InstallerRoot))
            throw new InvalidOperationException("Storage:InstallerRoot is not configured.");

        var options = _optionsMonitor.CurrentValue;
        var runtimeExePath = (await _settings.GetValueAsync(SystemSettingKeys.InstallerRuntimeExePath))?.Trim();
        if (string.IsNullOrWhiteSpace(runtimeExePath))
        {
            runtimeExePath = options.RuntimeExePath?.Trim();
        }

        if (string.IsNullOrWhiteSpace(runtimeExePath))
            throw new InvalidOperationException("Installer:RuntimeExePath is not configured.");

        if (!File.Exists(runtimeExePath))
            throw new InvalidOperationException($"Installer runtime EXE not found: {runtimeExePath}");

        var resolvedTemplatePath = ResolveManifestTemplatePath(options.ManifestTemplatePath);
        var prepared = await PrepareResourcesAsync(request, resolvedTemplatePath, cancellationToken);
        var payloadZipPath = Path.Combine(prepared.WorkRoot, "payload.zip");
        CreatePayloadZip(prepared.ResourcesDir, payloadZipPath);

        var appDir = Path.Combine(_storage.InstallerRoot, request.AppKey);
        Directory.CreateDirectory(appDir);
        var packageFileName = $"{request.AppKey}_installer_{DateTime.Now:yyyyMMddHHmmss}.exe";
        var packagePath = Path.Combine(appDir, packageFileName);

        AppendPayloadToRuntime(runtimeExePath, payloadZipPath, packagePath);

        var (size, sha256) = await ComputeFileHashAsync(packagePath, cancellationToken);
        return new InstallerBuildResult
        {
            PackagePath = packagePath,
            PackageSha256 = sha256,
            PackageSize = size,
            ManifestJson = prepared.ManifestJson
        };
    }

    /// <summary>
    /// 准备构建资源目录并生成 install.manifest.json。
    /// </summary>
    private async Task<PreparedResources> PrepareResourcesAsync(
        InstallerBuildRequest request,
        string? manifestTemplatePath,
        CancellationToken cancellationToken)
    {
        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmssfff");
        var workRoot = Path.Combine(_storage.InstallerRoot, "build", request.AppKey, timestamp);
        var resourcesDir = Path.Combine(workRoot, "Resources");
        Directory.CreateDirectory(resourcesDir);

        var backZipPath = Path.Combine(resourcesDir, "BackProgram.zip");
        var frontZipPath = Path.Combine(resourcesDir, "ForeProgram.zip");
        var startZipPath = Path.Combine(resourcesDir, "StartProgram.zip");
        var manifestPath = Path.Combine(resourcesDir, "install.manifest.json");

        File.Copy(request.BackPackagePath, backZipPath, true);
        File.Copy(request.FrontPackagePath, frontZipPath, true);
        File.Copy(request.StartPackagePath, startZipPath, true);

        UpdateStartConfigInZip(startZipPath, request.StartConfigJson);

        SqlManifestOptions? sqlOptions = null;
        if (request.InstallSqlServer && !string.IsNullOrWhiteSpace(request.SqlPackagePath))
        {
            var sqlDir = Path.Combine(resourcesDir, "sql");
            Directory.CreateDirectory(sqlDir);
            var sqlFileName = Path.GetFileName(request.SqlPackagePath);
            var sqlTarget = Path.Combine(sqlDir, sqlFileName);
            File.Copy(request.SqlPackagePath, sqlTarget, true);

            List<string>? initFiles = null;
            if (!string.IsNullOrWhiteSpace(request.SqlInitSqlFilePath))
            {
                var initName = string.IsNullOrWhiteSpace(request.SqlInitSqlFileName)
                    ? Path.GetFileName(request.SqlInitSqlFilePath)
                    : request.SqlInitSqlFileName;
                var initTarget = Path.Combine(sqlDir, initName);
                File.Copy(request.SqlInitSqlFilePath, initTarget, true);
                initFiles = new List<string> { $"Resources/sql/{initName}" };
            }

            sqlOptions = new SqlManifestOptions
            {
                FileName = sqlFileName,
                DisplayName = request.SqlPackageName,
                InstanceName = request.SqlInstanceName,
                SaPassword = request.SqlSaPassword,
                Features = request.SqlFeatures,
                TcpPort = request.SqlTcpPort,
                DatabaseName = request.SqlDatabaseName,
                InitSqlFiles = initFiles
            };
        }

        var manifestJson = BuildManifestJson(manifestTemplatePath, request.InstallRootName, request.ShortcutTitle, sqlOptions);
        await File.WriteAllTextAsync(manifestPath, manifestJson, new UTF8Encoding(false), cancellationToken);

        return new PreparedResources
        {
            WorkRoot = workRoot,
            ResourcesDir = resourcesDir,
            ManifestPath = manifestPath,
            ManifestJson = manifestJson,
            BackZipPath = backZipPath,
            FrontZipPath = frontZipPath,
            StartZipPath = startZipPath
        };
    }

    /// <summary>
    /// 解析并校验 manifest 模板路径，支持相对路径与绝对路径。
    /// </summary>
    private string? ResolveManifestTemplatePath(string? configuredPath)
    {
        var defaultPath = Path.Combine(_env.ContentRootPath, "Resources", "install.manifest.template.json");
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return File.Exists(defaultPath) ? defaultPath : null;
        }

        var raw = configuredPath.Trim();
        var candidates = new List<string>();
        if (Path.IsPathRooted(raw))
        {
            candidates.Add(raw);
        }
        else
        {
            candidates.Add(Path.GetFullPath(Path.Combine(_env.ContentRootPath, raw)));
            candidates.Add(Path.GetFullPath(raw));
        }

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            $"Manifest template not found. Configured: {raw}. " +
            $"Recommended: {_env.ContentRootPath}\\Resources\\install.manifest.template.json");
    }

    /// <summary>
    /// 将 Resources 目录打成 payload.zip。
    /// </summary>
    private static void CreatePayloadZip(string resourcesDir, string payloadZipPath)
    {
        if (File.Exists(payloadZipPath))
            File.Delete(payloadZipPath);

        using var archive = ZipFile.Open(payloadZipPath, ZipArchiveMode.Create);
        foreach (var file in Directory.EnumerateFiles(resourcesDir, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(resourcesDir, file);
            var entryName = $"Resources/{relative.Replace('\\', '/')}";
            archive.CreateEntryFromFile(file, entryName, CompressionLevel.Optimal);
        }
    }

    /// <summary>
    /// 将 payload 追加到运行时 EXE 末尾并写入 trailer。
    /// </summary>
    private static void AppendPayloadToRuntime(string runtimeExePath, string payloadZipPath, string outputPath)
    {
        var runtimeFull = Path.GetFullPath(runtimeExePath);
        var outputFull = Path.GetFullPath(outputPath);
        if (string.Equals(runtimeFull, outputFull, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Output path cannot be the same as runtime EXE path.");

        using var output = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        using (var runtime = new FileStream(runtimeExePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            runtime.CopyTo(output);
        }
        using (var payload = new FileStream(payloadZipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            payload.CopyTo(output);
            var trailer = BuildPayloadTrailer(payload.Length);
            output.Write(trailer, 0, trailer.Length);
        }
    }

    /// <summary>
    /// 构造 payload trailer（魔数 + payload 长度）。
    /// </summary>
    private static byte[] BuildPayloadTrailer(long payloadLength)
    {
        var trailer = new byte[PayloadTrailerSize];
        Encoding.ASCII.GetBytes(PayloadMagic, 0, PayloadMagic.Length, trailer, 0);
        var lenBytes = BitConverter.GetBytes(payloadLength);
        Array.Copy(lenBytes, 0, trailer, 8, 8);
        return trailer;
    }

    /// <summary>
    /// 计算文件大小与 SHA256。
    /// </summary>
    private static async Task<(long Size, string Sha256)> ComputeFileHashAsync(string filePath, CancellationToken cancellationToken)
    {
        await using var fs = File.OpenRead(filePath);
        var size = fs.Length;
        var hash = await SHA256.HashDataAsync(fs, cancellationToken);
        var sha256 = Convert.ToHexString(hash).ToLowerInvariant();
        return (size, sha256);
    }

    /// <summary>
    /// 生成最终 install.manifest.json 内容。
    /// </summary>
    private static string BuildManifestJson(
        string? baseManifestPath,
        string? installRootName,
        string? shortcutTitle,
        SqlManifestOptions? sqlOptions)
    {
        JsonObject node;
        if (string.IsNullOrWhiteSpace(baseManifestPath))
        {
            node = new JsonObject();
        }
        else
        {
            if (!File.Exists(baseManifestPath))
                throw new InvalidOperationException($"Manifest template not found: {baseManifestPath}");

            node = JsonNode.Parse(File.ReadAllText(baseManifestPath)) as JsonObject ?? new JsonObject();
        }

        node["installRootName"] = string.IsNullOrWhiteSpace(installRootName) ? "APP" : installRootName.Trim();

        var items = node["items"] as JsonArray ?? new JsonArray();
        var coreItems = BuildCoreItems(items, shortcutTitle);
        if (sqlOptions != null)
        {
            coreItems.Add(BuildSqlItem(sqlOptions));
        }
        node["items"] = coreItems;

        var options = new JsonSerializerOptions
        {
            WriteIndented = true
        };
        return node.ToJsonString(options);
    }

    /// <summary>
    /// 构建核心安装项（前端、后端、启动器、快捷方式）。
    /// </summary>
    private static JsonArray BuildCoreItems(JsonArray templateItems, string? shortcutTitle)
    {
        JsonObject? FindById(string id)
        {
            foreach (var item in templateItems)
            {
                if (item is not JsonObject obj)
                    continue;
                var value = obj["id"]?.GetValue<string>();
                if (string.Equals(value, id, StringComparison.OrdinalIgnoreCase))
                {
                    return (JsonObject)obj.DeepClone();
                }
            }
            return null;
        }

        var back = FindById("back") ?? new JsonObject
        {
            ["id"] = "back",
            ["name"] = "Backend",
            ["type"] = "zip",
            ["file"] = "Resources/BackProgram.zip",
            ["target"] = "BackProgram"
        };
        var front = FindById("front") ?? new JsonObject
        {
            ["id"] = "front",
            ["name"] = "Frontend",
            ["type"] = "zip",
            ["file"] = "Resources/ForeProgram.zip",
            ["target"] = "ForeProgram"
        };
        var start = FindById("start") ?? new JsonObject
        {
            ["id"] = "start",
            ["name"] = "Starter",
            ["type"] = "zip",
            ["file"] = "Resources/StartProgram.zip",
            ["target"] = ""
        };
        var shortcut = FindById("shortcut") ?? new JsonObject
        {
            ["id"] = "shortcut",
            ["name"] = "Desktop Shortcut",
            ["type"] = "shortcut",
            ["targetExe"] = "StartProgram.exe",
            ["title"] = "APP"
        };
        if (!string.IsNullOrWhiteSpace(shortcutTitle))
        {
            shortcut["title"] = shortcutTitle.Trim();
        }

        return new JsonArray { back, front, start, shortcut };
    }

    /// <summary>
    /// 构建 SQL Server 安装项配置节点。
    /// </summary>
    private static JsonObject BuildSqlItem(SqlManifestOptions options)
    {
        var displayName = string.IsNullOrWhiteSpace(options.DisplayName) ? "SQL Server" : options.DisplayName!.Trim();
        var source = $"Resources/sql/{options.FileName}";

        var config = new JsonObject
        {
            ["instanceName"] = string.IsNullOrWhiteSpace(options.InstanceName) ? "MSSQLSERVER" : options.InstanceName!.Trim(),
            ["features"] = string.IsNullOrWhiteSpace(options.Features) ? "SQLEngine" : options.Features!.Trim()
        };

        var enableMixedMode = !string.IsNullOrWhiteSpace(options.SaPassword);
        config["enableMixedMode"] = enableMixedMode;
        if (enableMixedMode)
        {
            config["saPassword"] = options.SaPassword;
        }
        if (options.TcpPort.HasValue)
        {
            config["tcpPort"] = options.TcpPort.Value;
        }
        if (!string.IsNullOrWhiteSpace(options.DatabaseName))
        {
            config["databaseName"] = options.DatabaseName.Trim();
        }
        if (options.InitSqlFiles != null && options.InitSqlFiles.Count > 0)
        {
            var arr = new JsonArray();
            foreach (var file in options.InitSqlFiles)
            {
                arr.Add(file);
            }
            config["initSqlFiles"] = arr;
        }

        return new JsonObject
        {
            ["id"] = "sqlserver",
            ["name"] = displayName,
            ["type"] = "sqlserver",
            ["file"] = source,
            ["config"] = config
        };
    }

    /// <summary>
    /// 更新启动器 zip 内的 start.config.json。
    /// </summary>
    private static void UpdateStartConfigInZip(string zipPath, string json)
    {
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Update);
        var entry = archive.GetEntry("start.config.json");
        entry?.Delete();
        entry = archive.CreateEntry("start.config.json");
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(json);
    }

    /// <summary>
    /// 资源准备阶段的中间结果对象。
    /// </summary>
    private sealed class PreparedResources
    {
        public string WorkRoot { get; set; } = "";
        public string ResourcesDir { get; set; } = "";
        public string ManifestPath { get; set; } = "";
        public string ManifestJson { get; set; } = "";
        public string BackZipPath { get; set; } = "";
        public string FrontZipPath { get; set; } = "";
        public string StartZipPath { get; set; } = "";
    }

    /// <summary>
    /// SQL 安装项在 manifest 中所需的配置参数。
    /// </summary>
    private sealed class SqlManifestOptions
    {
        public string FileName { get; set; } = "";
        public string? DisplayName { get; set; }
        public string? InstanceName { get; set; }
        public string? SaPassword { get; set; }
        public string? Features { get; set; }
        public int? TcpPort { get; set; }
        public string? DatabaseName { get; set; }
        public List<string>? InitSqlFiles { get; set; }
    }
}

/// <summary>
/// 安装器打包输入参数。
/// </summary>
public class InstallerBuildRequest
{
    public string AppKey { get; set; } = "";

    public string FrontPackagePath { get; set; } = "";

    public string BackPackagePath { get; set; } = "";

    public string StartPackagePath { get; set; } = "";

    public string StartConfigJson { get; set; } = "";

    public string? InstallRootName { get; set; }

    public string? ShortcutTitle { get; set; }

    public bool InstallSqlServer { get; set; }

    public string? SqlPackagePath { get; set; }

    public string? SqlPackageName { get; set; }

    public string? SqlInstanceName { get; set; }

    public string? SqlSaPassword { get; set; }

    public string? SqlFeatures { get; set; }

    public int? SqlTcpPort { get; set; }

    public string? SqlDatabaseName { get; set; }

    public string? SqlInitSqlFilePath { get; set; }

    public string? SqlInitSqlFileName { get; set; }
}

/// <summary>
/// 安装器打包结果信息。
/// </summary>
public class InstallerBuildResult
{
    public string PackagePath { get; set; } = "";

    public string? PackageSha256 { get; set; }

    public long? PackageSize { get; set; }

    public string ManifestJson { get; set; } = "";
}
