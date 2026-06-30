using TGADFilterBot.Core.Application.DTOs;
using TGADFilterBot.Core.Application.Interfaces;

namespace TGADFilterBot.Core.Application.Services;

/// <summary>统计数据服务 - 仪表盘概览</summary>
public class StatisticsService(
    IAdLogRepository adLogRepository,
    IRegexRuleRepository ruleRepository,
    IGroupSettingRepository groupSettingRepository,
    IFeedbackAdRepository feedbackRepository,
    IMessageCounterRepository messageCounterRepository)
{
    /// <summary>获取仪表盘概览统计（总规则数、今日删除、今日收到、7天趋势、群组排行）</summary>
    public async Task<DashboardStatsDto> GetDashboardStatsAsync()
    {
        var today = DateTime.UtcNow.Date;
        var tomorrow = today.AddDays(1);

        var allRules = await ruleRepository.GetAllEnabledRulesAsync();
        var activeGroups = await groupSettingRepository.GetAllActiveAsync();
        var deletedToday = await adLogRepository.GetCountByDateRangeAsync(today, tomorrow);
        var receivedToday = await messageCounterRepository.GetTotalCountByDateRangeAsync(today, tomorrow);
        var pendingFeedback = await feedbackRepository.GetPendingCountAsync();

        // 近 7 天趋势
        var dailyStats = new List<DailyStatsDto>();
        for (int i = 6; i >= 0; i--)
        {
            var day = today.AddDays(-i);
            dailyStats.Add(new DailyStatsDto
            {
                Date = day,
                TotalDeleted = await adLogRepository.GetCountByDateRangeAsync(day, day.AddDays(1))
            });
        }

        // 今日各群组删除统计
        var groupStats = new List<GroupStatsDto>();
        foreach (var group in activeGroups)
        {
            var count = await adLogRepository.GetCountByGroupAsync(group.GroupId, today, tomorrow);
            if (count > 0)
                groupStats.Add(new GroupStatsDto { GroupId = group.GroupId, GroupName = group.GroupName, TotalDeleted = count });
        }

        return new DashboardStatsDto
        {
            TotalRules = allRules.Count(), ActiveGroups = activeGroups.Count(),
            TotalDeletedToday = deletedToday, TotalReceivedToday = receivedToday,
            PendingFeedbackCount = pendingFeedback,
            DailyStats = dailyStats, GroupStats = groupStats
        };
    }
}
