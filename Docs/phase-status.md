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

---

## 阶段盘点（2026-02-15）

### 本次确认：已完成
- 应用管理（Apps）CRUD 已可用。
- 版本管理（Releases）已实现上传、列表、软删（`is_deleted`）。
- 部署管理（Deployments）已实现：环境创建/编辑、执行部署、运行/停止、日志查看。
- 字典管理（Dicts + Dict Items）CRUD 已可用，包含 `rv` 并发处理。
- 启动器包（Starters）已实现上传、编辑、软删。
- SQL 安装包（SqlPackages）已实现上传、编辑、软删、启用控制。
- 安装器包（Installers）已实现组合生成、下载、软删。
- 安装器运行时（InstallerRuntime）已实现上传、下载，并更新 `Installer:RuntimeExePath`。

### 本次确认：待补充
- 后台登录/权限未接入（`/Admin` 目前未保护）。
- 审计日志（`rel_audit_log`）仅有表映射，未落地写入与展示。
- Releases 缺少“下载版本包”入口与处理器（当前仅删除）。
- 环境管理尚未拆成独立 CRUD 页面（现集成在 Deployments 流程）。

### 本次识别：优先风险
- `appsettings.json` 中 `Installer:ManifestTemplatePath` 指向不存在路径，可能导致安装器生成失败。
- Releases 业务去重按 `(AppId, Version, PackageType)`，但 DB 索引映射仍显示 `(AppId, Version)` 唯一，需核对数据库实际约束。
- Deploy 流程中存在“先写部署记录再校验部分参数”的路径，可能产生 Pending 脏记录。
- `DeploymentStatus.Success` 枚举基本未被写入，状态语义不完整。

### 后续维护规范（从本次开始执行）
- 每次会话结束时，必须在本文件追加一段“阶段盘点（YYYY-MM-DD）”。
- 追加内容固定四块：`已完成`、`待补充`、`风险`、`下一步`。
- 若有代码改动，必须标注关键文件路径，便于下次会话快速定位。

### 建议下一步（优先级）
1. 修正 `Installer:ManifestTemplatePath` 为仓库内有效路径。
2. 补齐 `/Admin` 认证鉴权（至少 Cookie + `[Authorize]`）。
3. 实现 Releases 下载能力（列表按钮 + `OnGetDownloadAsync`）。
4. 接入审计日志写入（先覆盖上传/删除/部署动作）。
5. 统一核对并修复 Releases 唯一约束（代码与数据库一致）。

---

## 阶段盘点（2026-02-15，Admin 鉴权接入）

### 已完成
- 已接入后台最小可用认证鉴权：Cookie 登录、登录页、登出、`/Admin` 目录授权保护。
- 未登录访问 `/Admin` 将自动跳转 `/Account/Login`。
- 后台右上角“退出登录”已接入真实登出动作。
- 关键文件：
  - `CodeReleasePlatform.Web/Program.cs`
  - `CodeReleasePlatform.Web/appsettings.json`
  - `CodeReleasePlatform.Web/Pages/Account/Login.cshtml`
  - `CodeReleasePlatform.Web/Pages/Account/Login.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Account/Logout.cshtml`
  - `CodeReleasePlatform.Web/Pages/Account/Logout.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Shared/_AdminLayout.cshtml`

### 待补充
- 登录账户目前为配置项明文（`AdminAuth:Username/Password`），后续应替换为用户表 + 密码哈希。
- 细粒度权限（按菜单/动作）尚未接入，当前仅做后台整体保护。

### 风险
- 若 `appsettings*.json` 沿用默认账号密码，存在弱口令风险。
- 无登录失败次数限制与审计记录，存在被暴力尝试的风险。

### 下一步
1. 立即修改 `AdminAuth` 默认密码为强密码，并通过环境配置覆盖。
2. 开始第二项：接入 `rel_audit_log` 写入与展示（优先覆盖登录、上传、删除、部署）。
3. 规划用户表与密码哈希改造，替换当前配置式账号密码。

---

## 阶段盘点（2026-02-15，登录改为数据库用户）

### 已完成
- 登录鉴权从配置账号切换为数据库用户：新增 `rel_admin_user` 实体映射与认证服务。
- 登录页改为查库校验（仅允许 `is_enabled=1` 且 `is_deleted=0` 用户登录）。
- 登录成功后回写 `last_login_at/updated_at`。
- 新增密码哈希工具（PBKDF2，支持 `SHA256` 与兼容 `SHA1` 验证）。
- 新增建表脚本：`Docs/sql/20260215_add_rel_admin_user.sql`（含默认管理员初始化）。
- 关键文件：
  - `CodeReleasePlatform.Web/Data/ReleaseDbContext.Partial.cs`
  - `CodeReleasePlatform.Web/Models/RelAdminUser.cs`
  - `CodeReleasePlatform.Web/Services/AdminUserAuthService.cs`
  - `CodeReleasePlatform.Web/Security/PasswordHashing.cs`
  - `CodeReleasePlatform.Web/Pages/Account/Login.cshtml.cs`
  - `CodeReleasePlatform.Web/Program.cs`
  - `Docs/sql/20260215_add_rel_admin_user.sql`

### 待补充
- 仍缺后台“用户管理”页面（新增/禁用/改密/软删）。
- 仍缺按角色或菜单级别的权限控制（当前是 `/Admin` 整体授权）。

### 风险
- 若数据库尚未执行建表脚本，登录将因缺表失败。
- 脚本默认管理员密码为 `admin123`，生产环境需立即改密。

### 下一步
1. 执行 `Docs/sql/20260215_add_rel_admin_user.sql` 并验证登录。
2. 增加 `/Admin/Users` 管理页（至少改密与启停）。
3. 结合 `rel_audit_log` 记录登录成功/失败与管理动作。

---

## 阶段盘点（2026-02-15，补充 rel_sql_package 建表脚本）

### 已完成
- 新增 `rel_sql_package` 幂等建表脚本：`Docs/sql/20260215_add_rel_sql_package.sql`。
- 脚本包含：建表（缺失时创建）+ 索引 `ix_rel_sql_package_version_edition`（缺失时创建）。

### 待补充
- 需在目标数据库手工执行该脚本后，再验证 `/Admin/SqlPackages` 页面增删改查。

### 风险
- 若库中已有同名表但字段定义不一致，脚本不会自动修复结构差异，需单独做对比迁移。

### 下一步
1. 在 `code_release_platform` 库执行 `Docs/sql/20260215_add_rel_sql_package.sql`。
2. 执行后访问 `/Admin/SqlPackages` 验证列表与上传。

---

## 阶段盘点（2026-02-15，审计日志落地）

### 已完成
- 新增统一审计服务 `AuditLogService`，统一写入 `rel_audit_log`。
- 已接入审计写入动作：
  - 登录成功/失败、登出
  - Releases 上传/删除
  - SqlPackages 上传/删除
  - Deploy 执行、停止、单条运行、整应用运行、环境停用、应用环境批量停用
- 新增审计日志页面：`/Admin/AuditLogs`（支持按动作/操作人筛选，默认显示最近 500 条）。
- 后台侧边栏已新增“审计日志”入口。
- 关键文件：
  - `CodeReleasePlatform.Web/Services/AuditLogService.cs`
  - `CodeReleasePlatform.Web/Program.cs`
  - `CodeReleasePlatform.Web/Pages/Account/Login.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Account/Logout.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Upload.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/SqlPackages/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/SqlPackages/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/AuditLogs/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/AuditLogs/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Shared/_AdminLayout.cshtml`

### 待补充
- 目前审计动作命名已覆盖核心流程，但尚未统一动作字典（可后续接 `sys_dict`）。
- `detail_json` 暂为原始 JSON 字符串展示，后续可做结构化渲染。

### 风险
- 当前审计写入与业务写入共用事务上下文；若后续需要“业务失败也记录失败日志”，应考虑独立通道或兜底策略。
- 审计列表暂未分页（当前 `Take(500)`），数据增大后需分页查询。

### 下一步
1. 增加 `AuditLogs` 分页与时间范围筛选。
2. 将剩余高价值动作（如 Installers、Starters、Apps/Dicts 变更）接入审计。
3. 进入下一优先项：Releases 下载能力。

---

## 阶段盘点（2026-02-15，Releases 下载能力）

### 已完成
- `/Admin/Releases` 列表已新增“下载”按钮。
- 新增 `OnGetDownloadAsync`：仅允许下载未软删版本，且校验包文件存在。
- 下载动作已写入审计日志（`release_download`）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml.cs`

### 待补充
- 下载接口当前直接读取文件字节返回，后续可改为流式返回以优化大文件内存占用。

### 风险
- 若数据库路径有效但磁盘文件被人工删除，会返回 404（当前设计为显式失败）。

### 下一步
1. 进入下一项：环境管理（`rel_environment`）独立 CRUD 页面。
2. 可选优化：下载改为 `PhysicalFile`/流式返回并保留审计。

---

## 阶段盘点（2026-02-15，环境管理独立 CRUD）

### 已完成
- 新增独立环境管理页面：`/Admin/Environments`。
- 已实现能力：
  - 列表与筛选（按应用、作用域、是否显示停用）
  - 新增环境
  - 编辑环境（含 `rv` 并发校验）
  - 启用/停用切换
- 相关动作已接入审计日志：
  - `environment_create`
  - `environment_edit`
  - `environment_enable`
  - `environment_disable`
- 后台侧边栏已新增“环境管理”入口。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Create.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Edit.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Edit.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Shared/_AdminLayout.cshtml`

### 待补充
- 当前环境键唯一性按全局 `env_key` 校验（与现有 DbContext 映射一致）；若后续要改为“应用内唯一”，需同步调整数据库约束。

### 风险
- 若数据库唯一约束与页面规则不一致，可能在保存时触发数据库异常。

### 下一步
1. 统一核对并修复 Releases 唯一约束（代码与数据库一致）。
2. 修正 `Installer:ManifestTemplatePath` 到有效路径并补充校验。
3. 完善审计日志页面分页与时间筛选。

---

## 阶段盘点（2026-02-15，Releases 唯一约束统一）

### 已完成
- 代码侧：上传版本时对唯一键冲突做显式处理，避免未捕获异常。
  - 冲突时返回友好提示：同一应用下，版本+包类型组合已存在。
  - 冲突时会清理刚上传的物理文件，避免孤儿文件残留。
- 映射侧：在 `ReleaseDbContext.Partial` 增加 `ux_rel_release_app_version_type` 唯一索引映射。
- 数据库脚本：新增 `Docs/sql/20260215_fix_rel_release_unique_index.sql`，用于将唯一约束统一为 `(app_id, version, package_type)`。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Upload.cshtml.cs`
  - `CodeReleasePlatform.Web/Data/ReleaseDbContext.Partial.cs`
  - `Docs/sql/20260215_fix_rel_release_unique_index.sql`

### 待补充
- 需在目标库执行 `Docs/sql/20260215_fix_rel_release_unique_index.sql` 才能完成数据库侧一致性。

### 风险
- 若数据库仍保留旧唯一约束 `(app_id, version)`，前后端同版本前/后端包无法共存。

### 下一步
1. 执行 `Docs/sql/20260215_fix_rel_release_unique_index.sql`。
2. 验证同一应用下上传相同版本的“前端包+后端包”均可成功。
3. 继续处理风险项：修正 `Installer:ManifestTemplatePath` 并补校验。

---

## 阶段盘点（2026-02-15，修正 Installer 模板路径）

### 已完成
- 已将 `Installer:ManifestTemplatePath` 从失效绝对路径改为仓库相对路径：`Resources\\install.manifest.template.json`。
- 已在 `InstallerPackageService` 增加模板路径解析与前置校验：
  - 支持相对路径（相对 `ContentRootPath`）
  - 路径无效时抛出明确错误提示（含推荐路径）
  - 若配置为空时自动尝试默认模板路径
- 关键文件：
  - `CodeReleasePlatform.Web/appsettings.json`
  - `CodeReleasePlatform.Web/Services/InstallerPackageService.cs`

### 待补充
- 可进一步在后台“安装器生成页”增加模板路径状态展示（例如“模板已找到/未找到”）。

### 风险
- 若部署环境缺失 `Resources/install.manifest.template.json` 内容文件，仍会在生成时被拦截报错（当前属于显式失败，避免产出错误安装包）。

### 下一步
1. 可选：在 `/Admin/Installers/Create` 增加模板路径可用性提示。
2. 继续优化审计日志页：分页 + 时间范围筛选。

---

## 阶段盘点（2026-02-15，安装器页模板可用性提示）

### 已完成
- `/Admin/Installers/Create` 页面新增清单模板状态提示：
  - 可用时显示绿色提示并展示解析后的路径
  - 不可用时显示红色提示并展示解析后的路径
- 页面模型已增加模板路径解析逻辑（与服务侧规则一致，支持相对/绝对路径）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Create.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Create.cshtml.cs`

### 待补充
- 当前为页面提示，不阻断提交；若希望更严格，可在 UI 层直接禁用“生成”按钮。

### 风险
- 若部署后运行目录结构变化，需同步检查 `ManifestTemplatePath` 的相对路径基准是否一致（当前按 `ContentRootPath` 解析）。

### 下一步
1. 审计日志页加分页与时间范围筛选。
2. 可选：安装器页在模板不可用时禁用“生成”按钮。

---

## 阶段盘点（2026-02-15，审计日志分页与时间筛选）

### 已完成
- `/Admin/AuditLogs` 已支持分页查询：页码 + 每页条数（20/50/100/200）。
- 已支持时间范围筛选：`StartAt`、`EndAt`（datetime-local）。
- 保留并兼容原筛选项：动作、操作人。
- 列表页新增总数与当前页信息、上一页/下一页与页码导航。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/AuditLogs/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/AuditLogs/Index.cshtml.cs`

### 待补充
- 详情列目前仍展示原始 JSON 文本，可后续做结构化展示。

### 风险
- 时间筛选按服务器本地时间进行比较，如跨时区部署需统一时区策略。

### 下一步
1. 审计详情结构化展示（按 action 解析常见字段）。
2. 继续补齐剩余模块审计动作（Apps/Dicts/Installers/Starters）。

---

## 阶段盘点（2026-02-15，补齐类/方法注释规范）

### 已完成
- 已对本轮改动涉及的核心代码补齐注释：在类名与方法名定义处增加中文说明（`/// <summary>`）。
- 覆盖范围包含：认证、审计、安装器构建、发布上传下载、环境管理、部署管理、SQL 包管理等相关页面与服务。
- 已在 `AGENTS.md` 新增强制规范：后续所有新增/修改的类与方法必须添加中文注释并说明用途。
- 关键文件（规范更新）：
  - `AGENTS.md`

### 待补充
- 现存历史文件仍有部分旧乱码注释（非本次新增逻辑），后续可分批清理为统一中文注释。

### 风险
- 若后续提交未执行该规范，注释一致性会再次下降。

### 下一步
1. 按需清理历史乱码注释（优先 Deployments/PROJECT_CONTEXT 相关文件）。
2. 继续功能开发时按新规范执行注释检查。

---

## 阶段盘点（2026-02-15，补齐构造函数注释与编译校验）

### 已完成
- 已补齐本轮改动代码中的构造函数注释，确保“类名与方法名（含构造函数）定义处”均有中文 `/// <summary>` 说明。
- 已对改动后的解决方案执行完整编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Upload.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/SqlPackages/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/SqlPackages/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Services/InstallerPackageService.cs`
  - `CodeReleasePlatform.Web/Services/AdminUserAuthService.cs`
  - `CodeReleasePlatform.Web/Services/AuditLogService.cs`

### 待补充
- 历史未改动文件中仍可能存在旧风格注释，尚未全仓统一整改。

### 风险
- 若后续提交未遵守 `AGENTS.md` 注释规范，代码可读性会再次出现不一致。

### 下一步
1. 在后续功能迭代中，按 `AGENTS.md` 持续执行“类/方法注释必填”。
2. 视需要安排一次全仓注释清理，优先处理存在乱码注释的历史文件。

---

## 阶段盘点（2026-02-15，未完成功能核对）

### 已完成
- 已完成对当前代码与文档的未完成功能核对，确认早期主待办（登录保护、审计日志落地、Releases 下载、环境独立 CRUD、唯一约束与模板路径修正）均已在代码侧落地。
- 关键核对文件：
  - `Docs/phase-status.md`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Services/DeploymentService.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/AuditLogs/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/AuditLogs/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Starters/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml.cs`

### 待补充
- 审计日志详情仍为原始 JSON 文本展示，尚未做结构化展示。
- 审计覆盖仍未补齐到 Apps / Dicts / Installers / Starters 模块的关键增删改动作。
- Releases 下载仍为 `ReadAllBytesAsync` 返回，未改为流式下载。

### 风险
- Deploy 流程在 `Deploy.cshtml.cs` 中仍存在“先保存 Pending 记录，再校验前端 `NginxExePath` / 后端 `StartCommand`”路径，可能产生脏 Pending 记录。
- `DeploymentStatus.Success` 在 `DeploymentService` 中仍未写入，当前状态主要停留在 Running/Failed/Stopped，状态语义不完整。
- `appsettings.json` 当前数据库连接串仍为固定账号密码配置，存在明文凭据风险（需环境化管理）。

### 下一步
1. 修复 Deploy 提交流程：将必填参数校验前置到落库前，避免无效 Pending 记录。
2. 明确并实现 Success 状态写入策略（例如部署后健康检查通过再置 Success）。
3. 为 Apps / Dicts / Installers / Starters 接入审计写入并统一动作命名。
4. 审计日志详情做结构化展示，提升排障效率。

---

## 阶段盘点（2026-02-15，修复 Deploy 脏 Pending 记录路径）

### 已完成
- 已修复 Deploy 提交流程中的关键顺序问题：将前后端必填参数校验前置到部署记录落库之前，避免产生无效 `Pending` 脏记录。
- 前端发布在落库前校验 `Input.NginxExePath`，后端发布在落库前校验 `StartCommand`。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`

### 待补充
- 当前仅修复“先落库再校验”路径，尚未接入更细粒度的部署前参数有效性校验（例如可执行文件存在性、命令可执行性预检）。

### 风险
- 若部署目标环境本身异常（路径权限、进程权限、端口占用），仍会进入失败分支；该风险属于运行环境问题，不再产生脏 Pending 记录。

### 下一步
1. 处理下一个高优先项：明确并落地 `DeploymentStatus.Success` 的写入策略与状态转换。
2. 在 Apps / Dicts / Installers / Starters 补齐审计日志写入。
3. 将审计日志详情从原始 JSON 提升为结构化展示。

---

## 阶段盘点（2026-02-15，DeploymentStatus.Success 状态落地）

### 已完成
- 已将 `DeploymentStatus.Success` 明确为“部署动作成功完成”状态，并在前后端部署成功路径落库：
  - `DeployBackendAsync` 启动成功后写 `Success`；
  - `DeployFrontendAsync` 启动成功后写 `Success`。
- 已同步修正“运行中部署清理”逻辑：重启/重部署前会同时处理 `Running` 与 `Success` 状态的存活进程，避免遗留进程。
- 已调整部署列表页面按钮语义：
  - 当状态为 `Running` 或 `Success` 时显示“停止”；
  - 仅在非 `Running/Success` 状态显示“运行”。
- 同步修复了部署列表页中受历史编码影响的损坏文案与标签闭合问题。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Services/DeploymentService.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml`

### 待补充
- `StartExistingAsync/StartExistingFrontendAsync` 目前仍写 `Running`，后续可评估是否统一为“运行态”语义，或补充状态流转文档。

### 风险
- 当前 `Success` 定义为“部署流程成功”，并不等价于长时间健康运行；如需“可用性成功”语义，仍需补健康检查与回写机制。

### 下一步
1. 进入下一项：为 Apps / Dicts / Installers / Starters 补齐审计日志写入。
2. 审计日志详情由原始 JSON 升级为结构化展示。

---

## 阶段盘点（2026-02-15，补齐 Apps/Dicts/Installers/Starters 审计）

### 已完成
- 已为 Apps 模块补齐关键动作审计：
  - `app_create`、`app_edit`、`app_delete`。
- 已为 Dicts 模块补齐关键动作审计：
  - 字典类型：`dict_type_create`、`dict_type_edit`、`dict_type_delete`；
  - 字典项：`dict_item_create`、`dict_item_edit`、`dict_item_delete`。
- 已为 Installers 模块补齐关键动作审计：
  - `installer_create`、`installer_download`、`installer_delete`。
- 已为 Starters 模块补齐关键动作审计：
  - `starter_upload`、`starter_edit`、`starter_delete`。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Edit.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Delete.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Edit.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Delete.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Edit.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Delete.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Starters/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Starters/Edit.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Starters/Index.cshtml.cs`

### 待补充
- 审计动作命名已覆盖主要路径，但尚未统一到字典配置（可后续接 `sys_dict` 统一管理）。

### 风险
- 当前审计仍依赖业务请求流程触发；若存在离线脚本直接改库，不会被页面审计捕获。

### 下一步
1. 进入下一项：审计日志详情结构化展示（按 action 解析常见字段）。
2. 可选：将审计动作枚举化并接入字典管理，避免动作命名漂移。

---

## 阶段盘点（2026-02-15，审计详情结构化展示）

### 已完成
- `/Admin/AuditLogs` 已完成详情结构化展示：
  - 页面模型新增结构化行模型 `Row`；
  - 按 `action` 提取常见字段生成 `DetailSummary`（如发布、部署、环境、应用、字典、安装器、启动器等动作）；
  - 未命中规则时自动回退为通用字段摘要。
- 列表页改为“结构化摘要 + 原始 JSON 折叠区”双视图，排障更直观且保留原始数据可追溯。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/AuditLogs/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/AuditLogs/Index.cshtml`

### 待补充
- 当前摘要字段映射为代码内规则，后续可提取为可配置映射（便于新增 action 时免改代码）。

### 风险
- 若后续审计 `detail_json` 字段名发生变化但未同步规则，摘要可能回退到通用模式（不影响原始 JSON 查看）。

### 下一步
1. 可选优化：将审计动作与摘要字段规则迁移到字典配置（`sys_dict`）或配置文件。
2. 若继续迭代，可处理 Releases 下载改为流式返回，降低大文件下载内存占用。

---

## 阶段盘点（2026-02-15，Releases 下载改为流式返回）

### 已完成
- 已将 Releases 下载处理由一次性读入内存改为流式文件返回：
  - 从 `ReadAllBytesAsync + File(byte[])` 调整为 `PhysicalFile(...)`。
- 已保留现有下载审计写入逻辑（`release_download`）与下载文件名规则。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml.cs`

### 待补充
- 暂未启用断点续传相关参数（如显式 `enableRangeProcessing`），当前已满足大文件下载内存优化目标。

### 风险
- 若下载文件在请求过程中被外部进程移动或删除，仍会由底层文件响应返回失败（属于预期显式失败）。

### 下一步
1. 可选：评估是否为下载响应启用范围请求支持（Range），提升大文件中断续传体验。
2. 若进入新阶段，可开始处理登录防爆破（失败次数限制/锁定策略）与认证安全加固。

---

## 阶段盘点（2026-02-15，列表页筛选样式与分页统一）

### 已完成
- 已将多个后台列表页统一为“审计日志同款”筛选卡片样式（`card + form row`），并补齐分页能力（页码、每页条数、总数显示、上一页/下一页与页码导航）。
- 本次覆盖页面：
  - `/Admin/Apps`
  - `/Admin/Releases`
  - `/Admin/Installers`
  - `/Admin/Starters`
  - `/Admin/SqlPackages`
  - `/Admin/Environments`
  - `/Admin/Dicts`
  - `/Admin/Dicts/Items`
- 已同步处理操作后的筛选上下文保持（删除/启停后尽量回到当前筛选条件与页码）。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Starters/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Starters/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/SqlPackages/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/SqlPackages/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Index.cshtml.cs`

### 待补充
- 当前分页参数（20/50/100/200）为页面内固定值，后续可抽取为统一常量或公共组件，减少重复代码。

### 风险
- 历史页面文件中仍存在少量旧编码遗留文案；虽然不影响编译，但建议后续做一次文本清理，统一为可读中文。

### 下一步
1. 可选：提取列表页公共筛选/分页组件，降低维护成本。
2. 可选：统一列表页“空数据提示”与“操作后回跳策略”的交互细节。

---

## 阶段盘点（2026-02-16，列表页公共化改造）

### 已完成
- 已抽取分页公共工具 `PagingHelper`，统一处理页码归一化、每页条数校验、总页数计算与页码钳制。
- 已抽取分页相关公共视图模型：
  - `PageSizeSelectorModel`
  - `PagingSummaryModel`
  - `PaginationBarModel`
- 已新增并接入三个可复用局部视图：
  - `_PageSizeSelector`（每页下拉）
  - `_PagingSummary`（总数/当前页摘要）
  - `_PaginationBar`（上一页/页码窗口/下一页）
- 已将以下列表页改为复用公共分页组件与公共分页逻辑：
  - `/Admin/Apps`
  - `/Admin/Releases`
  - `/Admin/Installers`
  - `/Admin/Starters`
  - `/Admin/SqlPackages`
  - `/Admin/Environments`
  - `/Admin/Dicts`
  - `/Admin/Dicts/Items`
  - `/Admin/AuditLogs`
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Infrastructure/Paging/PagingHelper.cs`
  - `CodeReleasePlatform.Web/Models/Paging/PageSizeSelectorModel.cs`
  - `CodeReleasePlatform.Web/Models/Paging/PaginationModels.cs`
  - `CodeReleasePlatform.Web/Pages/Shared/_PageSizeSelector.cshtml`
  - `CodeReleasePlatform.Web/Pages/Shared/_PagingSummary.cshtml`
  - `CodeReleasePlatform.Web/Pages/Shared/_PaginationBar.cshtml`
  - `CodeReleasePlatform.Web/Pages/_ViewImports.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Starters/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Starters/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/SqlPackages/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/SqlPackages/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/AuditLogs/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/AuditLogs/Index.cshtml.cs`

### 待补充
- 当前“筛选条件卡片”的布局仍是页面内手写，尚未抽成统一筛选容器组件。
- 各列表页筛选字段（关键字、应用、作用域、时间范围）还未抽象成可配置化元数据驱动。

### 风险
- 分页导航当前基于 `Request.Query` 透传参数；若后续新增复杂筛选对象绑定，需确认查询参数序列化策略一致，避免漏参。
- `PaginationBarModel` 目前默认保留所有查询参数，若后续引入敏感参数（临时 token）需显式排除。

### 下一步
1. 继续第二步：抽取“统一筛选表单容器（含提交/重置）”局部视图，减少列表页重复 HTML 结构。
2. 为分页公共件补最小单元测试（`PagingHelper`）与一个 Razor 集成回归测试样例，降低后续改动风险。

---

## 阶段盘点（2026-02-16，Tabler 全站皮肤替换）

### 已完成
- 已将全站布局基础骨架统一为 Tabler 风格：`page + navbar-vertical + navbar + page-wrapper + page-body`。
- 已重写 `Pages/Shared/_Layout.cshtml` 的资源引用与默认导航结构：
  - 资源改为本地 Tabler：`~/lib/tabler/dist/css/tabler.min.css`、`~/lib/tabler/dist/js/tabler.min.js`。
  - 保留 Razor 结构：`@RenderBody()`、`@RenderSection("Scripts")`、`@RenderSection("Styles")`。
  - 默认侧边栏改为 Partial（`_Sidebar.cshtml`），并保留 Admin 页面通过 `@section Sidebar/@section Topbar` 覆盖布局能力。
- 已新增通用侧边栏 `Pages/Shared/_Sidebar.cshtml`（Home/Privacy/Admin 入口）。
- 已清理默认 Bootstrap 模板遗留样式，避免与 Tabler 冲突（`site.css`、`_Layout.cshtml.css`）。
- 已从官方推荐 jsDelivr（`@tabler/core@1.4.0`）下载并落地本地静态资源到 `wwwroot/lib/tabler/dist/`。
- 已完成可构建验证（独立输出目录）：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过。
- 已完成运行态页面结构验证（临时实例）：首页 HTML 确认包含 Tabler 本地 CSS/JS 与 `sidebar-menu` 结构。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Shared/_Layout.cshtml`
  - `CodeReleasePlatform.Web/Pages/Shared/_Sidebar.cshtml`
  - `CodeReleasePlatform.Web/Pages/Shared/_Layout.cshtml.css`
  - `CodeReleasePlatform.Web/wwwroot/css/site.css`
  - `CodeReleasePlatform.Web/wwwroot/lib/tabler/dist/css/tabler.min.css`
  - `CodeReleasePlatform.Web/wwwroot/lib/tabler/dist/js/tabler.min.js`

### 待补充
- 目前仅完成“全站皮肤层”替换，业务页面内部表格/表单细节样式仍沿用原有写法，可按模块逐步做 Tabler 组件化优化。
- 通用侧边栏目前为基础菜单（Home/Privacy/Admin），后续可按业务导航需求扩展。

### 风险
- 机器上已有运行中的 `CodeReleasePlatform.Web` 进程占用默认 `bin\Debug/Release` 输出，直接 `dotnet build` 到默认输出会出现文件锁（本次已通过独立输出目录规避）。
- 后台页面仍加载自定义 `admin.css`，个别视觉细节可能覆盖 Tabler 默认样式（功能不受影响）。

### 下一步
1. 按业务优先级逐页将筛选区、按钮组、表格、空态提示统一为 Tabler 组件写法，减少旧样式混排。
2. 统一收敛 `admin.css` 中可被 Tabler 原生样式替代的规则，降低维护成本。
3. 你确认菜单信息架构后，我再把 `_Sidebar.cshtml` 扩展为完整站点导航（含权限可见性控制）。

---

## 阶段盘点（2026-02-16，修复 jQuery Validate 运行时报错）

### 已完成
- 已修复 `jquery.validate.min.js` 运行时报错（`jQuery` 未定义）：在全局布局恢复 `jQuery` 脚本加载，并确保在页面 `@section Scripts` 之前可用。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Shared/_Layout.cshtml`
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。

### 待补充
- 可后续评估是否需要将表单校验脚本按页面懒加载优化，减少非表单页脚本体积。

### 风险
- 若后续再次调整全局脚本顺序，需保持 `jQuery` 在 `jquery.validate` / `jquery.validate.unobtrusive` 之前加载。

### 下一步
1. 你刷新浏览器缓存后复测表单页（Ctrl+F5），确认该报错消失。
2. 若仍有 JS 异常，我继续按控制台堆栈逐条处理。

---

## 阶段盘点（2026-02-16，登录页独立布局修复）

### 已完成
- 已修复登录页错误继承主站布局的问题：登录页不再显示左侧菜单与顶部菜单。
- 新增独立认证布局 `Pages/Shared/_AuthLayout.cshtml`，仅保留登录页所需基础结构与脚本。
- 新增 `Pages/Account/_ViewStart.cshtml`，将 `Pages/Account` 下页面默认布局切换为 `_AuthLayout`。
- 已验证 `/Account/Login` HTML 不包含 `navbar-vertical` 与 `sidebar-menu`。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Shared/_AuthLayout.cshtml`
  - `CodeReleasePlatform.Web/Pages/Account/_ViewStart.cshtml`

### 待补充
- 认证页目前为简洁布局，后续可按品牌规范补充背景图、Logo 与辅助文案。

### 风险
- 若后续在 `Pages/Account` 下新增“需要主站壳”的页面，需显式指定 `Layout = "_Layout"` 或放到其他目录。

### 下一步
1. 你刷新并复测登录页 UI（建议 Ctrl+F5）。
2. 若确认无误，我再继续处理你后续 Tabler 细节（比如登录页视觉统一）。

---

## 阶段盘点（2026-02-16，后台首页视觉与信息层次增强）

### 已完成
- 已完成 `/Admin` 首页 UI 增强改造（不改业务逻辑与数据来源）：
  - KPI 卡片由单行文本升级为带图标信息卡；
  - 新增“快捷入口”操作区（上传版本包、发起部署、应用管理、审计日志）；
  - 最近部署表格新增空态提示与状态徽标（运行中/成功/失败/已停止）；
  - 右侧卡片改为“状态分布”并展示最近 10 条部署的进度条占比。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Index.cshtml`
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。

### 待补充
- 当前状态映射仍以内联规则维护，后续可统一抽取为共享状态显示组件。

### 风险
- 状态分布基于“最近 10 条部署”，样本较小时波动较大，不代表全局长期趋势。

### 下一步
1. 若你认可这版方向，我可以继续把首页增加“按应用分组的最近部署”与“最近失败告警”两个模块。
2. 可选：把首页快捷入口按权限动态显示，避免不同角色看到无权限入口。

---

## 阶段盘点（2026-02-16，后台首页第二步增强）

### 已完成
- 已在后台首页新增“最近失败告警”模块（Top 5 失败部署），展示应用/环境、版本、时间与错误信息。
- 已在后台首页新增“按应用部署概览”模块（Top 8），展示总部署、成功数、失败数与成功率进度条。
- 已扩展首页页面模型数据：
  - `RecentFailed`
  - `AppDeployStats`
- 已为本次修改的页面模型补齐中文注释（类、构造函数、方法、内部展示模型）。
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Index.cshtml.cs`

### 待补充
- 失败告警当前为列表展示，尚未提供“跳转到部署日志详情”的直达按钮。
- 按应用统计当前为全量历史聚合，尚未增加时间范围筛选（如近7天/30天）。

### 风险
- 若历史部署数据量持续增长，全量应用聚合查询成本会增加，后续可考虑加时间窗口或预聚合缓存。

### 下一步
1. 增加“失败记录直达日志页”入口，缩短排障路径。
2. 为“按应用部署概览”增加时间范围切换（近7天/30天/全部）。
3. 可选：新增“最近成功部署”或“待处理异常数”卡片，增强运维可见性。

---

## 阶段盘点（2026-02-16，首页失败日志直达与统计时间范围）

### 已完成
- 已在后台首页“最近失败告警”模块增加“查看日志”按钮，支持一键跳转：`/Admin/Deployments/Logs?DeploymentId=...`。
- 已为“按应用部署概览”增加统计时间范围切换（近7天/近30天/全部）。
- 已在首页页面模型新增 `StatWindowDays`（GET 参数），并实现参数合法性归一化（仅允许 7/30/0）。
- 应用部署统计查询已按时间范围动态过滤，默认近30天。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Index.cshtml.cs`
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。

### 待补充
- 当前时间范围切换为同步提交，下阶段可优化为更平滑的无刷新切换（可选）。

### 风险
- “全部”统计在部署数据量极大时查询成本会提高，后续可考虑限制最大时间窗口或增加统计缓存。

### 下一步
1. 在失败告警中增加“应用到部署列表过滤”的快捷入口，进一步缩短排障路径。
2. 可选：将统计时间范围扩展到“自定义开始/结束时间”。
3. 可选：为首页卡片补充今日新增发布/今日部署成功率指标。

---

## 阶段盘点（2026-02-16，人员权限分层 RBAC 落地）

### 已完成
- 已按“软件部门 + 综合工程部门”场景落地最小可用 RBAC：
  - 角色：`admin`（平台管理员）、`software`（软件部门）、`field`（综合工程）。
- 已扩展后台用户模型与映射：
  - `rel_admin_user` 新增/映射 `role_code` 字段；
  - 登录成功后写入 `ClaimTypes.Role`，用于策略授权与菜单可见性控制。
- 已新增授权常量：
  - `AppRoles`
  - `PermissionPolicies`
- 已在 `Program.cs` 接入页面级授权策略：
  - `/Admin`：三类角色可访问；
  - 管理类目录（Apps/Dicts/Deployments/Environments/SqlPackages/Starters/InstallerRuntime/AuditLogs）：仅 `admin/software`；
  - `Releases/Upload`、`Installers/Create`：仅 `admin/software`。
- 已在页面与 Handler 落地越权防护：
  - `Releases/Index`、`Installers/Index` 对删除按钮按角色隐藏；
  - `OnPostDeleteAsync` 追加服务端角色校验（`field` 直接 `Forbid`）。
- 已按角色调整后台导航菜单：
  - `admin/software` 显示完整管理菜单；
  - `field` 仅显示下载相关入口（版本下载、安装包下载）。
- 已补充 SQL 脚本：
  - 新增增量脚本 `Docs/sql/20260216_add_rel_admin_user_role_code.sql`；
  - 更新初始化脚本 `Docs/sql/20260215_add_rel_admin_user.sql`（含 `role_code`）。
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Program.cs`
  - `CodeReleasePlatform.Web/Services/AdminUserAuthService.cs`
  - `CodeReleasePlatform.Web/Pages/Account/Login.cshtml.cs`
  - `CodeReleasePlatform.Web/Models/RelAdminUser.cs`
  - `CodeReleasePlatform.Web/Data/ReleaseDbContext.Partial.cs`
  - `CodeReleasePlatform.Web/Pages/Shared/_AdminLayout.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Security/AppRoles.cs`
  - `CodeReleasePlatform.Web/Security/PermissionPolicies.cs`
  - `Docs/sql/20260215_add_rel_admin_user.sql`
  - `Docs/sql/20260216_add_rel_admin_user_role_code.sql`

### 待补充
- 目前 `field` 角色以“下载可用”优先，尚未单独建设“下载中心”聚合页（后续可减少菜单分散）。
- 尚未提供后台用户管理页来维护 `role_code`（当前需 SQL 维护）。

### 风险
- 若数据库未执行 `role_code` 脚本，登录后角色将不可用，策略会导致访问异常。
- 当前 `AccessDeniedPath` 仍指向登录页，权限不足时体验不够直观（可后续新增 403 页面）。

### 下一步
1. 先在数据库执行：`Docs/sql/20260216_add_rel_admin_user_role_code.sql`。
2. 按人员分工分配角色：软件部门=`software`，综合工程=`field`。
3. 可选：新增 `/Admin/Users` 用户管理页（改密 + 启停 + 角色维护），彻底去掉手工 SQL 维护。

---

## 阶段盘点（2026-02-16，新增后台用户管理页）

### 已完成
- 已新增后台用户管理页面：`/Admin/Users`（仅 `admin` 角色可访问）。
- 页面能力已落地：
  - 用户筛选与分页（按关键字/角色/启停状态）；
  - 新增用户（账号、显示名、初始密码、角色）；
  - 启用/停用用户（禁止停用当前登录账号）；
  - 重置用户密码（现场输入新密码）。
- 已接入审计日志动作：
  - `admin_user_create`
  - `admin_user_enable`
  - `admin_user_disable`
  - `admin_user_reset_password`
- 已新增管理员专用授权策略 `AdminOnly` 并接入：
  - `Program.cs` 增加 `/Admin/Users` 目录授权。
- 已更新后台菜单：管理员可见“用户管理”入口。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Users/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Users/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Program.cs`
  - `CodeReleasePlatform.Web/Security/PermissionPolicies.cs`
  - `CodeReleasePlatform.Web/Pages/Shared/_AdminLayout.cshtml`
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。

### 待补充
- 目前用户管理页未提供“角色变更”独立操作（当前通过新建时指定角色，后续可补角色编辑）。
- 暂未提供“软删除用户”能力，当前以启停为主。

### 风险
- 重置密码为管理操作，建议后续补“密码复杂度提示”与“二次确认”交互，降低误操作风险。

### 下一步
1. 增加用户“角色变更”操作（admin/software/field 可切换）。
2. 可选：新增“强制下线（注销现有会话）”能力。
3. 可选：补一个 403 页面替代跳回登录页，提升权限不足体验。

---

## 阶段盘点（2026-02-16，用户角色可编辑）

### 已完成
- 已在 `/Admin/Users` 增加用户角色变更能力（软件部门/综合工程/平台管理员）。
- 已新增处理器 `OnPostChangeRoleAsync`，支持角色修改并写审计日志：`admin_user_change_role`。
- 已增加关键保护：禁止修改当前登录账号的角色，避免管理员误改后立即失去权限。
- 已修复 `Users` 页面与模型中的文本编码问题，统一为可读中文。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Users/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Users/Index.cshtml.cs`
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。

### 待补充
- 当前角色变更为单条即时提交，后续可补“批量角色调整”。

### 风险
- 若管理员账号较少，仍需规范操作流程，避免将唯一管理员账号停用（当前已禁止停用当前登录账号，但不阻止停用其他管理员）。

### 下一步
1. 可选：为“停用账号”增加“至少保留 1 个启用管理员”的硬校验。
2. 可选：加“强制下线”能力（重置密码/停用后立即使旧会话失效）。
3. 可选：补一个 403 权限不足页面，替代当前跳登录页的体验。

---

## 阶段盘点（2026-02-16，Users 改为列表与新增编辑分离）

### 已完成
- 已将用户管理改为“列表页 + 新增/编辑复用页”结构：
  - 列表页：`/Admin/Users`（仅筛选、分页、启停、跳转编辑）；
  - 新增/编辑页：`/Admin/Users/Edit`（通过 `id` 复用：`id<=0` 新增，`id>0` 编辑）。
- 编辑页已支持：
  - 账号（编辑模式只读）
  - 显示名
  - 角色
  - 启停状态
  - 密码（编辑时留空不改）
- 已增加编辑页保护规则：
  - 禁止修改当前登录账号角色；
  - 禁止停用当前登录账号；
  - 编辑模式禁止修改账号。
- 审计动作：
  - 新增：`admin_user_create`
  - 编辑：`admin_user_edit`
  - 列表启停：`admin_user_enable` / `admin_user_disable`
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Users/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Users/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Users/Edit.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Users/Edit.cshtml.cs`
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。

### 待补充
- 其余模块（Apps/Dicts/Releases/Installers 等）仍未统一为“单一新增编辑页（按 id 复用）”模式。

### 风险
- 当前仅完成 Users 模块重构；在全站统一前，不同模块页面形态仍存在差异，可能增加培训与维护成本。

### 下一步
1. 按同一规范迁移 `Apps`（优先），将 Create/Edit 合并为一个 Edit 页（id 复用）。
2. 迁移 `Dicts` 与 `Dicts/Items`。
3. 迁移 `SqlPackages`、`Starters`、`Installers`（其中 Installers 可保留生成页并补编辑页约束）。

---

## 阶段盘点（2026-02-16，Apps 改为列表与新增编辑分离）

### 已完成
- 已将 Apps 模块改为“列表页 + 新增/编辑复用页”结构：
  - 列表页：`/Admin/Apps`；
  - 新增/编辑复用页：`/Admin/Apps/Edit`（`id<=0` 新增，`id>0` 编辑）。
- 已调整 Apps 列表入口：
  - “新增应用”跳转改为 `/Admin/Apps/Edit`；
  - “编辑”继续跳转 `/Admin/Apps/Edit?id=...`。
- 已重写 Apps 编辑页面模型，统一处理新增与编辑，并保留审计日志：
  - 新增：`app_create`
  - 编辑：`app_edit`
- 已将旧路由 `/Admin/Apps/Create` 改为兼容跳转到统一 Edit 页（避免旧链接失效）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Edit.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Edit.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Create.cshtml.cs`
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。

### 待补充
- Apps 仍保留 `/Admin/Apps/Delete` 独立删除页（符合“列表 + 新增编辑分离”但未收敛删除交互形态）。

### 风险
- 旧 Create 页面已做跳转兼容；若未来删除该路由，需确认外部书签和文档链接已同步更新。

### 下一步
1. 按同一规范继续迁移 `Dicts` 与 `Dicts/Items`（优先）。
2. 再迁移 `SqlPackages` 与 `Starters` 的新增/编辑页复用逻辑。
3. 统一删除交互策略（弹窗确认 vs 独立确认页）。

---

## 阶段盘点（2026-02-16，Dicts 与 Dicts/Items 新增编辑合并）

### 已完成
- 已将 `Dicts` 模块改为“列表页 + 新增/编辑复用页”结构：
  - 列表页：`/Admin/Dicts/Index`
  - 新增/编辑复用页：`/Admin/Dicts/Edit`（`id<=0` 新增，`id>0` 编辑）
- 已将 `Dicts/Items` 模块改为“列表页 + 新增/编辑复用页”结构：
  - 列表页：`/Admin/Dicts/Items/Index`
  - 新增/编辑复用页：`/Admin/Dicts/Items/Edit`（`id<=0` 新增，`id>0` 编辑）
- 已调整列表页入口：
  - 字典类型“新增”改到 `Dicts/Edit`
  - 字典项“新增”改到 `Items/Edit?typeId=...`
- 已保留旧路由兼容：
  - `Dicts/Create` 改为跳转到 `Dicts/Edit`
  - `Dicts/Items/Create` 改为跳转到 `Dicts/Items/Edit`
- 已保留并发校验与审计写入：
  - `dict_type_create` / `dict_type_edit`
  - `dict_item_create` / `dict_item_edit`
- 已补 `Program.cs` 页面授权映射：
  - `/Admin/Apps/Edit`
  - `/Admin/Dicts/Edit`
  - `/Admin/Dicts/Items/Edit`
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Edit.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Edit.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Edit.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Edit.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Dicts/Items/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Program.cs`
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。

### 待补充
- 删除页目前仍独立存在（`Delete` 页面），与新增编辑分离策略不冲突，但删除交互形态未统一。

### 风险
- 旧 `Create` 页面保留为跳转兼容；若后续移除这些文件，需同步更新内部链接与文档。

### 下一步
1. 按同一规范迁移 `SqlPackages`（新增/编辑合并）。
2. 迁移 `Starters`（新增/编辑合并）。
3. 评估 `Installers` 是否保留生成页独立语义，或补统一编辑入口。

---

## 阶段盘点（2026-04-24，项目代码逻辑梳理）

### 已完成
- 已完成项目代码结构与业务逻辑梳理，覆盖启动配置、DbContext 映射、服务层、后台页面处理器与权限菜单。
- 确认当前项目定位：基于 ASP.NET Core Razor Pages + EF Core + SQL Server 的代码版本发布、下载、部署与安装器生成后台。
- 本次未修改业务代码；仅更新续接文档。
- 关键文件：
  - `CodeReleasePlatform.Web/Program.cs`
  - `CodeReleasePlatform.Web/Data/ReleaseDbContext.cs`
  - `CodeReleasePlatform.Web/Data/ReleaseDbContext.Partial.cs`
  - `CodeReleasePlatform.Web/Services/DeploymentService.cs`
  - `CodeReleasePlatform.Web/Services/InstallerPackageService.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/*`
  - `Docs/phase-status.md`

### 待补充
- `SqlPackages`、`Starters` 仍是独立 Create/Edit 页面，尚未迁移为统一新增/编辑复用页。
- `Installers` 目前以生成页为主，尚未建设安装器编辑或重新生成的统一入口。
- `field` 角色目前通过版本列表和安装器列表下载，尚未建设独立“下载中心”聚合页。
- 用户停用尚未做“至少保留 1 个启用管理员”的硬校验，重置密码/停用后也未强制旧会话失效。
- 权限不足仍跳转登录页，尚未提供独立 403 页面。

### 风险
- 仍有部分历史源码注释存在乱码或 TODO 占位，主要集中在 `DeploymentService`、`Deployments`、`Apps`、`Dicts` 等旧文件，影响维护阅读。
- `Apps/Delete` 会硬删除应用及关联版本、环境、部署、安装器记录，和其他模块大量使用软删的策略不一致，误操作风险较高。
- `InstallerRuntime` 上传后会直接写入 `appsettings.json`，部署环境若只读或多实例运行，可能产生配置写入失败或实例不一致。
- `appsettings.json` 当前包含本地 SQL Server `sa` 密码示例，生产部署需改为环境变量或机密配置。
- `SqlPackages/Edit` 当前未写审计日志，且类/方法注释不完整，不符合后续新增/修改规范。

### 下一步
1. 优先清理历史乱码注释与 TODO，占用小但能显著降低维护成本。
2. 将 `SqlPackages`、`Starters` 迁移为列表页 + 统一 Edit 页结构，并补齐审计与注释规范。
3. 收敛删除策略：优先把 `Apps/Delete` 改为禁用或软删，避免级联硬删除。
4. 增加独立 403 页面与下载中心页，改善 `field` 角色使用体验。
5. 评估 `InstallerRuntime` 配置更新方式，避免运行时直接改写 `appsettings.json` 带来的部署风险。

---

## 阶段盘点（2026-04-24，补齐未完成项）

### 已完成
- 已新增全局编码规范 skill：`C:\Users\13959\.codex\skills\coding-ground-rules\SKILL.md`，写入三条规则：拒绝复杂逻辑、公共方法集中复用、中文注释与 UTF-8 编码。
- 已新增公共上传工具 `FileUploadHelper`，统一上传文件落盘与 SHA256 计算，并在 SQL 安装包、启动器包页面复用。
- 已将 `SqlPackages` 改为列表页 + 统一新增/编辑页，旧 `/Create` 路由保留兼容跳转提示；编辑动作已补审计日志。
- 已将 `Starters` 改为列表页 + 统一新增/编辑页，旧 `/Create` 路由保留兼容跳转提示。
- 已新增 `/Account/AccessDenied`，权限不足不再跳回登录页。
- 已新增 `/Admin/Downloads` 下载中心，聚合版本包和安装器包下载入口，便于 `field` 角色使用。
- 已在安装器列表增加“重新生成”能力：非 SQL 安装器可基于原前端包、后端包、启动器包和 startConfig 生成新记录；包含 SQL 配置的安装器会提示回生成页重新选择 SQL 参数。
- 已增强用户安全：
  - 至少保留 1 个启用的 `admin` 账号；
  - 停用、改密、角色变更、账号信息更新后旧 Cookie 会失效。
- 已将应用“删除”收敛为“停用”，保留历史版本、环境、部署和安装器记录，避免级联硬删除。
- 已清理项目代码中的主要历史乱码注释与 TODO 占位。
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web/CodeReleasePlatform.Web.csproj -o ./artifacts/build-check -p:UseAppHost=false` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Infrastructure/FileUploadHelper.cs`
  - `CodeReleasePlatform.Web/Security/AuthClaimTypes.cs`
  - `CodeReleasePlatform.Web/Program.cs`
  - `CodeReleasePlatform.Web/Pages/Account/AccessDenied.cshtml`
  - `CodeReleasePlatform.Web/Pages/Account/AccessDenied.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Downloads/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Downloads/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/SqlPackages/*`
  - `CodeReleasePlatform.Web/Pages/Admin/Starters/*`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Users/*`
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Delete.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Delete.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Shared/_AdminLayout.cshtml`

### 待补充
- `InstallerRuntime` 仍会直接更新 `appsettings.json` 中的运行时路径；后续可改为数据库配置或独立配置表。
- 安装器重新生成暂不自动复用 SQL 安装参数，因为现有 `rel_installer_package` 未保存 SQL 包 ID 和初始化脚本来源。
- 下载中心当前按版本包和安装器包并列分页，后续可按实际使用习惯拆成独立分页或增加类型筛选。

### 风险
- Cookie 校验每次请求会查一次 `rel_admin_user`，数据量小影响很低；如后续访问量增大，可增加短缓存。
- `Apps/Delete` 旧路由语义仍叫 Delete，但实际执行停用；后续可新增 `/Disable` 路由并逐步移除旧路由。
- 旧 `/Create` 页面仍存在但只作兼容提示；外部书签不会报错，但建议后续文档统一指向 `/Edit`。

### 下一步
1. 将安装器 SQL 相关参数持久化到安装器记录，支持带 SQL 配置的完整重新生成。
2. 评估把 `InstallerRuntime` 路径配置迁移到数据库，避免运行时改写 `appsettings.json`。
3. 下载中心按现场使用反馈补充类型筛选、批量下载或更清晰的版本说明。

---

## 阶段盘点（2026-04-25，配置安全、SQL 安装器持久化与部署回滚）

### 已完成
- 已将安装器运行时路径从运行时改写 `appsettings.json` 改为写入数据库配置表 `rel_system_setting`，安装器构建优先读取数据库配置。
- 已新增系统检查页面 `/Admin/SystemCheck`，用于检查默认弱口令连接串、关键表、关键字段和唯一索引是否存在。
- 已将 `appsettings.json` 中示例连接串密码改为 `CHANGE_ME`，并将 `Installer:RuntimeExePath` 置空，避免仓库内保留本地真实路径。
- 已新增安装器 SQL 参数持久化字段，生成安装器时保存 SQL 包、实例名、端口、数据库名、初始化脚本路径和加密后的 SA 密码。
- 已增强安装器“重新生成”：可复用已保存的 SQL 配置完整重新生成；历史未持久化 SQL 参数的安装器会给出明确提示。
- 已新增部署前检查：部署记录落库前先检查部署目录、nginx.exe 文件和端口，减少 Pending 脏记录。
- 已在部署管理环境卡片增加“回滚”按钮，可启动上一条可复用部署记录，并写入 `deployment_rollback` 审计日志。
- 已新增数据库增量脚本：`Docs/sql/20260425_add_system_settings_and_installer_sql_config.sql`。
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/appsettings.json`
  - `CodeReleasePlatform.Web/Program.cs`
  - `CodeReleasePlatform.Web/Data/ReleaseDbContext.Partial.cs`
  - `CodeReleasePlatform.Web/Models/RelInstallerPackage.cs`
  - `CodeReleasePlatform.Web/Models/RelSystemSetting.cs`
  - `CodeReleasePlatform.Web/Security/SystemSettingKeys.cs`
  - `CodeReleasePlatform.Web/Services/SystemSettingService.cs`
  - `CodeReleasePlatform.Web/Services/InstallerPackageService.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/InstallerRuntime/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/SystemCheck/*`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Create.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Infrastructure/DeploymentPrecheckHelper.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Shared/_AdminLayout.cshtml`
  - `Docs/sql/20260425_add_system_settings_and_installer_sql_config.sql`

### 待补充
- 目标数据库需要执行 `Docs/sql/20260425_add_system_settings_and_installer_sql_config.sql`，否则新配置表和安装器 SQL 字段不可用。
- 需要在 `/Admin/InstallerRuntime` 重新上传或保存安装器运行时 EXE 路径，填充 `rel_system_setting`。
- 需要用真实 SQL 安装器配置做一次端到端生成与重新生成验证。
- 系统检查页面目前覆盖核心结构，后续可增加 DataProtection Key 持久化、运行时 EXE 路径和存储目录可写性检查。

### 风险
- `appsettings.json` 中的 `CHANGE_ME` 只是占位，真实环境必须用环境变量或安全配置覆盖连接串。
- 新增 SA 密码加密依赖 ASP.NET Core DataProtection；多实例部署时需配置共享 KeyRing，否则旧实例加密的新实例可能无法解密。
- 部署前端口检查为避免误拦截正在运行的同应用同作用域旧版本，会跳过该场景的端口占用检查；真实冲突仍可能在启动阶段暴露。
- 未执行数据库增量脚本时，安装器生成、重新生成和系统检查会因缺表/缺字段失败。

### 下一步
1. 在 `code_release_platform` 库执行 `Docs/sql/20260425_add_system_settings_and_installer_sql_config.sql`。
2. 重新配置真实连接串与安装器运行时 EXE 路径，并打开 `/Admin/SystemCheck` 验证结构与配置状态。
3. 用含 SQL Server 的安装器做“生成 -> 下载 -> 重新生成”完整验证。
4. 用前端和后端各做一次部署，确认部署前检查、日志、停止和回滚链路都能正常工作。

---

## 阶段盘点（2026-04-25，安装器运行时与启动器纳入平台管理）

### 已完成
- 已新增改造计划文档：`Docs/installcode-startprogram-platform-plan.md`。
- `InstallCode` 已支持平台追加 payload 协议：
  - 识别 EXE 尾部 `CRPZP001` trailer；
  - 解压平台生成的 `payload.zip` 到运行时 `Resources`；
  - `ManifestLoader` 优先读取 `Resources/install.manifest.json`，并兼容旧嵌入资源。
- `InstallCode` 已补充 `sqlserver` 安装项执行：
  - 支持 exe/zip SQL Server 安装包；
  - 支持实例名、特性、混合模式、SA 密码、TCP 端口、初始化数据库与 SQL 脚本；
  - 安装日志写入 `sql_install.log`，失败会抛出明确错误并回到安装界面。
- `StartProgram` 已改为只管理自身启动的进程：
  - 新增托管进程表；
  - 退出时只清理自身拉起的子进程，不再按进程名全局 kill；
  - 支持 `stopOnExit` 与 `webViewWaitSeconds`；
  - `start.config.json` 读取失败会记录日志并回退默认配置。
- 平台侧已新增启动器包结构校验：
  - 根目录必须直接包含 `StartProgram.exe`；
  - 拦截 `.svn/.vs/packages/obj/bin`、WebView2 缓存、嵌套 `StartProgram.zip` 等错误包结构。
- 平台侧已新增安装器运行时 EXE 基础校验，并将安装器生成记录的 `GeneratedBy` 改为当前登录用户。
- 已生成可上传平台的干净启动器包：
  - `D:\Code\Suite\StartProgram\StartProgram.runtime.zip`
- 已完成编译校验：
  - `dotnet build CodeReleasePlatform.Web\CodeReleasePlatform.Web.csproj -o .\artifacts\build-check -p:UseAppHost=false` 通过（0 warning，0 error）；
  - VS 2022 MSBuild 编译 `StartProgram.sln` 通过；
  - VS 2022 MSBuild 编译 `InstallCode.sln` 通过。
- 关键文件：
  - `Docs/installcode-startprogram-platform-plan.md`
  - `CodeReleasePlatform.Web/Infrastructure/StarterPackageValidator.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Starters/Edit.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/InstallerRuntime/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Installers/Create.cshtml.cs`
  - `InstallCode/InstallCode/Common/PayloadResourceManager.cs`
  - `InstallCode/InstallCode/Common/ManifestLoader.cs`
  - `InstallCode/InstallCode/Common/InstallExecutor.cs`
  - `InstallCode/InstallCode/Common/ZipHelper.cs`
  - `InstallCode/InstallCode/App.xaml.cs`
  - `InstallCode/InstallCode/ViewModels/InstallerViewModel.cs`
  - `StartProgram/StartProgram/Common/ManagedProcessRegistry.cs`
  - `StartProgram/StartProgram/Common/StartupConfig.cs`
  - `StartProgram/StartProgram/Common/StartupConfigLoader.cs`
  - `StartProgram/StartProgram/App.xaml.cs`
  - `StartProgram/StartProgram/MainWindow.xaml.cs`

### 待补充
- 仍需用真实 SQL Server 安装包做一次现场端到端安装验证，确认不同 SQL 安装介质的静默参数兼容。
- 仍需将 `InstallCode` 的运行时 EXE 重新上传到 `/Admin/InstallerRuntime`，再用平台重新生成安装器。
- 仍需把 `StartProgram.runtime.zip` 上传到 `/Admin/Starters`，替换旧的源码/缓存包。
- 可后续增加安装器运行时版本标识，平台上传时校验运行时支持的 manifest schema 和安装项类型。

### 风险
- SQL Server 静默安装参数在不同版本/介质上可能存在差异，当前实现按标准 setup 参数处理，真实安装包仍需实测。
- SQL 初始化连接默认使用 `127.0.0.1,{tcpPort}` + `sa`，如果目标机策略禁用 SQL 登录或端口未及时生效，初始化会失败并提示日志路径。
- `StartProgram.runtime.zip` 是本次基于 Debug 输出生成的干净运行包；正式发布建议由 Release 输出目录生成。
- 旧的 `D:\Code\Suite\StartProgram\StartProgram.zip` 仍存在且不建议上传，新平台校验会拒绝该类错误结构。

### 下一步
1. 用 Release 配置重新编译 `InstallCode` 与 `StartProgram`，生成正式运行时 EXE 和正式启动器 zip。
2. 在平台 `/Admin/InstallerRuntime` 上传新的 `InstallCode.exe`。
3. 在平台 `/Admin/Starters` 上传 `StartProgram.runtime.zip` 或 Release 版启动器 zip。
4. 选择前端包、后端包、启动器包生成安装器，并在测试机执行完整安装。
5. 用含 SQL Server 的安装器做真实安装、端口启用、建库和初始化脚本验证。

---

## 阶段盘点（2026-05-09，部署页面流程简化）

### 已完成
- `/Admin/Apps` 应用列表操作列新增“部署”按钮，跳转到 `/Admin/Deployments?AppId={应用ID}`，保留原有编辑与停用入口。
- `/Admin/Deployments` 无 `AppId` 时改为展示所有启用应用卡片，未部署的前端/后端显示“未部署”。
- `/Admin/Deployments?AppId=xxx` 改为固定展示“后端服务”和“前端站点”两张主卡片，显示当前版本、状态、部署根目录、最近部署路径、基础 URL 和访问地址。
- 前端/后端卡片新增明确部署入口：`PackageType=1` 进入前端部署，`PackageType=2` 进入后端部署；已有部署记录时保留启动、停止、日志、回滚与删除环境操作。
- `/Admin/Deployments/Deploy` 支持从 query 接收 `AppId` 与 `PackageType`，按部署类型筛选版本和环境，并按前端/后端隐藏无关字段；前端 nginx.conf 收纳到“高级配置：nginx.conf”。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Apps/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
  - `Docs/phase-status.md`

### 待补充
- 本次未做运行状态真实性刷新、健康检查、启动顺序优化，这些留到后续测试后再决定。

### 风险
- 本次主要是页面流程调整，底层部署启动逻辑未大改，需要用户手动测试验证。

### 下一步
1. 用户测试部署流程后，再根据实际问题处理状态刷新、日志展示、启动顺序等。

---

## 阶段盘点（2026-05-09，部署表单默认值自动填充）

### 已完成
- 已新增 `Storage:DeployRoot` 配置，默认值为 `D:\\Deploy\\apps`，并在 `StorageOptions` 中增加 `DeployRoot` 属性。
- 已在部署表单新增默认值填充：新增部署时按 `AppId`、`PackageType` 和版本自动补齐环境键、环境名称、部署根目录、部署路径、端口、URL、后端启动命令等常用字段。
- 已支持从 GET query 接收 `ReleaseId`，版本选择后会刷新页面并按版本号重新生成默认部署路径，同时保留 `AppId`、`PackageType`、`EnvId` 和编辑标记。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml`
  - `CodeReleasePlatform.Web/Program.cs`
  - `CodeReleasePlatform.Web/appsettings.json`
  - `Docs/phase-status.md`

### 待补充
- nginx.exe 路径仍暂时需要手动填写或继承历史记录。
- 启动命令默认 `dotnet Api.dll`，后续可从 Release Manifest 或应用配置读取。
- 端口仍是固定默认值，未做自动探测。

### 风险
- 默认端口 5000/8080 可能与本机已有服务冲突，需要用户部署时手动调整。
- 默认启动命令可能不匹配实际后端 dll 名称。

### 下一步
- 用户测试部署流程后，再决定是否做前端 dist 包校验、nginx 全局配置、运行状态刷新。

---

## 阶段盘点（2026-05-09，后端 exe 启动规则与部署卡片编辑入口）

### 已完成
- 后端默认启动命令已改为 `Api.exe`，页面提示统一改为 exe 启动说明。
- 后端部署提交已拦截 `dotnet` / `.dll` 启动命令，并提示填写发布包中的 exe 文件名。
- 创建部署记录时立即保存 `StartCommand`，便于启动失败后回查本次实际命令。
- 启动已有部署失败改为页面提示，不再抛到 ASP.NET 未处理异常页。
- 运行整个应用调整为后端先启动、前端后启动；后端失败时不继续启动前端。
- 启动日志已记录实际 `CommandLine` / `FileName` / `Arguments` / `WorkingDirectory`。
- 后端服务卡片已显示启动命令。
- 后端服务卡片和前端站点卡片已新增“编辑配置”入口。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml`
  - `CodeReleasePlatform.Web/Services/DeploymentService.cs`
  - `Docs/phase-status.md`

### 待补充
- 后续可从发布包自动识别唯一 exe 并自动填充启动命令。
- 后续可增加运行状态刷新。
- 后续可完善前端 dist 包校验和 nginx 全局配置。

### 风险
- 如果发布包中的 exe 不叫 `Api.exe`，需要用户手动修改启动命令。
- 如果目录中存在多个 exe，当前暂不自动判断。
- 当前仍未做健康检查，启动成功只代表进程未立即退出。

### 下一步
- 用户测试后，再决定是否做“自动扫描 exe 并填充启动命令”。
- 根据实际部署日志继续优化启动失败提示。

---

## 阶段盘点（2026-05-09，环境删除改为真删除）

### 已完成
- 部署管理页“删除环境”从停用改为真删除。
- 删除环境时同步删除该环境下的部署记录。
- 删除前尝试停止有 `ProcessId` 的部署进程，停止失败只记录日志不阻断删除。
- 应用环境批量删除从停用改为真删除，并同步删除相关部署记录。
- 环境管理页保留启用/停用，并新增真删除按钮。
- 环境唯一性规则调整为 `app_id + env_scope + env_key`。
- 新增数据库唯一索引修复脚本：`Docs/sql/20260509_fix_rel_environment_unique_index.sql`。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Environments/Index.cshtml`
  - `CodeReleasePlatform.Web/Data/ReleaseDbContext.cs`
  - `Docs/sql/20260509_fix_rel_environment_unique_index.sql`
  - `Docs/phase-status.md`

### 待补充
- 需要在目标数据库执行新增 SQL 脚本。
- 如果目标库存在重复 `app_id + env_scope + env_key` 数据，需要人工处理后再建唯一索引。

### 风险
- 真删除会删除 `rel_deployment` 部署记录，历史部署记录不再保留。
- 物理部署目录不会删除，需要用户自行清理磁盘。
- 如果数据库仍保留旧 `ux_rel_env_key`，不同应用的 `backend/frontend` 环境键仍会冲突。

### 下一步
- 执行 SQL 脚本。
- 测试删除环境后重新创建 `backend/frontend`。
- 测试不同应用都创建 `backend/frontend` 是否正常。

---

## 阶段盘点（2026-05-09，后端程序控制台输出窗口）

### 已完成
- 后端服务卡片新增“后端程序控制台输出”折叠窗口。
- 可在卡片内查看被部署后端程序 stdout/stderr 最后 200 行。
- 增加刷新日志入口和完整日志页入口。
- 日志读取使用 FileShare.ReadWrite，避免后端程序写日志时读取失败。
- 明确页面文案：展示的是被部署程序输出，不是平台自身日志。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml`
  - `Docs/phase-status.md`

### 待补充
- 当前日志窗口不是实时推送，需要手动刷新页面。
- 后续可按需增加自动刷新或 SignalR 实时日志。
- 后续可按需支持读取后端自定义日志文件，例如 logs/app.log。

### 风险
- 如果被部署后端程序不向 Console 输出日志，窗口中不会有业务日志。
- 如果后端日志量很大，当前只展示最后 200 行。
- 如果后端日志写入自定义文件而不是 stdout/stderr，本窗口暂时看不到。

### 下一步
- 测试后端程序 Console.WriteLine / ILogger Console 输出是否进入 deploy_stdout.log。
- 根据测试结果决定是否增加自动刷新或自定义日志文件读取。

---

## 阶段盘点（2026-05-09，后端控制台大日志面板自动刷新）

### 已完成
- 移除后端卡片内部小日志窗口。
- 移除部署管理中的单独日志页入口。
- 应用部署详情页新增全宽后端程序控制台输出面板。
- 日志区域放大，stdout/stderr 分区展示。
- 新增 AJAX 日志读取接口 BackendConsoleLog。
- 日志默认每 3 秒自动刷新。
- 支持关闭/开启自动刷新。
- 支持立即刷新。
- 刷新时不整页刷新，不丢失页面滚动位置。
- 接近底部时自动滚动到底部，查看历史时不强制滚动。
- 关键文件：
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Logs.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Logs.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Index.cshtml`
  - `Docs/phase-status.md`

### 待补充
- 当前只读取 stdout/stderr，暂未读取后端自定义日志文件。
- 当前自动刷新间隔固定为 3 秒，后续可做成可配置。
- 后续可按需增加清屏按钮、复制按钮、关键字过滤。

### 风险
- 如果被部署后端程序不向 Console 输出日志，日志面板不会显示业务日志。
- 如果后端日志写入自定义文件而不是 stdout/stderr，本窗口暂时看不到。
- 日志量很大时当前只展示最后 300 行。

### 下一步
- 测试后端程序运行时 Console.WriteLine / ILogger Console 输出是否能持续刷新显示。
- 根据体验决定是否增加日志过滤、复制和自动刷新间隔设置。

---

## 阶段盘点（2026-05-09，后端日志刷新状态文案优化）

### 已完成
- 移除“自动刷新中...”状态文案。
- 刷新成功状态改为“已刷新：HH:mm:ss，耗时 xxxms”。
- 前端计算 AJAX 请求耗时。
- 保留自动刷新、立即刷新和滚动逻辑。

### 待补充
- 后续可按需增加自动刷新间隔配置。

### 风险
- 该改动只影响页面显示文案，不改变日志读取和部署逻辑。

### 下一步
- 继续测试后端程序控制台输出刷新体验。

---

## 阶段盘点（2026-05-09，后端日志成功状态隐藏）

### 已完成
- 移除刷新成功后的“已刷新”状态显示。
- 日志刷新成功后只更新 stdout/stderr 内容，由用户根据输出内容判断刷新结果。
- 保留刷新失败提示和自动刷新暂停提示。
- 保留自动刷新、立即刷新和滚动逻辑。

### 待补充
- 后续可按需增加更轻量的刷新指示，例如按钮加载态样式。

### 风险
- 成功刷新不再显示时间或耗时，无法仅靠状态文字判断最近一次成功时间。

### 下一步
- 继续测试后端程序控制台输出刷新体验。

---

## 阶段盘点（2026-05-09，后端日志状态提示移除）

### 已完成
- 移除后端日志面板的等待刷新状态文字。
- 移除刷新失败和自动刷新暂停等状态提示。
- 立即刷新按钮不再切换禁用状态。
- 日志刷新失败时静默保留当前 stdout/stderr 内容。
- 保留自动刷新、立即刷新和滚动逻辑。

### 待补充
- 后续可按需增加不打扰页面的轻量状态展示。

### 风险
- 刷新失败时页面不再显示错误提示，需要通过浏览器开发者工具或后端日志排查接口异常。

### 下一步
- 继续测试后端程序控制台输出刷新体验。

---

## 阶段盘点（2026-05-09，版本包预解压与卡片切换版本）

### 已完成
- rel_release 增加预解压状态字段：`is_prepared`、`prepared_path`、`prepared_at`、`prepared_by`。
- 上传版本时支持勾选“添加到部署目录”。
- 包管理列表支持添加/重新添加到部署目录。
- 包管理列表支持移出部署目录，并保护运行中版本不被移出。
- 部署卡片支持选择已添加到部署目录的版本。
- 部署卡片支持“切换到选中版本”。
- 切换版本时不再解压 zip，直接使用 `prepared_path` 启动。
- 切换过程显示等待状态。
- 切换成功后跳转回部署管理应用详情页：`/Admin/Deployments?AppId={appId}`。
- 已完成编译校验：`dotnet build CodeReleasePlatform.sln` 通过（0 warning，0 error）。
- 关键文件路径：
  - `CodeReleasePlatform.Web/Models/RelRelease.Partial.cs`
  - `CodeReleasePlatform.Web/Data/ReleaseDbContext.Partial.cs`
  - `CodeReleasePlatform.Web/Services/ReleasePrepareService.cs`
  - `CodeReleasePlatform.Web/Program.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Upload.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Upload.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Releases/Index.cshtml.cs`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml`
  - `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
  - `Docs/sql/20260509_add_release_prepared_fields.sql`
  - `Docs/phase-status.md`

### 待补充
- 当前没有后台进度条，切换版本为同步等待。
- 当前只支持预解压 zip 到本地部署目录。
- 后续可考虑部署目录磁盘清理策略。
- 后续可考虑显示各版本目录占用空间。

### 风险
- 如果 `prepared_path` 被人工删除，切换版本会失败。
- 如果移出部署目录时误删目录，历史部署无法从该目录回滚。
- 如果版本包很大，添加到部署目录时页面会等待较久。
- 移出部署目录不会删除原始上传包。

### 下一步
- 测试上传时添加到部署目录。
- 测试包管理列表添加/移出部署目录。
- 测试后端卡片切换 1.0.0 / 1.0.1。
- 测试前端卡片切换版本。
- 根据测试结果再决定是否增加后台任务和进度条。

---

## 阶段盘点（2026-05-09，部署卡片切换版本与 Codex 规范补充）

### 已完成
- `AGENTS.md` 追加 Codex 执行规范和执行记录规范。
- 部署卡片空版本提示改为引导到版本管理添加到部署目录。
- 编辑配置页在编辑模式隐藏版本选择，只保留隐藏 `Input.ReleaseId`。
- 编辑配置页提示改为说明版本切换需返回部署卡片操作。
- 编辑保存不再因 `Input.ReleaseId` 校验失败，且不修改部署版本。
- 部署卡片切换失败时写入 `deployment_switch_prepared_release` 审计记录。
- 已执行 `dotnet build CodeReleasePlatform.sln`：通过，0 warning，0 error。

### 待补充
- 后续可按实际使用反馈再优化部署卡片版本下拉的排序或展示信息。

### 风险
- 本次未跑复杂回归测试，仅执行一次 solution build。
- 需用户后续在页面验证前端/后端卡片切换已准备版本的实际启动效果。

### 下一步
- 打开 `/Admin/Deployments?AppId=xxx` 验证卡片版本切换入口。
- 打开 `/Admin/Deployments/Deploy?EnvId=xxx&Edit=1` 验证编辑模式不再显示版本选择。

### 关键文件
- `AGENTS.md`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
- `Docs/phase-status.md`

---

## 阶段盘点（2026-05-09，后端启动前清空控制台日志）

### 已完成
- 确认版本选择已在 `/Admin/Deployments?AppId=xxx` 的后端服务卡片和前端站点卡片上。
- 确认应用列表卡片和编辑配置页不承载卡片版本切换入口。
- 后端部署启动前会清空 `_logs/deploy_stdout.log` 与 `_logs/deploy_stderr.log`。
- 点击“启动”已有后端部署、部署后端版本、切换后端已准备版本都会走统一清空逻辑。
- 清空日志时会创建 `_logs` 目录，日志文件不存在时会创建空文件。
- 已执行 `dotnet build CodeReleasePlatform.sln`：通过，0 warning，0 error。

### 待补充
- 后续可在真实后端程序上验证启动后日志面板只显示本次启动输出。

### 风险
- 本次未跑复杂回归测试，仅执行一次 solution build。
- 如果旧进程未被系统及时释放，极端情况下日志文件清空可能受进程占用影响。

### 下一步
- 通过部署后端版本、点击启动、卡片切换后端版本分别验证 stdout/stderr 从空日志开始。

### 关键文件
- `CodeReleasePlatform.Web/Services/DeploymentService.cs`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
- `Docs/phase-status.md`

---

## 阶段盘点（2026-05-09，新增部署自动准备版本包）

### 已完成
- 新增部署提交时复用 `ReleasePrepareService.PrepareReleaseAsync` 自动添加未准备版本到部署目录。
- 新增部署最终使用 `release.PreparedPath` / 自动准备返回路径作为 `RelDeployment.DeployPath`。
- 已准备但目录丢失的版本会重新调用准备逻辑修复目录。
- 新增部署改为调用 `StartExistingAsync` / `StartExistingFrontendAsync` 启动已准备目录，避免同一个 zip 再解压一份。
- 部署卡片版本下拉逻辑保持不变，仍只读取 `IsPrepared == true` 且 `PreparedPath` 不为空的版本。
- 已执行 `dotnet build CodeReleasePlatform.sln`：通过，0 warning，0 error。

### 待补充
- 后续可在页面上实际验证“上传后不手动添加，直接新增部署”后卡片下拉出现该版本。

### 风险
- 本次未跑复杂回归测试，仅执行一次 solution build。
- 自动准备发生在部署记录写入前；如果后续端口或 nginx 校验失败，版本仍可能已经被添加到部署目录。

### 下一步
- 测试后端未准备版本：新增部署成功后检查后端服务卡片版本下拉。
- 测试前端未准备版本：新增部署成功后检查前端站点卡片版本下拉。

### 关键文件
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
- `CodeReleasePlatform.Web/Services/ReleasePrepareService.cs`
- `CodeReleasePlatform.Web/Services/DeploymentService.cs`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
- `Docs/phase-status.md`

---

## 阶段盘点（2026-05-09，前端部署默认后端代理地址）

### 已完成
- 新增前端部署默认值会优先读取同应用最新后端部署记录。
- 优先使用 Running/Success 的最新后端部署；没有运行记录时使用最新一条后端部署。
- `BackendHost` 按部署记录、PublicUrl、环境 BaseUrl、旧默认值顺序补齐。
- `BackendPort` 按部署记录、PublicUrl、环境 BaseUrl、URL scheme、旧默认值顺序补齐。
- URL 解析做了容错，非标准 URL 不会阻断页面默认值填充。
- 已执行 `dotnet build CodeReleasePlatform.sln`：通过，0 warning，0 error。

### 待补充
- 后续可在页面上验证同应用已部署后端后，新增前端部署是否自动带出代理 IP 和端口。

### 风险
- 本次未跑复杂回归测试，仅执行一次 solution build。
- 如果历史后端部署记录中的 Host/URL 本身不适合作为前端代理地址，页面仍会按优先级带出，需要用户手动调整。

### 下一步
- 测试先部署后端，再新增前端部署，确认 `BackendHost` / `BackendPort` 默认值正确。

### 关键文件
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
- `Docs/phase-status.md`

---

## 阶段盘点（2026-05-09，系统级 NGINX 管理模块）

### 已完成
- 新增 `rel_nginx_instance` 幂等建表脚本，包含启用、默认、软删除和 rowversion 字段。
- 新增 `RelNginxInstance` 模型与 `ReleaseDbContext.Partial.cs` 映射。
- 新增后台 `/Admin/NginxInstances` 列表页，支持新增、编辑、启用/停用、设为默认、软删除。
- 新增后台 `/Admin/NginxInstances/Edit` 新增/编辑页，保存时校验 `nginx.exe` 文件存在。
- 保存时支持自动推断 NGINX 根目录，并保证默认实例唯一。
- 侧边栏新增“NGINX 管理”菜单。
- 接入基础审计：创建、编辑、启用、停用、设为默认、删除。
- 已执行 `dotnet build CodeReleasePlatform.sln`：通过，0 warning，0 error。

### 待补充
- 当前仅完成系统级 NGINX 维护，还没有接入前端部署页面选择。

### 风险
- 本次未跑复杂回归测试，仅执行一次 solution build。
- 数据库脚本需在目标库执行后，页面才能正常访问新表。

### 下一步
- 后续需要把前端部署页面的 `nginx.exe` 路径输入框改为选择 `rel_nginx_instance`。
- 后续需要部署记录保存选中的 nginx 信息。

### 关键文件
- `Docs/sql/20260509_add_rel_nginx_instance.sql`
- `CodeReleasePlatform.Web/Models/RelNginxInstance.cs`
- `CodeReleasePlatform.Web/Data/ReleaseDbContext.Partial.cs`
- `CodeReleasePlatform.Web/Pages/Admin/NginxInstances/Index.cshtml`
- `CodeReleasePlatform.Web/Pages/Admin/NginxInstances/Index.cshtml.cs`
- `CodeReleasePlatform.Web/Pages/Admin/NginxInstances/Edit.cshtml`
- `CodeReleasePlatform.Web/Pages/Admin/NginxInstances/Edit.cshtml.cs`
- `CodeReleasePlatform.Web/Pages/Shared/_AdminLayout.cshtml`
- `Docs/phase-status.md`

---

## 阶段盘点（2026-05-09，前端部署接入系统级 NGINX）

### 已完成
- 前端新增/编辑部署页面改为选择已启用的系统 NGINX，不再手填 `nginx.exe` 路径。
- 部署记录新增 `NginxInstanceId` 扩展字段映射，并新增 `rel_deployment.nginx_instance_id` 幂等 SQL 脚本。
- 前端部署和启动前会把系统 NGINX 根目录复制到当前部署目录 `_nginx`，并使用副本里的 `nginx.exe`。
- 前端版本切换会继承 `NginxInstanceId`，旧数据仅在没有来源 ID 时兼容已有 `NginxExePath`。
- 已执行 `dotnet build CodeReleasePlatform.sln`：通过，0 warning，0 error。

### 待补充
- 需要在目标数据库执行新增 SQL 脚本后再使用前端 NGINX 选择与启动流程。

### 风险
- 需要执行 `Docs/sql/20260509_add_rel_deployment_nginx_instance_id.sql` 给 `rel_deployment` 增加 `nginx_instance_id`。
- 需要用户实际验证多个前端应用同时启动时 NGINX 副本、配置、日志、临时目录互不影响。
- 本次未跑复杂回归测试，仅执行一次 solution build。

### 下一步
- 执行新增 SQL 脚本并在页面选择系统 NGINX 完成一次前端新增部署。
- 验证前端部署目录下 `_nginx`、`nginx.conf`、`logs`、`temp` 均按部署目录独立生成。

### 关键文件
- `Docs/sql/20260509_add_rel_deployment_nginx_instance_id.sql`
- `CodeReleasePlatform.Web/Models/RelDeployment.Partial.cs`
- `CodeReleasePlatform.Web/Data/ReleaseDbContext.Partial.cs`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Deploy.cshtml.cs`
- `CodeReleasePlatform.Web/Pages/Admin/Deployments/Index.cshtml.cs`
- `CodeReleasePlatform.Web/Services/DeploymentService.cs`
- `Docs/phase-status.md`
