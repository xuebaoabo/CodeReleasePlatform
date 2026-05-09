SET NOCOUNT ON;

IF EXISTS (
    SELECT 1
    FROM sys.key_constraints
    WHERE name = N'ux_rel_env_key'
      AND parent_object_id = OBJECT_ID(N'dbo.rel_environment')
)
BEGIN
    PRINT N'删除旧全局唯一约束 ux_rel_env_key...';
    ALTER TABLE dbo.rel_environment DROP CONSTRAINT ux_rel_env_key;
END
ELSE IF EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'ux_rel_env_key'
      AND object_id = OBJECT_ID(N'dbo.rel_environment')
)
BEGIN
    PRINT N'删除旧全局唯一索引 ux_rel_env_key...';
    DROP INDEX ux_rel_env_key ON dbo.rel_environment;
END

PRINT N'检查 rel_environment 环境键重复数据...';

SELECT
    app_id,
    env_scope,
    env_key,
    COUNT(*) AS duplicate_count
FROM rel_environment
GROUP BY app_id, env_scope, env_key
HAVING COUNT(*) > 1;

IF EXISTS (
    SELECT 1
    FROM rel_environment
    GROUP BY app_id, env_scope, env_key
    HAVING COUNT(*) > 1
)
BEGIN
    PRINT N'存在重复的 app_id + env_scope + env_key 数据，请人工处理后再创建唯一索引。';
END
ELSE
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM sys.indexes
        WHERE name = N'ux_rel_env_app_scope_key'
          AND object_id = OBJECT_ID(N'dbo.rel_environment')
    )
    BEGIN
        PRINT N'创建组合唯一索引 ux_rel_env_app_scope_key...';
        CREATE UNIQUE INDEX ux_rel_env_app_scope_key
        ON dbo.rel_environment(app_id, env_scope, env_key);
    END
    ELSE
    BEGIN
        PRINT N'组合唯一索引 ux_rel_env_app_scope_key 已存在。';
    END
END
