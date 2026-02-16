-- 2026-02-16: Add role_code for rel_admin_user (RBAC)
IF COL_LENGTH('rel_admin_user', 'role_code') IS NULL
BEGIN
    ALTER TABLE rel_admin_user
    ADD role_code NVARCHAR(32) NOT NULL CONSTRAINT DF_rel_admin_user_role_code DEFAULT(N'software');
END
GO

-- Normalize existing records
UPDATE rel_admin_user
SET role_code = N'software'
WHERE role_code IS NULL OR LTRIM(RTRIM(role_code)) = N'';
GO

-- Keep built-in admin as platform admin role
UPDATE rel_admin_user
SET role_code = N'admin'
WHERE username = N'admin';
GO
