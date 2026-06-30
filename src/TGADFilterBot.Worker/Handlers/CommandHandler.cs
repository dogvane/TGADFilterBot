using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;
using Telegram.Bot.Types;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Application.Services;
using TGADFilterBot.Core.Domain.Entities;
using TGADFilterBot.Core.Domain.Enums;

namespace TGADFilterBot.Worker.Handlers;

/// <summary>
/// Telegram 斜杠命令处理器（/addregex、/delregex、/listregex、/stats、/approve、/dashboard、/start）。
/// 每条命令在自己创建的 DI 作用域内解析仓储/服务。
/// </summary>
public class CommandHandler
{
    private readonly IServiceProvider _serviceProvider;

    /// <summary>创建 CommandHandler。</summary>
    public CommandHandler(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    /// <summary>解析并执行一条斜杠命令；任意异常都会以错误消息回复给用户。</summary>
    public async Task HandleCommandAsync(ITelegramBotClient botClient, Message message, string text)
    {
        var chatId = message.Chat.Id;
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var command = parts[0].ToLowerInvariant();
        var args = parts.Skip(1).ToArray();

        try
        {
            using var scope = _serviceProvider.CreateScope();

            switch (command)
            {
                case "/addregex":
                    await HandleAddRegex(scope, botClient, chatId, args);
                    break;
                case "/delregex":
                    await HandleDelRegex(scope, botClient, chatId, args);
                    break;
                case "/listregex":
                    await HandleListRegex(scope, botClient, chatId);
                    break;
                case "/stats":
                    await HandleStats(scope, botClient, chatId);
                    break;
                case "/approve":
                    await HandleApprove(scope, botClient, chatId, args, message.From?.Id ?? 0);
                    break;
                case "/dashboard":
                    await HandleDashboard(scope, botClient, message);
                    break;
                case "/start":
                    await botClient.SendMessage(chatId,
                        "👋 欢迎使用 TGADFilterBot!\n\n" +
                        "可用命令：\n" +
                        "/addregex <名称> <正则> - 添加过滤规则\n" +
                        "/delregex <id> - 删除规则\n" +
                        "/listregex - 查看规则列表\n" +
                        "/stats - 查看过滤统计\n" +
                        "/approve <反馈ID> <规则名> <正则> - 审核广告反馈\n" +
                        "/dashboard - 获取 Web 审核后台链接");
                    break;
                default:
                    await botClient.SendMessage(chatId, $"未知命令: {command}，发送 /start 查看帮助。");
                    break;
            }
        }
        catch (Exception ex)
        {
            await botClient.SendMessage(chatId, $"❌ 命令执行错误: {ex.Message}");
        }
    }

    private async Task HandleAddRegex(IServiceScope scope, ITelegramBotClient bot, long chatId, string[] args)
    {
        if (args.Length < 2)
        {
            await bot.SendMessage(chatId, "用法: /addregex <规则名称> <正则表达式>");
            return;
        }

        var name = args[0];
        var pattern = string.Join(' ', args.Skip(1));

        if (!RegexEngine.IsValidPattern(pattern))
        {
            await bot.SendMessage(chatId, "❌ 无效的正则表达式");
            return;
        }

        var repo = scope.ServiceProvider.GetRequiredService<IRegexRuleRepository>();
        var rule = new Core.Domain.Entities.RegexRule
        {
            Name = name,
            Pattern = pattern,
            Scope = RuleScope.Global,
            Action = MatchAction.Delete,
            CreatedByUserId = 0,
            IsEnabled = true
        };

        await repo.AddAsync(rule);
        await bot.SendMessage(chatId, $"✅ 规则已添加 (ID: {rule.Id})");
    }

    private async Task HandleDelRegex(IServiceScope scope, ITelegramBotClient bot, long chatId, string[] args)
    {
        if (args.Length < 1 || !long.TryParse(args[0], out var id))
        {
            await bot.SendMessage(chatId, "用法: /delregex <规则ID>");
            return;
        }

        var repo = scope.ServiceProvider.GetRequiredService<IRegexRuleRepository>();
        var rule = await repo.GetByIdAsync(id);
        if (rule == null)
        {
            await bot.SendMessage(chatId, $"❌ 规则 #{id} 不存在");
            return;
        }

        await repo.DeleteAsync(rule);
        await bot.SendMessage(chatId, $"✅ 规则 #{id} 已删除");
    }

    private async Task HandleListRegex(IServiceScope scope, ITelegramBotClient bot, long chatId)
    {
        var repo = scope.ServiceProvider.GetRequiredService<IRegexRuleRepository>();
        var rules = await repo.GetAllEnabledRulesAsync();
        var ruleList = rules.ToList();

        if (ruleList.Count == 0)
        {
            await bot.SendMessage(chatId, "📭 当前没有生效的规则");
            return;
        }

        var msg = $"📋 当前规则 ({ruleList.Count} 条):\n\n";
        foreach (var r in ruleList)
        {
            msg += $"#{r.Id} [{r.Name}]\n" +
                   $"  正则: `{TruncatePattern(r.Pattern)}`\n" +
                   (r.Scope == RuleScope.Global ? "  范围: 全局\n" : $"  范围: 群组 {r.GroupId}\n") +
                   $"  动作: {r.Action}\n\n";
        }

        await bot.SendMessage(chatId, msg);
    }

    private async Task HandleStats(IServiceScope scope, ITelegramBotClient bot, long chatId)
    {
        var statsService = scope.ServiceProvider.GetRequiredService<StatisticsService>();
        var stats = await statsService.GetDashboardStatsAsync();

        var msg = $"📊 过滤统计\n\n" +
                  $"今日删除: {stats.TotalDeletedToday}\n" +
                  $"活跃规则: {stats.TotalRules}\n" +
                  $"监控群组: {stats.ActiveGroups}\n" +
                  $"待审核反馈: {stats.PendingFeedbackCount}\n\n" +
                  $"近 7 天趋势:\n";

        foreach (var d in stats.DailyStats)
        {
            msg += $"  {d.Date:MM-dd}: {d.TotalDeleted} 次\n";
        }

        await bot.SendMessage(chatId, msg);
    }

    private async Task HandleApprove(IServiceScope scope, ITelegramBotClient bot, long chatId, string[] args, long adminUserId)
    {
        if (args.Length < 3 || !long.TryParse(args[0], out var feedbackId))
        {
            await bot.SendMessage(chatId, "用法: /approve <反馈ID> <规则名称> <正则表达式>");
            return;
        }

        var feedbackService = scope.ServiceProvider.GetRequiredService<FeedbackService>();
        // 命令在私聊中执行；若反馈反推出多个所属群则为各群分别建规则，否则建全局规则
        var rules = await feedbackService.ApproveAndCreateRuleAsync(
            feedbackId, args[1], string.Join(' ', args.Skip(2)),
            MatchAction.Delete, adminUserId, groupId: null);

        await bot.SendMessage(chatId, $"✅ 反馈 #{feedbackId} 已审核通过，已创建 {rules.Count} 条规则（首条 #{rules[0].Id}）");
    }

    private async Task HandleDashboard(IServiceScope scope, ITelegramBotClient bot, Message message)
    {
        var chatId = message.Chat.Id;
        var config = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<BotOptions>>().Value;
        var baseUrl = config.WebBaseUrl ?? "http://localhost:5000";

        var tokenRepo = scope.ServiceProvider.GetRequiredService<IAdminTokenRepository>();

        // 生成随机 Token（32 字节 hex = 64 字符）
        var tokenBytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToHexString(tokenBytes).ToLowerInvariant();

        var adminToken = new AdminToken
        {
            Token = token,
            AdminUserId = message.From?.Id ?? 0,
            DisplayName = message.From?.Username ?? $"User{chatId}",
            ExpiresAt = DateTime.UtcNow.AddHours(24),
            CreatedAt = DateTime.UtcNow
        };

        await tokenRepo.CreateAsync(adminToken);

        var link = $"{baseUrl.TrimEnd('/')}/review?token={token}";
        await bot.SendMessage(chatId,
            $"🔗 您的审核后台链接已生成（24 小时内有效）：\n\n{link}\n\n" +
            "在该页面中您可以：\n" +
            "• 查看待审核的广告反馈\n" +
            "• 审核通过并一键生成过滤规则\n" +
            "• 忽略垃圾反馈");
    }

    private static string TruncatePattern(string pattern, int maxLen = 60)
    {
        return pattern.Length > maxLen ? pattern[..maxLen] + "..." : pattern;
    }
}
