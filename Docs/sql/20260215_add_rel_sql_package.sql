-- 2026-02-15: create rel_sql_package if missing
IF OBJECT_ID(N'dbo.rel_sql_package', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.rel_sql_package (
      id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
      name NVARCHAR(128) NOT NULL,
      version NVARCHAR(32) NOT NULL,
      edition NVARCHAR(32) NOT NULL,
      package_path NVARCHAR(512) NOT NULL,
      package_size BIGINT NULL,
      package_sha256 CHAR(64) NULL,
      is_enabled BIT NOT NULL CONSTRAINT DF_rel_sql_package_is_enabled DEFAULT(1),
      is_deleted BIT NOT NULL CONSTRAINT DF_rel_sql_package_is_deleted DEFAULT(0),
      uploaded_by NVARCHAR(64) NULL,
      uploaded_at DATETIME2 NOT NULL CONSTRAINT DF_rel_sql_package_uploaded_at DEFAULT(sysdatetime()),
      rv ROWVERSION
    );
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'ix_rel_sql_package_version_edition'
      AND object_id = OBJECT_ID(N'dbo.rel_sql_package', N'U')
)
BEGIN
    CREATE INDEX ix_rel_sql_package_version_edition
    ON dbo.rel_sql_package(version, edition);
END
GO
