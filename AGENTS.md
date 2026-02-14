# AGENTS.md — CodeReleasePlatform（给 Codex / Agent 的项目指南）

> 目标：让任何新会话/新 Agent 不用翻历史聊天，也能稳定理解并继续开发这个项目。

## 项目概览
- 项目名：CodeReleasePlatform
- 当前代码：单项目 `CodeReleasePlatform.Web`（ASP.NET Core Razor Pages）
- TargetFramework：`net10.0`
- ORM：EF Core `10.0.2`（SQL Server）
- 数据库：`code_release_platform`
- 主要功能：后台页面 CRUD（应用、版本、字典），版本 zip 上传保存到磁盘并写库

## 运行与配置
- 连接串：`appsettings.json -> ConnectionStrings:Default`
- 存储目录：`appsettings.json -> Storage:PackageRoot`（默认 `D:\Deploy\packages`）
- 上传大小：Program.cs 已将 `MultipartBodyLengthLimit` 设为 1GB；若部署到 IIS，还需要同时配置 IIS 的 requestLimits。

常用命令：
- `dotnet restore`
- `dotnet run --project CodeReleasePlatform.Web`

## 代码结构（关键点）
- `Program.cs`：注册 Razor Pages、DbContext、上传限制、StorageOptions
- `Data/ReleaseDbContext.cs`：DB First 的 DbContext（含表映射与 FK）
- `Models/*`：DB First 实体（RelApp/RelRelease/.../SysDictType/SysDictItem）
- `Pages/Admin/*`：后台页面
  - `/Admin`：仪表盘
  - `/Admin/Apps`：应用管理
  - `/Admin/Releases`：版本列表
  - `/Admin/Releases/Upload`：上传 zip
  - `/Admin/Dicts`：字典类型
  - `/Admin/Dicts/Items`：字典项
- `Pages/Shared/_AdminLayout.cshtml`：后台侧边栏导航

## 开发约定（请严格遵守）
1. **DB First**：Models/DbContext 来源于 Scaffold；
   - 需要扩展实体时优先用 `partial class` 放到新文件里，不要直接改生成文件。
2. **改动输出**：
   - 优先“指出改动文件 + 关键 diff/代码段”，必要时再给完整文件。
3. **编码统一**：
   - 所有 `.cs/.cshtml` 统一保存为 UTF-8（建议 UTF-8 with BOM），避免中文字符串变乱码。
4. **页面模式**：
   - Razor Pages 里保持 `OnGet/OnPost` 逻辑清晰；查询尽量 `AsNoTracking()`；
   - 列表页面注意排序、分页（未来可加）。

## 近期待办（如果用户没指定任务，默认从这里挑）
- [ ] 环境管理（rel_environment）后台页面（CRUD）
- [ ] 部署记录页面完善（rel_deployment），以及“部署动作”的最小可用实现（先写记录，再逐步接入解压/拷贝/启动）
- [ ] 版本下载/删除（软删 is_deleted）
- [ ] 审计日志 rel_audit_log 写入与展示
- [ ] 加最基础的登录/权限（至少 /Admin 需要保护）

## 会话续接提示
- 新会话开始时，请优先读取阶段记录：`D:\MyCode\CodeReleasePlatform\Docs\phase-status.md`
- 用中文解释和回复用户
