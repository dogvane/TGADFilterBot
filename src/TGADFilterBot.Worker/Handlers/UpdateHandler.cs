using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Application.Services;
using TGADFilterBot.Core.Domain.Entities;
using TGADFilterBot.Infrastructure.Services;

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
        var mediaOptions = scope.ServiceProvider.GetRequiredService<IOptions<Infrastructure.Options.MediaOptions>>().Value;

        var chat = message.Chat;
        var from = message.From;

        // 群升级为超级群的服务消息：用新 ID 预先迁移记录，避免后续用失效的旧 ID 调 API
        if (message.MigrateToChatId is long newGroupId)
        {
            var oldGroupId = message.MigrateFromChatId ?? chat.Id;
            _logger.LogInformation("检测到群升级服务消息，迁移 GroupId {OldId} → {NewId}", oldGroupId, newGroupId);
            await groupRepo.MigrateGroupIdAsync(
                oldGroupId, newGroupId,
                chat.Title ?? "未知群组",
                "supergroup");
        }

        if (from == null) return;

        // 跳过其他 Bot 发送的消息（避免误删 Bot 回复，也防止命中自家规则后形成删除循环）
        if (from.IsBot) return;

        // 被动记录群：收到该群首条非 Bot 消息即写入 GroupSettings（供反馈反推与管理员缓存）
        await groupRepo.EnsureGroupAsync(chat.Id, chat.Title ?? "未知群组", chat.Type.ToString().ToLowerInvariant());

        var text = message.Text ?? message.Caption ?? string.Empty;

        // 详细日志：消息类型、是否转发及来源、媒体信息，便于排查“直接发送 vs 转发”和纯图片广告
        var isForwarded = message.ForwardDate != null || message.ForwardFrom != null
                          || message.ForwardFromChat != null || message.ForwardOrigin != null;

        var forwardSource = isForwarded
            ? (message.ForwardFromChat?.Title
               ?? message.ForwardFrom?.Username
               ?? message.ForwardFrom?.FirstName
               ?? (message.ForwardOrigin != null ? "隐藏来源用户/频道" : "未知来源"))
            : null;

        // 媒体信息：类型 + 数量 + caption 长度 + 是否相册
        var (mediaType, mediaCount) = GetMediaInfo(message);
        var hasCaption = !string.IsNullOrWhiteSpace(message.Caption);
        var isAlbum = !string.IsNullOrEmpty(message.MediaGroupId);

        _logger.LogInformation(
            "收到群消息: 群[{ChatTitle}] 消息Id[{MessageId}{Album}] 发送者[@{Username} ({UserId})] 类型[{MessageType}] 媒体[{Media}] caption[{Caption}] 转发[{IsForwarded}] 内容: {Text}",
            chat.Title ?? "未知群组",
            message.MessageId,
            isAlbum ? $" 相册组[{message.MediaGroupId}]" : "",
            from.Username ?? from.FirstName,
            from.Id,
            mediaType != "无" ? mediaType : "文本",
            mediaCount > 0 ? $"{mediaType}×{mediaCount}" : "无",
            hasCaption ? $"{message.Caption!.Length}字" : "无",
            isForwarded ? $"是(来源:{forwardSource})" : "否",
            text);

        // 若开启媒体下载，落地文件供后续 OCR/人工审核（与过滤管道相互独立，下载与否不影响是否删除）
        if (mediaOptions.EnableMediaDownload && mediaCount > 0)
        {
            try
            {
                var mediaDownloadService = scope.ServiceProvider.GetRequiredService<MediaDownloadService>();
                var paths = await mediaDownloadService.DownloadMediaAsync(message, chat.Id, ct);
                if (paths.Count > 0)
                    _logger.LogInformation("已下载媒体 {Count} 个 → {Paths}",
                        paths.Count, string.Join(", ", paths));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "媒体下载失败 Group={GroupId} MsgId={MessageId}", chat.Id, message.MessageId);
            }
        }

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

            var feedback = await feedbackService.ReceiveFeedbackAsync(
                from.Id,
                from.Username,
                forwardText,
                message.ForwardFromChat?.Id,
                message.ForwardFromChat?.Title ?? $"{message.ForwardFrom?.FirstName} {message.ForwardFrom?.LastName}".Trim(),
                message.ForwardFromMessageId);

            // 若反馈者反推出为某些群的管理员，为每个群生成专属审核链接（按群隔离 + 用户绑定）
            var resolvedGroups = ParseResolvedGroups(feedback.ResolvedGroupIds, feedback.ResolvedGroupNames);
            if (resolvedGroups.Count > 0)
            {
                var baseUrl = scope.ServiceProvider
                    .GetRequiredService<IOptions<BotOptions>>().Value.WebBaseUrl ?? "http://localhost:5000";
                var tokenRepo = scope.ServiceProvider.GetRequiredService<IAdminTokenRepository>();

                foreach (var (groupId, groupName) in resolvedGroups)
                {
                    var tokenStr = GenerateToken();
                    await tokenRepo.CreateAsync(new AdminToken
                    {
                        Token = tokenStr,
                        AdminUserId = from.Id,
                        DisplayName = from.Username ?? $"{from.FirstName} {from.LastName}".Trim(),
                        ScopeGroupId = groupId,
                        ScopeGroupName = groupName,
                        ExpiresAt = DateTime.UtcNow.AddHours(24),
                    });

                    var link = $"{baseUrl.TrimEnd('/')}/group-review?token={tokenStr}";
                    await botClient.SendMessage(
                        message.Chat.Id,
                        $"👋 您是群【{groupName}】的管理员，可在此链接审核该群的广告反馈（24 小时内有效）：\n{link}",
                        cancellationToken: ct);
                }
            }
            else
            {
                await botClient.SendMessage(
                    message.Chat.Id,
                    "✅ 已收到您的广告反馈，管理员将尽快审核处理。",
                    cancellationToken: ct);
            }
        }
    }

    /// <summary>生成 64 字符 hex 随机 token（与 /dashboard 一致）。</summary>
    private static string GenerateToken() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    /// <summary>把反馈的 ResolvedGroupIds/ResolvedGroupNames CSV 解析为 (群ID, 群名) 配对列表。</summary>
    private static List<(long GroupId, string GroupName)> ParseResolvedGroups(string? idsCsv, string? namesCsv)
    {
        if (string.IsNullOrWhiteSpace(idsCsv)) return new List<(long, string)>();

        var ids = idsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var names = (namesCsv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var result = new List<(long, string)>();
        for (var i = 0; i < ids.Length; i++)
        {
            if (long.TryParse(ids[i], out var id))
                result.Add((id, i < names.Length ? names[i] : id.ToString()));
        }
        return result;
    }

    /// <summary>识别消息携带的媒体类型及数量（用于日志区分纯文本与图片/视频等广告载体）。</summary>
    private static (string Type, int Count) GetMediaInfo(Message message)
    {
        if (message.Photo is { Length: > 0 } photos) return ("图片", photos.Length);
        if (message.Video != null) return ("视频", 1);
        if (message.VideoNote != null) return ("圆视频", 1);
        if (message.Animation != null) return ("动图", 1);
        if (message.Sticker != null) return ("贴纸", 1);
        if (message.Voice != null) return ("语音", 1);
        if (message.Audio != null) return ("音频", 1);
        if (message.Document != null) return ("文件", 1);
        if (message.Contact != null) return ("名片", 1);
        if (message.Location != null) return ("位置", 1);
        if (message.Poll != null) return ("投票", 1);
        if (message.Dice != null) return ("骰子", 1);
        return ("无", 0);
    }

    /// <summary>长轮询错误回调：记录日志后立即返回。</summary>
    public async Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source, CancellationToken ct)
    {
        _logger.LogError(exception, "轮询错误 (来源: {Source})", source);
        await Task.CompletedTask;
    }
}
