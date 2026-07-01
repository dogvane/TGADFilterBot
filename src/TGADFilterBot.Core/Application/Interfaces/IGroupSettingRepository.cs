using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Core.Application.Interfaces;

/// <summary>群组设置（GroupSetting）的持久化仓储。</summary>
public interface IGroupSettingRepository
{
    /// <summary>按 Telegram 群组 ChatId 获取设置，不存在返回 null。</summary>
    Task<GroupSetting?> GetByGroupIdAsync(long groupId);

    /// <summary>获取所有仍在群组中（IsActive）的设置。</summary>
    Task<IEnumerable<GroupSetting>> GetAllActiveAsync();

    /// <summary>新增群组设置，返回带主键的实体。</summary>
    Task<GroupSetting> AddAsync(GroupSetting setting);

    /// <summary>更新群组设置。</summary>
    Task UpdateAsync(GroupSetting setting);

    /// <summary>判断指定群组是否已有设置记录。</summary>
    Task<bool> ExistsAsync(long groupId);

    /// <summary>
    /// 确保群组已记录：不存在则按默认设置新增；存在则仅刷新名称/类型，绝不覆盖管理员配置项。
    /// 幂等：并发调用安全。返回是否为本次新增。
    /// </summary>
    Task<bool> EnsureGroupAsync(long groupId, string groupName, string groupType);

    /// <summary>将群组标记为已退出（IsActive=false）。不存在或已退出则无操作。</summary>
    Task SetInactiveAsync(long groupId);

    /// <summary>
    /// 群升级为超级群后迁移记录：把旧 GroupId 改写为新 GroupId。
    /// 若新 GroupId 已存在记录（去重），则将旧记录置 IsActive=false 而非改写，并刷新新记录的名称/类型。
    /// 返回迁移后的目标群设置（迁移后的新记录），不存在任何记录时返回 null。
    /// </summary>
    Task<GroupSetting?> MigrateGroupIdAsync(long oldGroupId, long newGroupId, string groupName, string groupType);
}
