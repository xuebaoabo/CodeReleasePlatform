using CodeReleasePlatform.Web;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin");
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.Cookie.Name = "crp_admin_auth";
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();

builder.Services.AddDbContext<ReleaseDbContext>(opt =>
{
    opt.UseSqlServer(builder.Configuration.GetConnectionString("Default"));
});

// Kestrel request body limit (match FormOptions)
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

// Deployment related services
builder.Services.AddScoped<CodeReleasePlatform.Web.Services.DeploymentService>();
builder.Services.AddScoped<CodeReleasePlatform.Web.Services.InstallerPackageService>();
builder.Services.AddScoped<AdminUserAuthService>();
builder.Services.AddScoped<AuditLogService>();

var app = builder.Build();

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();

app.MapGet("/", ctx =>
{
    ctx.Response.Redirect("/Admin");
    return Task.CompletedTask;
});

app.Run();

/// <summary>
/// 存储目录配置项。
/// </summary>
public class StorageOptions
{
    public string PackageRoot { get; set; } = @"D:\Deploy\packages";
    public string InstallerRoot { get; set; } = @"D:\Deploy\installers";
    public string SqlRoot { get; set; } = @"D:\Deploy\installers\sql";
}
