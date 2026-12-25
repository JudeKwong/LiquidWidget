using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LiquidWidget.Core;

namespace LiquidWidget.Services;

/// <summary>一键诊断包：环境、渲染后端、进程占用、错误日志与脱敏后的设置。</summary>
public static class DiagnosticsPack
{
    private static readonly string[] SecretProperties =
    {
        "Notes", "LauncherItems", "LauncherRecent", "Todos", "TodoArchive", "ClipboardItems",
        "City", "Cities", "Latitude", "Longitude", "Weather", "CalendarIcsPath", "CalendarSources",
        "MeetingIcsUrl", "FeedUrl", "PomodoroTask", "Countdowns", "Habits", "SavedAppVolumes",
        "ProbeHost", "DownloadsFolder", "FinanceAlert", "NotesTabs",
    };

    public static string Create(string path, AppSettings settings)
    {
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        if (File.Exists(path)) File.Delete(path);

        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        Write(zip, "info.txt", EnvironmentReport(settings));
        Write(zip, "settings.sanitized.json", SanitizedSettings(settings));
        Write(zip, "error.log.tail.txt", Tail(Path.Combine(SettingsStore.FolderPath, "error.log"), 200));

        var ui = Path.Combine(Path.GetTempPath(), "LiquidWidget-diag-" + Guid.NewGuid().ToString("N"));
        try
        {
            var uiText = Diagnostics.UiDump.WriteAll(ui);
            if (File.Exists(uiText)) Write(zip, "ui-tree.txt", File.ReadAllText(uiText));
        }
        catch
        {
            // 界面树导出失败不影响诊断包。
        }
        finally
        {
            try { if (Directory.Exists(ui)) Directory.Delete(ui, true); } catch { }
        }
        return path;
    }

    public static string DefaultPath() =>
        Path.Combine(Path.GetTempPath(), $"LiquidWidget-diag-{DateTime.Now:yyyyMMdd-HHmmss}.zip");

    private static string EnvironmentReport(AppSettings settings)
    {
        var report = new StringBuilder();
        var process = Process.GetCurrentProcess();
        report.AppendLine("Liquid Widget " + Program.VersionText);
        report.AppendLine("OS: " + Environment.OSVersion);
        report.AppendLine("64bit OS: " + Environment.Is64BitOperatingSystem + " / process: " + Environment.Is64BitProcess);
        report.AppendLine("GPU: " + GpuInfo.Describe());
        report.AppendLine("Hardware accel setting: " + settings.HardwareAcceleration + " · active=" + GpuInfo.Active);
        report.AppendLine("Remote session: " + Native.IsRemoteSession);
        report.AppendLine("Power profile: " + Services.PowerDirector.Reason);
        report.AppendLine("Working set MB: " + (process.WorkingSet64 / 1024.0 / 1024.0).ToString("0.0"));
        report.AppendLine("Private MB: " + (process.PrivateMemorySize64 / 1024.0 / 1024.0).ToString("0.0"));
        report.AppendLine("Handles: " + process.HandleCount + " · Threads: " + process.Threads.Count);
        report.AppendLine("Uptime: " + (DateTime.Now - process.StartTime).ToString(@"d\.hh\:mm\:ss"));
        report.AppendLine("DPI primary: " + Native.DpiScaleAt(new System.Windows.Point(1, 1)));
        foreach (var monitor in Native.Monitors())
            report.AppendLine($"Monitor {monitor.Device} primary={monitor.Primary} bounds={monitor.Bounds} work={monitor.Work}");
        report.AppendLine("Windows: " + System.Windows.Application.Current?.Windows.Count);
        return report.ToString();
    }

    private static string SanitizedSettings(AppSettings settings)
    {
        try
        {
            var node = JsonNode.Parse(JsonSerializer.Serialize(settings)) as JsonObject;
            if (node is null) return "{}";
            foreach (var property in SecretProperties)
            {
                if (!node.ContainsKey(property)) continue;
                var value = node[property];
                if (value is JsonArray array)
                {
                    for (int i = 0; i < array.Count; i++) array[i] = "***";
                }
                else
                {
                    node[property] = "***";
                }
            }
            return node.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }
        catch
        {
            return "{\"note\":\"sanitize failed\"}";
        }
    }

    private static string Tail(string path, int maxLines)
    {
        try
        {
            if (!File.Exists(path)) return "(no error.log)";
            var lines = File.ReadAllLines(path);
            int start = Math.Max(0, lines.Length - maxLines);
            return string.Join(Environment.NewLine, lines[start..]);
        }
        catch
        {
            return "(unreadable)";
        }
    }

    private static void Write(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }
}