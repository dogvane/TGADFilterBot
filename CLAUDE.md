# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 项目概述

TGADFilterBot 是一款基于 .NET 8 的 Telegram 群组广告过滤机器人，内置 Blazor Server Web 管理后台。它以单进程（Worker）运行，同时处理 Telegram Bot 长轮询和 Web 仪表盘。Bot 基于正则规则监控群组消息，自动删除广告并可选禁言发送者。用户可将广告消息转发给 Bot 作为反馈，管理员通过 Web 后台审核反馈并一键生成过滤规则。

## 架构

### 单进程双角色 Worker

`TGADFilterBot.Worker` 项目同时是 Telegram Bot（长轮询）和 ASP.NET Core 宿主（Blazor Server）。这是有意设计：Bot 和 Web UI 共享同一个 SQLite 数据库和 DI 容器。

```
Program.cs
├── BotWorker (BackgroundService) → Telegram 长轮询
│   └── UpdateHandler → MessageProcessingService → RegexEngine
├── Blazor Server（同一 Kestrel 实例）
│   └── Pages: Index, AdLogs, Rules, Feedback, Groups, Review
└── Shared: AppDbContext (SQLite) + 所有仓储/服务
```

关键要点：注册为 `Scoped` 或 `Transient` 的任何服务都必须在作用域内解析。`BotWorker` 和 `UpdateHandler` 手动创建作用域（`_serviceProvider.CreateScope()`），因为它们运行在 ASP.NET 请求管道之外。

### 分层项目结构

| 项目 | 职责 |
|---------|---------------|
| `TGADFilterBot.Core` | 领域实体、枚举、应用服务接口、DTO。除 `Telegram.Bot` 类型引用外无其他框架依赖。 |
| `TGADFilterBot.Infrastructure` | EF Core `AppDbContext`、仓储实现、`TelegramBotService`（包装 `ITelegramBotClient`）。 |
| `TGADFilterBot.Worker` | 入口点、`BotWorker` 后台服务、`UpdateHandler`/`CommandHandler`、Blazor 页面、`_Host.cshtml`。 |
| `TGADFilterBot.Tests` | xUnit 测试项目。 |

### 数据流：消息处理

```
UpdateHandler.HandleUpdateAsync
  → MessageProcessingService.ProcessMessageAsync
    1. 加载 GroupSetting（过滤开关、白名单）
    2. 跳过管理员/Bot/白名单用户
    3. RegexEngine.MatchAsync(text, groupId)
       → 遍历所有启用规则，返回第一条命中规则
    4. 执行动作：DeleteMessage → 可选 RestrictUser
    5. 记录到 AdLog 仓储
```

`RegexEngine` 每次匹配调用都会将所有规则加载到内存。对于小规模规则集这没问题；如果规则数量增长，应考虑添加缓存。

### 数据流：反馈 → 规则

```
用户将广告转发给 Bot（私聊）
  → UpdateHandler.HandlePrivateMessage
    → FeedbackService.ReceiveFeedbackAsync
      → 存入 FeedbackAds（status = Pending）

管理员发送 /dashboard
  → CommandHandler 生成随机 64 字符 hex Token
  → 存入 AdminTokens（24 小时过期）
  → 发送链接：/review?token=xxx

管理员打开链接 → Review.razor
  → 验证 Token → 列出待审核反馈
  → 通过审核：FeedbackService.ApproveAndCreateRuleAsync
    → 创建 RegexRule + 更新反馈状态
```

### 数据库

单个 SQLite 文件（默认 `TGADFilterBot.db`，Docker 中为 `/app/data/TGADFilterBot.db`）。5 张表：`RegexRules`、`AdLogs`、`GroupSettings`、`FeedbackAds`、`AdminTokens`。

迁移：启动时自动应用 EF Core 迁移（`Program.cs` 中的 `db.Database.MigrateAsync()`）。全新部署无需手动执行 `dotnet ef` 命令。

## 常用命令

### 构建与运行

```bash
# 构建整个解决方案（slnx 位于 src/ 下）
dotnet build src/TGADFilterBot.slnx

# 运行 Worker（同时启动 Bot 和 Web 仪表盘）
cd src/TGADFilterBot.Worker
dotnet run
# Web 仪表盘：http://localhost:5000
```

### 测试

```bash
# 运行所有测试
dotnet test src/TGADFilterBot.slnx

# 带详细输出运行
dotnet test src/TGADFilterBot.slnx --logger "console;verbosity=detailed"

# 运行指定测试类（示例）
dotnet test src/TGADFilterBot.slnx --filter "FullyQualifiedName~RegexEngineTests"

# 运行指定测试方法
dotnet test src/TGADFilterBot.slnx --filter "FullyQualifiedName~RegexEngineTests.TestMethodName"
```

### Docker

> Docker 文件位于 `docker/` 子目录，build context 为仓库根。推荐用 `scripts/deploy.sh` 一键部署。

```bash
# 构建并运行（推荐）
scripts/deploy.sh

# —— 或手动 ——
docker compose --env-file docker/.env -f docker/docker-compose.yml up -d

# 查看日志
docker compose -f docker/docker-compose.yml logs -f bot
```

### EF Core（如需修改 Schema）

```bash
cd src/TGADFilterBot.Infrastructure

# 添加迁移
dotnet ef migrations add MigrationName --startup-project ../TGADFilterBot.Worker

# 应用迁移（通常由 Program.cs 自动执行，但也可手动操作）
dotnet ef database update --startup-project ../TGADFilterBot.Worker
```

## 关键配置

配置读取优先级：`appsettings.json` → 环境变量。Bot Token 按以下顺序解析：

1. `Configuration["BotToken"]`（顶层键）
2. `Configuration["BotOptions:BotToken"]`（嵌套节）
3. `Environment.GetEnvironmentVariable("BOT_TOKEN")`

Docker 环境下通过 `BOT_TOKEN` 环境变量传入 Token。

### 重要配置项

| 配置键 | 默认值 | 用途 |
|-----|---------|---------|
| `BotOptions:BotToken` | `YOUR_BOT_TOKEN_HERE` | Telegram Bot Token |
| `BotOptions:DropPendingUpdates` | `true` | 启动时丢弃排队中的更新 |
| `BotOptions:WebBaseUrl` | `http://localhost:5000` | `/dashboard` 链接的基地址 |
| `ConnectionStrings:DefaultConnection` | `Data Source=TGADFilterBot.db` | SQLite 路径 |

## 代码模式

### 主构造函数

代码库大量使用 C# 12 主构造函数。示例：

```csharp
public class RegexEngine(IRegexRuleRepository ruleRepository)
{
    public async Task<RegexRule?> MatchAsync(string text, long groupId) { ... }
}
```

### Handler 中的服务作用域

`UpdateHandler` 和 `CommandHandler` 必须在作用域内解析服务，因为它们不在 ASP.NET 请求管道中：

```csharp
using var scope = _serviceProvider.CreateScope();
var service = scope.ServiceProvider.GetRequiredService<SomeService>();
```

Blazor 页面使用 `@inject IServiceProvider ServiceProvider` 并以相同方式解析服务（参见 `Review.razor`）。

### 仓储模式

所有数据访问通过 `Core/Application/Interfaces/` 中的仓储接口进行。实现在 `Infrastructure/Data/Repositories/` 中，并在 `Program.cs` 中注册为 `Scoped`。

### 正则安全

`RegexEngine.IsValidPattern()` 在存储前验证正则合法性。匹配时遇到无效正则会被捕获并静默跳过（记录日志）。目前 `Regex.IsMatch` 没有 ReDoS 超时保护——如果规则变得复杂，建议添加 `RegexOptions` 超时配置。

## 新增功能指南

新增实体时：

1. 实体类添加到 `TGADFilterBot.Core/Domain/Entities/`
2. 如有需要，枚举添加到 `TGADFilterBot.Core/Domain/Enums/`
3. 仓储接口添加到 `TGADFilterBot.Core/Application/Interfaces/`
4. EF 映射添加到 `AppDbContext.OnModelCreating()`
5. 仓储实现添加到 `TGADFilterBot.Infrastructure/Data/Repositories/`
6. 在 `Program.cs` 中注册
7. 如 Schema 变更，添加迁移：`dotnet ef migrations add ...`

新增 Blazor 页面时：

1. 在 `TGADFilterBot.Worker/Pages/` 中创建 `.razor` 文件
2. 添加路由 `@page "/your-route"`
3. 注入 `IServiceProvider ServiceProvider` 并在 `@code` 中解析服务（参见现有页面模式）
4. 无需单独注册路由——Blazor 约定自动处理

## 测试说明

- `TGADFilterBot.Tests` 使用 xUnit 和 `coverlet.collector`
- `ITelegramService` 是 Telegram API 的抽象层，便于 Mock
- 仓储可针对内存 SQLite 数据库测试，或使用 Mock
