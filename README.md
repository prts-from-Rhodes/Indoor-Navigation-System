# Indoor-Navigation-System

基于 Unity 的校园室内外一体化导航系统。项目分 Unity 客户端、后端服务、数据库三部分，文档与素材分别归在 `docs/` 和 `assets/`。

## 目录结构

```
Indoor-Navigation-System/
├── client/CampusNav/     Unity 客户端工程（用 Unity Hub 打开这一层）
├── server/               后端服务（Spring Boot 3.4 + MyBatis-Plus + MySQL 8）
├── db/                   数据库脚本与表结构
├── docs/                 需求、设计、计划、接口文档
├── assets/               设计素材、图片、原型、信标台账
└── .githooks/            Git 提交守卫脚本
```

> `client/CampusNav/` 才是 Unity 工程根（`Assets/` 的同级），别用 Unity Hub 打开仓库根目录。

## 一、开发环境版本

| 组件 | 版本 |
|---|---|
| Unity | 2022.3.62f3c1 |
| JDK | 21 |
| MySQL | 8.0.43 |
| Maven | 3.9.16 |
| IDE | IntelliJ IDEA 2026.2.1 |
| 数据库客户端 | Navicat 12 |

## 二、运行环境

- PC：Windows 10 / 11 64 位，内存 16G 以上
- 移动端：Android 12 及以上

### 真机基线

| 项 | 值 |
|---|---|
| 机型 | Redmi K30 Pro (lmi) |
| 系统 | Android 12 / SDK 31 / MIUI V140 |
| ABI | arm64-v8a, armeabi-v7a |
| PAGE_SIZE | 4096 |

## 三、启动顺序

```
MySQL → 后端工程 → Unity 工程
```

### 后端启动

```bash
# 1. 建库建表
mysql -uroot -p --default-character-set=utf8mb4 < db/init.sql

# 2. 启动服务（默认 8080 端口）
cd server
mvn spring-boot:run
```

首次启动会自动导入演示数据（用户 / 楼层 / POI / 信标 / 课表），库中已有用户则跳过。

- 接口文档（人读版）：[`docs/API.md`](docs/API.md)
- 接口文档（OpenAPI 3.0，可导入 Apifox / Swagger）：[`docs/openapi.yaml`](docs/openapi.yaml)

## 四、演示账号

| 角色 | 账号 | 密码 |
|---|---|---|
| 管理员 | admin | 123456 |
| 教师 | teacher | 123456 |
| 学生 | student | 123456 |

## 五、参与开发（Git 协作）

### 克隆后必须执行一次

```bash
git config core.hooksPath .githooks
```

钩子脚本本身在仓库里，但这项配置是**本地的**，不跟着仓库走。不做这一步，提交守卫不生效。

### 每次提交前

```bash
git status          # 确认暂存内容符合预期
git diff --cached   # 再扫一眼实际改动
```

### 绝不提交的内容

Unity 会自动生成大量缓存文件，它们**只对你这台机器有意义**，提交上去会让仓库体积暴涨、队友拉取时冲突不断：

- `Library/`、`Temp/`、`obj/`、`Logs/`、`UserSettings/`
- `.plastic/`、`ignore.conf`（Unity 版本控制插件的本地元数据，含本机路径）
- 自动生成的 `*.csproj`、`*.sln`

后端构建产物同理：`server/target/`、`*.class`。

这些已在 `.gitignore` 里排除，并由 `.githooks/pre-commit` 在提交时再拦一道。

> 如果提交被钩子拦住，按提示用 `git restore --staged <路径>` 取消暂存即可。
> **不要**为了绕过它而加 `--no-verify`。

### 行尾与编码

`.gitattributes` 已把源码与 Unity 文本资产统一为 LF，`.editorconfig` 统一了缩进。
请让编辑器正常读取这两个文件，**不要手动改行尾格式**——否则会出现「内容没变但整个文件都在 diff 里」的情况。

## 六、文档

需求分析、系统设计、选题报告与开发计划均在 `docs/` 目录。

| 文件 | 内容 |
|---|---|
| `docs/基于U3d的校园导航系统_需求分析与系统设计_v2.docx` | 需求与系统设计 |
| `docs/基于U3d的校园导航项目开发计划书.docx` | 分工与进度 |
| `docs/基于U3d的校园导航选题报告终版.docx` | 选题报告 |
| `docs/API.md` | 接口契约（唯一来源） |
| `docs/openapi.yaml` | OpenAPI 3.0 规格 |
| `docs/需求符合性核对.md` | 后端对设计文档 v4 的逐条核对结果 |

> 数据库字段按设计文档 3.2.1～3.2.3 命名（`poi_name`、`x_pos`、`audit_status`、`map_file` 等），
> 但**对外接口仍用精简字段名**（`name`、`x`、`auditStatus` 由实体 `@TableField` 映射），
> 前端按 `docs/API.md` 取值即可，不要照抄建表字段名。

