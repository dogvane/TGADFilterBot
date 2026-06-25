using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TGADFilterBot.Core.Application.Services;

namespace TGADFilterBot.Worker.Handlers;

/// <summary>
/// Telegram 更新分发器：把收到的 Message 路由到群组消息处理管道或私聊命令/反馈处理。
/// 因运行于 ASP.NET 请求管道之外，所有 Scoped 服务都在方法内手动创建作用域解析。
/// </summary>
public class UpdateHandler : IUpdateHandler
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger _logger;

    /// <summary>创建 UpdateHandler。</summary>
    public UpdateHandler(IServiceProvider serviceProvider, ILogger logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <summary>每条更新入口：私聊消息走命令/反馈，群组消息走广告过滤管道。</summary>
    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken ct)
    {
        if (update.Message is not { } message)
            return;

        // 忽略频道消息以外的非群组消息
        if (message.Chat.Type == ChatType.Private)
        {
            await HandlePrivateMessage(botClient, message, ct);
            return;
        }

        // 群组消息处理
        if (message.Chat.Type is ChatType.Group or ChatType.Supergroup)
        {
            await HandleGroupMessage(botClient, message, ct);
        }
    }

    /// <summary>处理来自群组/超级群组的消息：交由消息处理管道检测广告。</summary>
    private async Task HandleGroupMessage(ITelegramBotClient botClient, Message message, CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var processingService = scope.ServiceProvider.GetRequiredService<MessageProcessingService>();

        var chat = message.Chat;
        var from = message.From;

        if (from == null) return;

        // 跳过其他 Bot 发送的消息（避免误删 Bot 回复，也防止命中自家规则后形成删除循环）
        if (from.IsBot) return;

        var text = message.Text ?? message.Caption ?? string.Empty;

        await processingService.ProcessMessageAsync(
            chat.Id,
            chat.Title ?? "未知群组",
            from.Id,
            from.Username,
            $"{from.FirstName} {from.LastName}".Trim(),
            text,
            message.MessageId,
            // TODO: 管理员身份需通过 GetChatMember 校验；当前默认非管理员
            isSenderAdmin: false,
            isSenderBot: false);
    }

    /// <summary>处理私聊消息：以 / 开头按命令处理，否则若为转发消息则作为广告反馈收集。</summary>
    private async Task HandlePrivateMessage(ITelegramBotClient botClient, Message message, CancellationToken ct)
    {
        var text = message.Text ?? string.Empty;

        if (text.StartsWith("/"))
        {
            var commandHandler = new CommandHandler(_serviceProvider);
            await commandHandler.HandleCommandAsync(botClient, message, text);
        }
        else if (message.ForwardFromChat != null || message.ForwardFrom != null)
        {
            // 转发消息作为广告反馈处理
            using var scope = _serviceProvider.CreateScope();
            var feedbackService = scope.ServiceProvider.GetRequiredService<FeedbackService>();

            var from = message.From;
            if (from == null) return;

            var forwardText = message.Text ?? message.Caption ?? string.Empty;
            if (string.IsNullOrWhiteSpace(forwardText)) return;

            await feedbackService.ReceiveFeedbackAsync(
                from.Id,
                from.Username,
                forwardText,
                message.ForwardFromChat?.Id,
                message.ForwardFromChat?.Title ?? $"{message.ForwardFrom?.FirstName} {message.ForwardFrom?.LastName}".Trim(),
                message.ForwardFromMessageId);

            await botClient.SendMessage(
                message.Chat.Id,
                "✅ 已收到您的广告反馈，管理员将尽快审核处理。",
                cancellationToken: ct);
        }
    }

    /// <summary>长轮询错误回调：记录日志后立即返回。</summary>
    public async Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source, CancellationToken ct)
    {
        _logger.LogError(exception, "轮询错误 (来源: {Source})", source);
        await Task.CompletedTask;
    }
}
