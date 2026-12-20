using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LiquidWidget.Services;

public sealed record UpdateAsset(string Name, string Url, long Size);

public sealed record UpdateInfo(string Tag, string Url, IReadOnlyList<UpdateAsset> Assets)
{
    /// <summary>安装包优先（MSI），其次便携版；按当前架构挑。</summary>
    public UpdateAsset? PickAsset(bool x64)
    {
        string arch = x64 ? "x64" : "arm64";
        UpdateAsset? fallback = null;
        foreach (var asset in Assets)
        {
            var name = asset.Name.ToLowerInvariant();
            if (!name.EndsWith(".msi") && !name.EndsWith(".exe")) continue;
            bool matchesArch = name.Contains(arch);
            if (name.EndsWith(".msi") && matchesArch) return asset;
            if (name.EndsWith(".exe") && matchesArch && fallback is null) fallback = asset;
            if (fallback is null) fallback = asset;
        }
        return fallback;
    }
}

/// <summary>GitHub Releases 更新：检查版本、下载资产、交给安装器或原地换包。</summary>
public sealed class UpdateService
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidWidget/" + Program.VersionText);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static bool IsNewer(string current, string latest)
    {
        var a = VersionInfo.Parse(current);
        var b = VersionInfo.Parse(latest);
        if (a is null || b is null) return false;
        for (int i = 0; i < 3; i++)
        {
            if (b.Value.Parts[i] > a.Value.Parts[i]) return true;
            if (b.Value.Parts[i] < a.Value.Parts[i]) return false;
        }

        // 数字相同：正式版比测试版新；都是测试版时按字符串比。
        if (a.Value.Pre.Length == 0) return false;
        if (b.Value.Pre.Length == 0) return true;
        return string.CompareOrdinal(b.Value.Pre, a.Value.Pre) > 0;
    }

    private readonly record struct VersionInfo(int[] Parts, string Pre)
    {
        public static VersionInfo? Parse(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            text = text.Trim().TrimStart('v', 'V');
            int dash = text.IndexOfAny(new[] { '-', '+' });
            string pre = "";
            if (dash > 0)
            {
                pre = text[(dash + 1)..];
                text = text[..dash];
            }

            var parts = text.Split('.');
            var result = new int[3];
            for (int i = 0; i < 3 && i < parts.Length; i++)
            {
                var digits = new string(Array.FindAll(parts[i].ToCharArray(), char.IsDigit));
                if (digits.Length == 0)
                {
                    // 形如 1.0.3beta1：数字之后再取后缀
                    int cut = 0;
                    while (cut < parts[i].Length && char.IsDigit(parts[i][cut])) cut++;
                    if (cut > 0) digits = parts[i][..cut];
                    if (pre.Length == 0 && cut < parts[i].Length) pre = parts[i][cut..];
                }
                if (!int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out result[i]))
                    return null;
            }
            return new VersionInfo(result, pre);
        }
    }

    public async Task<UpdateInfo?> GetLatestAsync()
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

            var assets = new List<UpdateAsset>();
            if (root.TryGetProperty("assets", out var array) && array.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in array.EnumerateArray())
                {
                    if (!asset.TryGetProperty("name", out var name) ||
                        !asset.TryGetProperty("browser_download_url", out var download)) continue;
                    long size = asset.TryGetProperty("size", out var sizeElement) ? sizeElement.GetInt64() : 0;
                    assets.Add(new UpdateAsset(name.GetString() ?? "", download.GetString() ?? "", size));
                }
            }

            return new UpdateInfo(tag.GetString() ?? "", url.GetString() ?? "", assets);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>下载到临时目录，返回本地路径。进度是 0–1。</summary>
    public async Task<string> DownloadAsync(UpdateAsset asset, IProgress<double>? progress = null, CancellationToken token = default)
    {
        Directory.CreateDirectory(UpdateFolder);
        string target = Path.Combine(UpdateFolder, SanitizeFileName(asset.Name));

        using var response = await Client.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        long total = response.Content.Headers.ContentLength ?? asset.Size;
        await using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        await using var destination = File.Create(target);

        var buffer = new byte[81920];
        long received = 0;
        while (true)
        {
            int read = await source.ReadAsync(buffer, token).ConfigureAwait(false);
            if (read <= 0) break;
            await destination.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
            received += read;
            if (total > 0) progress?.Report(Math.Clamp(received / (double)total, 0, 1));
        }
        return target;
    }

    /// <summary>下载完成后的收尾：MSI 直接交给 msiexec；便携版由一段批处理等进程退出后原地替换再重启。</summary>
    public static void LaunchInstaller(string path)
    {
        if (path.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
        {
            Process.Start(new ProcessStartInfo("msiexec.exe", "/i \"" + path + "\"")
            {
                UseShellExecute = true,
            });
            return;
        }

        string? current = Environment.ProcessPath;
        if (string.IsNullOrEmpty(current)) throw new InvalidOperationException("找不到当前程序路径。");

        string script = Path.Combine(Path.GetTempPath(), "LiquidWidget-update.cmd");
        string content = string.Join("\r\n",
            "@echo off",
            "timeout /t 1 /nobreak > nul",
            ":wait",
            "tasklist /fi \"imagename eq " + Path.GetFileName(current) + "\" | find /i \"" + Path.GetFileName(current) + "\" > nul",
            "if not errorlevel 1 (",
            "  timeout /t 1 /nobreak > nul",
            "  goto wait",
            ")",
            "copy /y \"" + path + "\" \"" + current + "\" > nul",
            "start \"\" \"" + current + "\"",
            "del \"%~f0\"");
        File.WriteAllText(script, content);

        Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + script + "\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        });
    }

    public static string UpdateFolder { get; } = Path.Combine(Path.GetTempPath(), "LiquidWidget-update");

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name;
    }
}