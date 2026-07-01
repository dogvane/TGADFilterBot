using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;
using TGADFilterBot.Core.Domain.Enums;

namespace TGADFilterBot.Core.Application.Services;

/// <summary>
/// 回溯清理服务：规则创建后，扫描该规则作用域内 48 小时内的历史消息，
/// 删除文本命中该规则正则的旧消息。Telegram 仅允许删除 48 小时内的消息。
/// </summary>
public class RetroactiveCleanupService(
    IMessageLogRepository messageLogRepository,
    ITelegramService telegramService,
    ILogger<RetroactiveCleanupService> logger)
{
    /// <summary>Telegram 允许删除的消息时间窗口。</summary>
    private static readonly TimeSpan DeletionWindow = TimeSpan.FromHours(48);

    /// <summary>与 RegexEngine 一致的正则匹配选项。</summary>
    private const RegexOptions MatchOptions = RegexOptions.IgnoreCase | RegexOptions.Multiline;

    /// <summary>
    /// 对单条规则执行回溯：删除其作用域内 48h 内、文本命中正则的历史消息。
    /// 返回成功删除的条数。单条删除失败（如已超 48h）不阻断其余。
    /// </summary>
    public async Task<int> RunAsync(RegexRule rule)
    {
        var since = DateTime.UtcNow - DeletionWindow;
        // Group 作用域只查该群；Global 作用域查全部群
        long? scopeGroupId = rule.Scope == RuleScope.Group ? rule.GroupId : null;

        var candidates = await messageLogRepository.GetRecentForMatchingAsync(scopeGroupId, since);

        Regex regex;
        try
        {
            regex = new Regex(rule.Pattern, MatchOptions);
        }
        catch (RegexParseException ex)
        {
            logger.LogWarning(ex, "回溯规则 #{RuleId} 正则无效，跳过: {Pattern}", rule.Id, rule.Pattern);
            return 0;
        }

        var deleted = 0;
        foreach (var log in candidates)
        {
            if (!regex.IsMatch(log.OriginalText)) continue;

            try
            {
                await telegramService.DeleteMessageAsync(log.GroupId, log.MessageId);
                await messageLogRepository.MarkDeletedAsync(log.Id);
                deleted++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // 多数为超 48h 或 Bot 已无删除权限——记录即继续
                logger.LogWarning(ex, "回溯删除失败 Group={GroupId} MsgId={MessageId}", log.GroupId, log.MessageId);
            }
        }

        logger.LogInformation("规则 #{RuleId} 回溯完成，删除 {Count} 条历史匹配消息", rule.Id, deleted);
        return deleted;
    }
}
