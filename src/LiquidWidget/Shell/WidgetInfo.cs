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
        WidgetId.Todo, WidgetId.Clipboard,
    };

    public static Size SizeOf(WidgetId id) => id switch
    {
        WidgetId.Clock => new Size(340, 152),
        WidgetId.System => new Size(340, 226),
        WidgetId.Weather => new Size(340, 214),
        WidgetId.Notes => new Size(340, 256),
        WidgetId.Calendar => new Size(340, 300),
        WidgetId.Pomodoro => new Size(340, 208),
        WidgetId.Launcher => new Size(340, 248),
        WidgetId.Media => new Size(340, 252),
        WidgetId.Volume => new Size(340, 178),
        WidgetId.Todo => new Size(340, 300),
        _ => new Size(340, 260),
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
        _ => "剪贴板",
    };

    public static string Description(WidgetId id) => id switch
    {
        WidgetId.Clock => "时间、日期星期与今日进度",
        WidgetId.System => "CPU、内存、磁盘与网络实时曲线",
        WidgetId.Weather => "当前天气与未来四小时",
        WidgetId.Notes => "随手记，自动保存到本地",
        WidgetId.Calendar => "月历与今天高亮，可翻月",
        WidgetId.Pomodoro => "25 分钟专注 + 5 分钟休息",
        WidgetId.Launcher => "常用程序一键启动，最多 6 个",
        WidgetId.Media => "当前播放器、封面与播放控制",
        WidgetId.Volume => "系统主音量与静音",
        WidgetId.Todo => "添加、勾选、删除待办",
        _ => "最近复制过的文字，点击即可再复制",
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
        _ => IconKind.Clipboard,
    };
}
