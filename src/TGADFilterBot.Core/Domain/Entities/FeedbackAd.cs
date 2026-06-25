using TGADFilterBot.Core.Domain.Enums;

namespace TGADFilterBot.Core.Domain.Entities;

/// <summary>
/// 用户反馈的广告消息（转发给 Bot 的待审核广告）
/// </summary>
public class FeedbackAd
{
    public long Id { get; set; }

    /// <summary>转发者 Telegram ID</summary>
    public long ReporterUserId { get; set; }

    /// <summary>转发者用户名</summary>
    public string? ReporterUsername { get; set; }

    /// <summary>转发来源群组 ID</summary>
    public long? SourceGroupId { get; set; }

    /// <summary>转发来源群组名称</summary>
    public string? SourceGroupName { get; set; }

    /// <summary>消息原文</summary>
    public string MessageText { get; set; } = string.Empty;

    /// <summary>原始消息 ID（转发消息中）</summary>
    public int? OriginalMessageId { get; set; }

    /// <summary>状态</summary>
    public FeedbackAdStatus Status { get; set; } = FeedbackAdStatus.Pending;

    /// <summary>转成的规则 ID（Approved 后）</summary>
    public long? ConvertedRuleId { get; set; }

    /// <summary>提交时间</summary>
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

    /// <summary>处理时间</summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>处理人 Telegram ID</summary>
    public long? ProcessedByUserId { get; set; }

    /// <summary>处理备注</summary>
    public string? ProcessNote { get; set; }
}
