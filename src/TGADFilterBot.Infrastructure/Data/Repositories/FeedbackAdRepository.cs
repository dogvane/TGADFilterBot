using Microsoft.EntityFrameworkCore;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;
using TGADFilterBot.Core.Domain.Enums;

namespace TGADFilterBot.Infrastructure.Data.Repositories;

/// <summary>广告反馈仓储</summary>
public class FeedbackAdRepository(AppDbContext db) : IFeedbackAdRepository
{
    public Task<FeedbackAd?> GetByIdAsync(long id) => db.FeedbackAds.FirstOrDefaultAsync(x => x.Id == id);

    /// <summary>按状态获取反馈列表</summary>
    public Task<IEnumerable<FeedbackAd>> GetByStatusAsync(FeedbackAdStatus status) =>
        Task.FromResult(db.FeedbackAds.Where(x => x.Status == status).OrderByDescending(x => x.SubmittedAt).AsEnumerable());

    /// <summary>获取最近反馈</summary>
    public Task<IEnumerable<FeedbackAd>> GetRecentAsync(int limit = 50) =>
        Task.FromResult(db.FeedbackAds.OrderByDescending(x => x.SubmittedAt).Take(limit).AsEnumerable());

    public async Task<FeedbackAd> AddAsync(FeedbackAd feedback) { db.FeedbackAds.Add(feedback); await db.SaveChangesAsync(); return feedback; }

    public async Task UpdateAsync(FeedbackAd feedback) { db.FeedbackAds.Update(feedback); await db.SaveChangesAsync(); }

    /// <summary>获取待审核反馈数量</summary>
    public Task<int> GetPendingCountAsync() => db.FeedbackAds.CountAsync(x => x.Status == FeedbackAdStatus.Pending);
}
