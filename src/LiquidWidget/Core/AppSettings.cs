using System;
using System.Collections.Generic;
using System.Globalization;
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
    WorldClock,
    Battery,
    Feed,
    Finance,
    Network,
    Timers,
    Focus,
}

/// <summary>卡片尺寸档：内容用 LayoutTransform 等比缩放，窗口尺寸同步变化。</summary>
public enum WidgetSize
{
    Small,
    Normal,
    Large,
}

public sealed class WidgetState
{
    public bool Enabled { get; set; }
    public double? X { get; set; }
    public double? Y { get; set; }
    public WidgetSize Size { get; set; } = WidgetSize.Normal;
    public bool Collapsed { get; set; }
    public string Monitor { get; set; } = "";
    public bool? EdgePeek { get; set; }

    public WidgetState Clone() => new()
    {
        Enabled = Enabled,
        X = X,
        Y = Y,
        Size = Size,
        Collapsed = Collapsed,
        Monitor = Monitor,
        EdgePeek = EdgePeek,
    };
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
    public string Sunrise { get; set; } = "";
    public string Sunset { get; set; } = "";
    public double[] HourTemperatures { get; set; } = Array.Empty<double>();
    public int[] HourCodes { get; set; } = Array.Empty<int>();
    public string[] HourTimes { get; set; } = Array.Empty<string>();
    public double[] HourPrecip { get; set; } = Array.Empty<double>();
}

/// <summary>
/// 全部用户设置。存在 %AppData%\Liquid Widget\settings.json，
/// 属于个人数据，不进发布目录。
/// </summary>
public sealed class AppSettings
{
    public int Schema { get; set; } = 2;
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
    public double CornerRadius { get; set; } = 28;
    /// <summary>玻璃内侧投影。卡片默认 0（>0 会在边沿出现暗圈），只在想要更"厚"时开一点。</summary>
    public double GlassShadow { get; set; }
    public bool WallpaperTint { get; set; }
    public bool AdaptiveGlass { get; set; } = true;
    /// <summary>默认开启硬件加速（WPF 走 D3D 渲染管线）；关掉为软件渲染，需重启生效。</summary>
    public bool HardwareAcceleration { get; set; } = true;
    public bool ThemeFollow { get; set; }
    public List<MaterialPreset> Presets { get; set; } = new();
    public string ActivePreset { get; set; } = "";

    // 行为
    public bool Topmost { get; set; }
    public bool ExcludeFromCapture { get; set; } = true;
    public bool RunAtStartup { get; set; }
    public bool ShowSeconds { get; set; }
    public bool ClockProgress { get; set; } = true;
    public bool SnapEnabled { get; set; } = true;
    public bool EdgePeekEnabled { get; set; }
    public bool ClickThrough { get; set; }
    public bool NotifyEnabled { get; set; } = true;
    public bool HotkeyEnabled { get; set; } = true;
    public bool PerCardHotkeys { get; set; } = true;
    public bool AutoHideFullscreen { get; set; } = true;

    // 组件
    public Dictionary<string, WidgetState> Widgets { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // 天气
    public string City { get; set; } = "";
    public string[] Cities { get; set; } = Array.Empty<string>();
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public WeatherSnapshot? Weather { get; set; }
    public bool WeatherHourly { get; set; } = true;

    // 便签
    public string Notes { get; set; } = "";
    public List<NoteTab> NotesTabs { get; set; } = new();
    public int NotesActive { get; set; }

    // 快捷启动（绝对路径，个人数据，只在本地设置里）
    public string[] LauncherItems { get; set; } = Array.Empty<string>();
    public bool LauncherSearch { get; set; } = true;

    // 待办
    public List<TodoItem> Todos { get; set; } = new();
    public List<TodoItem> TodoArchive { get; set; } = new();

    // 剪贴板（个人数据，只写本地设置，可关掉持久化）
    public List<ClipItem> ClipboardItems { get; set; } = new();
    public bool ClipboardPersist { get; set; } = true;
    public int ClipboardMax { get; set; } = 40;

    // 日历
    public string CalendarIcsPath { get; set; } = "";
    public bool CalendarLunar { get; set; } = true;

    // 系统监控
    public bool SystemProcesses { get; set; } = true;
    public bool SystemCores { get; set; }

    // 音量
    public bool VolumeApps { get; set; } = true;

    // 番茄钟
    public int PomodoroFocus { get; set; } = 25;
    public int PomodoroBreak { get; set; } = 5;
    public bool PomodoroAutoStart { get; set; } = true;
    public PomodoroState Pomodoro { get; set; } = new();
    public List<FocusDay> FocusDays { get; set; } = new();

    // 布局方案
    public string ActiveLayout { get; set; } = "";
    public List<LayoutProfile> Layouts { get; set; } = new();

    // 新卡片
    public string[] WorldClockZones { get; set; } = { "GMT Standard Time", "Eastern Standard Time", "Tokyo Standard Time" };
    public bool BatteryTime { get; set; } = true;
    public string FeedKind { get; set; } = "HN";
    public string FeedUrl { get; set; } = "";
    public int FeedCount { get; set; } = 5;
    public string FinanceBase { get; set; } = "USD";
    public bool FinanceCrypto { get; set; } = true;
    public string FinanceTargets { get; set; } = "CNY,EUR,JPY";
    public string ProbeHost { get; set; } = "223.5.5.5";
    public int ProbeSeconds { get; set; } = 30;
    public List<TimerTask> Timers { get; set; } = new();
    public int TimerDefaultMinutes { get; set; } = 10;

    // 更新
    public bool AutoCheckUpdate { get; set; } = true;
    public string SkippedVersion { get; set; } = "";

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
        WidgetId.WorldClock => "worldclock",
        WidgetId.Battery => "battery",
        WidgetId.Feed => "feed",
        WidgetId.Finance => "finance",
        WidgetId.Network => "network",
        WidgetId.Timers => "timers",
        WidgetId.Focus => "focus",
        _ => "clock",
    };

    /// <summary>首次启动默认显示哪些卡片：新增的都不默认占版面。</summary>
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
        CornerRadius = Math.Clamp(CornerRadius, 12, 40);
        GlassShadow = Math.Clamp(GlassShadow, 0, 0.25);
        if (string.IsNullOrWhiteSpace(Tint)) Tint = "Neutral";
        Presets ??= new List<MaterialPreset>();
        if (Presets.Count > 24) Presets.RemoveRange(24, Presets.Count - 24);

        Notes ??= "";
        NotesTabs ??= new List<NoteTab>();
        if (NotesTabs.Count == 0 && !string.IsNullOrWhiteSpace(Notes))
            NotesTabs.Add(new NoteTab { Title = "默认", Text = Notes });
        if (NotesTabs.Count == 0) NotesTabs.Add(new NoteTab { Title = "便签", Text = "" });
        if (NotesTabs.Count > 8) NotesTabs.RemoveRange(8, NotesTabs.Count - 8);
        NotesActive = Math.Clamp(NotesActive, 0, NotesTabs.Count - 1);

        LauncherItems ??= Array.Empty<string>();
        if (LauncherItems.Length > 6) LauncherItems = LauncherItems[..6];

        Cities ??= Array.Empty<string>();
        if (Cities.Length == 0 && !string.IsNullOrWhiteSpace(City)) Cities = new[] { City };
        if (Cities.Length > 8) Cities = Cities[..8];
        City ??= "";

        Todos ??= new List<TodoItem>();
        if (Todos.Count > 200) Todos.RemoveRange(200, Todos.Count - 200);
        TodoArchive ??= new List<TodoItem>();
        if (TodoArchive.Count > 200) TodoArchive.RemoveRange(200, TodoArchive.Count - 200);

        ClipboardItems ??= new List<ClipItem>();
        if (ClipboardItems.Count > 200) ClipboardItems.RemoveRange(200, ClipboardItems.Count - 200);
        ClipboardMax = Math.Clamp(ClipboardMax, 5, 100);

        PomodoroFocus = Math.Clamp(PomodoroFocus, 5, 90);
        PomodoroBreak = Math.Clamp(PomodoroBreak, 1, 30);
        Pomodoro ??= new PomodoroState();
        FocusDays ??= new List<FocusDay>();
        if (FocusDays.Count > 90) FocusDays.RemoveRange(90, FocusDays.Count - 90);

        Layouts ??= new List<LayoutProfile>();
        if (Layouts.Count > 12) Layouts.RemoveRange(12, Layouts.Count - 12);

        WorldClockZones ??= Array.Empty<string>();
        if (WorldClockZones.Length == 0)
            WorldClockZones = new[] { "GMT Standard Time", "Eastern Standard Time", "Tokyo Standard Time" };
        if (WorldClockZones.Length > 4) WorldClockZones = WorldClockZones[..4];

        if (string.IsNullOrWhiteSpace(FeedKind)) FeedKind = "HN";
        FeedCount = Math.Clamp(FeedCount, 3, 8);
        FinanceBase ??= "USD";
        FinanceTargets ??= "CNY,EUR,JPY";
        ProbeHost ??= "223.5.5.5";
        ProbeSeconds = Math.Clamp(ProbeSeconds, 5, 300);
        Timers ??= new List<TimerTask>();
        if (Timers.Count > 6) Timers.RemoveRange(6, Timers.Count - 6);
        TimerDefaultMinutes = Math.Clamp(TimerDefaultMinutes, 1, 120);

        SkippedVersion ??= "";
    }
}

public sealed class TodoItem
{
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    public string Due { get; set; } = "";
    public int Priority { get; set; }
    public string Repeat { get; set; } = "None";

    public TodoItem Clone() => new() { Text = Text, Done = Done, Due = Due, Priority = Priority, Repeat = Repeat };
}

public sealed class NoteTab
{
    public string Title { get; set; } = "便签";
    public string Text { get; set; } = "";
}

public sealed class ClipItem
{
    public string Text { get; set; } = "";
    public string Kind { get; set; } = "text";
    public string Image { get; set; } = "";
    public bool Pinned { get; set; }
    public string At { get; set; } = "";
}

public sealed class TimerTask
{
    public string Label { get; set; } = "";
    public int Seconds { get; set; } = 600;
    public double Remaining { get; set; } = 600;
    public bool Running { get; set; }
    public string EndsAt { get; set; } = "";

    public DateTime EndTime() =>
        DateTime.TryParse(EndsAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var end)
            ? end
            : DateTime.Now;
}

public sealed class PomodoroState
{
    public bool Running { get; set; }
    public bool IsBreak { get; set; }
    public double Remaining { get; set; } = 1500;
    public string EndsAt { get; set; } = "";
    public int CompletedToday { get; set; }
    public string Day { get; set; } = "";
}

public sealed class FocusDay
{
    public string Day { get; set; } = "";
    public int Minutes { get; set; }
    public int Sessions { get; set; }
}

public sealed class MaterialPreset
{
    public string Name { get; set; } = "";
    public double Blur { get; set; } = 0.5;
    public double Refraction { get; set; } = 26;
    public double Edge { get; set; } = 22;
    public double Highlight { get; set; } = 0.62;
    public double Dispersion { get; set; } = 0.3;
    public double Transparency { get; set; } = 0.95;
    public string Tint { get; set; } = "Neutral";
}

/// <summary>一套桌面布局：哪些卡片、在哪、多大。</summary>
public sealed class LayoutProfile
{
    public string Name { get; set; } = "";
    public List<LayoutEntry> Widgets { get; set; } = new();
}

public sealed class LayoutEntry
{
    public string Key { get; set; } = "";
    public bool Enabled { get; set; }
    public double? X { get; set; }
    public double? Y { get; set; }
    public WidgetSize Size { get; set; } = WidgetSize.Normal;
}
