namespace TGADFilterBot.Core.Domain.Entities;

/// <summary>
/// 群组设置
/// </summary>
public class GroupSetting
{
    public long Id { get; set; }

    /// <summary>Telegram 群组 ChatId</summary>
    public long GroupId { get; set; }

    /// <summary>群组名称</summary>
    public string GroupName { get; set; } = string.Empty;

    /// <summary>群组类型（group / supergroup / channel）</summary>
    public string GroupType { get; set; } = "supergroup";

    /// <summary>是否启用过滤</summary>
    public bool IsFilterEnabled { get; set; } = true;

    /// <summary>是否自动禁言广告发送者</summary>
    public bool AutoMuteEnabled { get; set; }

    /// <summary>默认禁言时长（分钟）</summary>
    public int DefaultMuteMinutes { get; set; } = 60;

    /// <summary>是否忽略管理员消息</summary>
    public bool IgnoreAdminMessages { get; set; } = true;

    /// <summary>是否忽略 Bot 自身消息</summary>
    public bool IgnoreBotMessages { get; set; } = true;

    /// <summary>白名单用户（逗号分隔的 UserId）</summary>
    public string? WhitelistUserIds { get; set; }

    /// <summary>加入时间</summary>
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    /// <summary>是否仍在群组中</summary>
    public bool IsActive { get; set; } = true;
}
