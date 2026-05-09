using System.IO.Compression;

namespace CodeReleasePlatform.Web.Infrastructure;

/// <summary>
/// 启动器包结构校验工具，避免源码包或调试目录被上传为运行包。
/// </summary>
public static class StarterPackageValidator
{
    private static readonly string[] ForbiddenPrefixes =
    {
        ".svn/",
        ".vs/",
        "packages/",
        "obj/",
        "bin/debug/",
        "bin/release/",
        "startprogram/bin/",
        "backprogram/",
        "foreprogram/"
    };

    /// <summary>
    /// 校验启动器 zip 是否符合平台安装模板所需的根目录结构。
    /// </summary>
    public static void Validate(string zipPath)
    {
        if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
        {
            throw new InvalidOperationException("启动器 zip 文件不存在。");
        }

        using var archive = ZipFile.OpenRead(zipPath);
        var entries = archive.Entries
            .Where(x => !string.IsNullOrWhiteSpace(x.Name))
            .Select(x => NormalizeEntryName(x.FullName))
            .ToList();

        if (!entries.Any(x => string.Equals(x, "startprogram.exe", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("启动器 zip 根目录必须直接包含 StartProgram.exe。");
        }

        var forbidden = entries.FirstOrDefault(IsForbiddenEntry);
        if (!string.IsNullOrWhiteSpace(forbidden))
        {
            throw new InvalidOperationException($"启动器 zip 包含不应上传的目录或文件：{forbidden}");
        }
    }

    /// <summary>
    /// 标准化 zip 内部路径。
    /// </summary>
    private static string NormalizeEntryName(string entryName)
    {
        return entryName.Replace('\\', '/').TrimStart('/').ToLowerInvariant();
    }

    /// <summary>
    /// 判断 zip 条目是否属于源码、调试输出或运行缓存。
    /// </summary>
    private static bool IsForbiddenEntry(string entryName)
    {
        if (entryName.EndsWith("/startprogram.zip", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(entryName, "startprogram.zip", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (entryName.Contains("/startprogram.exe.webview2/", StringComparison.OrdinalIgnoreCase) ||
            entryName.StartsWith("startprogram.exe.webview2/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return ForbiddenPrefixes.Any(prefix => entryName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }
}
