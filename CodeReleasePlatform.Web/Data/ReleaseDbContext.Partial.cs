using CodeReleasePlatform.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Data;

/// <summary>
/// DbContext 扩展映射，承载 DB First 生成代码之外的自定义实体配置。
/// </summary>
public partial class ReleaseDbContext
{
    public virtual DbSet<RelAdminUser> RelAdminUsers { get; set; } = default!;
    public virtual DbSet<RelInstallerPackage> RelInstallerPackages { get; set; } = default!;
    public virtual DbSet<RelSqlPackage> RelSqlPackages { get; set; } = default!;
    public virtual DbSet<RelStarterPackage> RelStarterPackages { get; set; } = default!;

    // DB First 鐢熸垚鏂囦欢涓嶆敼锛岃繖閲岃ˉ鍏呮墿灞曟槧灏勩€?
    /// <summary>
    /// 自定义实体与字段映射配置入口。
    /// </summary>
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RelAdminUser>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__rel_admin_user__3213E83F");

            entity.ToTable("rel_admin_user");

            entity.HasIndex(e => e.Username, "ux_rel_admin_user_username").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Username)
                .HasMaxLength(64)
                .HasColumnName("username");
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(256)
                .HasColumnName("password_hash");
            entity.Property(e => e.DisplayName)
                .HasMaxLength(128)
                .HasColumnName("display_name");
            entity.Property(e => e.RoleCode)
                .HasMaxLength(32)
                .HasDefaultValue("software")
                .HasColumnName("role_code");
            entity.Property(e => e.IsEnabled)
                .HasDefaultValue(true)
                .HasColumnName("is_enabled");
            entity.Property(e => e.IsDeleted)
                .HasDefaultValue(false)
                .HasColumnName("is_deleted");
            entity.Property(e => e.LastLoginAt).HasColumnName("last_login_at");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.Rv)
                .IsRowVersion()
                .IsConcurrencyToken()
                .HasColumnName("rv");
        });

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
            entity.HasIndex(e => new { e.AppId, e.Version, e.PackageType }, "ux_rel_release_app_version_type").IsUnique();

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

        modelBuilder.Entity<RelInstallerPackage>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__rel_installer_package__3213E83F");

            entity.ToTable("rel_installer_package");

            entity.HasIndex(e => e.AppId, "ix_rel_installer_package_app");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AppId).HasColumnName("app_id");
            entity.Property(e => e.BackReleaseId).HasColumnName("back_release_id");
            entity.Property(e => e.FrontReleaseId).HasColumnName("front_release_id");
            entity.Property(e => e.StartPackageId).HasColumnName("start_package_id");
            entity.Property(e => e.ManifestJson).HasColumnName("manifest_json");
            entity.Property(e => e.PackagePath)
                .HasMaxLength(512)
                .HasColumnName("package_path");
            entity.Property(e => e.PackageSha256)
                .HasMaxLength(64)
                .IsUnicode(false)
                .IsFixedLength()
                .HasColumnName("package_sha256");
            entity.Property(e => e.PackageSize).HasColumnName("package_size");
            entity.Property(e => e.GeneratedBy)
                .HasMaxLength(64)
                .HasColumnName("generated_by");
            entity.Property(e => e.GeneratedAt)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnName("generated_at");
            entity.Property(e => e.IsDeleted).HasColumnName("is_deleted");
            entity.Property(e => e.Rv)
                .IsRowVersion()
                .IsConcurrencyToken()
                .HasColumnName("rv");

            entity.HasOne(d => d.App).WithMany(p => p.RelInstallerPackages)
                .HasForeignKey(d => d.AppId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_rel_installer_package_app");

            entity.HasOne(d => d.FrontRelease).WithMany()
                .HasForeignKey(d => d.FrontReleaseId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_rel_installer_package_front_release");

            entity.HasOne(d => d.BackRelease).WithMany()
                .HasForeignKey(d => d.BackReleaseId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_rel_installer_package_back_release");

            entity.HasOne(d => d.StartPackage).WithMany()
                .HasForeignKey(d => d.StartPackageId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_rel_installer_package_start_package");
        });

        modelBuilder.Entity<RelStarterPackage>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__rel_starter_package__3213E83F");

            entity.ToTable("rel_starter_package");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name)
                .HasMaxLength(128)
                .HasColumnName("name");
            entity.Property(e => e.Description)
                .HasMaxLength(256)
                .HasColumnName("description");
            entity.Property(e => e.PackagePath)
                .HasMaxLength(512)
                .HasColumnName("package_path");
            entity.Property(e => e.PackageSha256)
                .HasMaxLength(64)
                .IsUnicode(false)
                .IsFixedLength()
                .HasColumnName("package_sha256");
            entity.Property(e => e.PackageSize).HasColumnName("package_size");
            entity.Property(e => e.UploadedBy)
                .HasMaxLength(64)
                .HasColumnName("uploaded_by");
            entity.Property(e => e.UploadedAt)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnName("uploaded_at");
            entity.Property(e => e.IsDeleted).HasColumnName("is_deleted");
            entity.Property(e => e.Rv)
                .IsRowVersion()
                .IsConcurrencyToken()
                .HasColumnName("rv");
        });

        modelBuilder.Entity<RelSqlPackage>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__rel_sql_package__3213E83F");

            entity.ToTable("rel_sql_package");

            entity.HasIndex(e => new { e.Version, e.Edition }, "ix_rel_sql_package_version_edition");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name)
                .HasMaxLength(128)
                .HasColumnName("name");
            entity.Property(e => e.Version)
                .HasMaxLength(32)
                .HasColumnName("version");
            entity.Property(e => e.Edition)
                .HasMaxLength(32)
                .HasColumnName("edition");
            entity.Property(e => e.PackagePath)
                .HasMaxLength(512)
                .HasColumnName("package_path");
            entity.Property(e => e.PackageSha256)
                .HasMaxLength(64)
                .IsUnicode(false)
                .IsFixedLength()
                .HasColumnName("package_sha256");
            entity.Property(e => e.PackageSize).HasColumnName("package_size");
            entity.Property(e => e.IsEnabled)
                .HasDefaultValue(true)
                .HasColumnName("is_enabled");
            entity.Property(e => e.IsDeleted)
                .HasDefaultValue(false)
                .HasColumnName("is_deleted");
            entity.Property(e => e.UploadedBy)
                .HasMaxLength(64)
                .HasColumnName("uploaded_by");
            entity.Property(e => e.UploadedAt)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnName("uploaded_at");
            entity.Property(e => e.Rv)
                .IsRowVersion()
                .IsConcurrencyToken()
                .HasColumnName("rv");
        });
    }
}


