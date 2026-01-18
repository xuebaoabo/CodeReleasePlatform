using CodeReleasePlatform.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Data;

public partial class ReleaseDbContext
{
    // DB First 生成文件不改，这里补充扩展映射。
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RelEnvironment>(entity =>
        {
            entity.Property(e => e.DeployRoot)
                .HasMaxLength(512)
                .HasColumnName("deploy_root");
            entity.Property(e => e.StartCommand)
                .HasMaxLength(512)
                .HasColumnName("start_command");
            entity.Property(e => e.AppId)
                .HasColumnName("app_id");
            entity.Property(e => e.EnvScope)
                .HasColumnName("env_scope");
        });

        modelBuilder.Entity<RelRelease>(entity =>
        {
            entity.Property(e => e.PackageType)
                .HasColumnName("package_type");
        });

        modelBuilder.Entity<RelDeployment>(entity =>
        {
            entity.Property(e => e.StartCommand)
                .HasMaxLength(512)
                .HasColumnName("start_command");
            entity.Property(e => e.ProcessId)
                .HasColumnName("process_id");
            entity.Property(e => e.NginxExePath)
                .HasMaxLength(512)
                .HasColumnName("nginx_exe_path");
            entity.Property(e => e.NginxConfText)
                .HasColumnName("nginx_conf_text");
            entity.Property(e => e.FrontendHost)
                .HasMaxLength(128)
                .HasColumnName("frontend_host");
            entity.Property(e => e.FrontendPort)
                .HasColumnName("frontend_port");
            entity.Property(e => e.BackendHost)
                .HasMaxLength(128)
                .HasColumnName("backend_host");
        });
    }
}
