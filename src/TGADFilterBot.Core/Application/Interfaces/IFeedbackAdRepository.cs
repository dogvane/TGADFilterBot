using TGADFilterBot.Core.Domain.Entities;
using TGADFilterBot.Core.Domain.Enums;

namespace TGADFilterBot.Core.Application.Interfaces;

/// <summary>用户反馈的广告消息（FeedbackAd）的持久化仓储。</summary>
public interface IFeedbackAdRepository
{
    /// <summary>按主键获取反馈，不存在返回 null。</summary>
    Task<FeedbackAd?> GetByIdAsync(long id);

    /// <summary>按状态筛选反馈（如 Pending 待审核）。</summary>
    Task<IEnumerable<FeedbackAd>> GetByStatusAsync(FeedbackAdStatus status);

    /// <summary>获取最近的若干条反馈。</summary>
    Task<IEnumerable<FeedbackAd>> GetRecentAsync(int limit = 50);

    /// <summary>新增一条反馈，返回带主键的实体。</summary>
    Task<FeedbackAd> AddAsync(FeedbackAd feedback);

    /// <summary>更新反馈（状态流转、关联规则等）。</summary>
    Task UpdateAsync(FeedbackAd feedback);

    /// <summary>统计待审核（Pending）反馈数量。</summary>
    Task<int> GetPendingCountAsync();
}
