# PROJECT_CONTEXT.md — CodeReleasePlatform（跨聊天项目基线文档）

> 这份文档用于在 **ChatGPT 新聊天 / Codex 新 session** 中快速对齐项目背景。

## 重要规则（给新聊天的助手）
1. 用户把本文档贴进来后，你需要把它当作该项目的**唯一基线**。
2. 你在回答/改代码时要默认遵循本文档里的技术栈与约定。
3. **触发词**：当用户说 **“给我该聊天文档”** 时，你需要 **原样输出本文档全文**（不做删改、不做总结）。

---

## 1. 项目目标
- 构建一个部署在 IIS 的 **代码版本发布/下载/部署管理平台**。
- 支持：应用管理、版本上传（zip 保存到磁盘 + 写入数据库）、部署记录展示、字典管理。
- 当前阶段：先把 Razor 后台页面跑通，完成基础 CRUD 与版本上传。

## 2. 技术栈
- Web：ASP.NET Core Razor Pages（页面在 `Pages/`）
- .NET：`net10.0`
- ORM：EF Core `10.0.2`（DB First Scaffold）
- DB：SQL Server（库：`code_release_platform`）
- 部署：IIS（大文件上传需配置 IIS requestLimits；Program.cs 已设置 1GB）

## 3. 代码结构（当前仓库实际情况）
当前只有一个 Web 项目：
- `CodeReleasePlatform.Web/`
  - `Program.cs`：注册 Razor Pages / DbContext / 上传大小限制 / StorageOptions
  - `Data/ReleaseDbContext.cs`：DbContext（含映射与关系）
  - `Models/`：实体模型（rel_*、sys_dict_*）
  - `Pages/Admin/`：后台页面（仪表盘/应用/版本/字典）
  - `Pages/Shared/_AdminLayout.cshtml`：后台侧边栏导航

后台入口：
- `/` 会 redirect 到 `/Admin`

## 4. 数据库表（从 DbContext 推断）
- `rel_app`：应用
- `rel_release`：版本（包含 zip 保存路径、sha256、大小、上传人、上传时间）
- `rel_environment`：环境
- `rel_deployment`：部署记录（关联 env + release，包含路径、端口、publicUrl、status 等）
- `rel_audit_log`：审计日志
- `sys_dict_type`：字典类型
- `sys_dict_item`：字典项（FK -> dict_type）

## 5. 当前已实现的页面/能力
- 后台首页：`/Admin`（统计数量 + 最近部署 Top10）
- 应用管理：`/Admin/Apps`（CRUD）
- 版本列表：`/Admin/Releases`（Top200）
- 版本上传：`/Admin/Releases/Upload`
  - 仅允许上传 zip
  - 保存到：`{Storage:PackageRoot}\{appKey}\{version}\{timestamp_guid}.zip`
  - 写入 `rel_release`（PackagePath/Sha256/Size 等）
- 字典管理：
  - 字典类型：`/Admin/Dicts`
  - 字典项：`/Admin/Dicts/Items?typeId=xxx`

## 6. 已知注意点 / 坑
- **源码编码**：部分 `*.cshtml.cs` 曾出现 GBK/GB18030 编码导致中文字符串乱码；统一改为 UTF-8（建议带 BOM）。
- **敏感信息**：`appsettings.json` 里可能含 sa 密码，建议改为环境变量/用户机密（User Secrets）后再提交到仓库。
- **IIS 大文件上传**：Program.cs 已放开到 1GB，但 IIS 仍需 `requestFiltering/requestLimits` 配置。

## 7. 近期 TODO（优先级从上到下）
1. 环境管理（rel_environment）后台 CRUD 页面
2. 部署记录（rel_deployment）后台页面完善 + 最小可用部署流程
3. 版本下载 / 软删除（rel_release.is_deleted）
4. 审计日志写入（rel_audit_log）+ 页面展示
5. 登录与权限（最少保护 /Admin）

## 8. 给新聊天的启动方式
- 方式 A：新聊天第一条消息直接粘贴本文档。
- 方式 B：把本文档保存为 `PROJECT_CONTEXT.md` 上传给新聊天。
- 方式 C：用 ChatGPT Projects：把本文档放入项目文件，新对话都在该 Project 里开。
- 方式 D：用 Codex：把本文档与 `AGENTS.md` 放到仓库根目录，Codex 会自动读取并遵循。
