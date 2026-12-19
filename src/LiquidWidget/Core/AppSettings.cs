using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace LiquidWidget.Core;

public enum WidgetId
{
    Clock,
    System,
    Weather,
    Notes,
    Calendar,
    Pomodoro,
    Launcher,
    Media,
    Volume,
    Todo,
    Clipboard,
}

public sealed class WidgetState
{
    public bool Enabled { get; set; }
    public double? X { get; set; }
    public double? Y { get; set; }

    public WidgetState Clone() => new() { Enabled = Enabled, X = X, Y = Y };
}

public sealed class WeatherSnapshot
{
    public string Label { get; set; } = "";
    public double Temperature { get; set; }
    public double Apparent { get; set; }
    public double High { get; set; }
    public double Low { get; set; }
    public double Humidity { get; set; }
    public double Wind { get; set; }
    public int Code { get; set; }
    public bool IsDay { get; set; } = true;
    public int Aqi { get; set; }
    public string AqiLabel { get; set; } = "";
    public double PrecipProbability { get; set; }
    public double UvIndex { get; set; }
    public string UpdatedAt { get; set; } = "";
    public double[] HourTemperatures { get; set; } = Array.Empty<double>();
    public int[] HourCodes { get; set; } = Array.Empty<int>();
    public string[] HourTimes { get; set; } = Array.Empty<string>();
}

/// <summary>
/// 全部用户设置。存在 %AppData%\LiquidWidget\settings.json，
/// 属于个人数据，不进发布目录。
/// </summary>
public sealed class AppSettings
{
    public int Schema { get; set; } = 1;
    public string Version { get; set; } = Program.VersionText;
    public bool FirstRun { get; set; } = true;

    // 外观
    // 默认外观：晶莹通透（第 3 套搭配）
    public int Style { get; set; } = 3;
    public bool Custom { get; set; }
    public double Transparency { get; set; } = 0.95;
    public double Blur { get; set; } = 0.50;
    public double Refraction { get; set; } = 26;
    public double Edge { get; set; } = 22;
    public double Dispersion { get; set; } = 0.30;
    public double Highlight { get; set; } = 0.62;
    public string Tint { get; set; } = "Neutral";

    // 行为
    public bool Topmost { get; set; }
    public bool ExcludeFromCapture { get; set; } = true;
    public bool RunAtStartup { get; set; }
    public bool ShowSeconds { get; set; }

    // 组件
    public Dictionary<string, WidgetState> Widgets { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // 天气
    public string City { get; set; } = "";
    public string[] Cities { get; set; } = Array.Empty<string>();
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public WeatherSnapshot? Weather { get; set; }

    // 便签
    public string Notes { get; set; } = "";

    // 快捷启动（绝对路径，个人数据，只在本地设置里）
    public string[] LauncherItems { get; set; } = Array.Empty<string>();

    // 待办
    public List<TodoItem> Todos { get; set; } = new();

    // 全局快捷键：Ctrl+Alt+L 显示/隐藏全部卡片
    public bool HotkeyEnabled { get; set; } = true;
    public bool AutoHideFullscreen { get; set; } = true;
    public bool ThemeFollow { get; set; }

    // 番茄钟
    public int PomodoroFocus { get; set; } = 25;
    public int PomodoroBreak { get; set; } = 5;
    public bool PomodoroAutoStart { get; set; } = true;

    public WidgetState State(WidgetId id)
    {
        var key = Key(id);
        if (!Widgets.TryGetValue(key, out var state))
        {
            state = new WidgetState();
            Widgets[key] = state;
        }
        return state;
    }

    public static string Key(WidgetId id) => id switch
    {
        WidgetId.Clock => "clock",
        WidgetId.System => "system",
        WidgetId.Weather => "weather",
        WidgetId.Notes => "notes",
        WidgetId.Calendar => "calendar",
        WidgetId.Pomodoro => "pomodoro",
        WidgetId.Launcher => "launcher",
        WidgetId.Media => "media",
        WidgetId.Volume => "volume",
        WidgetId.Todo => "todo",
        WidgetId.Clipboard => "clipboard",
        _ => "clock",
    };

    /// <summary>首次启动默认显示哪些卡片：新增的番茄钟与快捷启动默认不占版面。</summary>
    public static readonly WidgetId[] DefaultEnabled =
    {
        WidgetId.Clock, WidgetId.System, WidgetId.Weather, WidgetId.Notes, WidgetId.Calendar,
    };

    public void EnsureDefaults()
    {
        Widgets ??= new Dictionary<string, WidgetState>(StringComparer.OrdinalIgnoreCase);
        if (FirstRun)
        {
            foreach (WidgetId id in DefaultEnabled)
                State(id).Enabled = true;
        }
        Style = Math.Clamp(Style, 1, 3);
        Transparency = Math.Clamp(Transparency, 0, 1);
        Blur = Math.Clamp(Blur, 0, 1);
        Refraction = Math.Clamp(Refraction, 0, 80);
        Edge = Math.Clamp(Edge, 1, 80);
        Dispersion = Math.Clamp(Dispersion, 0, 1);
        Highlight = Math.Clamp(Highlight, 0, 1.5);
        if (string.IsNullOrWhiteSpace(Tint)) Tint = "Neutral";
        Notes ??= "";
        LauncherItems ??= Array.Empty<string>();
        if (LauncherItems.Length > 6) LauncherItems = LauncherItems[..6];
        Cities ??= Array.Empty<string>();
        if (Cities.Length == 0 && !string.IsNullOrWhiteSpace(City)) Cities = new[] { City };
        if (Cities.Length > 8) Cities = Cities[..8];
        City ??= "";
        Todos ??= new List<TodoItem>();
        if (Todos.Count > 200) Todos.RemoveRange(200, Todos.Count - 200);
        PomodoroFocus = Math.Clamp(PomodoroFocus, 5, 90);
        PomodoroBreak = Math.Clamp(PomodoroBreak, 1, 30);
    }
}

public sealed class TodoItem
{
    public string Text { get; set; } = "";
    public bool Done { get; set; }
}
