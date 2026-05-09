using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;

namespace CodeReleasePlatform.Web.Infrastructure;

/// <summary>
/// 上传文件保存工具，统一处理扩展名校验、落盘与 SHA256 计算。
/// </summary>
public static class FileUploadHelper
{
    /// <summary>
    /// 保存上传文件到指定目录，并返回文件路径、大小与 SHA256。
    /// </summary>
    public static async Task<SavedUploadFile> SaveAsync(
        IFormFile file,
        string targetDirectory,
        IReadOnlyCollection<string> allowedExtensions,
        CancellationToken cancellationToken = default)
    {
        if (file == null || file.Length <= 0)
        {
            throw new InvalidOperationException("请选择要上传的文件。");
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext) || !allowedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"仅允许上传 {string.Join("/", allowedExtensions)} 文件。");
        }

        Directory.CreateDirectory(targetDirectory);

        var fileName = $"{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(targetDirectory, fileName);

        long size;
        await using (var fs = File.Create(fullPath))
        {
            await file.CopyToAsync(fs, cancellationToken);
            size = fs.Length;
        }

        await using var readStream = File.OpenRead(fullPath);
        var hash = await SHA256.HashDataAsync(readStream, cancellationToken);

        return new SavedUploadFile
        {
            FilePath = fullPath,
            FileSize = size,
            Sha256 = Convert.ToHexString(hash).ToLowerInvariant()
        };
    }
}

/// <summary>
/// 上传文件保存后的基础信息。
/// </summary>
public sealed class SavedUploadFile
{
    public string FilePath { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public string Sha256 { get; set; } = string.Empty;
}
