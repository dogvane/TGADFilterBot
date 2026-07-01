namespace TGADFilterBot.Core.Domain.Entities;

/// <summary>
/// 群组消息日志：留存每条收到的群消息，供规则创建后回溯匹配并删除历史匹配项。
/// 不自动清理，按需手动按日期清理。
/// </summary>
public class MessageLog
{
    public long Id { get; set; }

    /// <summary>Telegram 群组 ChatId。</summary>
    public long GroupId { get; set; }

    /// <summary>Telegram 消息 ID（删除时用）。</summary>
    public int MessageId { get; set; }

    /// <summary>原始消息文本。</summary>
    public string OriginalText { get; set; } = string.Empty;

    /// <summary>发送者 Telegram ID。</summary>
    public long SenderId { get; set; }

    /// <summary>发送者用户名。</summary>
    public string? SenderUsername { get; set; }

    /// <summary>收到时间（UTC）。</summary>
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

    /// <summary>是否已被回溯删除（避免重复调 deleteMessage）。</summary>
    public bool IsDeleted { get; set; }
}
