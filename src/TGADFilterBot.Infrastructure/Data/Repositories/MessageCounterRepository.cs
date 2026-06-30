using Microsoft.EntityFrameworkCore;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Infrastructure.Data.Repositories;

/// <summary>消息计数器仓储</summary>
public class MessageCounterRepository(AppDbContext db) : IMessageCounterRepository
{
    /// <summary>原子自增：存在则 +1，不存在则插入 1。按 (GroupId, Date) 唯一定位。</summary>
    public async Task IncrementAsync(long groupId, DateTime date)
    {
        var day = date.Date;
        var counter = await db.MessageCounters.FirstOrDefaultAsync(x => x.GroupId == groupId && x.Date == day);
        if (counter is null)
        {
            db.MessageCounters.Add(new MessageCounter { GroupId = groupId, Date = day, ReceivedCount = 1 });
        }
        else
        {
            counter.ReceivedCount++;
        }
        await db.SaveChangesAsync();
    }

    /// <summary>统计某时间范围内所有群组的收到消息总数。</summary>
    public Task<int> GetTotalCountByDateRangeAsync(DateTime from, DateTime to) =>
        db.MessageCounters.Where(x => x.Date >= from.Date && x.Date < to.Date).SumAsync(x => x.ReceivedCount);
}
