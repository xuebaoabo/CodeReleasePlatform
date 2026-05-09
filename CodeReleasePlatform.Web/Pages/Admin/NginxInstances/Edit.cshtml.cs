using System.ComponentModel.DataAnnotations;
using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using CodeReleasePlatform.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Pages.Admin.NginxInstances;

/// <summary>
/// NGINX 新增与编辑页面模型，负责保存系统级 NGINX 实例配置。
/// </summary>
public class EditModel : PageModel
{
    private readonly ReleaseDbContext _db;
    private readonly AuditLogService _auditLog;

    /// <summary>
    /// 初始化 NGINX 新增与编辑页面模型依赖。
    /// </summary>
    public EditModel(ReleaseDbContext db, AuditLogService auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    public bool IsCreate => Id <= 0 && Input.Id <= 0;

    /// <summary>
    /// NGINX 配置表单输入模型。
    /// </summary>
    public class InputModel
    {
        public long Id { get; set; }

        [Required(ErrorMessage = "请填写名称。")]
        [StringLength(64)]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "请填写 nginx.exe 路径。")]
        [StringLength(512)]
        public string NginxExePath { get; set; } = string.Empty;

        [StringLength(512)]
        public string? NginxRoot { get; set; }

        [StringLength(64)]
        public string? Version { get; set; }

        [StringLength(512)]
        public string? Remark { get; set; }

        public bool IsDefault { get; set; }

        public bool IsEnabled { get; set; } = true;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    /// <summary>
    /// 加载新增或编辑页面。
    /// </summary>
    public async Task<IActionResult> OnGetAsync()
    {
        if (IsCreate)
        {
            return Page();
        }

        var entity = await _db.RelNginxInstances
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == Id && !x.IsDeleted);
        if (entity == null)
        {
            return NotFound();
        }

        Input = new InputModel
        {
            Id = entity.Id,
            Name = entity.Name,
            NginxExePath = entity.NginxExePath,
            NginxRoot = entity.NginxRoot,
            Version = entity.Version,
            Remark = entity.Remark,
            IsDefault = entity.IsDefault,
            IsEnabled = entity.IsEnabled
        };

        return Page();
    }

    /// <summary>
    /// 保存 NGINX 实例配置，并在需要时维护唯一默认实例。
    /// </summary>
    public async Task<IActionResult> OnPostAsync()
    {
        var exePath = Input.NginxExePath?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            ModelState.AddModelError("Input.NginxExePath", "nginx.exe 路径不能为空。");
        }
        else if (!System.IO.File.Exists(exePath))
        {
            ModelState.AddModelError("Input.NginxExePath", "nginx.exe 文件不存在。");
        }

        var name = Input.Name?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(name))
        {
            var duplicated = await _db.RelNginxInstances
                .AsNoTracking()
                .AnyAsync(x => !x.IsDeleted && x.Name == name && x.Id != Input.Id);
            if (duplicated)
            {
                ModelState.AddModelError("Input.Name", "NGINX 名称已存在。");
            }
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var nginxRoot = string.IsNullOrWhiteSpace(Input.NginxRoot)
            ? Path.GetDirectoryName(exePath)
            : Input.NginxRoot.Trim();

        RelNginxInstance entity;
        if (IsCreate)
        {
            entity = new RelNginxInstance
            {
                Name = name,
                NginxExePath = exePath,
                NginxRoot = nginxRoot,
                Version = Input.Version?.Trim(),
                Remark = Input.Remark?.Trim(),
                IsDefault = Input.IsDefault,
                IsEnabled = Input.IsEnabled,
                IsDeleted = false,
                CreatedAt = DateTime.Now
            };
            _db.RelNginxInstances.Add(entity);
        }
        else
        {
            entity = await _db.RelNginxInstances.FirstOrDefaultAsync(x => x.Id == Input.Id && !x.IsDeleted)
                ?? throw new InvalidOperationException("NGINX 配置不存在。");
            entity.Name = name;
            entity.NginxExePath = exePath;
            entity.NginxRoot = nginxRoot;
            entity.Version = Input.Version?.Trim();
            entity.Remark = Input.Remark?.Trim();
            entity.IsDefault = Input.IsDefault;
            entity.IsEnabled = Input.IsEnabled;
            entity.UpdatedAt = DateTime.Now;
        }

        if (entity.IsDefault)
        {
            entity.IsEnabled = true;

            var others = await _db.RelNginxInstances
                .Where(x => !x.IsDeleted && x.Id != entity.Id)
                .ToListAsync();
            foreach (var item in others)
            {
                item.IsDefault = false;
                item.UpdatedAt = DateTime.Now;
            }
        }

        await _db.SaveChangesAsync();

        await _auditLog.WriteAsync(
            action: IsCreate ? "nginx_instance_create" : "nginx_instance_edit",
            targetType: "nginx_instance",
            targetId: entity.Id,
            httpContext: HttpContext,
            detail: new
            {
                entity.Name,
                entity.NginxExePath,
                entity.NginxRoot,
                entity.Version,
                entity.IsDefault,
                entity.IsEnabled
            });

        return RedirectToPage("/Admin/NginxInstances/Index");
    }
}
