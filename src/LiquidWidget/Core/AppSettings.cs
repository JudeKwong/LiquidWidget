using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
    Countdown,
    Habit,
    Downloads,
    Screenshot,
    Meeting,
    QuickToggles,
    Notifications,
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
    /// <summary>只在 Monitor 记录的那块屏幕显示。</summary>
    public bool MonitorOnly { get; set; }
    public bool EdgeDock { get; set; }
    public string Group { get; set; } = "";
    /// <summary>手动拖出来的高度（按 100% 尺寸的 DIP），null = 使用尺寸档的默认高度。</summary>
    public double? CustomHeight { get; set; }

    public WidgetState Clone() => new()
    {
        Enabled = Enabled,
        X = X,
        Y = Y,
        Size = Size,
        Collapsed = Collapsed,
        Monitor = Monitor,
        EdgePeek = EdgePeek,
        MonitorOnly = MonitorOnly,
        EdgeDock = EdgeDock,
        Group = Group,
        CustomHeight = CustomHeight,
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
    public double[] MinutelyPrecip { get; set; } = Array.Empty<double>();
    public string[] MinutelyTimes { get; set; } = Array.Empty<string>();
}

/// <summary>
/// 全部用户设置。存在 %AppData%\Liquid Widget\settings.json，
/// 属于个人数据，不进发布目录。
/// </summary>
public sealed partial class AppSettings
{
    public int Schema { get; set; } = 2;
    public string Version { get; set; } = Program.VersionText;
    public bool FirstRun { get; set; } = true;

    // 外观
    /// <summary>应用主题："Dark"（默认）或 "Light"。</summary>
    public string Theme { get; set; } = "Dark";
    [JsonIgnore]
    public bool IsLightTheme => string.Equals(Theme, "Light", StringComparison.OrdinalIgnoreCase);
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
    public bool AccentFromWallpaper { get; set; }
    /// <summary>磨砂噪点强度（0–1）。</summary>
    public double GlassNoise { get; set; }
    /// <summary>边角暗角强度（0–1）。</summary>
    public double GlassVignette { get; set; }
    /// <summary>顶部到玻璃的渐变浓度（0–1）。</summary>
    public double GlassGradient { get; set; }
    public bool Animations { get; set; } = true;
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
    public bool OcclusionPause { get; set; } = true;
    public bool SmartFrameRate { get; set; } = true;
    public bool AutoRetryCapture { get; set; } = true;
    /// <summary>网格吸附步长（px），0 = 关闭。</summary>
    public int GridSnap { get; set; }
    public bool AlignmentGuides { get; set; } = true;

    // 组件
    public Dictionary<string, WidgetState> Widgets { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> GroupActive { get; set; } = new();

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
    public int LauncherPage { get; set; }
    public List<string> LauncherRecent { get; set; } = new();

    // 待办
    public List<TodoItem> Todos { get; set; } = new();
    public List<TodoItem> TodoArchive { get; set; } = new();
    /// <summary>可放入网盘同步目录的待办 JSON 文件（手动导出/导入合并）。</summary>
    public string TodoSyncPath { get; set; } = "";

    // 剪贴板（个人数据，只写本地设置，可关掉持久化）
    public List<ClipItem> ClipboardItems { get; set; } = new();
    public bool ClipboardPersist { get; set; } = true;
    public int ClipboardMax { get; set; } = 40;

    // 日历
    public string CalendarIcsPath { get; set; } = "";
    public bool CalendarLunar { get; set; } = true;
    public string[] CalendarSources { get; set; } = Array.Empty<string>();

    // 系统监控
    public bool SystemProcesses { get; set; } = true;
    public bool SystemCores { get; set; }
    public bool SystemGpu { get; set; }

    // 音量
    public bool VolumeApps { get; set; } = true;
    public bool VolumeRemember { get; set; }
    public bool VolumeDevices { get; set; } = true;
    public Dictionary<string, double> SavedAppVolumes { get; set; } = new();

    // 番茄钟
    public int PomodoroFocus { get; set; } = 25;
    public int PomodoroBreak { get; set; } = 5;
    public bool PomodoroAutoStart { get; set; } = true;
    public string PomodoroTask { get; set; } = "";
    public bool PomodoroNoise { get; set; }
    public PomodoroState Pomodoro { get; set; } = new();
    public List<FocusDay> FocusDays { get; set; } = new();

    // 布局方案
    public string ActiveLayout { get; set; } = "";
    public List<LayoutProfile> Layouts { get; set; } = new();

    // 新卡片
    public string[] WorldClockZones { get; set; } = { "GMT Standard Time", "Eastern Standard Time", "Tokyo Standard Time" };
    public bool WorldClockMeeting { get; set; }
    public bool BatteryTime { get; set; } = true;
    public string FeedKind { get; set; } = "HN";
    public string FeedUrl { get; set; } = "";
    public int FeedCount { get; set; } = 5;
    public string FinanceBase { get; set; } = "USD";
    public bool FinanceCrypto { get; set; } = true;
    public string FinanceTargets { get; set; } = "CNY,EUR,JPY";
    public string FinanceCoins { get; set; } = "bitcoin,ethereum";
    public string FinanceAlert { get; set; } = "";
    public string FinanceAlertDay { get; set; } = "";
    public string ProbeHost { get; set; } = "223.5.5.5";
    public int ProbeSeconds { get; set; } = 30;
    public List<TimerTask> Timers { get; set; } = new();
    public int TimerDefaultMinutes { get; set; } = 10;

    // 自动布局规则 / 新卡片
    public List<AutoLayoutRule> LayoutRules { get; set; } = new();
    public List<CountdownItem> Countdowns { get; set; } = new();
    public List<HabitItem> Habits { get; set; } = new();
    public string DownloadsFolder { get; set; } = "";
    public string DownloadsExtensions { get; set; } = ".crdownload;.part;.tmp;.download;.opdownload";
    public int ScreenshotDelay { get; set; }
    public bool ScreenshotSaveFile { get; set; }
    public string MeetingIcsUrl { get; set; } = "";
    public bool MediaLyrics { get; set; } = true;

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
        WidgetId.Countdown => "countdown",
        WidgetId.Habit => "habit",
        WidgetId.Downloads => "downloads",
        WidgetId.Screenshot => "screenshot",
        WidgetId.Meeting => "meeting",
        WidgetId.QuickToggles => "quicktoggles",
        WidgetId.Notifications => "notifications",
        _ => "clock",
    };

    /// <summary>首次启动默认显示哪些卡片：新增的都不默认占版面。</summary>
    public static readonly WidgetId[] DefaultEnabled =
    {
        WidgetId.Clock, WidgetId.System, WidgetId.Weather, WidgetId.Notes, WidgetId.Calendar,
    };

    public void EnsureDefaults()
    {
        Theme = IsLightTheme ? "Light" : "Dark";
        Widgets ??= new Dictionary<string, WidgetState>(StringComparer.OrdinalIgnoreCase);
        if (FirstRun)
        {
            foreach (WidgetId id in DefaultEnabled)
                State(id).Enabled = true;
        }

        // 只迁移完全没动过尺寸组的两代旧默认值，避免覆盖用户已经手工调过的参数：
        // 1) WinIslands 的 38 / 9 / 1.55 / 141 / 8；2) 初版 MyDockFinder 对照的 45 / 3 / 2.844 / 144 / -5。
        if (Math.Abs(DockIconSize - 38.0) < 0.001
            && Math.Abs(DockIconSpacing - 9.0) < 0.001
            && Math.Abs(DockMagnification - 1.55) < 0.001
            && Math.Abs(DockMagnificationRange - 141.0) < 0.001
            && Math.Abs(DockBottomMargin - 8.0) < 0.001)
        {
            DockIconSize = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultIconSize;
            DockIconSpacing = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultSpacing;
            DockMagnification = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultMagnification;
            DockMagnificationRange = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultRange;
            DockBottomMargin = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultBottomMargin;
        }
        else if (Math.Abs(DockIconSize - 45.0) < 0.01
            && Math.Abs(DockIconSpacing - 3.0) < 0.01
            && Math.Abs(DockMagnification - 128.0 / 45.0) < 0.01
            && Math.Abs(DockMagnificationRange - 144.0) < 0.01
            && Math.Abs(DockBottomMargin + 5.0) < 0.01)
        {
            DockIconSize = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultIconSize;
            DockIconSpacing = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultSpacing;
            DockMagnification = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultMagnification;
            DockMagnificationRange = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultRange;
            DockBottomMargin = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultBottomMargin;
        }
        else if (Math.Abs(DockIconSize - 36.0) < 0.01
            && Math.Abs(DockIconSpacing - 2.0) < 0.01
            && Math.Abs(DockMagnification - 1.55) < 0.01
            && Math.Abs(DockMagnificationRange - 112.0) < 0.01
            && Math.Abs(DockBottomMargin + 5.0) < 0.01)
        {
            DockIconSize = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultIconSize;
            DockIconSpacing = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultSpacing;
            DockMagnification = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultMagnification;
            DockMagnificationRange = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultRange;
            DockBottomMargin = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultBottomMargin;
        }
        if ((string.Equals(Version, "1.0.5beta1", StringComparison.OrdinalIgnoreCase)
             || string.Equals(Version, "1.0.5-beta1", StringComparison.OrdinalIgnoreCase))
            && Math.Abs(MenuBarHeight - 28.0) < 0.001)
            MenuBarHeight = 24.0;

        DockIconSize = LiquidWidget.DockSystem.Services.DockLayoutMath.NormalizeIconSize(DockIconSize);
        DockIconSpacing = LiquidWidget.DockSystem.Services.DockLayoutMath.NormalizeSpacing(DockIconSpacing);
        DockMagnification = LiquidWidget.DockSystem.Services.DockLayoutMath.NormalizeMagnification(DockMagnification);
        DockIconEffect = LiquidWidget.DockSystem.Services.DockLayoutMath.NormalizeIconEffect(DockIconEffect);
        DockMagnificationRange = LiquidWidget.DockSystem.Services.DockLayoutMath.NormalizeRange(DockMagnificationRange);
        DockBottomMargin = LiquidWidget.DockSystem.Services.DockLayoutMath.NormalizeBottomMargin(DockBottomMargin);
        if (!double.IsFinite(MenuBarHeight)) MenuBarHeight = 24.0;
        MenuBarHeight = Math.Clamp(MenuBarHeight, 20.0, 40.0);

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
        if (LauncherItems.Length > 36) LauncherItems = LauncherItems[..36];

        Cities ??= Array.Empty<string>();
        if (Cities.Length == 0 && !string.IsNullOrWhiteSpace(City)) Cities = new[] { City };
        if (Cities.Length > 8) Cities = Cities[..8];
        City ??= "";

        Todos ??= new List<TodoItem>();
        if (Todos.Count > 200) Todos.RemoveRange(200, Todos.Count - 200);
        TodoArchive ??= new List<TodoItem>();
        TodoSyncPath ??= "";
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

        GlassNoise = Math.Clamp(GlassNoise, 0, 1);
        GlassVignette = Math.Clamp(GlassVignette, 0, 1);
        GlassGradient = Math.Clamp(GlassGradient, 0, 1);
        GridSnap = Math.Clamp(GridSnap, 0, 80);
        SavedAppVolumes ??= new Dictionary<string, double>();
        GroupActive ??= new Dictionary<string, string>();
        FinanceCoins ??= "bitcoin,ethereum";
        FinanceAlert ??= "";
        FinanceAlertDay ??= "";
        PomodoroTask ??= "";
        LauncherRecent ??= new List<string>();
        if (LauncherRecent.Count > 12) LauncherRecent.RemoveRange(12, LauncherRecent.Count - 12);
        LauncherPage = Math.Clamp(LauncherPage, 0, 20);
        CalendarSources ??= Array.Empty<string>();
        CalendarSources = CalendarSources.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Take(8).ToArray();

        LayoutRules ??= new List<AutoLayoutRule>();
        if (LayoutRules.Count > 16) LayoutRules.RemoveRange(16, LayoutRules.Count - 16);
        Countdowns ??= new List<CountdownItem>();
        if (Countdowns.Count > 8) Countdowns.RemoveRange(8, Countdowns.Count - 8);
        Habits ??= new List<HabitItem>();
        if (Habits.Count > 6) Habits.RemoveRange(6, Habits.Count - 6);
        DownloadsExtensions ??= ".crdownload;.part;.tmp;.download;.opdownload";
        ScreenshotDelay = Math.Clamp(ScreenshotDelay, 0, 20);
        MeetingIcsUrl ??= "";
    }
}

public sealed class TodoItem
{
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    public string Due { get; set; } = "";
    public int Priority { get; set; }
    public string Repeat { get; set; } = "None";
    public List<TodoSub> Subs { get; set; } = new();
    public string RemindAt { get; set; } = "";
    public bool Reminded { get; set; }

    public TodoItem Clone() => new()
    {
        Text = Text, Done = Done, Due = Due, Priority = Priority, Repeat = Repeat,
        Subs = Subs.Select(s => new TodoSub { Text = s.Text, Done = s.Done }).ToList(),
        RemindAt = RemindAt,
    };
}

public sealed class TodoSub
{
    public string Text { get; set; } = "";
    public bool Done { get; set; }
}

public sealed class NoteTab
{
    public string Title { get; set; } = "便签";
    public string Text { get; set; } = "";
    public bool Pinned { get; set; }
    public bool Preview { get; set; }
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

/// <summary>自动布局规则：前台程序 / 时间段 / 电源状态命中时套用某个布局方案。</summary>
public sealed class AutoLayoutRule
{
    public string Name { get; set; } = "";
    public string Layout { get; set; } = "";
    /// <summary>Foreground / Time / Power</summary>
    public string Trigger { get; set; } = "Foreground";
    /// <summary>程序名（如 game.exe）或 "09:00-18:00" 或 "battery"/"ac"。</summary>
    public string Value { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class CountdownItem
{
    public string Name { get; set; } = "";
    public string Date { get; set; } = "";
}

public sealed class HabitItem
{
    public string Name { get; set; } = "";
    public List<string> Days { get; set; } = new();
}
