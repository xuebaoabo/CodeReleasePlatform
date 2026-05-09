using CodeReleasePlatform.Web.Infrastructure;
using CodeReleasePlatform.Web.Security;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace CodeReleasePlatform.Web.Pages.Admin.InstallerRuntime;

/// <summary>
/// 安装器运行时管理页面模型，负责上传、展示和下载运行时 EXE。
/// </summary>
public class IndexModel : PageModel
{
    private static readonly string[] AllowedExtensions = { ".exe" };
    private readonly StorageOptions _storage;
    private readonly IConfiguration _config;
    private readonly SystemSettingService _settings;

    /// <summary>
    /// 初始化安装器运行时管理页面依赖。
    /// </summary>
    public IndexModel(IOptions<StorageOptions> storage, IConfiguration config, SystemSettingService settings)
    {
        _storage = storage.Value;
        _config = config;
        _settings = settings;
    }

    [BindProperty]
    public IFormFile? RuntimeFile { get; set; }

    public string? CurrentRuntimePath { get; set; }
    public string? CurrentRuntimeSha256 { get; set; }
    public long? CurrentRuntimeSize { get; set; }
    public DateTime? CurrentRuntimeUpdatedAt { get; set; }
    public string? ResultMessage { get; set; }
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// 加载当前运行时文件信息。
    /// </summary>
    public async Task OnGetAsync()
    {
        await LoadCurrentAsync();
    }

    /// <summary>
    /// 下载当前运行时 EXE。
    /// </summary>
    public async Task<IActionResult> OnGetDownloadAsync()
    {
        var path = await ResolveRuntimePathAsync();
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

    /// <summary>
    /// 上传新的运行时 EXE，并写入系统配置表。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        await LoadCurrentAsync();

        if (RuntimeFile == null || RuntimeFile.Length <= 0)
        {
            ErrorMessage = "请选择运行时 EXE 文件。";
            return Page();
        }

        if (string.IsNullOrWhiteSpace(_storage.InstallerRoot))
        {
            ErrorMessage = "Storage:InstallerRoot 未配置。";
            return Page();
        }

        var runtimeDir = Path.Combine(_storage.InstallerRoot, "runtime");
        SavedUploadFile? savedFile = null;
        try
        {
            savedFile = await FileUploadHelper.SaveAsync(RuntimeFile, runtimeDir, AllowedExtensions, HttpContext.RequestAborted);
            ValidateRuntimeExe(savedFile.FilePath);
        }
        catch (InvalidOperationException ex)
        {
            if (savedFile != null && System.IO.File.Exists(savedFile.FilePath))
            {
                System.IO.File.Delete(savedFile.FilePath);
            }

            ErrorMessage = ex.Message;
            return Page();
        }

        await _settings.SetValueAsync(
            SystemSettingKeys.InstallerRuntimeExePath,
            savedFile!.FilePath,
            "安装器运行时 EXE 路径",
            User.Identity?.Name);

        SetCurrentFromFile(savedFile.FilePath, savedFile.FileSize, savedFile.Sha256);
        ResultMessage = "上传成功，已更新数据库中的运行时路径。";
        return Page();
    }

    /// <summary>
    /// 从系统配置或 appsettings 加载当前运行时信息。
    /// </summary>
    private async Task LoadCurrentAsync()
    {
        var path = await ResolveRuntimePathAsync();
        CurrentRuntimePath = path;
        if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path))
        {
            return;
        }

        var info = new FileInfo(path);
        CurrentRuntimeSize = info.Length;
        CurrentRuntimeUpdatedAt = info.LastWriteTime;
        CurrentRuntimeSha256 = await ComputeFileHashAsync(path);
    }

    /// <summary>
    /// 设置当前运行时展示信息。
    /// </summary>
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

    /// <summary>
    /// 解析运行时路径，数据库配置优先，appsettings 兜底。
    /// </summary>
    private async Task<string?> ResolveRuntimePathAsync()
    {
        var dbPath = await _settings.GetValueAsync(SystemSettingKeys.InstallerRuntimeExePath);
        return string.IsNullOrWhiteSpace(dbPath) ? _config["Installer:RuntimeExePath"] : dbPath;
    }

    /// <summary>
    /// 计算指定文件的 SHA256。
    /// </summary>
    private static async Task<string> ComputeFileHashAsync(string filePath)
    {
        await using var fs = System.IO.File.OpenRead(filePath);
        var hash = await System.Security.Cryptography.SHA256.HashDataAsync(fs);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// 校验上传的安装器运行时是否为基础 Windows EXE。
    /// </summary>
    private static void ValidateRuntimeExe(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
        {
            throw new InvalidOperationException("运行时 EXE 文件不存在。");
        }

        using var fs = System.IO.File.OpenRead(filePath);
        if (fs.Length < 2)
        {
            throw new InvalidOperationException("运行时 EXE 文件为空或损坏。");
        }

        if (fs.ReadByte() != 'M' || fs.ReadByte() != 'Z')
        {
            throw new InvalidOperationException("运行时文件不是有效的 Windows EXE。");
        }
    }
}
