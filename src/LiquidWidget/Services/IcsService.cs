using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace LiquidWidget.Services;

public sealed record IcsEvent(DateTime Start, string Title, bool AllDay)
{
    public string When()
    {
        if (AllDay) return $"{Start:M月d日} 全天";
        if (Start.Date == DateTime.Today) return "今天 " + Start.ToString("HH:mm", CultureInfo.InvariantCulture);
        return Start.ToString("M月d日 HH:mm", CultureInfo.InvariantCulture);
    }
}

/// <summary>
/// 只读的 ICS 日程：从本地 .ics 文件里取 VEVENT 的 DTSTART 与 SUMMARY，列出最近的几条。
/// 不处理 RRULE 展开，重复日程只显示第一次；够日历卡片当"接下来"用。
/// </summary>
public static class IcsService
{
    public static List<IcsEvent> Upcoming(string path, int count = 4)
    {
        var result = new List<IcsEvent>();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return result;
        try
        {
            return Parse(File.ReadAllLines(path), count);
        }
        catch
        {
            return result;
        }
    }

    public static List<IcsEvent> UpcomingFromText(string text, int count = 4)
    {
        try
        {
            return Parse(text.Split('\n'), count);
        }
        catch
        {
            return new List<IcsEvent>();
        }
    }

    private static readonly System.Net.Http.HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };

    /// <summary>支持本地路径或 http(s) 地址的多个来源，合并后按时间排序。</summary>
    public static async System.Threading.Tasks.Task<List<IcsEvent>> FetchAllAsync(
        IEnumerable<string> sources, int count = 4, System.Threading.CancellationToken token = default)
    {
        var all = new List<IcsEvent>();
        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source)) continue;
            try
            {
                if (source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    var text = await Client.GetStringAsync(source, token).ConfigureAwait(false);
                    all.AddRange(UpcomingFromText(text, count));
                }
                else if (File.Exists(source))
                {
                    all.AddRange(Upcoming(source, count));
                }
            }
            catch
            {
                // 单个来源失败不影响其它来源。
            }
        }
        return all.OrderBy(e => e.Start).Take(count).ToList();
    }

    private static List<IcsEvent> Parse(IEnumerable<string> rawLines, int count)
    {
        var result = new List<IcsEvent>();
        var lines = Unfold(rawLines.ToArray());
        string title = "";
        bool inEvent = false;
        bool allDay = false;
        DateTime? start = null;

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd('\r');
            if (line.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                inEvent = true;
                title = "";
                start = null;
                allDay = false;
                continue;
            }

            if (line.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                if (inEvent && start is { } when && when.Date >= DateTime.Today.AddDays(-1) && when < DateTime.Today.AddDays(120))
                    result.Add(new IcsEvent(when, string.IsNullOrWhiteSpace(title) ? "（无标题）" : title, allDay));
                inEvent = false;
                continue;
            }

            if (!inEvent) continue;

            if (line.StartsWith("DTSTART", StringComparison.OrdinalIgnoreCase))
            {
                allDay = line.StartsWith("DTSTART;VALUE=DATE", StringComparison.OrdinalIgnoreCase);
                start = ParseDate(line);
            }
            else if (line.StartsWith("SUMMARY", StringComparison.OrdinalIgnoreCase))
            {
                int colon = line.IndexOf(':');
                if (colon > 0) title = Unescape(line[(colon + 1)..]);
            }
        }

        return result.OrderBy(e => e.Start).Take(count).ToList();
    }

    private static List<string> Unfold(string[] lines)
    {
        var result = new List<string>(lines.Length);
        foreach (var line in lines)
        {
            if (line.StartsWith(' ') && result.Count > 0) result[^1] += line[1..];
            else if (line.StartsWith('\t') && result.Count > 0) result[^1] += line[1..];
            else result.Add(line);
        }
        return result;
    }

    private static DateTime? ParseDate(string line)
    {
        int colon = line.IndexOf(':');
        if (colon < 0 || colon + 1 >= line.Length) return null;
        string value = line[(colon + 1)..].Trim();

        if (value.Length == 8 && DateTime.TryParseExact(value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;

        if (value.Length >= 15 && DateTime.TryParseExact(value[..15], "yyyyMMddTHHmmss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var utc))
            return value.EndsWith('Z') ? utc.ToLocalTime() : utc;

        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var loose))
            return loose;

        return null;
    }

    private static string Unescape(string text) => text
        .Replace("\\,", ",")
        .Replace("\\;", ";")
        .Replace("\\n", " ")
        .Replace("\\N", " ")
        .Replace("\\\\", "\\");
}
