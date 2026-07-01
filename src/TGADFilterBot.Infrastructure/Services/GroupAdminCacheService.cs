using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Telegram.Bot.Exceptions;
using TGADFilterBot.Core.Application.Interfaces;

namespace TGADFilterBot.Infrastructure.Services;

/// <summary>
/// 群管理员缓存服务：后台定时刷新各监控群的管理员列表到内存，
/// 查询时若某群缓存超过 <see cref="RefreshHours"/> 小时未刷新则实时补查一次。
/// </summary>
public class GroupAdminCacheService : BackgroundService, IGroupAdminCacheService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<GroupAdminCacheService> _logger;

    /// <summary>缓存刷新间隔（小时）。超过此时长的群在查询时实时补查。</summary>
    private const int RefreshHours = 6;

    /// <summary>后台定时全量刷新的间隔。</summary>
    private static readonly TimeSpan FullRefreshInterval = TimeSpan.FromHours(RefreshHours);

    /// <summary>群 → (管理员Id列表, 上次刷新时间)。</summary>
    private readonly ConcurrentDictionary<long, (List<long> AdminIds, DateTime RefreshedAt, string GroupName)> _cache = new();

    public GroupAdminCacheService(IServiceProvider serviceProvider, ILogger<GroupAdminCacheService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <summary>
    /// 返回指定用户作为管理员的全部监控群。
    /// 以数据库活跃群列表为权威来源（而非仅内存缓存），确保运行中新记录的群也能被反推覆盖：
    /// 缓存命中且未过期则直接用；缺失或过期则实时补查一次管理员列表。
    /// </summary>
    public async Task<IReadOnlyList<(long GroupId, string GroupName)>> GetGroupsForUserAsync(long userId)
    {
        // 取数据库当前全部活跃群，避免遗漏「启动后才入库」的新群
        List<(long GroupId, string GroupName)> activeGroups;
        using (var scope = _serviceProvider.CreateScope())
        {
            var groupRepo = scope.ServiceProvider.GetRequiredService<IGroupSettingRepository>();
            activeGroups = (await groupRepo.GetAllActiveAsync())
                .Select(g => (g.GroupId, g.GroupName))
                .ToList();
        }

        var result = new List<(long, string)>();
        foreach (var (groupId, groupName) in activeGroups)
        {
            // 缓存缺失或过期则实时补查一次
            if (!_cache.TryGetValue(groupId, out var entry) ||
                DateTime.UtcNow - entry.RefreshedAt > TimeSpan.FromHours(RefreshHours))
            {
                await RefreshGroupAsync(groupId, groupName);
            }

            if (_cache.TryGetValue(groupId, out var current) && current.AdminIds.Contains(userId))
            {
                result.Add((groupId, current.GroupName));
            }
        }
        return result;
    }

    /// <summary>后台循环：定时全量刷新所有监控群的管理员列表。</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("群管理员缓存服务已启动，刷新间隔 {Hours} 小时", RefreshHours);
        // 启动后稍等片刻，避免与 Bot 长轮询启动抢资源
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RefreshAllAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "群管理员缓存全量刷新失败");
            }
            await Task.Delay(FullRefreshInterval, stoppingToken);
        }
    }

    /// <summary>全量刷新所有活跃监控群的管理员列表。</summary>
    private async Task RefreshAllAsync()
    {
        using var scope = _serviceProvider.CreateScope();
        var telegramService = scope.ServiceProvider.GetRequiredService<ITelegramService>();
        var groupRepo = scope.ServiceProvider.GetRequiredService<IGroupSettingRepository>();

        var groups = await groupRepo.GetAllActiveAsync();
        foreach (var g in groups)
        {
            await RefreshGroupAsync(g.GroupId, g.GroupName, telegramService);
        }
        _logger.LogDebug("群管理员缓存全量刷新完成，共 {Count} 个群", groups.Count());
    }

    /// <summary>刷新单个群的管理员列表。可在后台循环或实时补查时调用。</summary>
    /// <param name="isRetry">内部防死循环：已用迁移后的新 ID 重试过则不再递归。</param>
    private async Task RefreshGroupAsync(long groupId, string groupName, ITelegramService? telegramService = null, bool isRetry = false)
    {
        telegramService ??= CreateScopedTelegramService();
        try
        {
            var adminIds = (await telegramService.GetChatAdministratorsAsync(groupId)).ToList();
            _cache[groupId] = (adminIds, DateTime.UtcNow, groupName);
            _logger.LogDebug("已刷新群 [{Group}] 管理员列表，共 {Count} 人", groupName, adminIds.Count);
        }
        catch (ApiRequestException ex) when (!isRetry
            && ex.ErrorCode == 400
            && ex.Parameters?.MigrateToChatId is long newGroupId
            && newGroupId != groupId)
        {
            // 该普通群已升级为超级群：迁移 DB 记录到新 ID，清旧缓存条目，用新 ID 重试一次
            _logger.LogInformation(
                "群 [{Group}] 已升级为超级群，迁移 GroupId {OldId} → {NewId}", groupName, groupId, newGroupId);

            using var scope = _serviceProvider.CreateScope();
            var groupRepo = scope.ServiceProvider.GetRequiredService<IGroupSettingRepository>();
            var groupType = groupId.ToString().StartsWith("-100", StringComparison.Ordinal) ? "supergroup" : "group";
            await groupRepo.MigrateGroupIdAsync(groupId, newGroupId, groupName, groupType);

            _cache.TryRemove(groupId, out _);
            await RefreshGroupAsync(newGroupId, groupName, telegramService, isRetry: true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Bot 可能已不在该群，或无权获取管理员列表——保留旧缓存，记录警告即可
            _logger.LogWarning(ex, "刷新群 [{Group} ({GroupId})] 管理员列表失败", groupName, groupId);
        }
    }

    private ITelegramService CreateScopedTelegramService()
    {
        var scope = _serviceProvider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ITelegramService>();
    }
}
