using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TGADFilterBot.Core.Application.Interfaces;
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
    private readonly long _botUserId;

    /// <summary>创建 UpdateHandler。</summary>
    /// <param name="botUserId">Bot 自身 UserId（来自 GetMe），用于校验 MyChatMember 事件确实关于本 Bot。</param>
    public UpdateHandler(IServiceProvider serviceProvider, ILogger logger, long botUserId)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _botUserId = botUserId;
    }

    /// <summary>每条更新入口：成员变更走群成员感知；私聊消息走命令/反馈；群组消息走广告过滤管道。</summary>
    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken ct)
    {
        // Bot 自身被加入/移出群：优先处理（与 Message 互斥）
        if (update.MyChatMember is { } myChatMember)
        {
            await HandleMyChatMemberAsync(botClient, myChatMember, ct);
            return;
        }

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

    /// <summary>
    /// 处理 Bot 自身的群成员状态变更：被加入群则记录，被移出/离开则置为失活。
    /// 这是绕过「Bot 无法主动列出所在群」限制、感知新群的最及时途径。
    /// </summary>
    private async Task HandleMyChatMemberAsync(ITelegramBotClient botClient, ChatMemberUpdated cm, CancellationToken ct)
    {
        // MyChatMember 理论上只关于本 Bot，校验 User.Id 作为防御性 guard
        if (cm.NewChatMember.User.Id != _botUserId) return;

        using var scope = _serviceProvider.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IGroupSettingRepository>();

        var chat = cm.Chat;
        var groupName = chat.Title ?? "未知群组";
        var groupType = chat.Type.ToString().ToLowerInvariant();
        var status = cm.NewChatMember.Status;

        if (status is ChatMemberStatus.Left or ChatMemberStatus.Kicked)
        {
            await repo.SetInactiveAsync(chat.Id);
            _logger.LogInformation("Bot 已离开/被移出群 [{Group}] ({Id})", groupName, chat.Id);
        }
        else
        {
            // Member / Administrator / Creator / Restricted → Bot 仍在群内
            var inserted = await repo.EnsureGroupAsync(chat.Id, groupName, groupType);
            if (inserted)
                _logger.LogInformation("发现新群 [{Group}] ({Id})，已记录", groupName, chat.Id);
        }
    }

    /// <summary>处理来自群组/超级群组的消息：先确保群已记录，再交由消息处理管道检测广告。</summary>
    private async Task HandleGroupMessage(ITelegramBotClient botClient, Message message, CancellationToken ct)
    {
        using var scope = _serviceProvider.CreateScope();
        var processingService = scope.ServiceProvider.GetRequiredService<MessageProcessingService>();
        var groupRepo = scope.ServiceProvider.GetRequiredService<IGroupSettingRepository>();

        var chat = message.Chat;
        var from = message.From;

        if (from == null) return;

        // 跳过其他 Bot 发送的消息（避免误删 Bot 回复，也防止命中自家规则后形成删除循环）
        if (from.IsBot) return;

        // 被动记录群：收到该群首条非 Bot 消息即写入 GroupSettings（供反馈反推与管理员缓存）
        await groupRepo.EnsureGroupAsync(chat.Id, chat.Title ?? "未知群组", chat.Type.ToString().ToLowerInvariant());

        var text = message.Text ?? message.Caption ?? string.Empty;

        _logger.LogInformation(
            "收到群消息: 群[{ChatTitle}] 发送者[@{Username} ({UserId})] 内容: {Text}",
            chat.Title ?? "未知群组",
            from.Username ?? from.FirstName,
            from.Id,
            text);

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
