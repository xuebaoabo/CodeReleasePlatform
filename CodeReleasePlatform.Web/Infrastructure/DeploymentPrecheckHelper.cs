using System.Net;
using System.Net.Sockets;

namespace CodeReleasePlatform.Web.Infrastructure;

/// <summary>
/// 部署前检查公共工具，集中处理端口与目录这类基础校验。
/// </summary>
public static class DeploymentPrecheckHelper
{
    /// <summary>
    /// 检查 TCP 端口是否可监听。
    /// </summary>
    public static bool IsTcpPortAvailable(string? host, int port, out string message)
    {
        if (port <= 0 || port > 65535)
        {
            message = "端口必须在 1 到 65535 之间。";
            return false;
        }

        var address = ResolveListenAddress(host);
        TcpListener? listener = null;
        try
        {
            listener = new TcpListener(address, port);
            listener.Start();
            message = "端口可用。";
            return true;
        }
        catch (SocketException)
        {
            message = $"端口 {port} 已被占用或当前账号无权监听。";
            return false;
        }
        finally
        {
            listener?.Stop();
        }
    }

    /// <summary>
    /// 检查部署目录或其父目录是否可创建。
    /// </summary>
    public static bool CanPrepareDeployDirectory(string deployPath, out string message)
    {
        if (string.IsNullOrWhiteSpace(deployPath))
        {
            message = "部署路径不能为空。";
            return false;
        }

        try
        {
            var fullPath = Path.GetFullPath(deployPath);
            var target = Directory.Exists(fullPath)
                ? fullPath
                : Path.GetDirectoryName(fullPath);
            if (string.IsNullOrWhiteSpace(target))
            {
                message = "部署路径不合法。";
                return false;
            }

            Directory.CreateDirectory(target);
            message = "部署目录可用。";
            return true;
        }
        catch (Exception ex)
        {
            message = $"部署目录不可用：{ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// 将页面填写的监听地址转换成 TcpListener 使用的地址。
    /// </summary>
    private static IPAddress ResolveListenAddress(string? host)
    {
        if (string.IsNullOrWhiteSpace(host) ||
            string.Equals(host.Trim(), "0.0.0.0", StringComparison.OrdinalIgnoreCase))
        {
            return IPAddress.Any;
        }

        return IPAddress.TryParse(host.Trim(), out var address)
            ? address
            : IPAddress.Loopback;
    }
}
