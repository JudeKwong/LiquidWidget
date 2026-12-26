using System.Collections.Generic;
using WinIslands.Services;

namespace LiquidWidget.Core;

/// <summary>
/// LiquidWidget: 从 WinIslands 迁移过来的 Dock 与顶部菜单栏设置（默认都关闭）。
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
    public double DockMagnificationRange { get; set; } = DockLayoutMath.DefaultRange;
    public double DockIconSpacing { get; set; } = DockLayoutMath.DefaultSpacing;
    public double DockBottomMargin { get; set; } = DockLayoutMath.DefaultBottomMargin;
    public List<string> DockPinnedApps { get; set; } = DockAppInfo.CreateDefaultPinnedApps();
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
    public bool MenuBarSolid { get; set; } = false;
    public double MenuBarHeight { get; set; } = 28;
    public double MenuBarOpacity { get; set; } = 0.72;

    // ── 迁移过来的窗口使用的玻璃 / 动效兼容字段 ────────────────
    public string LiquidGlassMode { get; set; } = "Liquid";
    public bool ReduceMotion { get; set; } = false;
}
