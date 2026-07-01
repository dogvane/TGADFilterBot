namespace TGADFilterBot.Infrastructure.Options;

/// <summary>媒体下载配置（绑定 appsettings 的 MediaOptions 节或环境变量）。</summary>
public class MediaOptions
{
    /// <summary>是否启用群消息媒体自动下载（默认关闭，按需打开以免磁盘/流量暴增）。</summary>
    public bool EnableMediaDownload { get; set; } = false;

    /// <summary>媒体文件落地根目录（相对路径基于运行目录解析）。默认 data/media。</summary>
    public string MediaDownloadPath { get; set; } = "data/media";
}
