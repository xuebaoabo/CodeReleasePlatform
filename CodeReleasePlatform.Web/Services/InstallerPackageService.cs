using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Services;

public class InstallerPackageService
{
    private const string PayloadMagic = "CRPZP001";
    private const int PayloadTrailerSize = 16;
    private static readonly SemaphoreSlim BuildLock = new(1, 1);
    private readonly StorageOptions _storage;
    private readonly IOptionsMonitor<InstallerBuildOptions> _optionsMonitor;

    public InstallerPackageService(IOptions<StorageOptions> storage, IOptionsMonitor<InstallerBuildOptions> options)
    {
        _storage = storage.Value;
        _optionsMonitor = options;
    }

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

    private async Task<InstallerBuildResult> BuildInternalAsync(InstallerBuildRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_storage.InstallerRoot))
            throw new InvalidOperationException("Storage:InstallerRoot is not configured.");

        var options = _optionsMonitor.CurrentValue;
        var runtimeExePath = options.RuntimeExePath?.Trim();
        if (string.IsNullOrWhiteSpace(runtimeExePath))
            throw new InvalidOperationException("Installer:RuntimeExePath is not configured.");

        if (!File.Exists(runtimeExePath))
            throw new InvalidOperationException($"Installer runtime EXE not found: {runtimeExePath}");

        var prepared = await PrepareResourcesAsync(request, options.ManifestTemplatePath, cancellationToken);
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

    private static byte[] BuildPayloadTrailer(long payloadLength)
    {
        var trailer = new byte[PayloadTrailerSize];
        Encoding.ASCII.GetBytes(PayloadMagic, 0, PayloadMagic.Length, trailer, 0);
        var lenBytes = BitConverter.GetBytes(payloadLength);
        Array.Copy(lenBytes, 0, trailer, 8, 8);
        return trailer;
    }

    private static async Task<(long Size, string Sha256)> ComputeFileHashAsync(string filePath, CancellationToken cancellationToken)
    {
        await using var fs = File.OpenRead(filePath);
        var size = fs.Length;
        var hash = await SHA256.HashDataAsync(fs, cancellationToken);
        var sha256 = Convert.ToHexString(hash).ToLowerInvariant();
        return (size, sha256);
    }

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

public class InstallerBuildResult
{
    public string PackagePath { get; set; } = "";

    public string? PackageSha256 { get; set; }

    public long? PackageSize { get; set; }

    public string ManifestJson { get; set; } = "";
}
