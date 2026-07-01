using Microsoft.EntityFrameworkCore;
using TGADFilterBot.Core.Domain.Entities;

namespace TGADFilterBot.Infrastructure.Data;

/// <summary>EF Core 数据库上下文，管理所有实体映射和表结构</summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<RegexRule> RegexRules => Set<RegexRule>();
    public DbSet<AdLog> AdLogs => Set<AdLog>();
    public DbSet<GroupSetting> GroupSettings => Set<GroupSetting>();
    public DbSet<FeedbackAd> FeedbackAds => Set<FeedbackAd>();
    public DbSet<AdminToken> AdminTokens => Set<AdminToken>();
    public DbSet<MessageCounter> MessageCounters => Set<MessageCounter>();
    public DbSet<MessageLog> MessageLogs => Set<MessageLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // 过滤规则表
        builder.Entity<RegexRule>(e =>
        {
            e.ToTable("RegexRules");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Pattern).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Scope).HasConversion<int>();
            e.Property(x => x.Action).HasConversion<int>();
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => x.Scope);
            e.HasIndex(x => x.IsEnabled);
        });

        // 过滤日志表
        builder.Entity<AdLog>(e =>
        {
            e.ToTable("AdLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.GroupName).HasMaxLength(200);
            e.Property(x => x.SenderUsername).HasMaxLength(100);
            e.Property(x => x.SenderFullName).HasMaxLength(200);
            e.Property(x => x.OriginalText).HasMaxLength(4000);
            e.Property(x => x.MatchedRuleName).HasMaxLength(200);
            e.Property(x => x.MatchedPattern).HasMaxLength(2000);
            e.Property(x => x.Result).HasConversion<int>();
            e.HasIndex(x => x.GroupId);
            e.HasIndex(x => x.OccurredAt);
        });

        // 群组设置表
        builder.Entity<GroupSetting>(e =>
        {
            e.ToTable("GroupSettings");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.GroupId).IsUnique();
            e.Property(x => x.GroupName).HasMaxLength(200).IsRequired();
            e.Property(x => x.GroupType).HasMaxLength(50);
            e.Property(x => x.WhitelistUserIds).HasMaxLength(2000);
        });

        // 广告反馈表
        builder.Entity<FeedbackAd>(e =>
        {
            e.ToTable("FeedbackAds");
            e.HasKey(x => x.Id);
            e.Property(x => x.ReporterUsername).HasMaxLength(100);
            e.Property(x => x.SourceGroupName).HasMaxLength(200);
            e.Property(x => x.ResolvedGroupIds).HasMaxLength(500);
            e.Property(x => x.ResolvedGroupNames).HasMaxLength(1000);
            e.Property(x => x.MessageText).HasMaxLength(4000).IsRequired();
            e.Property(x => x.Status).HasConversion<int>();
            e.Property(x => x.ProcessNote).HasMaxLength(500);
            e.HasIndex(x => x.Status);
        });

        // 管理员 Token 表
        builder.Entity<AdminToken>(e =>
        {
            e.ToTable("AdminTokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.Token).HasMaxLength(128).IsRequired();
            e.Property(x => x.DisplayName).HasMaxLength(200);
            e.Property(x => x.ScopeGroupName).HasMaxLength(200);
            e.HasIndex(x => x.Token).IsUnique();
        });

        // 消息计数器表（按 群组+日期 唯一）
        builder.Entity<MessageCounter>(e =>
        {
            e.ToTable("MessageCounters");
            e.HasKey(x => x.Id);
            e.Property(x => x.Date);
            e.HasIndex(x => new { x.GroupId, x.Date }).IsUnique();
        });

        // 群组消息日志表（留存历史消息，供规则创建后回溯删除）
        builder.Entity<MessageLog>(e =>
        {
            e.ToTable("MessageLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.OriginalText).HasMaxLength(4096).IsRequired();
            e.Property(x => x.SenderUsername).HasMaxLength(100);
            e.HasIndex(x => x.GroupId);
            e.HasIndex(x => new { x.GroupId, x.MessageId });
            e.HasIndex(x => x.ReceivedAt);
        });
    }
}
