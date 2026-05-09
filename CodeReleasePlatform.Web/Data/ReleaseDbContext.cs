using System;
using System.Collections.Generic;
using CodeReleasePlatform.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Data;

public partial class ReleaseDbContext : DbContext
{
    public ReleaseDbContext(DbContextOptions<ReleaseDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<RelApp> RelApps { get; set; }

    public virtual DbSet<RelAuditLog> RelAuditLogs { get; set; }

    public virtual DbSet<RelDeployment> RelDeployments { get; set; }

    public virtual DbSet<RelEnvironment> RelEnvironments { get; set; }

    public virtual DbSet<RelRelease> RelReleases { get; set; }

    public virtual DbSet<SysDictItem> SysDictItems { get; set; }

    public virtual DbSet<SysDictType> SysDictTypes { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RelApp>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__rel_app__3213E83F11D723ED");

            entity.ToTable("rel_app");

            entity.HasIndex(e => e.AppKey, "ux_rel_app_key").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AppKey)
                .HasMaxLength(64)
                .HasColumnName("app_key");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnName("created_at");
            entity.Property(e => e.Description)
                .HasMaxLength(512)
                .HasColumnName("description");
            entity.Property(e => e.IsEnabled)
                .HasDefaultValue(true)
                .HasColumnName("is_enabled");
            entity.Property(e => e.Name)
                .HasMaxLength(128)
                .HasColumnName("name");
            entity.Property(e => e.Rv)
                .IsRowVersion()
                .IsConcurrencyToken()
                .HasColumnName("rv");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<RelAuditLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__rel_audi__3213E83FF3002EB8");

            entity.ToTable("rel_audit_log");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Action)
                .HasMaxLength(64)
                .HasColumnName("action");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnName("created_at");
            entity.Property(e => e.DetailJson).HasColumnName("detail_json");
            entity.Property(e => e.Ip)
                .HasMaxLength(64)
                .HasColumnName("ip");
            entity.Property(e => e.Operator)
                .HasMaxLength(64)
                .HasColumnName("operator");
            entity.Property(e => e.TargetId).HasColumnName("target_id");
            entity.Property(e => e.TargetType)
                .HasMaxLength(64)
                .HasColumnName("target_type");
        });

        modelBuilder.Entity<RelDeployment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__rel_depl__3213E83F88CC548E");

            entity.ToTable("rel_deployment");

            entity.HasIndex(e => new { e.EnvId, e.Status }, "ix_rel_deployment_env_status");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.BackendPort).HasColumnName("backend_port");
            entity.Property(e => e.DeployPath)
                .HasMaxLength(512)
                .HasColumnName("deploy_path");
            entity.Property(e => e.EnvId).HasColumnName("env_id");
            entity.Property(e => e.ErrorMessage)
                .HasMaxLength(1024)
                .HasColumnName("error_message");
            entity.Property(e => e.FinishedAt).HasColumnName("finished_at");
            entity.Property(e => e.Operator)
                .HasMaxLength(64)
                .HasColumnName("operator");
            entity.Property(e => e.PublicUrl)
                .HasMaxLength(512)
                .HasColumnName("public_url");
            entity.Property(e => e.ReleaseId).HasColumnName("release_id");
            entity.Property(e => e.Rv)
                .IsRowVersion()
                .IsConcurrencyToken()
                .HasColumnName("rv");
            entity.Property(e => e.StartedAt).HasColumnName("started_at");
            entity.Property(e => e.Status).HasColumnName("status");

            entity.HasOne(d => d.Env).WithMany(p => p.RelDeployments)
                .HasForeignKey(d => d.EnvId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_rel_deployment_env");

            entity.HasOne(d => d.Release).WithMany(p => p.RelDeployments)
                .HasForeignKey(d => d.ReleaseId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_rel_deployment_release");
        });

        modelBuilder.Entity<RelEnvironment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__rel_envi__3213E83FEF268717");

            entity.ToTable("rel_environment");

            entity.HasIndex(e => new { e.AppId, e.EnvScope, e.EnvKey }, "ux_rel_env_app_scope_key").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.BaseUrl)
                .HasMaxLength(256)
                .HasColumnName("base_url");
            entity.Property(e => e.EnvKey)
                .HasMaxLength(32)
                .HasColumnName("env_key");
            entity.Property(e => e.IsEnabled)
                .HasDefaultValue(true)
                .HasColumnName("is_enabled");
            entity.Property(e => e.Name)
                .HasMaxLength(64)
                .HasColumnName("name");
            entity.Property(e => e.Rv)
                .IsRowVersion()
                .IsConcurrencyToken()
                .HasColumnName("rv");
        });

        modelBuilder.Entity<RelRelease>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__rel_rele__3213E83F25F773C2");

            entity.ToTable("rel_release");

            entity.HasIndex(e => new { e.AppId, e.Version }, "ux_rel_release_app_version").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AppId).HasColumnName("app_id");
            entity.Property(e => e.IsDeleted).HasColumnName("is_deleted");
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
            entity.Property(e => e.Rv)
                .IsRowVersion()
                .IsConcurrencyToken()
                .HasColumnName("rv");
            entity.Property(e => e.UploadedAt)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnName("uploaded_at");
            entity.Property(e => e.UploadedBy)
                .HasMaxLength(64)
                .HasColumnName("uploaded_by");
            entity.Property(e => e.Version)
                .HasMaxLength(64)
                .HasColumnName("version");

            entity.HasOne(d => d.App).WithMany(p => p.RelReleases)
                .HasForeignKey(d => d.AppId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_rel_release_app");
        });

        modelBuilder.Entity<SysDictItem>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__sys_dict__3213E83F1808FB9A");

            entity.ToTable("sys_dict_item");

            entity.HasIndex(e => new { e.TypeId, e.Code }, "ux_sys_dict_item_type_code").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code)
                .HasMaxLength(64)
                .HasColumnName("code");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnName("created_at");
            entity.Property(e => e.IsEnabled)
                .HasDefaultValue(true)
                .HasColumnName("is_enabled");
            entity.Property(e => e.Name)
                .HasMaxLength(128)
                .HasColumnName("name");
            entity.Property(e => e.Remark)
                .HasMaxLength(256)
                .HasColumnName("remark");
            entity.Property(e => e.Rv)
                .IsRowVersion()
                .IsConcurrencyToken()
                .HasColumnName("rv");
            entity.Property(e => e.Sort).HasColumnName("sort");
            entity.Property(e => e.TypeId).HasColumnName("type_id");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.Value)
                .HasMaxLength(128)
                .HasColumnName("value");

            entity.HasOne(d => d.Type).WithMany(p => p.SysDictItems)
                .HasForeignKey(d => d.TypeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_sys_dict_item_type");
        });

        modelBuilder.Entity<SysDictType>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__sys_dict__3213E83F92440B02");

            entity.ToTable("sys_dict_type");

            entity.HasIndex(e => e.Code, "ux_sys_dict_type_code").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Code)
                .HasMaxLength(64)
                .HasColumnName("code");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(sysdatetime())")
                .HasColumnName("created_at");
            entity.Property(e => e.IsEnabled)
                .HasDefaultValue(true)
                .HasColumnName("is_enabled");
            entity.Property(e => e.Name)
                .HasMaxLength(128)
                .HasColumnName("name");
            entity.Property(e => e.Remark)
                .HasMaxLength(256)
                .HasColumnName("remark");
            entity.Property(e => e.Rv)
                .IsRowVersion()
                .IsConcurrencyToken()
                .HasColumnName("rv");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
