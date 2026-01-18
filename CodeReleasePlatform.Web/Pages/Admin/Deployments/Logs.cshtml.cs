using CodeReleasePlatform.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.Deployments;

// 部署日志查看页。
public class LogsModel : PageModel
{
    private readonly ReleaseDbContext _db;

    public LogsModel(ReleaseDbContext db)
    {
        _db = db;
    }

    [BindProperty(SupportsGet = true)]
    public long DeploymentId { get; set; }

    public string HeaderText { get; set; } = "";
    public string StdoutText { get; set; } = "";
    public string StderrText { get; set; } = "";
    public string? ErrorMessage { get; set; }

    // 加载日志内容。
    public async Task<IActionResult> OnGetAsync()
    {
        if (DeploymentId <= 0)
        {
            ErrorMessage = "部署记录不存在。";
            return Page();
        }

        var deployment = await _db.RelDeployments
            .AsNoTracking()
            .Include(d => d.Release)
            .ThenInclude(r => r.App)
            .FirstOrDefaultAsync(d => d.Id == DeploymentId);
        if (deployment == null)
        {
            ErrorMessage = "部署记录不存在。";
            return Page();
        }

        HeaderText = $"{deployment.Release.App.AppKey} {deployment.Release.Version}";

        if (string.IsNullOrWhiteSpace(deployment.DeployPath))
        {
            ErrorMessage = "部署路径为空。";
            return Page();
        }

        var logDir = Path.Combine(deployment.DeployPath, "_logs");
        var stdoutPath = Path.Combine(logDir, "deploy_stdout.log");
        var stderrPath = Path.Combine(logDir, "deploy_stderr.log");

        StdoutText = ReadLastLines(stdoutPath, 200);
        StderrText = ReadLastLines(stderrPath, 200);
        return Page();
    }

    // 读取日志末尾行，避免大文件卡顿。
    private static string ReadLastLines(string path, int maxLines)
    {
        if (!System.IO.File.Exists(path))
        {
            return "日志文件不存在。";
        }

        var queue = new Queue<string>(maxLines);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (queue.Count == maxLines)
            {
                queue.Dequeue();
            }
            queue.Enqueue(line);
        }

        return string.Join(Environment.NewLine, queue);
    }
}
