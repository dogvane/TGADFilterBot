using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Core.Application.Interfaces;

/// <summary>管理员 Web 登录令牌（AdminToken）的持久化仓储。</summary>
public interface IAdminTokenRepository
{
    /// <summary>按 Token 字符串获取令牌（用于 /review 页面鉴权），不存在或已过期返回 null。</summary>
    Task<AdminToken?> GetByTokenAsync(string token);

    /// <summary>创建一个新的登录令牌，返回带主键的实体。</summary>
    Task<AdminToken> CreateAsync(AdminToken adminToken);

    /// <summary>使令牌失效（标记已使用/撤销）。</summary>
    Task InvalidateAsync(AdminToken adminToken);
}
