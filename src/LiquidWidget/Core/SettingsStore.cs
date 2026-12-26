using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Threading;

namespace LiquidWidget.Core;

/// <summary>设置的读写：%AppData%\LiquidWidget\settings.json，原子替换，失败不覆盖旧文件。</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
    };

    private readonly DispatcherTimer _debounce;
    private bool _pending;

    public SettingsStore()
    {
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            if (!_pending) return;
            _pending = false;
            SaveNow();
        };
    }

    public static string FolderPath { get; } = ResolveFolderPath();

    public static string FilePath { get; } = Path.Combine(FolderPath, "settings.json");

    /// <summary>测试/并行验收可用 LIQUIDWIDGET_SETTINGS_DIR 指定独立配置目录，不触碰用户的 settings.json。</summary>
    private static string ResolveFolderPath()
    {
        try
        {
            var overridden = Environment.GetEnvironmentVariable("LIQUIDWIDGET_SETTINGS_DIR");
            if (!string.IsNullOrWhiteSpace(overridden)) return Path.GetFullPath(overridden);
        }
        catch { /* 环境变量无效时回退到用户配置目录 */ }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Liquid Widget");
    }

    public AppSettings Settings { get; private set; } = new();

    public event EventHandler? Saved;

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                Settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            }
        }
        catch
        {
            // 损坏的配置不阻塞启动：备份后回到默认值。
            TryBackup();
            Settings = new AppSettings();
        }

        Settings.EnsureDefaults();
        return Settings;
    }

    private static void TryBackup()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            Directory.CreateDirectory(FolderPath);
            File.Move(FilePath, FilePath + ".bad", true);
        }
        catch
        {
            // 备份失败也无所谓，继续用默认值。
        }
    }

    /// <summary>标记有改动，700ms 后合并写盘（拖动窗口时不会每像素写一次）。</summary>
    public void SaveSoon()
    {
        _pending = true;
        _debounce.Stop();
        _debounce.Start();
    }

    public void Flush()
    {
        _debounce.Stop();
        if (!_pending) return;
        _pending = false;
        SaveNow();
    }

    public void SaveNow()
    {
        try
        {
            Directory.CreateDirectory(FolderPath);
            Settings.Version = Program.VersionText;
            var json = JsonSerializer.Serialize(Settings, JsonOptions);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, FilePath, true);
            Saved?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            // 磁盘权限/占用问题：保留内存中的设置，不丢用户当前会话。
        }
    }
}
