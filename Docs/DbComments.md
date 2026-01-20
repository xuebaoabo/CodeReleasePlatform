# 数据库表与字段注释

以下为 DB First 实体对应的表与字段说明，避免直接修改 Scaffold 生成文件。

## rel_app（应用）
- id: 主键
- app_key: 应用唯一标识
- name: 应用名称
- description: 应用描述
- is_enabled: 是否启用
- created_at: 创建时间
- updated_at: 更新时间
- rv: 行版本（并发控制）

## rel_release（版本包）
- id: 主键
- app_id: 所属应用 ID（FK）
- version: 版本号（同应用内按 package_type 区分）
- manifest_json: 包清单/扩展信息（JSON）
- package_type: 包类型（1=Frontend, 2=Backend, 3=Database）
- package_path: 包文件存储路径
- package_sha256: 包文件哈希（SHA256）
- package_size: 包文件大小（字节）
- uploaded_by: 上传人
- uploaded_at: 上传时间
- is_deleted: 软删除标记
- rv: 行版本（并发控制）

## rel_installer_package（安装器包）
- id: 主键
- app_id: 所属应用 ID（FK）
- front_release_id: 前端包版本 ID（FK）
- back_release_id: 后端包版本 ID（FK）
- start_package_id: 启动器包 ID（FK）
- manifest_json: 安装清单与启动配置（JSON）
- package_path: 安装器包存储路径
- package_sha256: 安装器包哈希（SHA256）
- package_size: 安装器包大小（字节）
- generated_by: 生成者
- generated_at: 生成时间
- is_deleted: 软删除标记
- rv: 行版本（并发控制）

## rel_starter_package（启动器包）
- id: 主键
- name: 启动器名称
- description: 备注
- package_path: 包存储路径
- package_sha256: 包哈希（SHA256）
- package_size: 包大小（字节）
- uploaded_by: 上传人
- uploaded_at: 上传时间
- is_deleted: 软删除标记
- rv: 行版本（并发控制）

## rel_environment（环境）
- id: 主键
- app_id: 归属应用 ID
- env_key: 环境唯一标识
- env_scope: 环境作用域（1=前端，2=后端）
- name: 环境名称
- base_url: 环境基础 URL
- deploy_root: 部署根目录
- start_command: 默认启动命令
- is_enabled: 是否启用
- rv: 行版本（并发控制）

## rel_deployment（部署记录）
- id: 主键
- release_id: 版本包 ID（FK）
- env_id: 环境 ID（FK）
- status: 部署状态
- deploy_path: 部署路径
- start_command: 启动命令（可覆盖环境默认值）
- process_id: 运行进程号
- nginx_exe_path: nginx 可执行文件路径
- nginx_conf_text: nginx.conf 内容
- frontend_host: 前端服务绑定 IP/域名
- frontend_port: 前端服务端口
- backend_host: 后端 API IP/域名
- public_url: 部署访问地址
- backend_port: 后端端口
- operator: 操作人
- started_at: 开始时间
- finished_at: 完成时间
- error_message: 错误信息
- rv: 行版本（并发控制）

## rel_audit_log（审计日志）
- id: 主键
- target_type: 目标类型
- target_id: 目标 ID
- action: 操作类型
- detail_json: 详细信息（JSON）
- operator: 操作人
- ip: 操作 IP
- created_at: 创建时间

## sys_dict_type（字典类型）
- id: 主键
- code: 类型编码（唯一）
- name: 类型名称
- remark: 备注
- is_enabled: 是否启用
- created_at: 创建时间
- updated_at: 更新时间
- rv: 行版本（并发控制）

## sys_dict_item（字典项）
- id: 主键
- type_id: 字典类型 ID（FK）
- code: 字典项编码
- name: 字典项名称
- value: 字典项值
- remark: 备注
- sort: 排序号
- is_enabled: 是否启用
- created_at: 创建时间
- updated_at: 更新时间
- rv: 行版本（并发控制）
