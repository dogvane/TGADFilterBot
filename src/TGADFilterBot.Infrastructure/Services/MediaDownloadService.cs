using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Types;
using TGADFilterBot.Infrastructure.Options;

namespace TGADFilterBot.Infrastructure.Services;

/// <summary>
/// 群消息媒体文件下载服务：把消息里携带的图片/视频/文件等下载到本地，
/// 供后续 OCR/视觉识别或人工审核。下载失败不影响主流程（过滤/删除）。
/// </summary>
public class MediaDownloadService(
    ITelegramBotClient botClient,
    IOptions<MediaOptions> mediaOptions,
    ILogger<MediaDownloadService> logger)
{
    /// <summary>下载消息中携带的全部媒体文件，返回已落地文件的本地完整路径列表。</summary>
    public async Task<List<string>> DownloadMediaAsync(Message message, long groupId, CancellationToken ct = default)
    {
        var savedPaths = new List<string>();
        var media = EnumerateMedia(message).ToList();
        if (media.Count == 0) return savedPaths;

        var baseDir = ResolveBaseDirectory();
        var groupDir = Path.Combine(baseDir, groupId.ToString());
        Directory.CreateDirectory(groupDir);

        for (var i = 0; i < media.Count; i++)
        {
            var (fileId, ext) = media[i];
            // 命名：{messageId}_{序号}.{ext}；同一条消息内多个媒体（如多图相册）靠序号区分
            var fileName = media.Count == 1
                ? $"{message.MessageId}{ext}"
                : $"{message.MessageId}_{i + 1}{ext}";
            var destPath = Path.Combine(groupDir, fileName);

            try
            {
                // GetInfoAndDownloadFile 把字节写入给定流并返回文件信息（含原始 FilePath）
                using var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
                await botClient.GetInfoAndDownloadFile(fileId, fs, ct);
                savedPaths.Add(destPath);
            }
            catch (Exception ex)
            {
                // 单个文件失败（如 >20MB 超限、网络）跳过，不中断其余下载；清理半成品文件
                try { if (File.Exists(destPath)) File.Delete(destPath); } catch { /* 忽略清理失败 */ }
                logger.LogWarning(ex,
                    "下载媒体失败 Group={GroupId} MsgId={MessageId} FileId={FileId}",
                    groupId, message.MessageId, fileId);
            }
        }

        return savedPaths;
    }

    /// <summary>枚举消息中所有可下载媒体（FileId + 推断扩展名）。无文件的消息返回空。</summary>
    private static IEnumerable<(string FileId, string Ext)> EnumerateMedia(Message message)
    {
        // 图片：取分辨率最高那张（数组按尺寸升序，最后一张最大）
        if (message.Photo is { Length: > 0 } photos)
            yield return (photos[^1].FileId, ".jpg");

        if (message.Video is { } video)
            yield return (video.FileId, ExtFromFileName(video.FileName) ?? ".mp4");

        if (message.Animation is { } animation)
            yield return (animation.FileId, ExtFromFileName(animation.FileName) ?? ".mp4");

        if (message.Document is { } document)
            yield return (document.FileId, ExtFromFileName(document.FileName) ?? ".bin");

        if (message.Audio is { } audio)
            yield return (audio.FileId, ExtFromFileName(audio.FileName) ?? ".mp3");

        if (message.Voice is { } voice)
            yield return (voice.FileId, ".ogg");

        if (message.VideoNote is { } videoNote)
            yield return (videoNote.FileId, ".mp4");

        if (message.Sticker is { } sticker)
            yield return (sticker.FileId, sticker.IsVideo ? ".webm" : sticker.IsAnimated ? ".tgs" : ".webp");

        // 注：Photo 数组取最大张而非全部尺寸，避免重复下载同一张图的不同缩略图。
    }

    /// <summary>从原始文件名提取扩展名（如 "a.jpg" → ".jpg"）；无扩展名返回 null。</summary>
    private static string? ExtFromFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        var ext = Path.GetExtension(fileName);
        return string.IsNullOrEmpty(ext) ? null : ext.ToLowerInvariant();
    }

    /// <summary>解析媒体根目录：绝对路径直接用，相对路径基于 AppContext.BaseDirectory 解析，保证部署行为可预测。</summary>
    private string ResolveBaseDirectory()
    {
        var configured = mediaOptions.Value.MediaDownloadPath;
        return Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(AppContext.BaseDirectory, configured);
    }
}
