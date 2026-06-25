using Microsoft.EntityFrameworkCore;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Infrastructure.Data.Repositories;

/// <summary>管理员 Token 仓储</summary>
public class AdminTokenRepository(AppDbContext db) : IAdminTokenRepository
{
    /// <summary>按 Token 值查找未过期且未被使用的令牌</summary>
    public Task<AdminToken?> GetByTokenAsync(string token) =>
        db.AdminTokens.FirstOrDefaultAsync(t => t.Token == token && !t.IsUsed && t.ExpiresAt > DateTime.UtcNow);

    /// <summary>创建新 Token</summary>
    public async Task<AdminToken> CreateAsync(AdminToken adminToken) { db.AdminTokens.Add(adminToken); await db.SaveChangesAsync(); return adminToken; }

    /// <summary>标记 Token 为已使用</summary>
    public async Task InvalidateAsync(AdminToken adminToken) { adminToken.IsUsed = true; db.AdminTokens.Update(adminToken); await db.SaveChangesAsync(); }
}
