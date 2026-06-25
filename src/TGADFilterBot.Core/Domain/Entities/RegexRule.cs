using TGADFilterBot.Core.Domain.Enums;

namespace TGADFilterBot.Core.Domain.Entities;

/// <summary>
/// 正则过滤规则
/// </summary>
public class RegexRule
{
    public long Id { get; set; }

    /// <summary>规则名称</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>正则表达式</summary>
    public string Pattern { get; set; } = string.Empty;

    /// <summary>规则作用域</summary>
    public RuleScope Scope { get; set; } = RuleScope.Global;

    /// <summary>适用群组 ID（Scope=Group 时有效）</summary>
    public long? GroupId { get; set; }

    /// <summary>匹配后执行动作</summary>
    public MatchAction Action { get; set; } = MatchAction.Delete;

    /// <summary>禁言时长（分钟），Action=DeleteAndMute 时有效</summary>
    public int? MuteDurationMinutes { get; set; }

    /// <summary>是否启用</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>创建时间</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>更新时间</summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>创建者 Telegram ID</summary>
    public long CreatedByUserId { get; set; }

    /// <summary>备注</summary>
    public string? Description { get; set; }
}
