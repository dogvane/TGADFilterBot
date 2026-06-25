using System.Text.RegularExpressions;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Core.Application.Services;

/// <summary>正则匹配引擎 - 遍历全局和群组规则，命中即返回</summary>
public class RegexEngine(IRegexRuleRepository ruleRepository)
{
    /// <summary>对消息文本执行匹配，返回第一条命中的规则</summary>
    public async Task<RegexRule?> MatchAsync(string text, long groupId)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        foreach (var rule in await ruleRepository.GetAllEnabledRulesAsync())
        {
            // 群组规则只匹配对应群组
            if (rule.Scope == Domain.Enums.RuleScope.Group && rule.GroupId != groupId) continue;

            try
            {
                if (Regex.IsMatch(text, rule.Pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline))
                    return rule;
            }
            catch (RegexParseException) { /* 跳过无效正则 */ }
        }
        return null;
    }

    /// <summary>验证正则表达式是否合法</summary>
    public static bool IsValidPattern(string pattern)
    {
        try { _ = new Regex(pattern); return true; }
        catch (RegexParseException) { return false; }
    }
}
