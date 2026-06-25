using Microsoft.EntityFrameworkCore;
using Telegram.Bot;
using TGADFilterBot.Core.Application.Interfaces;
using TGADFilterBot.Core.Application.Services;
using TGADFilterBot.Infrastructure.Data;
using TGADFilterBot.Infrastructure.Data.Repositories;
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

// ─── Telegram Bot ───
builder.Services.AddSingleton<ITelegramBotClient>(new TelegramBotClient(botToken));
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

// ─── 服务 ───
builder.Services.AddScoped<ITelegramService, TelegramBotService>();
builder.Services.AddScoped<RegexEngine>();
builder.Services.AddScoped<MessageProcessingService>();
builder.Services.AddScoped<FeedbackService>();
builder.Services.AddScoped<StatisticsService>();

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

// ─── 自动迁移 ───
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

app.Run();
