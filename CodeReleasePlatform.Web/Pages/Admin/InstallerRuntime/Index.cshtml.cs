using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using CodeReleasePlatform.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.InstallerRuntime;

public class IndexModel : PageModel
{
    private readonly StorageOptions _storage;
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _config;

    public IndexModel(IOptions<StorageOptions> storage, IWebHostEnvironment env, IConfiguration config)
    {
        _storage = storage.Value;
        _env = env;
        _config = config;
    }

    [BindProperty]
    public IFormFile? RuntimeFile { get; set; }

    public string? CurrentRuntimePath { get; set; }
    public string? CurrentRuntimeSha256 { get; set; }
    public long? CurrentRuntimeSize { get; set; }
    public DateTime? CurrentRuntimeUpdatedAt { get; set; }
    public string? ResultMessage { get; set; }
    public string? ErrorMessage { get; set; }

    public async Task OnGetAsync()
    {
        await LoadCurrentAsync();
    }

    public async Task<IActionResult> OnGetDownloadAsync()
    {
        var path = _config["Installer:RuntimeExePath"];
        if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
        {
            return NotFound();
        }

        var fileName = Path.GetFileName(path);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "installer_runtime.exe";
        }

        return PhysicalFile(path, "application/octet-stream", fileName);
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadCurrentAsync();

        if (RuntimeFile == null || RuntimeFile.Length <= 0)
        {
            ErrorMessage = "请选择运行时 EXE 文件。";
            return Page();
        }

        if (!RuntimeFile.FileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            ErrorMessage = "只支持 .exe 文件。";
            return Page();
        }

        if (string.IsNullOrWhiteSpace(_storage.InstallerRoot))
        {
            ErrorMessage = "Storage:InstallerRoot 未配置。";
            return Page();
        }

        var runtimeDir = Path.Combine(_storage.InstallerRoot, "runtime");
        Directory.CreateDirectory(runtimeDir);

        var baseName = Path.GetFileNameWithoutExtension(RuntimeFile.FileName);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "installer_runtime";
        }

        var fileName = $"{baseName}_{DateTime.Now:yyyyMMddHHmmss}.exe";
        var fullPath = Path.Combine(runtimeDir, fileName);

        await using (var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await RuntimeFile.CopyToAsync(fs);
        }

        var (size, sha256) = await ComputeFileHashAsync(fullPath);
        UpdateRuntimePath(fullPath);
        SetCurrentFromFile(fullPath, size, sha256);

        ResultMessage = "上传成功，已更新运行时路径。";
        return Page();
    }

    private async Task LoadCurrentAsync()
    {
        var path = _config["Installer:RuntimeExePath"];
        if (string.IsNullOrWhiteSpace(path))
        {
            CurrentRuntimePath = null;
            return;
        }

        CurrentRuntimePath = path;
        if (!System.IO.File.Exists(path))
        {
            return;
        }

        var info = new FileInfo(path);
        CurrentRuntimeSize = info.Length;
        CurrentRuntimeUpdatedAt = info.LastWriteTime;
        var (_, sha) = await ComputeFileHashAsync(path);
        CurrentRuntimeSha256 = sha;
    }

    private void SetCurrentFromFile(string path, long size, string sha256)
    {
        CurrentRuntimePath = path;
        CurrentRuntimeSize = size;
        CurrentRuntimeSha256 = sha256;
        if (System.IO.File.Exists(path))
        {
            CurrentRuntimeUpdatedAt = System.IO.File.GetLastWriteTime(path);
        }
    }

    private void UpdateRuntimePath(string fullPath)
    {
        var settingsPath = Path.Combine(_env.ContentRootPath, "appsettings.json");
        if (!System.IO.File.Exists(settingsPath))
        {
            return;
        }

        var root = JsonNode.Parse(System.IO.File.ReadAllText(settingsPath)) as JsonObject ?? new JsonObject();
        var installer = root["Installer"] as JsonObject ?? new JsonObject();
        installer["RuntimeExePath"] = fullPath;
        root["Installer"] = installer;

        var options = new JsonSerializerOptions { WriteIndented = true };
        System.IO.File.WriteAllText(settingsPath, root.ToJsonString(options), new UTF8Encoding(false));
    }

    private static async Task<(long Size, string Sha256)> ComputeFileHashAsync(string filePath)
    {
        await using var fs = System.IO.File.OpenRead(filePath);
        var size = fs.Length;
        var hash = await SHA256.HashDataAsync(fs);
        var sha256 = Convert.ToHexString(hash).ToLowerInvariant();
        return (size, sha256);
    }
}
