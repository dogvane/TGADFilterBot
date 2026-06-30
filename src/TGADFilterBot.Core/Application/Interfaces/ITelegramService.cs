using Telegram.Bot.Types;

namespace TGADFilterBot.Core.Application.Interfaces;

/// <summary>
/// Telegram 客户端抽象接口，便于测试与解耦
/// </summary>
public interface ITelegramService
{
    /// <summary>向指定会话发送一条文本消息。</summary>
    Task<Message> SendTextMessageAsync(long chatId, string text);

    /// <summary>删除指定会话中的某条消息。</summary>
    Task DeleteMessageAsync(long chatId, int messageId);

    /// <summary>在指定会话中禁言某用户，持续 <paramref name="untilMinutes"/> 分钟。</summary>
    Task RestrictUserAsync(long chatId, long userId, int untilMinutes);

    /// <summary>获取当前 Bot 的账户信息。</summary>
    Task<User> GetMeAsync();

    /// <summary>获取指定群组的全部管理员的 UserId。</summary>
    Task<IReadOnlyList<long>> GetChatAdministratorsAsync(long chatId);
}
