using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Core.Application.Interfaces;

/// <summary>群组消息日志（MessageLog）的持久化仓储。</summary>
public interface IMessageLogRepository
{
    /// <summary>新增一条消息日志。</summary>
    Task AddAsync(MessageLog log);

    /// <summary>
    /// 取回溯候选：指定群（null=全部）在 <paramref name="since"/> 之后、未删除的消息。
    /// </summary>
    Task<IEnumerable<MessageLog>> GetRecentForMatchingAsync(long? groupId, DateTime since);

    /// <summary>标记单条消息日志为已删除。</summary>
    Task MarkDeletedAsync(long id);

    /// <summary>删除 <paramref name="before"/> 之前的所有消息日志（手动清理用）。返回删除行数。</summary>
    Task<int> DeleteBeforeAsync(DateTime before);
}
