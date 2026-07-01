using Microsoft.EntityFrameworkCore;
using System.Net;
using Telegram.Bot;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Application.Services;
using TGADFilterBot.Infrastructure.Data;
using TGADFilterBot.Infrastructure.Data.Repositories;
using TGADFilterBot.Infrastructure.Options;
using TGADFilterBot.Infrastructure.Services;
using TGADFilterBot.Worker;

// 入口点：装配单进程双角色宿主 —— 同时承载 Telegram Bot 长轮询（BotWorker）与 Blazor Server Web 后台。
// 两者共享同一个 Kestrel 实例、DI 容器和 SQLite 数据库。
var builder = WebApplication.CreateBuilder(args);

// ─── 配置 ───
var botToken = builder.Configuration["BotToken"]
    ?? builder.Configuration.GetSection("BotOptions")["BotToken"]
    ?? Environment.GetEnvironmentVariable("BOT_TOKEN")
    ?? throw new InvalidOperationException("BotToken is not configured");

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=TGADFilterBot.db";

builder.Services.Configure<BotOptions>(builder.Configuration.GetSection("BotOptions"));
builder.Services.Configure<MediaOptions>(builder.Configuration.GetSection("MediaOptions"));

// ─── Telegram Bot ───
// 若配置了 BotOptions:ProxyUrl，则让 HttpClient 走该代理（用于无法直连 api.telegram.org 的环境）。
var logger = LoggerFactory.Create(b => b.AddConsole()).CreateLogger<Program>();
var proxyUrl = builder.Configuration.GetSection("BotOptions")["ProxyUrl"];
HttpClient? proxyHttpClient = null;
if (!string.IsNullOrWhiteSpace(proxyUrl))
{
    proxyHttpClient = new HttpClient(new HttpClientHandler
    {
        Proxy = new WebProxy(proxyUrl) { BypassProxyOnLocal = false },
        UseProxy = true
    });
    logger.LogInformation("Telegram Bot 已启用代理: {ProxyUrl}", proxyUrl);
}
else
{
    logger.LogInformation("Telegram Bot 未配置代理，将直连 api.telegram.org");
}
builder.Services.AddSingleton<ITelegramBotClient>(_ =>
    new TelegramBotClient(botToken, proxyHttpClient));
builder.Services.AddHostedService<BotWorker>();

// ─── EF Core + SQLite ───
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));

// ─── 仓储 ───
builder.Services.AddScoped<IRegexRuleRepository, RegexRuleRepository>();
builder.Services.AddScoped<IAdLogRepository, AdLogRepository>();
builder.Services.AddScoped<IGroupSettingRepository, GroupSettingRepository>();
builder.Services.AddScoped<IFeedbackAdRepository, FeedbackAdRepository>();
builder.Services.AddScoped<IAdminTokenRepository, AdminTokenRepository>();
builder.Services.AddScoped<IMessageCounterRepository, MessageCounterRepository>();
builder.Services.AddScoped<IMessageLogRepository, MessageLogRepository>();

// ─── 服务 ───
builder.Services.AddScoped<ITelegramService, TelegramBotService>();
builder.Services.AddScoped<MediaDownloadService>();
builder.Services.AddScoped<RegexEngine>();
builder.Services.AddScoped<MessageProcessingService>();
builder.Services.AddScoped<FeedbackService>();
builder.Services.AddScoped<RetroactiveCleanupService>();
builder.Services.AddScoped<StatisticsService>();

// 群管理员缓存：后台定时刷新 + 查询时按需补查。接口与 HostedService 共享同一单例实例。
builder.Services.AddSingleton<GroupAdminCacheService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<GroupAdminCacheService>());
builder.Services.AddSingleton<IGroupAdminCacheService>(sp => sp.GetRequiredService<GroupAdminCacheService>());

// ─── Blazor Server ───
builder.Services.AddRazorPages();
builder.Services.AddServerSideBlazor();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.MapBlazorHub();
app.MapFallbackToPage("/_Host");

// ─── 自动建表 ───
// 项目尚未生成 EF Core 迁移文件，改用 EnsureCreatedAsync 根据实体模型直接建库建表。
// 注意：EnsureCreatedAsync 与 MigrateAsync 不可混用；后续如需 schema 变更管理，应改回迁移方式。
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.Run();
