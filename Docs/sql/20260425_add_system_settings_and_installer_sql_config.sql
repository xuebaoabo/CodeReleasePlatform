IF OBJECT_ID(N'dbo.rel_system_setting', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.rel_system_setting
    (
        id BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT pk_rel_system_setting PRIMARY KEY,
        setting_key NVARCHAR(128) NOT NULL,
        setting_value NVARCHAR(MAX) NULL,
        description NVARCHAR(256) NULL,
        updated_at DATETIME2 NOT NULL CONSTRAINT df_rel_system_setting_updated_at DEFAULT (sysdatetime()),
        updated_by NVARCHAR(64) NULL,
        rv ROWVERSION NOT NULL
    );
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'ux_rel_system_setting_key'
      AND object_id = OBJECT_ID(N'dbo.rel_system_setting')
)
BEGIN
    CREATE UNIQUE INDEX ux_rel_system_setting_key
    ON dbo.rel_system_setting(setting_key);
END;

IF COL_LENGTH(N'dbo.rel_installer_package', N'install_sql_server') IS NULL
BEGIN
    ALTER TABLE dbo.rel_installer_package
    ADD install_sql_server BIT NOT NULL CONSTRAINT df_rel_installer_package_install_sql_server DEFAULT(0);
END;

IF COL_LENGTH(N'dbo.rel_installer_package', N'sql_package_id') IS NULL
BEGIN
    ALTER TABLE dbo.rel_installer_package ADD sql_package_id BIGINT NULL;
END;

IF COL_LENGTH(N'dbo.rel_installer_package', N'sql_instance_name') IS NULL
BEGIN
    ALTER TABLE dbo.rel_installer_package ADD sql_instance_name NVARCHAR(64) NULL;
END;

IF COL_LENGTH(N'dbo.rel_installer_package', N'sql_sa_password_protected') IS NULL
BEGIN
    ALTER TABLE dbo.rel_installer_package ADD sql_sa_password_protected NVARCHAR(MAX) NULL;
END;

IF COL_LENGTH(N'dbo.rel_installer_package', N'sql_features') IS NULL
BEGIN
    ALTER TABLE dbo.rel_installer_package ADD sql_features NVARCHAR(64) NULL;
END;

IF COL_LENGTH(N'dbo.rel_installer_package', N'sql_tcp_port') IS NULL
BEGIN
    ALTER TABLE dbo.rel_installer_package ADD sql_tcp_port INT NULL;
END;

IF COL_LENGTH(N'dbo.rel_installer_package', N'sql_database_name') IS NULL
BEGIN
    ALTER TABLE dbo.rel_installer_package ADD sql_database_name NVARCHAR(128) NULL;
END;

IF COL_LENGTH(N'dbo.rel_installer_package', N'sql_init_file_name') IS NULL
BEGIN
    ALTER TABLE dbo.rel_installer_package ADD sql_init_file_name NVARCHAR(260) NULL;
END;

IF COL_LENGTH(N'dbo.rel_installer_package', N'sql_init_file_path') IS NULL
BEGIN
    ALTER TABLE dbo.rel_installer_package ADD sql_init_file_path NVARCHAR(512) NULL;
END;
