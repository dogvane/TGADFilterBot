namespace TGADFilterBot.Core.Domain.Enums;

/// <summary>
/// 规则作用域
/// </summary>
public enum RuleScope
{
    /// <summary>全局规则</summary>
    Global = 0,
    /// <summary>群组级规则</summary>
    Group = 1
}

/// <summary>
/// 规则匹配模式
/// </summary>
public enum MatchAction
{
    /// <summary>仅删除消息</summary>
    Delete = 0,
    /// <summary>删除并禁言</summary>
    DeleteAndMute = 1
}

/// <summary>
/// 广告反馈状态
/// </summary>
public enum FeedbackAdStatus
{
    /// <summary>待审核</summary>
    Pending = 0,
    /// <summary>已转为规则</summary>
    Approved = 1,
    /// <summary>已忽略</summary>
    Ignored = 2
}

/// <summary>
/// 日志级别
/// </summary>
public enum FilterResult
{
    /// <summary>已删除</summary>
    Deleted = 0,
    /// <summary>已删除并禁言</summary>
    DeletedAndMuted = 1,
    /// <summary>已忽略（管理员/白名单）</summary>
    Ignored = 2
}
