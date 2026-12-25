using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace LiquidWidget.Services;

/// <summary>在线歌词：lyrics.ovh 免费接口，按「歌手 + 歌名」取纯文本歌词（无时间轴）。</summary>
public sealed class LyricsService
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(8) };

    public async Task<string?> FetchAsync(string artist, string title)
    {
        title = (title ?? "").Trim();
        if (title.Length == 0) return null;
        artist = (artist ?? "").Trim();
        try
        {
            string url = $"https://api.lyrics.ovh/v1/{Uri.EscapeDataString(artist)}/{Uri.EscapeDataString(title)}";
            string json = await Client.GetStringAsync(url).ConfigureAwait(false);
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("lyrics", out var lyrics))
                return lyrics.GetString();
        }
        catch
        {
            // 没有收录、超时或网络不可用。
        }
        return null;
    }
}