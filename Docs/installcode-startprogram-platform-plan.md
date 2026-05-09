# InstallCode、StartProgram 纳入 CodeReleasePlatform 管理改造计划

日期：2026-04-25

## 目标

- `CodeReleasePlatform` 作为唯一打包与发布入口，负责管理版本包、启动器包、SQL 安装包和安装器运行时。
- `InstallCode` 作为纯运行时，不再依赖编译期固定资源，能够读取平台追加到 EXE 尾部的 payload。
- `StartProgram` 作为通用启动器，所有进程、URL、退出清理和守护行为通过 `start.config.json` 控制。
- 平台侧增加必要校验，避免上传错误结构的启动器包或不兼容的安装器运行时。

## 当前主要问题

1. 平台生成安装器时使用 `CRPZP001` trailer 将 `payload.zip` 追加到运行时 EXE 尾部，但 `InstallCode` 只从嵌入资源读取 `install.manifest.json`。
2. 平台会生成 `type = "sqlserver"` 的安装项，但 `InstallCode` 执行器目前不支持该类型。
3. `StartProgram.zip` 当前包含源码目录、`.svn/.vs/packages/obj/bin`、WebView2 缓存、嵌套 zip 等内容，不符合平台安装模板的根目录结构。
4. `StartProgram` 退出时按进程名全局杀进程，和平台生成的通用启动配置不匹配。
5. 平台缺少对启动器包结构、安装器运行时协议的上传校验。

## 改造步骤

### 第一阶段：InstallCode 运行时协议

- 新增 payload 读取逻辑：
  - 读取自身 EXE 最后 16 字节 trailer；
  - 校验 magic：`CRPZP001`；
  - 读取 payload 长度并解压尾部 `payload.zip`；
  - 解压后得到 `Resources/install.manifest.json` 和各资源包。
- 修改启动顺序：
  - 先判断管理员权限，不足时提权重启；
  - 管理员进程启动后再准备资源；
  - 退出时清理临时释放的 `Resources`。
- 修改 manifest 加载：
  - 优先读取 EXE 同级 `Resources/install.manifest.json`；
  - 兼容旧的嵌入资源模式。

### 第二阶段：InstallCode 安装项执行

- 扩展 manifest 模型，支持 `config` 对象。
- 新增 `sqlserver` 安装项执行：
  - 支持 exe/zip SQL 安装包；
  - 支持实例名、特性、混合模式、SA 密码、TCP 端口、数据库名、初始化 SQL 文件；
  - 安装日志落盘，失败时向 UI 抛出明确错误。
- 优化 zip 解压错误处理，不再吞异常。

### 第三阶段：StartProgram 通用化

- 保留并强化 `start.config.json` 作为唯一启动配置。
- 进程管理改为记录自身启动的 `Process`，避免按进程名误杀外部进程。
- 退出清理和异常清理改为按配置和自身进程实例处理。
- 增加 JSON 配置容错，配置错误时记录日志并回退默认配置。
- 支持等待前端 URL 可用后再导航 WebView。

### 第四阶段：平台校验与打包体验

- 上传启动器 zip 时校验：
  - 根目录必须包含 `StartProgram.exe`；
  - 根目录必须包含 `start.config.json` 或允许平台生成后写入；
  - 禁止 `.svn/.vs/packages/obj/bin`、WebView2 缓存和嵌套 zip 等明显错误内容。
- 上传安装器运行时 EXE 时校验协议：
  - 保留无 payload 的运行时 EXE；
  - 校验文件存在、扩展名、大小和基础可用性；
  - 后续可增加运行时版本标记。
- 生成安装器时使用当前登录用户写入 `GeneratedBy`。

### 第五阶段：验证

- 编译 `InstallCode.sln`、`StartProgram.sln`、`CodeReleasePlatform.sln`。
- 端到端验证：
  - 上传 `InstallCode.exe` 作为运行时；
  - 上传干净的 `StartProgram.zip`；
  - 选择前端包、后端包、启动器包生成安装器；
  - 验证安装器能解包、安装、创建快捷方式、启动应用；
  - 使用含 SQL 配置的安装器验证 SQL 安装和初始化脚本。

## 优先级

1. 必须先完成 `InstallCode` payload 协议和 manifest 加载，否则平台生成的安装器无法稳定运行。
2. 其次完成 `sqlserver` 安装项，否则平台 SQL 安装器功能不可用。
3. 再处理 `StartProgram` 进程管理，降低现场误杀进程和启动失败风险。
4. 最后补平台上传校验，防止错误包再次进入平台。

## 本次执行记录

- 已完成 `InstallCode` 平台 payload 读取、manifest 文件优先加载、`sqlserver` 安装项分支、zip 解压失败抛错和安装失败 UI 提示。
- 已完成 `StartProgram` 托管进程表、按自身进程实例守护重启、退出清理托管进程、配置读取容错、`webViewWaitSeconds` 和 `stopOnExit`。
- 已完成平台侧启动器 zip 结构校验、运行时 EXE 基础校验、安装器生成用户记录修正、默认 `start.config.json` 字段补充。
- 已完成 `CodeReleasePlatform.Web` 编译验证；旧式 .NET Framework WPF 项目需要 Visual Studio 版 MSBuild 才能完整编译。
