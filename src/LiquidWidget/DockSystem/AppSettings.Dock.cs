using System.Collections.Generic;
using LiquidWidget.DockSystem.Services;

namespace LiquidWidget.Core;

/// <summary>
/// LiquidWidget: Dock 与顶部菜单栏设置（从早期迁移版本延续，默认都关闭）。
/// 与原有小组件设置存在同一个 settings.json 里。
/// </summary>
public sealed partial class AppSettings
{
    // ── Dock ─────────────────────────────────────────────────
    public bool DockEnabled { get; set; } = false;
    public bool DockAutoHide { get; set; } = false;
    public bool DockReserveSpace { get; set; } = true;
    public bool DockShowRunningApps { get; set; } = true;
    public double DockIconSize { get; set; } = DockLayoutMath.DefaultIconSize;
    public double DockMagnification { get; set; } = DockLayoutMath.DefaultMagnification;
    /// <summary>None / Scale / Light / ScaleAndLight / Select / SelectAndLight；默认保持放大。</summary>
    public string DockIconEffect { get; set; } = "Scale";
    public double DockMagnificationRange { get; set; } = DockLayoutMath.DefaultRange;
    public double DockIconSpacing { get; set; } = DockLayoutMath.DefaultSpacing;
    public double DockBottomMargin { get; set; } = DockLayoutMath.DefaultBottomMargin;
    public List<string> DockPinnedApps { get; set; } = DockAppInfo.CreateDefaultPinnedApps();
    /// <summary>自定义 Dock 应用图标：可执行文件完整路径 → 用户选择的 ico / png / jpg / bmp 图片路径。</summary>
    public Dictionary<string, string> DockCustomIcons { get; set; } = new(System.StringComparer.OrdinalIgnoreCase);
    public bool DockShowRecents { get; set; } = true;
    public List<string> DockRecentApps { get; set; } = new();
    public bool DockShowAppsEntry { get; set; } = true;
    public bool DockShowDownloads { get; set; } = true;
    public bool DockShowTrash { get; set; } = true;
    public bool DockBadges { get; set; } = true;
    public bool DockHideTaskbar { get; set; } = false;

    // ── 顶部菜单栏 ───────────────────────────────────────────
    public bool MenuBarEnabled { get; set; } = false;
    public bool MenuBarTransparent { get; set; } = true;
    public bool MenuBarShowClock { get; set; } = true;
    public bool MenuBarShowDate { get; set; } = true;
    public bool MenuBarShowBattery { get; set; } = true;
    public bool MenuBarShowNetwork { get; set; } = true;
    public bool MenuBarShowBluetooth { get; set; } = true;
    public bool MenuBarShowMonitor { get; set; } = true;
    public bool MenuBarShowWeather { get; set; } = true;
    public bool MenuBarShowVolume { get; set; } = true;
    public bool MenuBarSolid { get; set; } = false;
    public double MenuBarHeight { get; set; } = 24;
    public double MenuBarOpacity { get; set; } = 0.72;

    // ── 迁移过来的窗口使用的玻璃 / 动效兼容字段 ────────────────
    public string LiquidGlassMode { get; set; } = "Liquid";
    public bool ReduceMotion { get; set; } = false;
}
