using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LiquidWidget.Services;

public sealed record Quote(string Label, string Value, double ChangePercent, string Unit);

/// <summary>
/// 汇率与加密行情：Frankfurter（ECB 汇率，免密钥）+ CoinGecko（加密，免密钥）。
/// 两个源各自独立失败，能拿到几个就显示几个。
/// </summary>
public sealed class FinanceService
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidWidget/" + Program.VersionText);
        return client;
    }

    public async Task<List<Quote>> FetchAsync(string baseCurrency, string targets, bool crypto, CancellationToken token, string? coins = null)
    {
        var quotes = new List<Quote>();
        string from = string.IsNullOrWhiteSpace(baseCurrency) ? "USD" : baseCurrency.Trim().ToUpperInvariant();
        var list = (targets ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (list.Length > 0)
        {
            try
            {
                string url = $"https://api.frankfurter.app/latest?from={from}&to={string.Join(',', list)}";
                using var response = await Client.GetAsync(url, token).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                    using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
                    if (document.RootElement.TryGetProperty("rates", out var rates))
                    {
                        foreach (var rate in rates.EnumerateObject())
                            quotes.Add(new Quote($"{from}/{rate.Name}", rate.Value.GetDouble().ToString("0.####", CultureInfo.InvariantCulture), 0, ""));
                    }
                }
            }
            catch
            {
                // 汇率源不可用时留空。
            }
        }

        if (crypto)
        {
            try
            {
                var ids = (coins ?? "bitcoin,ethereum").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (ids.Length == 0) ids = new[] { "bitcoin", "ethereum" };
                if (ids.Length > 8) ids = ids[..8];
                string url = "https://api.coingecko.com/api/v3/simple/price?ids=" + Uri.EscapeDataString(string.Join(',', ids)) +
                             "&vs_currencies=usd&include_24hr_change=true";
                using var response = await Client.GetAsync(url, token).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                    using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
                    foreach (var id in ids)
                    {
                        if (!document.RootElement.TryGetProperty(id, out var node)) continue;
                        if (!node.TryGetProperty("usd", out var price)) continue;
                        double change = node.TryGetProperty("usd_24h_change", out var ch) ? ch.GetDouble() : 0;
                        quotes.Add(new Quote(CoinSymbol(id), "$" + price.GetDouble().ToString("#,0.##", CultureInfo.InvariantCulture), change, "24h"));
                    }
                }
            }
            catch
            {
                // 加密源不可用时留空。
            }
        }

        return quotes;
    }

    private static string CoinSymbol(string id) => id.ToLowerInvariant() switch
    {
        "bitcoin" => "BTC",
        "ethereum" => "ETH",
        "solana" => "SOL",
        "dogecoin" => "DOGE",
        "ripple" => "XRP",
        "cardano" => "ADA",
        "binancecoin" => "BNB",
        "tron" => "TRX",
        _ => id.Length <= 6 ? id.ToUpperInvariant() : id[..6].ToUpperInvariant(),
    };
}
