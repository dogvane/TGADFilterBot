namespace TGADFilterBot.Core.Domain.Entities;

/// <summary>
/// 群组消息计数器：按「群组 + 日期」累计收到的消息总数。
/// 用于在仪表盘上对比「收到消息数」与「删除广告数」，衡量广告占比。
/// </summary>
public class MessageCounter
{
    public long Id { get; set; }

    /// <summary>群组 ChatId。</summary>
    public long GroupId { get; set; }

    /// <summary>统计日期（UTC，仅日期部分）。</summary>
    public DateTime Date { get; set; }

    /// <summary>当日收到的消息总数。</summary>
    public int ReceivedCount { get; set; }
}
