using CodeReleasePlatform.Web;
using CodeReleasePlatform.Web.Data;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

builder.Services.AddDbContext<ReleaseDbContext>(opt =>
{
    opt.UseSqlServer(builder.Configuration.GetConnectionString("Default"));
});

// Kestrel 请求体大小上限（与 FormOptions 一致）。
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 1024L * 1024L * 1024L; // 1GB
});

builder.Services.Configure<FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = 1024L * 1024L * 1024L; // 1GB
});
builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection("Storage"));
builder.Services.Configure<InstallerBuildOptions>(builder.Configuration.GetSection("Installer"));
// 部署服务（本地解压并启动）。
builder.Services.AddScoped<CodeReleasePlatform.Web.Services.DeploymentService>();
builder.Services.AddScoped<CodeReleasePlatform.Web.Services.InstallerPackageService>();

var app = builder.Build();

app.UseStaticFiles();
app.UseRouting();
app.MapRazorPages();

app.MapGet("/", ctx =>
{
    ctx.Response.Redirect("/Admin");
    return Task.CompletedTask;
});

app.Run();

public class StorageOptions
{
    public string PackageRoot { get; set; } = @"D:\Deploy\packages";
    public string InstallerRoot { get; set; } = @"D:\Deploy\installers";
    public string SqlRoot { get; set; } = @"D:\Deploy\installers\sql";
}
