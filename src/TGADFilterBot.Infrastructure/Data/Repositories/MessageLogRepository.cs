using Microsoft.EntityFrameworkCore;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Infrastructure.Data.Repositories;

/// <summary>消息日志仓储</summary>
public class MessageLogRepository(AppDbContext db) : IMessageLogRepository
{
    /// <summary>新增一条消息日志。</summary>
    public async Task AddAsync(MessageLog log)
    {
        db.MessageLogs.Add(log);
        await db.SaveChangesAsync();
    }

    /// <summary>取指定群（null=全部）、since 之后、未删除的消息，用于回溯匹配。</summary>
    public Task<IEnumerable<MessageLog>> GetRecentForMatchingAsync(long? groupId, DateTime since)
    {
        IQueryable<MessageLog> q = db.MessageLogs.Where(x => !x.IsDeleted && x.ReceivedAt >= since);
        if (groupId.HasValue)
            q = q.Where(x => x.GroupId == groupId.Value);
        return Task.FromResult(q.AsEnumerable());
    }

    /// <summary>标记单条消息日志为已删除。</summary>
    public async Task MarkDeletedAsync(long id)
    {
        var log = await db.MessageLogs.FirstOrDefaultAsync(x => x.Id == id);
        if (log is { IsDeleted: false })
        {
            log.IsDeleted = true;
            await db.SaveChangesAsync();
        }
    }

    /// <summary>删除 before 之前的全部消息日志（手动清理）。返回删除行数。</summary>
    public async Task<int> DeleteBeforeAsync(DateTime before)
    {
        var stale = db.MessageLogs.Where(x => x.ReceivedAt < before);
        db.MessageLogs.RemoveRange(stale);
        return await db.SaveChangesAsync();
    }
}
