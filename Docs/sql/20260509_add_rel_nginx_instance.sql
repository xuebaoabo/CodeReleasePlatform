IF OBJECT_ID(N'dbo.rel_nginx_instance', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.rel_nginx_instance
    (
        id bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_rel_nginx_instance PRIMARY KEY,
        name nvarchar(64) NOT NULL,
        nginx_exe_path nvarchar(512) NOT NULL,
        nginx_root nvarchar(512) NULL,
        version nvarchar(64) NULL,
        remark nvarchar(512) NULL,
        is_default bit NOT NULL CONSTRAINT df_rel_nginx_instance_is_default DEFAULT(0),
        is_enabled bit NOT NULL CONSTRAINT df_rel_nginx_instance_is_enabled DEFAULT(1),
        is_deleted bit NOT NULL CONSTRAINT df_rel_nginx_instance_is_deleted DEFAULT(0),
        created_at datetime2 NOT NULL CONSTRAINT df_rel_nginx_instance_created_at DEFAULT(sysdatetime()),
        updated_at datetime2 NULL,
        rv rowversion NOT NULL
    );
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'ix_rel_nginx_instance_enabled'
      AND object_id = OBJECT_ID(N'dbo.rel_nginx_instance')
)
BEGIN
    CREATE INDEX ix_rel_nginx_instance_enabled
        ON dbo.rel_nginx_instance(is_deleted, is_enabled);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'ux_rel_nginx_instance_name'
      AND object_id = OBJECT_ID(N'dbo.rel_nginx_instance')
)
BEGIN
    CREATE UNIQUE INDEX ux_rel_nginx_instance_name
        ON dbo.rel_nginx_instance(name)
        WHERE is_deleted = 0;
END;
GO
