using Microsoft.EntityFrameworkCore;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Infrastructure.Data.Repositories;

/// <summary>过滤规则仓储</summary>
public class RegexRuleRepository(AppDbContext db) : IRegexRuleRepository
{
    public Task<RegexRule?> GetByIdAsync(long id) => db.RegexRules.FirstOrDefaultAsync(x => x.Id == id);

    /// <summary>获取所有全局规则</summary>
    public Task<IEnumerable<RegexRule>> GetAllGlobalRulesAsync() =>
        Task.FromResult(db.RegexRules.Where(x => x.Scope == Core.Domain.Enums.RuleScope.Global).AsEnumerable());

    /// <summary>获取指定群组的独立规则</summary>
    public Task<IEnumerable<RegexRule>> GetGroupRulesAsync(long groupId) =>
        Task.FromResult(db.RegexRules.Where(x => x.GroupId == groupId).AsEnumerable());

    /// <summary>获取所有已启用的规则（含全局和群组级）</summary>
    public Task<IEnumerable<RegexRule>> GetAllEnabledRulesAsync() =>
        Task.FromResult(db.RegexRules.Where(x => x.IsEnabled).AsEnumerable());

    public async Task<RegexRule> AddAsync(RegexRule rule) { db.RegexRules.Add(rule); await db.SaveChangesAsync(); return rule; }

    public async Task UpdateAsync(RegexRule rule) { rule.UpdatedAt = DateTime.UtcNow; db.RegexRules.Update(rule); await db.SaveChangesAsync(); }

    public async Task DeleteAsync(RegexRule rule) { db.RegexRules.Remove(rule); await db.SaveChangesAsync(); }
}
