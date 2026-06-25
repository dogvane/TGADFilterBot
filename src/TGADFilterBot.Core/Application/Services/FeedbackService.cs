using Microsoft.Extensions.Logging;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;
using TGADFilterBot.Core.Domain.Enums;

namespace TGADFilterBot.Core.Application.Services;

/// <summary>广告反馈处理服务: 接收反馈 → 审核通过转规则 / 忽略</summary>
public class FeedbackService(
    IFeedbackAdRepository feedbackRepository,
    IRegexRuleRepository ruleRepository,
    ILogger<FeedbackService> logger)
{
    /// <summary>接收用户转发来的广告消息，存入待审核池</summary>
    public async Task<FeedbackAd> ReceiveFeedbackAsync(
        long reporterUserId, string? reporterUsername,
        string messageText, long? sourceGroupId, string? sourceGroupName,
        int? originalMessageId)
    {
        var feedback = new FeedbackAd
        {
            ReporterUserId = reporterUserId, ReporterUsername = reporterUsername,
            SourceGroupId = sourceGroupId, SourceGroupName = sourceGroupName,
            MessageText = messageText, OriginalMessageId = originalMessageId,
            Status = FeedbackAdStatus.Pending, SubmittedAt = DateTime.UtcNow
        };
        var created = await feedbackRepository.AddAsync(feedback);
        logger.LogInformation("收到广告反馈 #{Id} 来自 {UserId}", created.Id, reporterUserId);
        return created;
    }

    /// <summary>审核通过，将反馈消息转为一条正则过滤规则</summary>
    public async Task<RegexRule> ApproveAndCreateRuleAsync(
        long feedbackId, string ruleName, string pattern,
        MatchAction action, long createdByUserId, long? groupId = null)
    {
        var feedback = await feedbackRepository.GetByIdAsync(feedbackId)
            ?? throw new ArgumentException($"反馈 #{feedbackId} 不存在");

        if (!RegexEngine.IsValidPattern(pattern))
            throw new ArgumentException($"无效的正则: {pattern}");

        var rule = await ruleRepository.AddAsync(new RegexRule
        {
            Name = ruleName, Pattern = pattern,
            Scope = groupId.HasValue ? RuleScope.Group : RuleScope.Global,
            GroupId = groupId, Action = action,
            CreatedByUserId = createdByUserId,
            Description = $"来源: 广告反馈 #{feedbackId}"
        });

        feedback.Status = FeedbackAdStatus.Approved;
        feedback.ConvertedRuleId = rule.Id;
        feedback.ProcessedAt = DateTime.UtcNow;
        feedback.ProcessedByUserId = createdByUserId;
        await feedbackRepository.UpdateAsync(feedback);

        logger.LogInformation("反馈 #{FeedbackId} → 规则 #{RuleId}", feedbackId, rule.Id);
        return rule;
    }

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
