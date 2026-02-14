# 当前阶段进度（CodeReleasePlatform + InstallCode）

日期：2026-01-24

## 已完成（平台侧）
- 新增 SQL 安装包管理（CRUD + 上传 + 软删）
  - 页面：/Admin/SqlPackages（列表/新增/编辑）
  - 允许上传 .exe/.iso/.zip（运行时仅支持 exe/zip）
- 安装器生成页支持 SQL 选项
  - 勾选是否安装 SQL Server
  - 选择 SQL 安装包
  - 实例名 / SA 密码 / 特性 / TCP 端口
  - 初始化数据库名 + 初始化 SQL 脚本上传（.sql）
- 打包时将 SQL 安装包与初始化 SQL 拷贝进 Resources/sql
- manifest 追加 sqlserver 项，并写入 config：
  - instanceName / features / saPassword / tcpPort / databaseName / initSqlFiles
- 新增配置 Storage:SqlRoot

平台相关关键文件：
- CodeReleasePlatform.Web\Models\RelSqlPackage.cs
- CodeReleasePlatform.Web\Data\ReleaseDbContext.Partial.cs
- CodeReleasePlatform.Web\Pages\Admin\SqlPackages\*.cshtml
- CodeReleasePlatform.Web\Pages\Admin\Installers\Create.cshtml
- CodeReleasePlatform.Web\Pages\Admin\Installers\Create.cshtml.cs
- CodeReleasePlatform.Web\Services\InstallerPackageService.cs
- CodeReleasePlatform.Web\Pages\Shared\_AdminLayout.cshtml
- CodeReleasePlatform.Web\Program.cs
- CodeReleasePlatform.Web\appsettings.json

## 已完成（InstallCode 运行时）
- 新增 sqlserver 安装类型执行
- 支持 SQL 安装包 exe/zip
- 安装完成后：
  - 启用 TCP/IP
  - 设置静态端口（未填默认 1433）
  - 重启 SQL 服务
- 安装目录绑定到“安装器选择的程序目录”下：
  - <InstallPath>\SqlServer\<InstanceName>\...
  - 参数：/INSTANCEDIR /INSTALLSQLDATADIR /SQLUSERDBDIR /SQLUSERDBLOGDIR /SQLTEMPDBDIR /SQLTEMPDBLOGDIR /SQLBACKUPDIR
- 初始化数据库：
  - 使用 sa 密码连接
  - 若库不存在则创建
  - 执行上传的 .sql（支持 GO 分批）
  - 日志写入 sql_install.log

运行时关键文件：
- D:\MRJ\安装程序\InstallCode\InstallCode\Common\SqlServerHelper.cs
- D:\MRJ\安装程序\InstallCode\InstallCode\Common\InstallExecutor.cs
- D:\MRJ\安装程序\InstallCode\InstallCode\Models\InstallManifest.cs
- D:\MRJ\安装程序\InstallCode\InstallCode\InstallCode.csproj

## manifest 示例（自动生成）
```
{
  "id": "sqlserver",
  "type": "sqlserver",
  "file": "Resources/sql/SQLEXPR_x64_CHS.exe",
  "config": {
    "instanceName": "MSSQLSERVER",
    "features": "SQLEngine",
    "saPassword": "******",
    "tcpPort": 1433,
    "databaseName": "code_release_platform",
    "initSqlFiles": [
      "Resources/sql/create.sql"
    ]
  }
}
```

## 数据库建表提醒（平台 SQL 包管理）
需手工在 code_release_platform 库执行：
```
CREATE TABLE rel_sql_package (
  id BIGINT IDENTITY(1,1) PRIMARY KEY,
  name NVARCHAR(128) NOT NULL,
  version NVARCHAR(32) NOT NULL,
  edition NVARCHAR(32) NOT NULL,
  package_path NVARCHAR(512) NOT NULL,
  package_size BIGINT NULL,
  package_sha256 CHAR(64) NULL,
  is_enabled BIT NOT NULL DEFAULT(1),
  is_deleted BIT NOT NULL DEFAULT(0),
  uploaded_by NVARCHAR(64) NULL,
  uploaded_at DATETIME2 NOT NULL DEFAULT(sysdatetime()),
  rv ROWVERSION
);

CREATE INDEX ix_rel_sql_package_version_edition
ON rel_sql_package(version, edition);
```

## 运行方式建议
- 重新编译 InstallCode 并更新平台运行时 EXE
- 在平台生成安装器时上传 SQL 初始化脚本

## 待确认/可选增强
- 多个 SQL 文件顺序执行
- 支持 .iso 自动挂载与执行
- 初始化脚本幂等/版本控制
```
