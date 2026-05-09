using CodeReleasePlatform.Web;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Security;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin", PermissionPolicies.AdminOrSoftwareOrField);

    options.Conventions.AuthorizeFolder("/Admin/Apps", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizeFolder("/Admin/AuditLogs", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizeFolder("/Admin/Deployments", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizeFolder("/Admin/Dicts", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizeFolder("/Admin/Environments", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizeFolder("/Admin/InstallerRuntime", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizeFolder("/Admin/SqlPackages", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizeFolder("/Admin/Starters", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizeFolder("/Admin/SystemCheck", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizeFolder("/Admin/Users", PermissionPolicies.AdminOnly);

    options.Conventions.AuthorizePage("/Admin/Releases/Upload", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizePage("/Admin/Installers/Create", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizePage("/Admin/Apps/Edit", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizePage("/Admin/Dicts/Edit", PermissionPolicies.AdminOrSoftware);
    options.Conventions.AuthorizePage("/Admin/Dicts/Items/Edit", PermissionPolicies.AdminOrSoftware);
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "crp_admin_auth";
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var userIdText = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var roleText = context.Principal?.FindFirstValue(ClaimTypes.Role);
                var versionText = context.Principal?.FindFirstValue(AuthClaimTypes.AuthVersion);
                if (!long.TryParse(userIdText, out var userId) || !long.TryParse(versionText, out var cookieVersion))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                await using var scope = context.HttpContext.RequestServices.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ReleaseDbContext>();
                var user = await db.RelAdminUsers
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == userId && !x.IsDeleted);

                var role = AdminUserAuthService.NormalizeRole(user?.RoleCode);
                var dbVersion = (user?.UpdatedAt ?? user?.CreatedAt)?.Ticks;
                if (user == null || !user.IsEnabled || role != roleText || dbVersion != cookieVersion)
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(PermissionPolicies.AdminOnly, policy =>
        policy.RequireRole(AppRoles.Admin));

    options.AddPolicy(PermissionPolicies.AdminOrSoftwareOrField, policy =>
        policy.RequireRole(AppRoles.Admin, AppRoles.Software, AppRoles.Field));

    options.AddPolicy(PermissionPolicies.AdminOrSoftware, policy =>
        policy.RequireRole(AppRoles.Admin, AppRoles.Software));
});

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
builder.Services.AddScoped<ReleasePrepareService>();
builder.Services.AddScoped<CodeReleasePlatform.Web.Services.InstallerPackageService>();
builder.Services.AddScoped<AdminUserAuthService>();
builder.Services.AddScoped<AuditLogService>();
builder.Services.AddScoped<SystemSettingService>();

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
    public string DeployRoot { get; set; } = @"D:\Deploy\apps";
}
