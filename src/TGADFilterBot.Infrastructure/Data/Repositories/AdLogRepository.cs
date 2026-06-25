using Microsoft.EntityFrameworkCore;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Infrastructure.Data.Repositories;

/// <summary>过滤日志仓储</summary>
public class AdLogRepository(AppDbContext db) : IAdLogRepository
{
    public Task<AdLog?> GetByIdAsync(long id) => db.AdLogs.FirstOrDefaultAsync(x => x.Id == id);

    public async Task AddAsync(AdLog log) { db.AdLogs.Add(log); await db.SaveChangesAsync(); }

    /// <summary>获取指定群组的最近日志</summary>
    public Task<IEnumerable<AdLog>> GetByGroupAsync(long groupId, int limit = 50) =>
        Task.FromResult(db.AdLogs.Where(x => x.GroupId == groupId).OrderByDescending(x => x.OccurredAt).Take(limit).AsEnumerable());

    /// <summary>获取最近日志</summary>
    public Task<IEnumerable<AdLog>> GetRecentAsync(int limit = 100) =>
        Task.FromResult(db.AdLogs.OrderByDescending(x => x.OccurredAt).Take(limit).AsEnumerable());

    /// <summary>统计某时间范围内的删除次数</summary>
    public Task<int> GetCountByDateRangeAsync(DateTime from, DateTime to) =>
        db.AdLogs.CountAsync(x => x.OccurredAt >= from && x.OccurredAt < to);

    /// <summary>统计某群组在时间范围内的删除次数</summary>
    public Task<int> GetCountByGroupAsync(long groupId, DateTime from, DateTime to) =>
        db.AdLogs.CountAsync(x => x.GroupId == groupId && x.OccurredAt >= from && x.OccurredAt < to);

    /// <summary>清理指定时间之前的旧日志</summary>
    public async Task CleanOlderThanAsync(DateTime cutoff) { db.AdLogs.RemoveRange(db.AdLogs.Where(x => x.OccurredAt < cutoff)); await db.SaveChangesAsync(); }
}
