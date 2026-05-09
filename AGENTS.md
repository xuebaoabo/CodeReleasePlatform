# AGENTS.md — CodeReleasePlatform（给 Codex / Agent 的项目指南）

> 目标：让任何新会话/新 Agent 不用翻历史聊天，也能稳定理解并继续开发这个项目。

## 项目概览
- 项目名：CodeReleasePlatform
- 当前代码：单项目 `CodeReleasePlatform.Web`（ASP.NET Core Razor Pages）
- TargetFramework：`net10.0`
- ORM：EF Core `10.0.2`（SQL Server）
- 数据库：`code_release_platform`
- 主要功能：后台页面 CRUD（应用、版本、字典、部署、安装器等），版本 zip 上传保存到磁盘并写库

## 运行与配置
- 连接串：`appsettings.json -> ConnectionStrings:Default`
- 存储目录：`appsettings.json -> Storage:PackageRoot`（默认 `D:\Deploy\packages`）
- 上传大小：`Program.cs` 已将 `MultipartBodyLengthLimit` 设为 1GB；若部署到 IIS，还需要同时配置 IIS 的 `requestLimits`

常用命令：
- `dotnet restore`
- `dotnet run --project CodeReleasePlatform.Web`

## 代码结构（关键点）
- `Program.cs`：注册 Razor Pages、DbContext、上传限制、StorageOptions
- `Data/ReleaseDbContext.cs`：DB First 的 DbContext（含表映射与 FK）
- `Models/*`：DB First 实体（`RelApp/RelRelease/.../SysDictType/SysDictItem`）
- `Pages/Admin/*`：后台页面
  - `/Admin`：仪表盘
  - `/Admin/Apps`：应用管理
  - `/Admin/Releases`：版本列表
  - `/Admin/Releases/Upload`：上传 zip
  - `/Admin/Deployments`：部署管理（含环境选择/操作）
  - `/Admin/Dicts`：字典类型
  - `/Admin/Dicts/Items`：字典项
  - `/Admin/SqlPackages`：SQL 安装包管理
  - `/Admin/Installers`：安装器管理
  - `/Admin/InstallerRuntime`：安装器运行时管理
- `Pages/Shared/_AdminLayout.cshtml`：后台侧边栏导航

## 开发约定（请严格遵守）
1. **DB First**：`Models/DbContext` 来源于 Scaffold。
   - 需要扩展实体时优先用 `partial class` 放到新文件里，不要直接改生成文件。
2. **改动输出**：
   - 优先“指出改动文件 + 关键 diff/代码段”，必要时再给完整文件。
3. **编码统一**：
   - 所有 `.cs/.cshtml/.md` 统一保存为 UTF-8（建议 UTF-8 with BOM），避免中文字符串乱码。
4. **页面模式**：
   - Razor Pages 里保持 `OnGet/OnPost` 逻辑清晰；查询尽量 `AsNoTracking()`。
   - 列表页面注意排序、分页（可逐步补齐）。
5. **注释要求（强制）**：
   - 所有新增或修改的 `class`、`public/private` 方法，必须在定义处添加简洁中文注释（建议使用 `/// <summary>`）。
   - 注释需明确“这个类/方法是做什么的”，禁止无意义注释。

## Codex 执行规范
- 控制 token 消耗，只查看与当前任务直接相关的文件。
- 不要大范围搜索、扫描全仓、重构无关代码。
- 优先复用现有逻辑，不要另起一套流程。
- 只改用户明确要求的功能点。
- 除非用户明确要求，不跑复杂回归测试。
- 最多执行一次 `dotnet build CodeReleasePlatform.sln`。
- 如果未执行 build，要在 `Docs/phase-status.md` 记录。

## Codex 执行记录规范
- 每次任务结束必须更新 `Docs/phase-status.md`。
- 只追加本次记录，不要重写历史内容。
- 固定包含：已完成、待补充、风险、下一步、关键文件。
- 记录要短，写清实际改了什么、哪些文件改了、是否执行 build。

## 当前状态（基于 Docs/phase-status.md，2026-02-15）
### 已完成（摘要）
- Apps / Releases（上传、软删）/ Deployments / Dicts / Starters / SqlPackages / Installers / InstallerRuntime 均已有可用页面与基础流程。

### 近期待办（如果用户没指定任务，默认从这里挑）
- [ ] 加最基础的登录/权限（至少 `/Admin` 需要保护）
- [ ] 审计日志 `rel_audit_log` 写入与展示
- [ ] Releases 增加“下载版本包”入口与处理器（保留软删）
- [ ] 环境管理（`rel_environment`）拆分为独立后台 CRUD 页面

### 优先风险（需尽快处理）
- [ ] `appsettings.json` 中 `Installer:ManifestTemplatePath` 指向不存在路径，可能导致安装器生成失败
- [ ] Releases 业务去重与数据库唯一约束可能不一致（代码 `(AppId, Version, PackageType)` vs DB `(AppId, Version)`），需核对并统一
- [ ] Deploy 流程存在“先写部署记录再校验参数”的路径，可能产生 Pending 脏记录
- [ ] `DeploymentStatus.Success` 状态使用不足，状态语义不完整

## 会话续接提示
- 新会话开始时，请优先读取：`D:\MyCode\CodeReleasePlatform\Docs\phase-status.md`
- 用中文解释和回复用户

## 会话续接补充（强制）
- 每次会话结束前，必须更新 `Docs/phase-status.md`。
- 更新内容固定四块：`已完成`、`待补充`、`风险`、`下一步`。
- 若有代码改动，需在该次记录中列出关键文件路径。
