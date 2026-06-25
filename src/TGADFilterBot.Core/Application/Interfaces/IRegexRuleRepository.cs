using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Core.Application.Interfaces;

/// <summary>正则过滤规则的持久化仓储。</summary>
public interface IRegexRuleRepository
{
    /// <summary>按主键获取规则，不存在返回 null。</summary>
    Task<RegexRule?> GetByIdAsync(long id);

    /// <summary>获取所有全局规则（Scope=Global）。</summary>
    Task<IEnumerable<RegexRule>> GetAllGlobalRulesAsync();

    /// <summary>获取指定群组的群组级规则（Scope=Group 且 GroupId 匹配）。</summary>
    Task<IEnumerable<RegexRule>> GetGroupRulesAsync(long groupId);

    /// <summary>获取所有已启用（IsEnabled）的规则，供匹配引擎遍历。</summary>
    Task<IEnumerable<RegexRule>> GetAllEnabledRulesAsync();

    /// <summary>新增一条规则，返回带主键的实体。</summary>
    Task<RegexRule> AddAsync(RegexRule rule);

    /// <summary>更新已有规则。</summary>
    Task UpdateAsync(RegexRule rule);

    /// <summary>删除规则。</summary>
    Task DeleteAsync(RegexRule rule);
}
