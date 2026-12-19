using System;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace LiquidWidget.Services;

/// <summary>GitHub Releases 更新检查：只比较版本号，不自动下载。</summary>
public sealed class UpdateService
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidWidget/" + Program.VersionText);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static bool IsNewer(string current, string latest)
    {
        var a = VersionParts(current);
        var b = VersionParts(latest);
        if (a is null || b is null) return false;
        for (int i = 0; i < 3; i++)
        {
            if (b[i] > a[i]) return true;
            if (b[i] < a[i]) return false;
        }
        return false;
    }

    private static int[]? VersionParts(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim().TrimStart('v', 'V');
        int dash = text.IndexOf('-');
        if (dash > 0) text = text[..dash];
        var parts = text.Split('.');
        var result = new int[3];
        for (int i = 0; i < 3; i++)
        {
            if (i >= parts.Length) break;
            if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out result[i]))
                return null;
        }
        return result;
    }

    public async Task<(string Tag, string Url)?> GetLatestAsync()
    {
        try
        {
            using var response = await Client.GetAsync(
                "https://api.github.com/repos/JudeKwong/LiquidWidget/releases/latest").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            await using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);
            var root = document.RootElement;
            if (!root.TryGetProperty("tag_name", out var tag) || !root.TryGetProperty("html_url", out var url)) return null;
            return (tag.GetString() ?? "", url.GetString() ?? "");
        }
        catch
        {
            return null;
        }
    }
}