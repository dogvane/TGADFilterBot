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
}
