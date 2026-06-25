# TGADFilterBot

一款基于 .NET 8 的 **Telegram 群组广告过滤机器人**，支持正则规则匹配、自动删除/禁言，提供 Web 管理后台供管理员审核广告反馈并一键生成过滤规则。

---

## 功能概要

### 核心过滤
- 实时监控群组消息，基于正则表达式检测广告
- 命中规则后自动删除消息，规则可配置为"删除并禁言发送者"
- 支持**全局规则**（所有群组生效）+ **群组级规则**（仅指定群组生效）
- 支持跳过 Bot 账户、白名单用户的消息（管理员跳过功能见 [已知限制](#已知限制)）

### 广告反馈与审核
- 用户可将看到的广告消息**转发给机器人**，自动存入待审核池
- 管理员私聊 Bot 发送 `/dashboard`，获取**24 小时有效的随机 Token 链接**
- 打开链接进入 Web 审核页面，逐条查看待审核反馈
- 可**审核通过并输入正则表达式**一键生成过滤规则，也可忽略

### 管理命令（Telegram 内）
| 命令 | 说明 |
|------|------|
| `/start` | 查看帮助与命令列表 |
| `/addregex <名称> <正则>` | 添加全局过滤规则（仅删除） |
| `/delregex <ID>` | 删除指定规则 |
| `/listregex` | 查看当前启用的规则列表 |
| `/stats` | 查看过滤统计 |
| `/approve <反馈ID> <名称> <正则>` | 在 Telegram 内审核反馈并生成全局规则 |
| `/dashboard` | 生成 Web 审核后台链接（24h 有效） |

### Web 管理后台（Blazor Server）
- **仪表盘**（`/`）— 今日删除数、生效规则数、监控群组数、待审核反馈、近 7 天趋势、今日各群组删除排行
- **过滤日志**（`/adlogs`）— 被删除的广告记录（原文、匹配规则、时间、群组）
- **规则管理**（`/rules`）— 查看启用的正则规则
- **广告审核**（`/feedback`）— 查看反馈记录
- **群组管理**（`/groups`）— 查看 Bot 加入的群组及其过滤设置
- **Token 审核**（`/review?token=xxx`）— 通过 `/dashboard` 链接进入，逐条审核待处理反馈

---

## 系统架构

```
Telegram 用户/群组
     ↓ (消息 / 转发)
TGADFilterBot.Worker（单进程）
  ├── BotWorker (BackgroundService)
  │   └── UpdateHandler
  │       ├── 群组消息 → MessageProcessingService → RegexEngine → 删除/禁言 → 记 AdLog
  │       └── 私聊消息 → CommandHandler（命令）/ FeedbackService（转发反馈）
  ├── Blazor Server (Web 管理后台，同一 Kestrel 实例)
  └── EF Core → SQLite (TGADFilterBot.db)
```

**关键设计**：Bot 长轮询与 Web 后台运行在**同一个进程**、共享同一个 DI 容器与 SQLite 数据库。`BotWorker` / `UpdateHandler` / `CommandHandler` 不在 ASP.NET 请求管道内，因此通过 `IServiceProvider.CreateScope()` 手动创建作用域来解析 Scoped 服务。

### 技术栈
| 模块 | 选型 |
|------|------|
| 框架 | .NET 8 + ASP.NET Core (SDK.Web) |
| Telegram | Telegram.Bot v22 |
| 数据库 | SQLite + EF Core 8 |
| 正则引擎 | System.Text.RegularExpressions |
| Web 前端 | Blazor Server（内嵌于 Worker 进程） |
| 部署 | Docker 单容器 |

---

## 项目结构

```
TGADFilterBot/
├── src/
│   ├── TGADFilterBot.slnx               # 解决方案文件（构建入口）
│   ├── TGADFilterBot.Core/              # 领域实体 + 应用服务
│   │   ├── Domain/Entities/             # RegexRule, AdLog, GroupSetting, FeedbackAd, AdminToken
│   │   ├── Domain/Enums/                # RuleScope, MatchAction, FeedbackAdStatus, FilterResult
│   │   ├── Application/Interfaces/      # 仓储接口 + ITelegramService
│   │   ├── Application/Services/        # RegexEngine, MessageProcessingService, FeedbackService, StatisticsService
│   │   └── Application/DTOs/            # DashboardStatsDto, DailyStatsDto, GroupStatsDto
│   ├── TGADFilterBot.Infrastructure/    # EF Core + Repository 实现 + Telegram API 封装
│   │   ├── Data/AppDbContext.cs         # 5 张表的映射配置
│   │   ├── Data/Repositories/           # 仓储实现
│   │   └── Services/TelegramBotService.cs
│   ├── TGADFilterBot.Worker/            # 主程序（Bot + Web 合为一体的单进程）
│   │   ├── Program.cs                   # 入口：Bot 后台服务 + Blazor Server 配置 + 自动迁移
│   │   ├── BotWorker.cs                 # Telegram Long Polling 后台服务 + BotOptions
│   │   ├── Handlers/
│   │   │   ├── UpdateHandler.cs         # 群组消息过滤 / 私聊命令 / 转发反馈分发
│   │   │   └── CommandHandler.cs        # 斜杠命令处理
│   │   ├── Pages/                       # Blazor 页面（Index/AdLogs/Rules/Feedback/Groups/Review）
│   │   ├── Shared/                      # MainLayout / NavMenu
│   │   └── wwwroot/                     # 静态资源（Bootstrap 等）
│   └── TGADFilterBot.Tests/             # xUnit 测试项目（RegexEngineTests）
├── docker/
│   ├── Dockerfile                       # 单容器构建（Worker，含 Web 后台）
│   ├── docker-compose.yml               # 编排：bot 容器 + SQLite 数据卷（build context 为仓库根）
│   ├── .env.example                     # 环境变量模板
│   └── .dockerignore                    # 构建上下文排除规则（部署脚本会临时拷贝到仓库根）
├── scripts/
│   ├── init.sh                          # 初始化脚本（校验环境、生成 .env、还原并编译）
│   └── deploy.sh                        # Docker 部署脚本（一键构建并启动）
├── readme.md
├── CLAUDE.md
└── .gitignore
```

---

## 数据库设计

单 SQLite 文件（默认 `TGADFilterBot.db`，容器内为 `/app/data/TGADFilterBot.db`），5 张表：

| 表名 | 说明 |
|------|------|
| `RegexRules` | 过滤规则（名称、正则、作用域、动作、禁言时长、是否启用） |
| `AdLogs` | 过滤日志（群组、发送者、原文、匹配规则、结果、时间） |
| `GroupSettings` | 群组设置（过滤开关、默认禁言时长、忽略管理员/Bot、白名单） |
| `FeedbackAds` | 用户反馈广告（提交者、原文、来源、状态、转换规则 ID） |
| `AdminTokens` | Web 审核 Token（Token 值、管理员 ID、显示名、过期时间） |

数据库迁移在启动时由 `Program.cs` 的 `db.Database.MigrateAsync()` 自动应用，全新部署无需手动执行 `dotnet ef`。

---

## 快速开始

### 本地开发

```bash
# 1. 克隆并进入项目
cd TGADFilterBot

# 2. 配置 Bot Token（三选一）
#    a) 编辑 src/TGADFilterBot.Worker/appsettings.json 的 BotOptions:BotToken
#    b) 或设置环境变量 BOT_TOKEN
#    c) 或运行 scripts/init.sh 自动生成 docker/.env

# 3. 还原并编译
dotnet build src/TGADFilterBot.slnx

# 4. 运行 Worker（同时启动 Bot 和 Web 仪表盘，自动创建 SQLite 数据库）
cd src/TGADFilterBot.Worker
dotnet run
```

Bot 启动后：
- Telegram Bot 开始接收消息
- Web 管理后台：`http://localhost:5000`（本地开发端口见 `Properties/launchSettings.json`）

### Docker 部署

> Docker 相关文件（`Dockerfile`、`docker-compose.yml`、`.env.example`、`.dockerignore`）统一放在 `docker/` 子目录，根目录保持整洁。
> 推荐使用 `scripts/deploy.sh` 一键部署——它会自动临时把 `.dockerignore` 放到仓库根供 Docker 读取（Docker 只读取 build-context 根目录的 `.dockerignore`），构建完成后清理。

```bash
# 1. 配置环境变量
cp docker/.env.example docker/.env
# 编辑 docker/.env，填入 BOT_TOKEN

# 2. 一键启动（推荐）
scripts/deploy.sh

# —— 或手动执行 ——
docker compose --env-file docker/.env -f docker/docker-compose.yml up -d
```

访问 `http://localhost:5000` 进入 Web 管理后台。

---

## 部署说明

### 生产环境建议
- **反向代理**：Web 端口默认 8080（容器内），建议使用 Nginx / Caddy 反代并配置 HTTPS
- **持久化**：SQLite 数据库文件存储在 Docker 命名卷 `bot-data:/app/data`，不会随容器销毁丢失
- **日志**：`docker compose -f docker/docker-compose.yml logs -f bot`
- **更新**：重新构建并启动：`docker compose -f docker/docker-compose.yml up -d --build`

### 环境变量

| 变量 | 必填 | 说明 |
|------|------|------|
| `BOT_TOKEN` | 是 | Telegram Bot Token |
| `BotOptions__DropPendingUpdates` | 否 | 启动时丢弃待处理更新（默认 true） |
| `BotOptions__WebBaseUrl` | 否 | Web 审核页面的外部访问地址（生成 `/dashboard` 链接时使用） |
| `ConnectionStrings__DefaultConnection` | 否 | SQLite 连接串，默认 `Data Source=/app/data/TGADFilterBot.db` |

Bot Token 解析顺序：`BotOptions:BotToken`（appsettings） → `BOT_TOKEN` 环境变量。

示例 `docker/.env`：

```bash
BOT_TOKEN=123456:ABC-DEF1234ghIkl-zyx57W2v1u123ew11
```

### 端口说明

| 端口 | 说明 |
|------|------|
| 容器内 8080 | ASP.NET Core Web 服务 |
| 宿主机 5000 | docker-compose 默认映射端口（`5000:8080`） |

### 使用流程

```
1. 在 @BotFather 创建 Bot，拿到 Token
2. 将 Bot 加入群组并设为管理员（需删除消息 + 限制成员权限）
3. 私聊 Bot 发送 /start 查看帮助
4. 发送 /addregex 广告关键词 (免费|优惠|折扣) 添加过滤规则
5. 群成员转发广告消息给 Bot → 自动进入待审核池
6. 管理员发送 /dashboard → 获得 24h 有效的审核链接
7. 打开链接进入 Web 审核页 → 查看反馈 → 输入正则 → 确认生成规则
```

---

## 开发说明

### 代码风格
- 使用 C# 12 主构造函数（primary constructor）减少样板代码
- 关键类与方法带有中文 `///` XML 文档注释
- 仓储基于接口实现（Core 定义接口，Infrastructure 实现），便于单元测试
- 所有数据访问通过仓储接口进行；EF 映射集中在 `AppDbContext.OnModelCreating`

### 构建与测试

```bash
# 构建（slnx 位于 src/ 下）
dotnet build src/TGADFilterBot.slnx

# 运行测试
dotnet test src/TGADFilterBot.slnx

# 运行指定测试
dotnet test src/TGADFilterBot.slnx --filter "FullyQualifiedName~RegexEngineTests"
```

### 修改数据库 Schema

```bash
cd src/TGADFilterBot.Infrastructure
dotnet ef migrations add MigrationName --startup-project ../TGADFilterBot.Worker
# 迁移会在下次启动时由 Program.cs 自动应用
```

---

## 已知限制

以下为当前代码的已知限制，部署前请评估：

| 项 | 说明 | 位置 |
|------|------|------|
| **`/dashboard` 无鉴权** | 任何私聊 Bot 的用户都能执行 `/dashboard` 拿到有效 24h 审核 Token，进而创建规则、查看所有反馈。生产环境务必限制为管理员白名单。 | [CommandHandler.cs](src/TGADFilterBot.Worker/Handlers/CommandHandler.cs) `HandleDashboard` |
| **管理员身份未校验** | `IgnoreAdminMessages` 设置存在，但群消息处理时 `isSenderAdmin` 恒为 `false`（未通过 `GetChatMember` 校验），因此管理员消息**不会**被跳过。 | [UpdateHandler.cs](src/TGADFilterBot.Worker/Handlers/UpdateHandler.cs) `HandleGroupMessage` |
| **正则无 ReDoS 超时** | `Regex.IsMatch` 未设置超时，恶意或失误的回溯正则可能阻塞消息处理线程。规则来源含用户反馈，建议为复杂规则加超时。 | [RegexEngine.cs](src/TGADFilterBot.Core/Application/Services/RegexEngine.cs) `MatchAsync` |
| **仪表盘 N+1 查询** | 统计服务对 7 天趋势逐天查询、对每个活跃群组逐个查询，群组多时数据库往返较多。 | [StatisticsService.cs](src/TGADFilterBot.Core/Application/Services/StatisticsService.cs) `GetDashboardStatsAsync` |
| **规则每次全量加载** | `RegexEngine` 每次匹配都从数据库加载所有启用规则，规则量大时应考虑缓存。 | [RegexEngine.cs](src/TGADFilterBot.Core/Application/Services/RegexEngine.cs) |

---

## 许可

详见仓库根目录的许可声明（如有）。
