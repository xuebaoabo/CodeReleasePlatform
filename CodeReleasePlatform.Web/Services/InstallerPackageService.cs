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
    private static readonly SemaphoreSlim BuildLock = new(1, 1);
    private readonly StorageOptions _storage;
    private readonly InstallerBuildOptions _options;

    public InstallerPackageService(IOptions<StorageOptions> storage, IOptions<InstallerBuildOptions> options)
    {
        _storage = storage.Value;
        _options = options.Value;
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
            throw new InvalidOperationException("Storage:InstallerRoot 未配置。");

        if (string.IsNullOrWhiteSpace(_options.ProjectPath))
            throw new InvalidOperationException("Installer:ProjectPath 未配置。");

        if (!File.Exists(_options.ProjectPath))
            throw new InvalidOperationException("安装器项目文件不存在。");

        var projectDir = Path.GetDirectoryName(_options.ProjectPath) ?? string.Empty;
        if (string.IsNullOrWhiteSpace(projectDir))
            throw new InvalidOperationException("无法解析安装器项目目录。");

        var assemblyName = string.IsNullOrWhiteSpace(_options.AssemblyName)
            ? Path.GetFileNameWithoutExtension(_options.ProjectPath)
            : _options.AssemblyName;

        var baseManifestPath = Path.Combine(projectDir, "Resources", "install.manifest.json");
        if (!File.Exists(baseManifestPath))
            throw new InvalidOperationException("安装器清单模板不存在。");

        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmssfff");
        var workRoot = Path.Combine(_storage.InstallerRoot, "build", request.AppKey, timestamp);
        var resourcesDir = Path.Combine(workRoot, "Resources");
        var outputDir = Path.Combine(workRoot, "output");

        Directory.CreateDirectory(resourcesDir);
        Directory.CreateDirectory(outputDir);

        var backZipPath = Path.Combine(resourcesDir, "BackProgram.zip");
        var frontZipPath = Path.Combine(resourcesDir, "ForeProgram.zip");
        var startZipPath = Path.Combine(resourcesDir, "StartProgram.zip");
        var manifestPath = Path.Combine(resourcesDir, "install.manifest.json");

        File.Copy(request.BackPackagePath, backZipPath, true);
        File.Copy(request.FrontPackagePath, frontZipPath, true);
        File.Copy(request.StartPackagePath, startZipPath, true);

        UpdateStartConfigInZip(startZipPath, request.StartConfigJson);

        var manifestJson = BuildManifestJson(baseManifestPath, request.InstallRootName, request.ShortcutTitle);
        await File.WriteAllTextAsync(manifestPath, manifestJson, new UTF8Encoding(false), cancellationToken);

        var autogenTargetsPath = Path.Combine(projectDir, "Resources.autogen.targets");
        var autogenContent = BuildAutogenTargets(assemblyName, backZipPath, frontZipPath, startZipPath, manifestPath);
        await File.WriteAllTextAsync(autogenTargetsPath, autogenContent, new UTF8Encoding(false), cancellationToken);

        try
        {
            await RunMsbuildAsync(_options.ProjectPath, _options.MsbuildPath, outputDir, cancellationToken);

            var appDir = Path.Combine(_storage.InstallerRoot, request.AppKey);
            Directory.CreateDirectory(appDir);
            var packageFileName = $"{request.AppKey}_installer_{DateTime.Now:yyyyMMddHHmmss}.exe";
            var packagePath = Path.Combine(appDir, packageFileName);

            var exePath = Path.Combine(outputDir, $"{assemblyName}.exe");
            if (!File.Exists(exePath))
            {
                throw new InvalidOperationException($"未找到生成的安装器 EXE：{exePath}");
            }

            File.Copy(exePath, packagePath, true);

            long size;
            string sha256;
            await using (var fs = File.OpenRead(packagePath))
            {
                size = fs.Length;
                var hash = await SHA256.HashDataAsync(fs, cancellationToken);
                sha256 = Convert.ToHexString(hash).ToLowerInvariant();
            }

            return new InstallerBuildResult
            {
                PackagePath = packagePath,
                PackageSha256 = sha256,
                PackageSize = size,
                ManifestJson = manifestJson
            };
        }
        finally
        {
            if (File.Exists(autogenTargetsPath))
            {
                File.Delete(autogenTargetsPath);
            }
        }
    }

    private static string BuildManifestJson(string baseManifestPath, string? installRootName, string? shortcutTitle)
    {
        var node = JsonNode.Parse(File.ReadAllText(baseManifestPath)) as JsonObject ?? new JsonObject();

        node["installRootName"] = string.IsNullOrWhiteSpace(installRootName) ? "APP" : installRootName.Trim();

        var items = node["items"] as JsonArray ?? new JsonArray();
        node["items"] = BuildCoreItems(items, shortcutTitle);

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

    private static string BuildAutogenTargets(
        string assemblyName,
        string backZipPath,
        string frontZipPath,
        string startZipPath,
        string manifestPath)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<Project xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">");
        sb.AppendLine("  <Target Name=\"ReplaceInstallResources\" BeforeTargets=\"CoreCompile\">");
        sb.AppendLine("    <ItemGroup>");
        sb.AppendLine("      <EmbeddedResource Remove=\"Resources\\BackProgram.zip;Resources\\ForeProgram.zip;Resources\\StartProgram.zip;Resources\\install.manifest.json\" />");
        sb.AppendLine($"      <EmbeddedResource Include=\"{backZipPath}\">");
        sb.AppendLine($"        <LogicalName>{assemblyName}.Resources.BackProgram.zip</LogicalName>");
        sb.AppendLine("      </EmbeddedResource>");
        sb.AppendLine($"      <EmbeddedResource Include=\"{frontZipPath}\">");
        sb.AppendLine($"        <LogicalName>{assemblyName}.Resources.ForeProgram.zip</LogicalName>");
        sb.AppendLine("      </EmbeddedResource>");
        sb.AppendLine($"      <EmbeddedResource Include=\"{startZipPath}\">");
        sb.AppendLine($"        <LogicalName>{assemblyName}.Resources.StartProgram.zip</LogicalName>");
        sb.AppendLine("      </EmbeddedResource>");
        sb.AppendLine($"      <EmbeddedResource Include=\"{manifestPath}\">");
        sb.AppendLine($"        <LogicalName>{assemblyName}.Resources.install.manifest.json</LogicalName>");
        sb.AppendLine("      </EmbeddedResource>");
        sb.AppendLine("    </ItemGroup>");
        sb.AppendLine("  </Target>");
        sb.AppendLine("</Project>");
        return sb.ToString();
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

    private static async Task RunMsbuildAsync(
        string projectPath,
        string? msbuildPath,
        string outputDir,
        CancellationToken cancellationToken)
    {
        var tool = string.IsNullOrWhiteSpace(msbuildPath) ? "msbuild" : msbuildPath;
        var args = $"\"{projectPath}\" /t:Build /p:Configuration=Release /p:OutputPath=\"{outputDir}\"";

        using var process = new System.Diagnostics.Process();
        process.StartInfo = new System.Diagnostics.ProcessStartInfo
        {
            FileName = tool,
            Arguments = args,
            WorkingDirectory = Path.GetDirectoryName(projectPath) ?? string.Empty,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        process.Start();
        var stdOutTask = process.StandardOutput.ReadToEndAsync();
        var stdErrTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync(cancellationToken);

        var stdOut = await stdOutTask;
        var stdErr = await stdErrTask;
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"msbuild 失败: {stdOut}\n{stdErr}");
        }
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
}

public class InstallerBuildResult
{
    public string PackagePath { get; set; } = "";

    public string? PackageSha256 { get; set; }

    public long? PackageSize { get; set; }

    public string ManifestJson { get; set; } = "";
}
