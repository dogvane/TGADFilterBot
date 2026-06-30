using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Core.Application.Interfaces;

/// <summary>群组消息计数器（MessageCounter）的持久化仓储。</summary>
public interface IMessageCounterRepository
{
    /// <summary>将指定群组在指定日期的计数 +1；记录不存在则新建。</summary>
    Task IncrementAsync(long groupId, DateTime date);

    /// <summary>统计指定时间区间 [from, to) 内所有群组的收到消息总数。</summary>
    Task<int> GetTotalCountByDateRangeAsync(DateTime from, DateTime to);
}
