using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Core.Application.Interfaces;

/// <summary>广告过滤日志（AdLog）的持久化仓储。</summary>
public interface IAdLogRepository
{
    /// <summary>按主键获取日志，不存在返回 null。</summary>
    Task<AdLog?> GetByIdAsync(long id);

    /// <summary>记录一条过滤日志。</summary>
    Task AddAsync(AdLog log);

    /// <summary>获取指定群组最近的若干条日志。</summary>
    Task<IEnumerable<AdLog>> GetByGroupAsync(long groupId, int limit = 50);

    /// <summary>获取全局最近的若干条日志（用于仪表盘）。</summary>
    Task<IEnumerable<AdLog>> GetRecentAsync(int limit = 100);

    /// <summary>统计指定时间区间 [from, to) 内的日志总数。</summary>
    Task<int> GetCountByDateRangeAsync(DateTime from, DateTime to);

    /// <summary>统计指定群组在时间区间 [from, to) 内的日志数。</summary>
    Task<int> GetCountByGroupAsync(long groupId, DateTime from, DateTime to);

    /// <summary>清理 <paramref name="cutoff"/> 之前的日志。</summary>
    Task CleanOlderThanAsync(DateTime cutoff);
}
