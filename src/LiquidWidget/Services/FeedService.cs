using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace LiquidWidget.Services;

public sealed record FeedItem(string Title, string Meta, string Url);

/// <summary>
/// 热榜数据：Hacker News / V2EX / GitHub 各用一条公开接口，另外支持自定义 RSS。
/// 全部只读，失败时返回空列表，卡片显示上一次结果。
/// </summary>
public sealed class FeedService
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidWidget/" + Program.VersionText);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return client;
    }

    public async Task<List<FeedItem>> FetchAsync(string kind, string customUrl, int count, CancellationToken token)
    {
        try
        {
            return kind switch
            {
                "V2EX" => await V2exAsync(count, token).ConfigureAwait(false),
                "GitHub" => await GitHubAsync(count, token).ConfigureAwait(false),
                "RSS" => await RssAsync(customUrl, count, token).ConfigureAwait(false),
                _ => await HackerNewsAsync(count, token).ConfigureAwait(false),
            };
        }
        catch
        {
            return new List<FeedItem>();
        }
    }

    private static async Task<List<FeedItem>> HackerNewsAsync(int count, CancellationToken token)
    {
        var url = $"https://hn.algolia.com/api/v1/search?tags=front_page&hitsPerPage={Math.Clamp(count, 3, 10)}";
        using var response = await Client.GetAsync(url, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return new List<FeedItem>();
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);

        var items = new List<FeedItem>();
        if (!document.RootElement.TryGetProperty("hits", out var hits)) return items;
        foreach (var hit in hits.EnumerateArray())
        {
            string title = hit.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
            if (title.Length == 0) continue;
            string link = hit.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
            if (link.Length == 0 && hit.TryGetProperty("objectID", out var id))
                link = "https://news.ycombinator.com/item?id=" + id.GetString();
            int points = hit.TryGetProperty("points", out var p) ? p.GetInt32() : 0;
            int comments = hit.TryGetProperty("num_comments", out var c) ? c.GetInt32() : 0;
            items.Add(new FeedItem(title, $"{points} 分 · {comments} 评论", link));
        }
        return items;
    }

    private static async Task<List<FeedItem>> V2exAsync(int count, CancellationToken token)
    {
        using var response = await Client.GetAsync("https://www.v2ex.com/api/topics/hot.json", token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return new List<FeedItem>();
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);

        var items = new List<FeedItem>();
        foreach (var topic in document.RootElement.EnumerateArray())
        {
            if (items.Count >= count) break;
            string title = topic.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
            string url = topic.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
            int replies = topic.TryGetProperty("replies", out var r) ? r.GetInt32() : 0;
            if (title.Length == 0) continue;
            items.Add(new FeedItem(title, $"{replies} 回复", url));
        }
        return items;
    }

    private static async Task<List<FeedItem>> GitHubAsync(int count, CancellationToken token)
    {
        string since = DateTime.Today.AddDays(-14).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var url = $"https://api.github.com/search/repositories?q=created:>{since}&sort=stars&order=desc&per_page={Math.Clamp(count, 3, 10)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await Client.SendAsync(request, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return new List<FeedItem>();
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);

        var items = new List<FeedItem>();
        if (!document.RootElement.TryGetProperty("items", out var repos)) return items;
        foreach (var repo in repos.EnumerateArray())
        {
            string name = repo.TryGetProperty("full_name", out var n) ? n.GetString() ?? "" : "";
            int stars = repo.TryGetProperty("stargazers_count", out var s) ? s.GetInt32() : 0;
            string url2 = repo.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "";
            string desc = repo.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "";
            if (name.Length == 0) continue;
            items.Add(new FeedItem(name, $"★ {stars}" + (desc.Length > 0 ? " · " + desc : ""), url2));
        }
        return items;
    }

    private static async Task<List<FeedItem>> RssAsync(string url, int count, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(url)) return new List<FeedItem>();
        string xml = await Client.GetStringAsync(url, token).ConfigureAwait(false);
        var document = XDocument.Parse(xml);

        var items = new List<FeedItem>();
        foreach (var item in document.Descendants().Where(e => e.Name.LocalName == "item").Take(count))
        {
            string title = item.Elements().FirstOrDefault(e => e.Name.LocalName == "title")?.Value?.Trim() ?? "";
            string link = item.Elements().FirstOrDefault(e => e.Name.LocalName == "link")?.Value?.Trim() ?? "";
            string date = item.Elements().FirstOrDefault(e => e.Name.LocalName == "pubDate")?.Value ?? "";
            if (title.Length == 0) continue;
            items.Add(new FeedItem(title, date.Length > 16 ? date[..16] : date, link));
        }

        if (items.Count > 0) return items;

        // Atom
        foreach (var entry in document.Descendants().Where(e => e.Name.LocalName == "entry").Take(count))
        {
            string title = entry.Elements().FirstOrDefault(e => e.Name.LocalName == "title")?.Value?.Trim() ?? "";
            string link = entry.Elements().FirstOrDefault(e => e.Name.LocalName == "link")?.Attribute("href")?.Value ?? "";
            if (title.Length == 0) continue;
            items.Add(new FeedItem(title, "Atom", link));
        }
        return items;
    }
}