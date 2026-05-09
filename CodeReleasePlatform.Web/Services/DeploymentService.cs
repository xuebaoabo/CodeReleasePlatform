using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CodeReleasePlatform.Web.Services;

// 本地部署服务：解压发布包并启动进程。
/// <summary>
/// 本地部署服务，负责解压发布包并启动前端或后端进程。
/// </summary>
public class DeploymentService
{
    private readonly ReleaseDbContext _db;
    private readonly ILogger<DeploymentService> _logger;

    // 部署日志输出路径。
    public class DeploymentResult
    {
        public string StdoutPath { get; set; } = "";
        public string StderrPath { get; set; } = "";
    }

    public DeploymentService(ReleaseDbContext db, ILogger<DeploymentService> logger)
    {
        _db = db;
        _logger = logger;
    }

    // 手动停止运行中的部署。
    public async Task StopDeploymentAsync(long deploymentId)
    {
        var deployment = await _db.RelDeployments.FirstOrDefaultAsync(d => d.Id == deploymentId);
        if (deployment == null)
        {
            throw new InvalidOperationException("部署记录不存在。");
        }

        if (deployment.ProcessId.HasValue)
        {
            TryKillProcess(deployment.ProcessId.Value);
        }

        deployment.Status = (int)DeploymentStatus.Stopped;
        deployment.FinishedAt = DateTime.Now;
        await _db.SaveChangesAsync();
    }

    // 执行后端部署，确保同一应用仅一个版本处于运行态。
    /// <summary>
    /// 执行后端部署并在启动成功后写入成功状态。
    /// </summary>
    public async Task<DeploymentResult> DeployBackendAsync(RelRelease release, RelEnvironment env, RelDeployment deployment, string deployPath, string startCommand)
    {
        await StopRunningDeploymentsAsync(release.AppId, env.EnvScope);
        await _db.SaveChangesAsync();
        var actualDeployPath = PrepareDirectory(deployPath);
        ZipFile.ExtractToDirectory(release.PackagePath, actualDeployPath, overwriteFiles: true);

        var result = ClearBackendConsoleLogs(actualDeployPath);
        var process = StartProcess(startCommand, actualDeployPath, result.StdoutPath, result.StderrPath);

        await Task.Delay(2000);
        if (process.HasExited)
        {
            throw new InvalidOperationException($"进程启动后立即退出（ExitCode={process.ExitCode}），请查看日志：{result.StderrPath}");
        }

        deployment.ProcessId = process?.Id;
        deployment.Status = (int)DeploymentStatus.Success;
        deployment.StartedAt = DateTime.Now;
        deployment.FinishedAt = DateTime.Now;
        deployment.StartCommand = startCommand;
        deployment.DeployPath = actualDeployPath;

        await _db.SaveChangesAsync();
        return result;
    }

    // 执行前端部署：生成 nginx.conf 并启动 nginx。
    /// <summary>
    /// 执行前端部署并在启动成功后写入成功状态。
    /// </summary>
    public async Task<DeploymentResult> DeployFrontendAsync(RelRelease release, RelEnvironment env, RelDeployment deployment, string deployPath)
    {
        await StopRunningDeploymentsAsync(release.AppId, env.EnvScope);
        await _db.SaveChangesAsync();

        var actualDeployPath = PrepareDirectory(deployPath);
        ZipFile.ExtractToDirectory(release.PackagePath, actualDeployPath, overwriteFiles: true);

        await PrepareFrontendNginxCopyAsync(deployment, actualDeployPath);
        var webRoot = ResolveFrontendRoot(actualDeployPath);
        EnsureNginxLogDir(actualDeployPath);
        EnsureNginxTempDirs(actualDeployPath);
        var nginxConfText = BuildNginxConf(deployment, webRoot, actualDeployPath);
        var nginxConfPath = Path.Combine(actualDeployPath, "nginx.conf");
        File.WriteAllText(nginxConfPath, nginxConfText);

        var result = PrepareLogFiles(actualDeployPath);
        var nginxCommand = BuildNginxCommand(deployment.NginxExePath, nginxConfPath, actualDeployPath);
        var process = StartProcess(nginxCommand, actualDeployPath, result.StdoutPath, result.StderrPath);

        await Task.Delay(2000);
        if (process.HasExited)
        {
            throw new InvalidOperationException($"nginx 启动后立即退出（ExitCode={process.ExitCode}），请查看日志：{result.StderrPath}");
        }

        deployment.ProcessId = process.Id;
        deployment.Status = (int)DeploymentStatus.Success;
        deployment.StartedAt = DateTime.Now;
        deployment.FinishedAt = DateTime.Now;
        deployment.DeployPath = actualDeployPath;

        await _db.SaveChangesAsync();
        return result;
    }

    // 启动已部署目录，不做解压覆盖。
    /// <summary>
    /// 启动已有后端部署目录并在启动前清空本次控制台日志。
    /// </summary>
    public async Task<DeploymentResult> StartExistingAsync(RelRelease release, RelEnvironment env, RelDeployment deployment, string deployPath, string startCommand)
    {
        await StopRunningDeploymentsAsync(release.AppId, env.EnvScope);
        await _db.SaveChangesAsync();

        var result = ClearBackendConsoleLogs(deployPath);
        var process = StartProcess(startCommand, deployPath, result.StdoutPath, result.StderrPath);

        await Task.Delay(2000);
        if (process.HasExited)
        {
            throw new InvalidOperationException($"进程启动后立即退出（ExitCode={process.ExitCode}），请查看日志：{result.StderrPath}");
        }

        deployment.ProcessId = process.Id;
        deployment.Status = (int)DeploymentStatus.Running;
        deployment.StartedAt = DateTime.Now;
        deployment.FinishedAt = null;
        deployment.StartCommand = startCommand;

        await _db.SaveChangesAsync();
        return result;
    }

    /// <summary>
    /// 启动已有前端部署目录，并确保使用该部署目录下的独立 NGINX 副本。
    /// </summary>
    public async Task<DeploymentResult> StartExistingFrontendAsync(RelRelease release, RelEnvironment env, RelDeployment deployment, string deployPath)
    {
        await StopRunningDeploymentsAsync(release.AppId, env.EnvScope);
        await _db.SaveChangesAsync();

        await PrepareFrontendNginxCopyAsync(deployment, deployPath);
        var webRoot = ResolveFrontendRoot(deployPath);
        EnsureNginxLogDir(deployPath);
        EnsureNginxTempDirs(deployPath);
        var nginxConfText = BuildNginxConf(deployment, webRoot, deployPath);
        var nginxConfPath = Path.Combine(deployPath, "nginx.conf");
        File.WriteAllText(nginxConfPath, nginxConfText);

        var result = PrepareLogFiles(deployPath);
        var nginxCommand = BuildNginxCommand(deployment.NginxExePath, nginxConfPath, deployPath);
        var process = StartProcess(nginxCommand, deployPath, result.StdoutPath, result.StderrPath);

        await Task.Delay(2000);
        if (process.HasExited)
        {
            throw new InvalidOperationException($"nginx 启动后立即退出（ExitCode={process.ExitCode}），请查看日志：{result.StderrPath}");
        }

        deployment.ProcessId = process.Id;
        deployment.Status = (int)DeploymentStatus.Running;
        deployment.StartedAt = DateTime.Now;
        deployment.FinishedAt = null;

        await _db.SaveChangesAsync();
        return result;
    }

    /// <summary>
    /// 准备前端部署目录内的 NGINX 副本，并返回实际使用的 nginx.exe 路径。
    /// </summary>
    private async Task<string> PrepareFrontendNginxCopyAsync(RelDeployment deployment, string deployPath)
    {
        if (!string.IsNullOrWhiteSpace(deployment.NginxExePath) &&
            File.Exists(deployment.NginxExePath) &&
            IsCopiedNginxExePath(deployPath, deployment.NginxExePath))
        {
            return deployment.NginxExePath;
        }

        if (deployment.NginxInstanceId.HasValue)
        {
            var nginx = await _db.RelNginxInstances
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == deployment.NginxInstanceId.Value && x.IsEnabled && !x.IsDeleted);
            if (nginx == null)
            {
                throw new InvalidOperationException("选中的系统 NGINX 不存在或已停用。");
            }

            var copiedNginxExePath = CopyFrontendNginxInstance(nginx, deployPath);
            deployment.NginxExePath = copiedNginxExePath;
            return copiedNginxExePath;
        }

        if (!string.IsNullOrWhiteSpace(deployment.NginxExePath) && File.Exists(deployment.NginxExePath))
        {
            return deployment.NginxExePath;
        }

        throw new InvalidOperationException("请选择可用的系统 NGINX。");
    }

    /// <summary>
    /// 将系统 NGINX 根目录复制到当前前端部署目录的 _nginx 子目录。
    /// </summary>
    private static string CopyFrontendNginxInstance(RelNginxInstance nginx, string deployPath)
    {
        var sourceExePath = nginx.NginxExePath?.Trim();
        if (string.IsNullOrWhiteSpace(sourceExePath) || !File.Exists(sourceExePath))
        {
            throw new InvalidOperationException("系统 NGINX 的 nginx.exe 文件不存在。");
        }

        var sourceExeFullPath = Path.GetFullPath(sourceExePath);
        var sourceRoot = string.IsNullOrWhiteSpace(nginx.NginxRoot)
            ? Path.GetDirectoryName(sourceExeFullPath)
            : nginx.NginxRoot.Trim();
        if (string.IsNullOrWhiteSpace(sourceRoot) || !Directory.Exists(sourceRoot))
        {
            throw new InvalidOperationException("系统 NGINX 根目录不存在。");
        }

        var sourceRootFullPath = Path.GetFullPath(sourceRoot);
        var targetRoot = Path.Combine(deployPath, "_nginx");
        var targetRootFullPath = Path.GetFullPath(targetRoot);
        if (string.Equals(
            sourceRootFullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            targetRootFullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase))
        {
            return sourceExeFullPath;
        }

        DeleteDirectoryWithRetry(targetRoot);
        CopyDirectoryWithOverwrite(sourceRootFullPath, targetRoot);

        var relativeExePath = Path.GetRelativePath(sourceRootFullPath, sourceExeFullPath);
        if (Path.IsPathRooted(relativeExePath) ||
            relativeExePath == ".." ||
            relativeExePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            relativeExePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
        {
            relativeExePath = Path.GetFileName(sourceExeFullPath);
        }

        var copiedNginxExePath = Path.Combine(targetRoot, relativeExePath);
        if (!File.Exists(copiedNginxExePath))
        {
            throw new InvalidOperationException("复制后的 nginx.exe 文件不存在。");
        }

        return copiedNginxExePath;
    }

    /// <summary>
    /// 递归复制目录内容，目标文件已存在时覆盖。
    /// </summary>
    private static void CopyDirectoryWithOverwrite(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);

        foreach (var directory in Directory.EnumerateDirectories(sourceDir, "*", SearchOption.AllDirectories))
        {
            var relativeDir = Path.GetRelativePath(sourceDir, directory);
            Directory.CreateDirectory(Path.Combine(targetDir, relativeDir));
        }

        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var relativeFile = Path.GetRelativePath(sourceDir, file);
            var targetFile = Path.Combine(targetDir, relativeFile);
            var targetFileDir = Path.GetDirectoryName(targetFile);
            if (!string.IsNullOrWhiteSpace(targetFileDir))
            {
                Directory.CreateDirectory(targetFileDir);
            }

            File.Copy(file, targetFile, overwrite: true);
        }
    }

    /// <summary>
    /// 判断 nginx.exe 是否位于当前部署目录的 _nginx 副本内。
    /// </summary>
    private static bool IsCopiedNginxExePath(string deployPath, string nginxExePath)
    {
        var targetRoot = Path.GetFullPath(Path.Combine(deployPath, "_nginx"))
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var nginxFullPath = Path.GetFullPath(nginxExePath);
        return nginxFullPath.StartsWith(targetRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            nginxFullPath.StartsWith(targetRoot + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 删除已有 NGINX 副本目录，遇到短暂占用时进行有限重试。
    /// </summary>
    private static void DeleteDirectoryWithRetry(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        const int maxRetries = 5;
        for (var i = 0; i < maxRetries; i++)
        {
            try
            {
                Directory.Delete(directory, recursive: true);
                return;
            }
            catch (IOException)
            {
                Thread.Sleep(500);
            }
            catch (UnauthorizedAccessException)
            {
                Thread.Sleep(500);
            }
        }

        Directory.Delete(directory, recursive: true);
    }

    // 停止同应用下的运行中部署，避免多个版本同时运行。
    /// <summary>
    /// 停止同一应用同作用域下处于运行态或已完成态但进程仍在的部署。
    /// </summary>
    private async Task StopRunningDeploymentsAsync(long appId, int envScope)
    {
        var running = await _db.RelDeployments
            .Include(d => d.Release)
            .Where(d => d.Release.AppId == appId
                && d.Env.EnvScope == envScope
                && (d.Status == (int)DeploymentStatus.Running
                    || d.Status == (int)DeploymentStatus.Success))
            .ToListAsync();

        foreach (var d in running)
        {
            if (d.ProcessId.HasValue)
            {
                TryKillProcess(d.ProcessId.Value);
            }

            d.Status = (int)DeploymentStatus.Stopped;
            d.FinishedAt = DateTime.Now;
        }
    }

    // 创建干净的部署目录，避免旧文件残留。
    private static string PrepareDirectory(string deployPath)
    {
        if (!Directory.Exists(deployPath))
        {
            Directory.CreateDirectory(deployPath);
            return deployPath;
        }

        // 进程退出可能有延迟，删除目录时做重试。
        const int maxRetries = 5;
        for (var i = 0; i < maxRetries; i++)
        {
            try
            {
                Directory.Delete(deployPath, recursive: true);
                Directory.CreateDirectory(deployPath);
                return deployPath;
            }
            catch (IOException)
            {
                Thread.Sleep(500);
            }
            catch (UnauthorizedAccessException)
            {
                Thread.Sleep(500);
            }
        }

        // 删除失败则落到新目录，避免文件占用导致部署失败。
        var fallback = deployPath + "_run_" + DateTime.Now.ToString("yyyyMMddHHmmss");
        Directory.CreateDirectory(fallback);
        return fallback;
    }

    /// <summary>
    /// 以工作目录启动进程，支持带引号的命令行并写入启动元数据。
    /// </summary>
    private Process StartProcess(string commandLine, string workingDirectory, string stdoutPath, string stderrPath)
    {
        var (fileName, args) = SplitCommandLine(commandLine);

        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new InvalidOperationException("启动命令不能为空。");
        }

        // 如果是相对路径，优先以部署目录作为可执行文件位置。
        if (!Path.IsPathRooted(fileName))
        {
            var candidate = Path.Combine(workingDirectory, fileName);
            if (File.Exists(candidate))
            {
                fileName = candidate;
            }
        }

        try
        {
            var startInfoLog = new StringBuilder()
                .AppendLine($"[StartTime] {DateTime.Now:yyyy-MM-dd HH:mm:ss}")
                .AppendLine($"[CommandLine] {commandLine}")
                .AppendLine($"[FileName] {fileName}")
                .AppendLine($"[Arguments] {args}")
                .AppendLine($"[WorkingDirectory] {workingDirectory}")
                .AppendLine()
                .ToString();
            File.AppendAllText(stdoutPath, startInfoLog, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "写入启动信息日志失败：{StdoutPath}", stdoutPath);
        }

        var stdoutWriter = new StreamWriter(new FileStream(stdoutPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8)
        {
            AutoFlush = true
        };
        var stderrWriter = new StreamWriter(new FileStream(stderrPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8)
        {
            AutoFlush = true
        };

        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = args,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        try
        {
            var process = Process.Start(startInfo);
            if (process == null)
            {
                throw new InvalidOperationException("启动进程失败。");
            }

            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data != null)
                {
                    stdoutWriter.WriteLine(e.Data);
                }
            };
            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data != null)
                {
                    stderrWriter.WriteLine(e.Data);
                }
            };
            process.Exited += (_, _) =>
            {
                stdoutWriter.Dispose();
                stderrWriter.Dispose();
            };

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            return process;
        }
        catch (Exception ex)
        {
            stdoutWriter.Dispose();
            stderrWriter.Dispose();
            _logger.LogError(ex, "启动进程失败：{CommandLine}", commandLine);
            throw;
        }
    }

    // 解析前端根目录，优先 dist 目录。
    private static string ResolveFrontendRoot(string deployPath)
    {
        var distPath = Path.Combine(deployPath, "dist");
        return Directory.Exists(distPath) ? distPath : deployPath;
    }

    // 生成 nginx.conf 内容，支持用户自定义文本。
    private static string BuildNginxConf(RelDeployment deployment, string webRoot, string deployPath)
    {
        var host = string.IsNullOrWhiteSpace(deployment.FrontendHost) ? "0.0.0.0" : deployment.FrontendHost!;
        var port = deployment.FrontendPort ?? 80;
        var apiHost = string.IsNullOrWhiteSpace(deployment.BackendHost) ? "127.0.0.1" : deployment.BackendHost!;
        var apiPort = deployment.BackendPort ?? 5000;

        var root = webRoot.Replace("\\", "/");
        var logsDir = Path.Combine(deployPath, "logs").Replace("\\", "/");
        var tempDir = Path.Combine(deployPath, "temp").Replace("\\", "/");
        var clientBodyTemp = Path.Combine(deployPath, "temp", "client_body_temp").Replace("\\", "/");
        var proxyTemp = Path.Combine(deployPath, "temp", "proxy_temp").Replace("\\", "/");
        var fastcgiTemp = Path.Combine(deployPath, "temp", "fastcgi_temp").Replace("\\", "/");
        var uwsgiTemp = Path.Combine(deployPath, "temp", "uwsgi_temp").Replace("\\", "/");
        var scgiTemp = Path.Combine(deployPath, "temp", "scgi_temp").Replace("\\", "/");
        var mimeTypes = ResolveMimeTypesPath(deployment.NginxExePath);
        var includeMime = string.IsNullOrWhiteSpace(mimeTypes) ? string.Empty : $"    include       \"{mimeTypes}\";\n";

        if (!string.IsNullOrWhiteSpace(deployment.NginxConfText))
        {
            return ApplyTemplate(deployment.NginxConfText, host, port, apiHost, apiPort, root, logsDir, mimeTypes, tempDir, clientBodyTemp, proxyTemp, fastcgiTemp, uwsgiTemp, scgiTemp);
        }

        var template = $@"
worker_processes  1;

events {{
    worker_connections  1024;
}}

http {{
{includeMime}    default_type  application/octet-stream;
    sendfile      on;
    keepalive_timeout  65;
    access_log  ""{logsDir}/access.log"";
    error_log   ""{logsDir}/error.log"";
    client_body_temp_path ""{clientBodyTemp}"";
    proxy_temp_path ""{proxyTemp}"";
    fastcgi_temp_path ""{fastcgiTemp}"";
    uwsgi_temp_path ""{uwsgiTemp}"";
    scgi_temp_path ""{scgiTemp}"";

    server {{
        listen       {host}:{port};
        server_name  {host};
        root         ""{root}"";
        index        index.html;

        location / {{
            try_files $uri $uri/ /index.html;
        }}

        location /api/ {{
            proxy_pass http://{apiHost}:{apiPort};
            proxy_set_header Host $host;
            proxy_set_header X-Real-IP $remote_addr;
        }}
    }}
}}
".Trim();

        return template;
    }

    // 替换模板变量与常见 include。
    private static string ApplyTemplate(string text, string host, int port, string apiHost, int apiPort, string root, string logsDir, string? mimeTypesPath, string tempDir, string clientBodyTemp, string proxyTemp, string fastcgiTemp, string uwsgiTemp, string scgiTemp)
    {
        var result = text
            .Replace("{{frontend_host}}", host, StringComparison.OrdinalIgnoreCase)
            .Replace("{{frontend_port}}", port.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{{backend_host}}", apiHost, StringComparison.OrdinalIgnoreCase)
            .Replace("{{backend_port}}", apiPort.ToString(), StringComparison.OrdinalIgnoreCase)
            .Replace("{{root}}", root, StringComparison.OrdinalIgnoreCase)
            .Replace("{{logs_dir}}", logsDir, StringComparison.OrdinalIgnoreCase)
            .Replace("{{temp_dir}}", tempDir, StringComparison.OrdinalIgnoreCase)
            .Replace("{{client_body_temp}}", clientBodyTemp, StringComparison.OrdinalIgnoreCase)
            .Replace("{{proxy_temp}}", proxyTemp, StringComparison.OrdinalIgnoreCase)
            .Replace("{{fastcgi_temp}}", fastcgiTemp, StringComparison.OrdinalIgnoreCase)
            .Replace("{{uwsgi_temp}}", uwsgiTemp, StringComparison.OrdinalIgnoreCase)
            .Replace("{{scgi_temp}}", scgiTemp, StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(mimeTypesPath))
        {
            var include = $"include \"{mimeTypesPath}\";";
            var lines = result.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("include", StringComparison.OrdinalIgnoreCase) &&
                    line.Contains("mime.types", StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = include;
                }
            }

            result = string.Join(Environment.NewLine, lines);
            result = result.Replace("{{mime_types}}", mimeTypesPath, StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }

    // Ensure nginx log directory exists.
    private static void EnsureNginxLogDir(string deployPath)
    {
        var logDir = Path.Combine(deployPath, "logs");
        Directory.CreateDirectory(logDir);
    }

    // Ensure nginx temp directories exist.
    private static void EnsureNginxTempDirs(string deployPath)
    {
        Directory.CreateDirectory(Path.Combine(deployPath, "temp"));
        Directory.CreateDirectory(Path.Combine(deployPath, "temp", "client_body_temp"));
        Directory.CreateDirectory(Path.Combine(deployPath, "temp", "proxy_temp"));
        Directory.CreateDirectory(Path.Combine(deployPath, "temp", "fastcgi_temp"));
        Directory.CreateDirectory(Path.Combine(deployPath, "temp", "uwsgi_temp"));
        Directory.CreateDirectory(Path.Combine(deployPath, "temp", "scgi_temp"));
    }

    // Try to locate nginx mime.types in install directory.
    private static string ResolveMimeTypesPath(string? nginxExePath)
    {
        if (string.IsNullOrWhiteSpace(nginxExePath))
        {
            return string.Empty;
        }

        var nginxDir = Path.GetDirectoryName(nginxExePath);
        if (string.IsNullOrWhiteSpace(nginxDir))
        {
            return string.Empty;
        }

        var confPath = Path.Combine(nginxDir, "conf", "mime.types");
        if (File.Exists(confPath))
        {
            return confPath.Replace("\\", "/");
        }

        var rootPath = Path.Combine(nginxDir, "mime.types");
        if (File.Exists(rootPath))
        {
            return rootPath.Replace("\\", "/");
        }

        return string.Empty;
    }

    // 构建 nginx 启动命令。
    private static string BuildNginxCommand(string? nginxExePath, string confPath, string prefixPath)
    {
        if (string.IsNullOrWhiteSpace(nginxExePath))
        {
            throw new InvalidOperationException("nginx.exe 路径不能为空。");
        }

        return $"\"{nginxExePath}\" -c \"{confPath}\" -p \"{prefixPath}\"";
    }
    // 解析命令行的可执行文件与参数。
    private static (string FileName, string Arguments) SplitCommandLine(string commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return ("", "");
        }

        var trimmed = commandLine.Trim();
        if (trimmed.StartsWith("\"", StringComparison.Ordinal))
        {
            var end = trimmed.IndexOf('"', 1);
            if (end > 1)
            {
                var fileName = trimmed.Substring(1, end - 1);
                var args = trimmed.Substring(end + 1).Trim();
                return (fileName, args);
            }
        }

        var firstSpace = trimmed.IndexOf(' ');
        if (firstSpace < 0)
        {
            return (trimmed, "");
        }

        return (trimmed.Substring(0, firstSpace), trimmed.Substring(firstSpace + 1).Trim());
    }

    // 尝试停止指定进程。
    private void TryKillProcess(int processId)
    {
        try
        {
            var process = Process.GetProcessById(processId);
            process.Kill(entireProcessTree: true);
            process.WaitForExit(5000);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "停止进程失败：{ProcessId}", processId);
        }
    }

    // 准备日志目录与文件路径。
    private static DeploymentResult PrepareLogFiles(string deployPath)
    {
        var logDir = Path.Combine(deployPath, "_logs");
        Directory.CreateDirectory(logDir);

        return new DeploymentResult
        {
            StdoutPath = Path.Combine(logDir, "deploy_stdout.log"),
            StderrPath = Path.Combine(logDir, "deploy_stderr.log")
        };
    }

    /// <summary>
    /// 清空后端控制台 stdout/stderr 日志，并返回本次启动使用的日志路径。
    /// </summary>
    private static DeploymentResult ClearBackendConsoleLogs(string deployPath)
    {
        var result = PrepareLogFiles(deployPath);
        foreach (var path in new[] { result.StdoutPath, result.StderrPath })
        {
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        }

        return result;
    }
}

