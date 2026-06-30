using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Worker.Handlers;

namespace TGADFilterBot.Worker;

/// <summary>
/// 后台服务：启动 Telegram 长轮询，接收并分发更新到 <see cref="Handlers.UpdateHandler"/>。
/// 与 ASP.NET Core 宿主同进程运行，共享 DI 容器与 SQLite 数据库。
/// </summary>
public class BotWorker : BackgroundService
{
    private readonly ITelegramBotClient _botClient;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<BotWorker> _logger;
    private readonly BotOptions _options;

    public BotWorker(
        ITelegramBotClient botClient,
        IServiceProvider serviceProvider,
        IOptions<BotOptions> options,
        ILogger<BotWorker> logger)
    {
        _botClient = botClient;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _options = options.Value;
    }

    /// <summary>启动长轮询，阻塞直到收到取消信号。</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        User me;
        try
        {
            me = await _botClient.GetMe(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex,
                "连接 Telegram API 失败（GetMe）。若是网络无法直连，请在 BotOptions:ProxyUrl 配置 HTTP 代理。");
            throw;
        }
        _logger.LogInformation("Bot 已启动: @{Username} (Id: {Id})", me.Username, me.Id);

        // 启动状态日志：说明当前已记录的活跃监控群数量。
        // Telegram Bot API 无法主动列出 Bot 所在的全部群，只能被动感知（消息 / 成员变更事件）。
        int activeGroupCount;
        using (var statusScope = _serviceProvider.CreateScope())
        {
            var groupRepo = statusScope.ServiceProvider.GetRequiredService<IGroupSettingRepository>();
            activeGroupCount = (await groupRepo.GetAllActiveAsync()).Count();
        }
        if (activeGroupCount > 0)
        {
            _logger.LogInformation("当前已记录 {Count} 个活跃监控群", activeGroupCount);
        }
        else
        {
            _logger.LogWarning(
                "当前未记录任何活跃群组。Bot 无法主动列出已加入的群，需被动感知：" +
                "请将 Bot 加入目标群并发送一条消息，或等待 Bot 被加入/移出群时的成员变更事件。");
        }

        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = new[] { UpdateType.Message, UpdateType.MyChatMember },
            DropPendingUpdates = _options.DropPendingUpdates
        };

        var updateHandler = new UpdateHandler(_serviceProvider, _logger, me.Id);

        await _botClient.ReceiveAsync(
            updateHandler,
            receiverOptions,
            stoppingToken);
    }
}

/// <summary>Bot 运行时配置选项（绑定 appsettings 的 BotOptions 节或环境变量）。</summary>
public class BotOptions
{
    /// <summary>Telegram Bot Token（由 BotFather 颁发）。</summary>
    public string BotToken { get; set; } = string.Empty;

    /// <summary>启动时是否丢弃排队中的待处理更新。</summary>
    public bool DropPendingUpdates { get; set; } = true;

    /// <summary>Web 后台基地址，用于生成 /dashboard 审核链接。</summary>
    public string? WebBaseUrl { get; set; }

    /// <summary>HTTP 代理地址（如 http://127.0.0.1:10811）。留空则直连 Telegram。</summary>
    public string? ProxyUrl { get; set; }
}
