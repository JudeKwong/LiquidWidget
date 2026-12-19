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
    };

    public static Size SizeOf(WidgetId id) => id switch
    {
        WidgetId.Clock => new Size(340, 152),
        WidgetId.System => new Size(340, 226),
        WidgetId.Weather => new Size(340, 214),
        _ => new Size(340, 256),
    };

    public static string Name(WidgetId id) => id switch
    {
        WidgetId.Clock => "时钟",
        WidgetId.System => "系统监控",
        WidgetId.Weather => "天气",
        _ => "便签",
    };

    public static string Description(WidgetId id) => id switch
    {
        WidgetId.Clock => "时间、日期星期与今日进度",
        WidgetId.System => "CPU、内存、磁盘与网络实时曲线",
        WidgetId.Weather => "当前天气与未来四小时",
        _ => "随手记，自动保存到本地",
    };

    public static IconKind Icon(WidgetId id) => id switch
    {
        WidgetId.Clock => IconKind.Clock,
        WidgetId.System => IconKind.Gauge,
        WidgetId.Weather => IconKind.CloudSun,
        _ => IconKind.Note,
    };
}