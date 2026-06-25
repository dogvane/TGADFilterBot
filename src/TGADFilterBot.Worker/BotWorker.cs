using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types.Enums;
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
        var me = await _botClient.GetMe(stoppingToken);
        _logger.LogInformation("Bot 已启动: @{Username} (Id: {Id})", me.Username, me.Id);

        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = new[] { UpdateType.Message },
            DropPendingUpdates = _options.DropPendingUpdates
        };

        var updateHandler = new UpdateHandler(_serviceProvider, _logger);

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
}
