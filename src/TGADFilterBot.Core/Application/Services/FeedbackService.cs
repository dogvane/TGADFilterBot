using Microsoft.Extensions.Logging;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;
using TGADFilterBot.Core.Domain.Enums;

namespace TGADFilterBot.Core.Application.Services;

/// <summary>广告反馈处理服务: 接收反馈 → 审核通过转规则 / 忽略</summary>
public class FeedbackService(
    IFeedbackAdRepository feedbackRepository,
    IRegexRuleRepository ruleRepository,
    IGroupAdminCacheService groupAdminCacheService,
    RetroactiveCleanupService retroactiveCleanupService,
    ILogger<FeedbackService> logger)
{
    /// <summary>接收用户转发来的广告消息，存入待审核池，并按反馈者身份反推所属群。</summary>
    public async Task<FeedbackAd> ReceiveFeedbackAsync(
        long reporterUserId, string? reporterUsername,
        string messageText, long? sourceGroupId, string? sourceGroupName,
        int? originalMessageId)
    {
        // 通过反馈者身份反推其作为管理员的全部监控群（绕过匿名转发对来源的隐藏）
        List<(long GroupId, string GroupName)> resolvedGroups = new();
        try
        {
            var groups = await groupAdminCacheService.GetGroupsForUserAsync(reporterUserId);
            resolvedGroups = groups.ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "反推反馈者 {UserId} 所属群失败", reporterUserId);
        }

        var feedback = new FeedbackAd
        {
            ReporterUserId = reporterUserId, ReporterUsername = reporterUsername,
            SourceGroupId = sourceGroupId, SourceGroupName = sourceGroupName,
            // 多群以逗号分隔存储（无任何命中时为空）
            ResolvedGroupIds = resolvedGroups.Count > 0
                ? string.Join(",", resolvedGroups.Select(g => g.GroupId))
                : null,
            ResolvedGroupNames = resolvedGroups.Count > 0
                ? string.Join(",", resolvedGroups.Select(g => g.GroupName))
                : null,
            MessageText = messageText, OriginalMessageId = originalMessageId,
            Status = FeedbackAdStatus.Pending, SubmittedAt = DateTime.UtcNow
        };
        var created = await feedbackRepository.AddAsync(feedback);
        logger.LogInformation("收到广告反馈 #{Id} 来自 {UserId}，归属 {Count} 个群: {Groups}",
            created.Id, reporterUserId, resolvedGroups.Count,
            resolvedGroups.Count > 0 ? string.Join(", ", resolvedGroups.Select(g => g.GroupName)) : "（无法识别来源）");
        return created;
    }

    /// <summary>审核通过，将反馈消息转为一条正则过滤规则</summary>
    /// <summary>
    /// 审核通过，将反馈消息转为正则规则。
    /// 若反馈反推出多个所属群（ResolvedGroupIds），则为每个群各创建一条 Group 作用域规则；
    /// 无所属群时则按调用方传入的 <paramref name="groupId"/> 创建（全局或指定群）。
    /// </summary>
    public async Task<List<RegexRule>> ApproveAndCreateRuleAsync(
        long feedbackId, string ruleName, string pattern,
        MatchAction action, long createdByUserId, long? groupId = null,
        long? singleGroupId = null)
    {
        var feedback = await feedbackRepository.GetByIdAsync(feedbackId)
            ?? throw new ArgumentException($"反馈 #{feedbackId} 不存在");

        if (!RegexEngine.IsValidPattern(pattern))
            throw new ArgumentException($"无效的正则: {pattern}");

        // 确定要创建规则的目标群列表：
        // - singleGroupId 有值（群级审核页调用）：只为该群建一条，绕过反推多群逻辑
        // - 否则：优先用反推出的多群，无则用调用方传入的单群
        List<long> targetGroupIds;
        if (singleGroupId.HasValue)
        {
            targetGroupIds = [singleGroupId.Value];
        }
        else
        {
            targetGroupIds = ParseIdList(feedback.ResolvedGroupIds);
            if (targetGroupIds.Count == 0 && groupId.HasValue)
                targetGroupIds.Add(groupId.Value);
        }

        var createdRules = new List<RegexRule>();
        if (targetGroupIds.Count == 0)
        {
            // 无任何目标群 → 全局规则
            createdRules.Add(await CreateRuleAsync(ruleName, pattern, action, createdByUserId, feedbackId, null));
        }
        else
        {
            foreach (var gid in targetGroupIds)
            {
                createdRules.Add(await CreateRuleAsync(ruleName, pattern, action, createdByUserId, feedbackId, gid));
            }
        }

        feedback.Status = FeedbackAdStatus.Approved;
        feedback.ConvertedRuleId = createdRules.First().Id;
        feedback.ProcessedAt = DateTime.UtcNow;
        feedback.ProcessedByUserId = createdByUserId;
        await feedbackRepository.UpdateAsync(feedback);

        logger.LogInformation("反馈 #{FeedbackId} → {Count} 条规则 (群: {Groups})",
            feedbackId, createdRules.Count,
            targetGroupIds.Count > 0 ? string.Join(", ", targetGroupIds) : "全局");

        // 规则创建后回溯删除该群历史匹配消息（48h 内）。回溯失败不影响规则已创建的事实。
        try
        {
            var totalDeleted = 0;
            foreach (var rule in createdRules)
                totalDeleted += await retroactiveCleanupService.RunAsync(rule);
            if (totalDeleted > 0)
                logger.LogInformation("反馈 #{FeedbackId} 回溯共删除 {Count} 条历史匹配消息", feedbackId, totalDeleted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "反馈 #{FeedbackId} 回溯删除失败", feedbackId);
        }

        return createdRules;
    }

    private async Task<RegexRule> CreateRuleAsync(
        string name, string pattern, MatchAction action, long createdByUserId, long feedbackId, long? groupId)
    {
        return await ruleRepository.AddAsync(new RegexRule
        {
            Name = name, Pattern = pattern,
            Scope = groupId.HasValue ? RuleScope.Group : RuleScope.Global,
            GroupId = groupId, Action = action,
            CreatedByUserId = createdByUserId,
            Description = $"来源: 广告反馈 #{feedbackId}"
        });
    }

    private static List<long> ParseIdList(string? csv) =>
        csv?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => long.TryParse(s, out var id) ? id : (long?)null)
            .Where(id => id.HasValue).Select(id => id!.Value).ToList()
            ?? new List<long>();

    /// <summary>忽略反馈</summary>
    public async Task IgnoreFeedbackAsync(long feedbackId, long processedByUserId, string? note = null)
    {
        var feedback = await feedbackRepository.GetByIdAsync(feedbackId);
        if (feedback == null) return;

        feedback.Status = FeedbackAdStatus.Ignored;
        feedback.ProcessedAt = DateTime.UtcNow;
        feedback.ProcessedByUserId = processedByUserId;
        feedback.ProcessNote = note;
        await feedbackRepository.UpdateAsync(feedback);
    }
}
