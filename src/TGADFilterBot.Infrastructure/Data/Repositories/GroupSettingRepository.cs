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

    /// <summary>
    /// 确保群组已记录：不存在则按默认设置新增；存在则仅刷新名称/类型，绝不覆盖管理员配置项。
    /// 并发安全：命中 GroupId 唯一索引时 catch DbUpdateException 视为已存在并重读。
    /// </summary>
    public async Task<bool> EnsureGroupAsync(long groupId, string groupName, string groupType)
    {
        // GroupName 列为 Required + MaxLength(200)：合并 null 与截断超长标题
        var safeName = Truncate(groupName, 200);

        var existing = await db.GroupSettings.FirstOrDefaultAsync(x => x.GroupId == groupId);
        if (existing != null)
        {
            // 仅刷新可能变化的展示字段；过滤开关/白名单等管理员配置保持不动
            if (existing.GroupName != safeName || existing.GroupType != groupType)
            {
                existing.GroupName = safeName;
                existing.GroupType = groupType;
                await db.SaveChangesAsync();
            }
            return false;
        }

        db.GroupSettings.Add(new GroupSetting
        {
            GroupId = groupId,
            GroupName = safeName,
            GroupType = groupType,
            // 实体默认值: IsFilterEnabled=true, IsActive=true, JoinedAt=UtcNow 等
        });
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            // 并发插入命中 UNIQUE(GroupId)：重读后走更新路径
            existing = await db.GroupSettings.FirstAsync(x => x.GroupId == groupId);
            if (existing.GroupName != safeName || existing.GroupType != groupType)
            {
                existing.GroupName = safeName;
                existing.GroupType = groupType;
                await db.SaveChangesAsync();
            }
            return false;
        }
    }

    /// <summary>将群组标记为已退出（IsActive=false）。不删行，保留审计与管理员配置。</summary>
    public async Task SetInactiveAsync(long groupId)
    {
        var existing = await db.GroupSettings.FirstOrDefaultAsync(x => x.GroupId == groupId);
        if (existing is { IsActive: true })
        {
            existing.IsActive = false;
            await db.SaveChangesAsync();
        }
    }

    /// <summary>
    /// 群升级为超级群后迁移记录：把旧 GroupId 改写为新 GroupId。
    /// 若新 GroupId 已存在记录，则将旧记录失活去重（而非改写），并刷新新记录名称/类型。
    /// </summary>
    public async Task<GroupSetting?> MigrateGroupIdAsync(long oldGroupId, long newGroupId, string groupName, string groupType)
    {
        var safeName = Truncate(groupName, 200);
        var oldExisting = await db.GroupSettings.FirstOrDefaultAsync(x => x.GroupId == oldGroupId);
        var newExisting = await db.GroupSettings.FirstOrDefaultAsync(x => x.GroupId == newGroupId);

        if (newExisting != null)
        {
            // 新 ID 已有记录：刷新其展示字段，旧记录失活去重
            if (newExisting.GroupName != safeName || newExisting.GroupType != groupType)
            {
                newExisting.GroupName = safeName;
                newExisting.GroupType = groupType;
            }
            if (!newExisting.IsActive)
                newExisting.IsActive = true;

            if (oldExisting is { IsActive: true })
                oldExisting.IsActive = false;

            await db.SaveChangesAsync();
            return newExisting;
        }

        if (oldExisting != null)
        {
            // 新 ID 无记录：直接改写旧记录的 GroupId
            oldExisting.GroupId = newGroupId;
            if (oldExisting.GroupName != safeName || oldExisting.GroupType != groupType)
            {
                oldExisting.GroupName = safeName;
                oldExisting.GroupType = groupType;
            }
            await db.SaveChangesAsync();
            return oldExisting;
        }

        // 旧记录也不存在（罕见）：按默认设置新建一条新 ID 记录
        db.GroupSettings.Add(new GroupSetting
        {
            GroupId = newGroupId,
            GroupName = safeName,
            GroupType = groupType,
        });
        await db.SaveChangesAsync();
        return await db.GroupSettings.FirstAsync(x => x.GroupId == newGroupId);
    }

    private static string Truncate(string value, int maxLength) =>
        string.IsNullOrEmpty(value)
            ? "未知群组"
            : (value.Length <= maxLength ? value : value[..maxLength]);
}
