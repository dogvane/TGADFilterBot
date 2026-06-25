using TGADFilterBot.Core.Domain.Enums;

namespace TGADFilterBot.Core.Domain.Entities;

/// <summary>
/// 广告过滤日志
/// </summary>
public class AdLog
{
    public long Id { get; set; }

    /// <summary>群组 ID</summary>
    public long GroupId { get; set; }

    /// <summary>群组名称</summary>
    public string GroupName { get; set; } = string.Empty;

    /// <summary>发送者 Telegram ID</summary>
    public long SenderId { get; set; }

    /// <summary>发送者用户名</summary>
    public string? SenderUsername { get; set; }

    /// <summary>发送者显示名称</summary>
    public string? SenderFullName { get; set; }

    /// <summary>原始消息文本</summary>
    public string OriginalText { get; set; } = string.Empty;

    /// <summary>命中的规则 ID</summary>
    public long MatchedRuleId { get; set; }

    /// <summary>命中的规则名称</summary>
    public string MatchedRuleName { get; set; } = string.Empty;

    /// <summary>匹配的正则表达式</summary>
    public string MatchedPattern { get; set; } = string.Empty;

    /// <summary>过滤结果</summary>
    public FilterResult Result { get; set; }

    /// <summary>Telegram 消息 ID</summary>
    public int MessageId { get; set; }

    /// <summary>发生时间</summary>
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
