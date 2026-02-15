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
