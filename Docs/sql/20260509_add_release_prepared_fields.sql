IF COL_LENGTH('dbo.rel_release', 'is_prepared') IS NULL
BEGIN
    ALTER TABLE dbo.rel_release
        ADD is_prepared bit NOT NULL
            CONSTRAINT DF_rel_release_is_prepared DEFAULT (0) WITH VALUES;
END
ELSE IF NOT EXISTS (
    SELECT 1
    FROM sys.default_constraints dc
    WHERE dc.parent_object_id = OBJECT_ID('dbo.rel_release')
      AND dc.parent_column_id = COLUMNPROPERTY(OBJECT_ID('dbo.rel_release'), 'is_prepared', 'ColumnId')
)
BEGIN
    ALTER TABLE dbo.rel_release
        ADD CONSTRAINT DF_rel_release_is_prepared DEFAULT (0) FOR is_prepared;
END
GO

IF COL_LENGTH('dbo.rel_release', 'prepared_path') IS NULL
BEGIN
    ALTER TABLE dbo.rel_release
        ADD prepared_path nvarchar(512) NULL;
END
GO

IF COL_LENGTH('dbo.rel_release', 'prepared_at') IS NULL
BEGIN
    ALTER TABLE dbo.rel_release
        ADD prepared_at datetime2 NULL;
END
GO

IF COL_LENGTH('dbo.rel_release', 'prepared_by') IS NULL
BEGIN
    ALTER TABLE dbo.rel_release
        ADD prepared_by nvarchar(64) NULL;
END
GO
