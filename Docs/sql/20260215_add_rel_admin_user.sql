-- 2026-02-15: Admin users for backend authentication
CREATE TABLE rel_admin_user (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  username NVARCHAR(64) NOT NULL,
  password_hash NVARCHAR(256) NOT NULL,
  display_name NVARCHAR(128) NULL,
  role_code NVARCHAR(32) NOT NULL DEFAULT(N'software'),
  is_enabled BIT NOT NULL DEFAULT(1),
  is_deleted BIT NOT NULL DEFAULT(0),
  last_login_at DATETIME2 NULL,
  created_at DATETIME2 NOT NULL DEFAULT(sysdatetime()),
  updated_at DATETIME2 NULL,
  rv ROWVERSION,
  CONSTRAINT ux_rel_admin_user_username UNIQUE (username)
);

-- Default admin account: admin / admin123
-- Password hash format: PBKDF2$<PRF>$<iterations>$<saltBase64>$<hashBase64>
INSERT INTO rel_admin_user (username, password_hash, display_name, role_code, is_enabled, is_deleted)
VALUES (
  N'admin',
  N'PBKDF2$SHA1$100000$bNNgQ2t4KjXArHFiZiV5jQ==$QJuBVFsQ4Wq4DBPexiTIi935qyB/miDiHOYOs3LSA3s=',
  N'系统管理员',
  N'admin',
  1,
  0
);
