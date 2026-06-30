using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;
using TGADFilterBot.Core.Application.Interfaces;

namespace TGADFilterBot.Infrastructure.Services;

/// <summary>Telegram Bot API 封装</summary>
public class TelegramBotService(ITelegramBotClient botClient, ILogger<TelegramBotService> logger) : ITelegramService
{
    /// <inheritdoc/>
    public async Task<Message> SendTextMessageAsync(long chatId, string text) => await botClient.SendMessage(chatId, text);

    /// <inheritdoc/>
    public async Task DeleteMessageAsync(long chatId, int messageId) => await botClient.DeleteMessage(chatId, messageId);

    /// <inheritdoc/>
    public async Task RestrictUserAsync(long chatId, long userId, int untilMinutes)
    {
        await botClient.RestrictChatMember(chatId, userId, new ChatPermissions { CanSendMessages = false }, false, DateTime.UtcNow.AddMinutes(untilMinutes));
        logger.LogInformation("已禁言用户 {UserId} 在群组 {ChatId}，时长 {Minutes} 分钟", userId, chatId, untilMinutes);
    }

    /// <inheritdoc/>
    public async Task<User> GetMeAsync() => await botClient.GetMe();

    /// <inheritdoc/>
    public async Task<IReadOnlyList<long>> GetChatAdministratorsAsync(long chatId)
    {
        var admins = await botClient.GetChatAdministrators(chatId);
        return admins.Select(a => a.User.Id).ToList();
    }
}
