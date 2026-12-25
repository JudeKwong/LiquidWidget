using System;
using System.Windows;
using LiquidWidget.Controls;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>小组件的静态描述：窗口尺寸、名称、说明、图标。</summary>
public static class WidgetInfo
{
    public static readonly WidgetId[] Order =
    {
        WidgetId.Clock, WidgetId.System, WidgetId.Weather, WidgetId.Notes,
        WidgetId.Calendar, WidgetId.Pomodoro, WidgetId.Launcher, WidgetId.Media, WidgetId.Volume,
        WidgetId.Todo, WidgetId.Clipboard, WidgetId.WorldClock, WidgetId.Battery, WidgetId.Feed,
        WidgetId.Finance, WidgetId.Network, WidgetId.Timers, WidgetId.Focus,
        WidgetId.Countdown, WidgetId.Habit, WidgetId.Downloads, WidgetId.Screenshot,
        WidgetId.Meeting, WidgetId.QuickToggles, WidgetId.Notifications,
    };

    public static Size SizeOf(WidgetId id) => id switch
    {
        WidgetId.Clock => new Size(340, 152),
        WidgetId.System => new Size(340, 320),
        WidgetId.Weather => new Size(340, 252),
        WidgetId.Notes => new Size(340, 300),
        WidgetId.Calendar => new Size(340, 316),
        WidgetId.Pomodoro => new Size(340, 208),
        WidgetId.Launcher => new Size(340, 268),
        WidgetId.Media => new Size(340, 276),
        WidgetId.Volume => new Size(340, 328),
        WidgetId.Todo => new Size(340, 316),
        WidgetId.Clipboard => new Size(340, 292),
        WidgetId.WorldClock => new Size(340, 208),
        WidgetId.Battery => new Size(340, 158),
        WidgetId.Feed => new Size(340, 292),
        WidgetId.Finance => new Size(340, 226),
        WidgetId.Network => new Size(340, 196),
        WidgetId.Timers => new Size(340, 272),
        WidgetId.Focus => new Size(340, 226),
        WidgetId.Countdown => new Size(340, 222),
        WidgetId.Habit => new Size(340, 238),
        WidgetId.Downloads => new Size(340, 218),
        WidgetId.Screenshot => new Size(340, 190),
        WidgetId.Meeting => new Size(340, 232),
        WidgetId.QuickToggles => new Size(340, 176),
        WidgetId.Notifications => new Size(340, 190),
        _ => new Size(340, 260),
    };

    /// <summary>尺寸档的缩放系数：文字、圆角、内边距一起等比缩放。</summary>
    public static double ScaleOf(WidgetSize size) => size switch
    {
        WidgetSize.Small => 0.86,
        WidgetSize.Large => 1.14,
        _ => 1.0,
    };

    public static string SizeName(WidgetSize size) => size switch
    {
        WidgetSize.Small => "小",
        WidgetSize.Large => "大",
        _ => "标准",
    };

    public static string Name(WidgetId id) => id switch
    {
        WidgetId.Clock => "时钟",
        WidgetId.System => "系统监控",
        WidgetId.Weather => "天气",
        WidgetId.Notes => "便签",
        WidgetId.Calendar => "日历",
        WidgetId.Pomodoro => "番茄钟",
        WidgetId.Launcher => "快捷启动",
        WidgetId.Media => "媒体",
        WidgetId.Volume => "音量",
        WidgetId.Todo => "待办",
        WidgetId.Clipboard => "剪贴板",
        WidgetId.WorldClock => "世界时钟",
        WidgetId.Battery => "电池",
        WidgetId.Feed => "热榜",
        WidgetId.Finance => "汇率行情",
        WidgetId.Network => "网络延迟",
        WidgetId.Timers => "计时器",
        WidgetId.Focus => "专注统计",
        WidgetId.Countdown => "倒数日",
        WidgetId.Habit => "习惯打卡",
        WidgetId.Downloads => "下载进度",
        WidgetId.Screenshot => "截图",
        WidgetId.Meeting => "会议",
        WidgetId.QuickToggles => "快捷开关",
        _ => "通知未读",
    };

    public static string Description(WidgetId id) => id switch
    {
        WidgetId.Clock => "时间、日期星期与今日进度",
        WidgetId.System => "CPU、内存、磁盘、网络与占用进程",
        WidgetId.Weather => "当前天气、逐小时与空气质量",
        WidgetId.Notes => "多页签便签，自动保存到本地",
        WidgetId.Calendar => "月历、农历与日程",
        WidgetId.Pomodoro => "专注计时与今日统计",
        WidgetId.Launcher => "常用程序一键启动，支持搜索",
        WidgetId.Media => "当前播放器、封面与播放控制",
        WidgetId.Volume => "系统与应用音量",
        WidgetId.Todo => "待办、优先级与截止日期",
        WidgetId.Clipboard => "复制历史，可固定与搜索",
        WidgetId.WorldClock => "三地时区对照",
        WidgetId.Battery => "电量、供电状态与剩余时间",
        WidgetId.Feed => "Hacker News / V2EX / GitHub 热榜",
        WidgetId.Finance => "汇率与加密货币行情",
        WidgetId.Network => "网关与公网延迟曲线",
        WidgetId.Timers => "多路倒计时同时运行",
        WidgetId.Focus => "今日与本周专注时长",
        WidgetId.Countdown => "重要日子的倒数",
        WidgetId.Habit => "连续打卡与最近 30 天",
        WidgetId.Downloads => "监视下载目录里的未完成文件",
        WidgetId.Screenshot => "延时截图并复制到剪贴板",
        WidgetId.Meeting => "从 Outlook/Teams 的 ICS 地址读下一场会",
        WidgetId.QuickToggles => "Wi-Fi 与蓝牙开关",
        _ => "系统通知未读数",
    };

    public static IconKind Icon(WidgetId id) => id switch
    {
        WidgetId.Clock => IconKind.Clock,
        WidgetId.System => IconKind.Gauge,
        WidgetId.Weather => IconKind.CloudSun,
        WidgetId.Notes => IconKind.Note,
        WidgetId.Calendar => IconKind.Calendar,
        WidgetId.Pomodoro => IconKind.Timer,
        WidgetId.Launcher => IconKind.Launch,
        WidgetId.Media => IconKind.Music,
        WidgetId.Volume => IconKind.Volume,
        WidgetId.Todo => IconKind.Check,
        WidgetId.Clipboard => IconKind.Clipboard,
        WidgetId.WorldClock => IconKind.Globe,
        WidgetId.Battery => IconKind.Battery,
        WidgetId.Feed => IconKind.Feed,
        WidgetId.Finance => IconKind.Coin,
        WidgetId.Network => IconKind.Wifi,
        WidgetId.Timers => IconKind.Stopwatch,
        WidgetId.Focus => IconKind.Chart,
        WidgetId.Countdown => IconKind.Hourglass,
        WidgetId.Habit => IconKind.Repeat,
        WidgetId.Downloads => IconKind.Download,
        WidgetId.Screenshot => IconKind.Camera,
        WidgetId.Meeting => IconKind.Users,
        WidgetId.QuickToggles => IconKind.Toggle,
        _ => IconKind.Bell,
    };
}
