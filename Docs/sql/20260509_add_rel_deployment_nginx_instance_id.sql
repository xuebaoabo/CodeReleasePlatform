IF COL_LENGTH(N'dbo.rel_deployment', N'nginx_instance_id') IS NULL
BEGIN
    ALTER TABLE dbo.rel_deployment
        ADD nginx_instance_id bigint NULL;
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'ix_rel_deployment_nginx_instance'
      AND object_id = OBJECT_ID(N'dbo.rel_deployment')
)
BEGIN
    CREATE INDEX ix_rel_deployment_nginx_instance
        ON dbo.rel_deployment(nginx_instance_id);
END;
GO
