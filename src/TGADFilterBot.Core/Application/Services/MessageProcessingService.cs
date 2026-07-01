using Microsoft.Extensions.Logging;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;
using TGADFilterBot.Core.Domain.Enums;

namespace TGADFilterBot.Core.Application.Services;

/// <summary>消息处理管道: 白名单检查 → 正则匹配 → 删除/禁言 → 记录日志</summary>
public class MessageProcessingService(
    RegexEngine regexEngine,
    IAdLogRepository adLogRepository,
    IGroupSettingRepository groupSettingRepository,
    IMessageCounterRepository messageCounterRepository,
    IMessageLogRepository messageLogRepository,
    ITelegramService telegramService,
    ILogger<MessageProcessingService> logger)
{
    /// <summary>处理群组消息，命中广告规则则执行删除/禁言</summary>
    public async Task<FilterResult?> ProcessMessageAsync(
        long groupId, string groupName,
        long senderId, string? senderUsername, string? senderFullName,
        string messageText, int messageId,
        bool isSenderAdmin, bool isSenderBot)
    {
        // 留存消息日志（供规则创建后回溯删除）。写在所有过滤判断之前，确保漏网广告也有记录可查。
        try
        {
            await messageLogRepository.AddAsync(new MessageLog
            {
                GroupId = groupId,
                MessageId = messageId,
                OriginalText = messageText,
                SenderId = senderId,
                SenderUsername = senderUsername,
                ReceivedAt = DateTime.UtcNow,
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "写入消息日志失败 Group={GroupId} MsgId={MessageId}", groupId, messageId);
        }

        // 累计今日收到消息数（用于仪表盘对比广告占比）。计数失败不应影响主流程。
        try
        {
            await messageCounterRepository.IncrementAsync(groupId, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "消息计数失败 Group={GroupId}", groupId);
        }

        var settings = await groupSettingRepository.GetByGroupIdAsync(groupId);
        if (settings == null || !settings.IsFilterEnabled) return null;

        // 跳过管理员 / Bot / 白名单
        if ((isSenderAdmin && settings.IgnoreAdminMessages) ||
            (isSenderBot && settings.IgnoreBotMessages) ||
            IsWhitelisted(senderId, settings.WhitelistUserIds))
            return null;

        // 正则匹配
        var matchedRule = await regexEngine.MatchAsync(messageText, groupId);
        if (matchedRule == null) return null;

        logger.LogInformation("命中规则 [{Rule}] 群组 [{Group}]: {Text}",
            matchedRule.Name, groupName, messageText[..Math.Min(messageText.Length, 80)]);

        // 执行动作
        var result = FilterResult.Deleted;
        try
        {
            await telegramService.DeleteMessageAsync(groupId, messageId);
            if (matchedRule.Action == MatchAction.DeleteAndMute)
            {
                await telegramService.RestrictUserAsync(groupId, senderId,
                    matchedRule.MuteDurationMinutes ?? settings.DefaultMuteMinutes);
                result = FilterResult.DeletedAndMuted;
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "删除/禁言失败 Group={GroupId} MsgId={MessageId}", groupId, messageId);
            // 即使执行失败也记录日志
        }

        // 记录过滤日志
        await adLogRepository.AddAsync(new AdLog
        {
            GroupId = groupId, GroupName = groupName,
            SenderId = senderId, SenderUsername = senderUsername, SenderFullName = senderFullName,
            OriginalText = messageText,
            MatchedRuleId = matchedRule.Id, MatchedRuleName = matchedRule.Name, MatchedPattern = matchedRule.Pattern,
            Result = result, MessageId = messageId, OccurredAt = DateTime.UtcNow
        });

        return result;
    }

    private static bool IsWhitelisted(long userId, string? whitelist) =>
        whitelist?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(id => long.TryParse(id, out var parsed) && parsed == userId) ?? false;
}
