using Microsoft.EntityFrameworkCore;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Infrastructure.Data.Repositories;

/// <summary>群组设置仓储</summary>
public class GroupSettingRepository(AppDbContext db) : IGroupSettingRepository
{
    /// <summary>根据 Telegram GroupId 获取群组设置</summary>
    public Task<GroupSetting?> GetByGroupIdAsync(long groupId) => db.GroupSettings.FirstOrDefaultAsync(x => x.GroupId == groupId);

    /// <summary>获取所有活跃群组的设置</summary>
    public Task<IEnumerable<GroupSetting>> GetAllActiveAsync() =>
        Task.FromResult(db.GroupSettings.Where(x => x.IsActive).AsEnumerable());

    public async Task<GroupSetting> AddAsync(GroupSetting setting) { db.GroupSettings.Add(setting); await db.SaveChangesAsync(); return setting; }

    public async Task UpdateAsync(GroupSetting setting) { db.GroupSettings.Update(setting); await db.SaveChangesAsync(); }

    /// <summary>检查群组是否已存在</summary>
    public Task<bool> ExistsAsync(long groupId) => db.GroupSettings.AnyAsync(x => x.GroupId == groupId);
}
