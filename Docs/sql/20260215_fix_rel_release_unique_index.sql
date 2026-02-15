-- 2026-02-15: align rel_release unique key with business rule
-- target unique key: (app_id, version, package_type)

IF OBJECT_ID(N'dbo.rel_release', N'U') IS NULL
BEGIN
    RAISERROR(N'rel_release table not found.', 16, 1);
    RETURN;
END
GO

-- drop old unique index if exists
IF EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.rel_release', N'U')
      AND name = N'ux_rel_release_app_version'
)
BEGIN
    DROP INDEX ux_rel_release_app_version ON dbo.rel_release;
END
GO

-- ensure target unique index exists
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.rel_release', N'U')
      AND name = N'ux_rel_release_app_version_type'
)
BEGIN
    CREATE UNIQUE INDEX ux_rel_release_app_version_type
    ON dbo.rel_release(app_id, version, package_type);
END
GO
