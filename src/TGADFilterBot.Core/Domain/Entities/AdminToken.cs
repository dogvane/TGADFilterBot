namespace TGADFilterBot.Core.Domain.Entities;

/// <summary>
/// 管理员 Web 登录令牌
/// </summary>
public class AdminToken
{
    public long Id { get; set; }

    /// <summary>随机生成的 Token 字符串</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>管理员的 Telegram UserId</summary>
    public long AdminUserId { get; set; }

    /// <summary>Token 显示名称（便于区分）</summary>
    public string? DisplayName { get; set; }

    /// <summary>是否已使用</summary>
    public bool IsUsed { get; set; }

    /// <summary>创建时间</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>过期时间</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>群级 token 的作用域群 ID。null = 全局 token（/review，看所有群）；有值 = 仅该群（/group-review）。</summary>
    public long? ScopeGroupId { get; set; }

    /// <summary>作用域群名称（仅展示用）。</summary>
    public string? ScopeGroupName { get; set; }
}
