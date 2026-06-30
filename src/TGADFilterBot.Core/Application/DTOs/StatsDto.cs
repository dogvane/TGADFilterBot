namespace TGADFilterBot.Core.Application.DTOs;

/// <summary>单日过滤统计（用于 7 天趋势图）。</summary>
public class DailyStatsDto
{
    /// <summary>统计日期（UTC）。</summary>
    public DateTime Date { get; set; }

    /// <summary>当日删除的广告消息数。</summary>
    public int TotalDeleted { get; set; }

    /// <summary>当日禁言的用户数。</summary>
    public int TotalMuted { get; set; }
}

/// <summary>单个群组的过滤统计。</summary>
public class GroupStatsDto
{
    /// <summary>群组 ChatId。</summary>
    public long GroupId { get; set; }

    /// <summary>群组名称。</summary>
    public string GroupName { get; set; } = string.Empty;

    /// <summary>统计区间内的删除数。</summary>
    public int TotalDeleted { get; set; }
}

/// <summary>仪表盘概览统计（首页/统计页用）。</summary>
public class DashboardStatsDto
{
    /// <summary>已启用的规则总数。</summary>
    public int TotalRules { get; set; }

    /// <summary>当前监控的活跃群组数。</summary>
    public int ActiveGroups { get; set; }

    /// <summary>今日（UTC）删除的广告数。</summary>
    public int TotalDeletedToday { get; set; }

    /// <summary>今日（UTC）收到的群组消息总数（用于对比广告占比）。</summary>
    public int TotalReceivedToday { get; set; }

    /// <summary>待审核的反馈数。</summary>
    public int PendingFeedbackCount { get; set; }

    /// <summary>近 7 天每日删除趋势。</summary>
    public List<DailyStatsDto> DailyStats { get; set; } = new();

    /// <summary>今日各群组删除排行。</summary>
    public List<GroupStatsDto> GroupStats { get; set; } = new();
}
