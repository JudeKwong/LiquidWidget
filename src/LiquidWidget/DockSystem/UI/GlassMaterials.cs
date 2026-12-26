using System;
using LiquidGlass;
using AppSettings = LiquidWidget.Core.AppSettings;

namespace LiquidWidget.DockSystem.UI;

/// <summary>液态玻璃要铺在哪种表面上。同一份设置，两种表面取值不同。</summary>
internal enum GlassSurfaceKind
{
    /// <summary>灵动岛卡片：几乎全透。</summary>
    Island,

    /// <summary>右键菜单 / 菜单栏：小面积文字表面，背景必须压住，文字才读得清。</summary>
    Menu,

    /// <summary>设置窗口：大面积文字更实。</summary>
    Settings,
}

/// <summary>
/// 把 LiquidWidget 的玻璃设置翻译成 Dock / 菜单栏用的材质。
/// Dock 与菜单栏本身使用 LiquidWidget 的 GlassLook 风格参数；菜单再压到可读的透明度与模糊。
/// </summary>
internal static class GlassMaterials
{
    internal static GlassMaterial Build(AppSettings settings, GlassSurfaceKind surface, uint? menuTint = null)
    {
        var mode = GlassMode.Normalize(settings.LiquidGlassMode);
        var material = GlassMaterial.ForPreset(mode);
        if (string.Equals(mode, GlassMode.Custom, StringComparison.OrdinalIgnoreCase))
            material = GlassMaterial.Liquid();

        if (menuTint is uint tint) material.Tint = tint;

        if (surface == GlassSurfaceKind.Menu)
        {
            material.Transparency = Math.Min(material.Transparency, 0.62);
            material.Blur = Math.Max(material.Blur, 0.70);
            material.Refraction = Math.Min(material.Refraction, 22);
            material.Edge = Math.Min(material.Edge, 18);
            material.Dispersion = Math.Min(material.Dispersion, 0.20);
            material.Highlight = Math.Min(material.Highlight, 1.0);
        }
        else if (surface == GlassSurfaceKind.Settings)
        {
            material.Transparency = Math.Min(material.Transparency, 0.30);
            material.Blur = Math.Max(material.Blur, 0.85);
            material.Refraction = Math.Min(material.Refraction, 26);
            material.Edge = Math.Min(material.Edge, 22);
            material.Dispersion = Math.Min(material.Dispersion, 0.15);
            material.Highlight = Math.Min(material.Highlight, 1.0);
        }

        material.Shadow = 0;
        material.Normalize();
        return material;
    }
}
