namespace TGADFilterBot.Core.Application.Interfaces;

/// <summary>
/// 群管理员缓存：维护「群组 → 管理员 UserId 列表」的映射。
/// 用于通过反馈者身份反推广告来源群（绕过 Telegram 转发隐私对来源的隐藏）。
/// </summary>
public interface IGroupAdminCacheService
{
    /// <summary>返回指定用户作为管理员的全部监控群 (GroupId, GroupName)。</summary>
    Task<IReadOnlyList<(long GroupId, string GroupName)>> GetGroupsForUserAsync(long userId);
}
