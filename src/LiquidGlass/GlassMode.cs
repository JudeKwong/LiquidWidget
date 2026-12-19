using System;
using System.Linq;

namespace LiquidGlass;

/// <summary>
/// 液态玻璃的外观模式：设置窗口的单选组与灵动岛右键菜单共用同一套取值，
/// 存进 <c>AppSettings.LiquidGlassMode</c>。
/// </summary>
public static class GlassMode
{
    /// <summary>关闭：使用改动前的不透明胶囊外观。</summary>
    public const string Off = "Off";
    /// <summary>通透（Atrium 的 liquid 预设）。</summary>
    public const string LiquidPreset = "Liquid";
    /// <summary>磨砂。</summary>
    public const string Frosted = "Frosted";
    /// <summary>自定义：用 settings.json 里 LiquidGlass* 那组逐项数值。</summary>
    public const string Custom = "Custom";

    /// <summary>所有合法取值，顺序即界面上的显示顺序。</summary>
    public static readonly string[] All = { Off, LiquidPreset, Frosted, Custom };

    /// <summary>未知或空值一律回落到通透。</summary>
    public static string Normalize(string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode)) return LiquidPreset;
        var trimmed = mode.Trim();
        return All.FirstOrDefault(m => string.Equals(m, trimmed, StringComparison.OrdinalIgnoreCase)) ?? LiquidPreset;
    }

    /// <summary>该模式是否需要绘制玻璃。</summary>
    public static bool IsEnabled(string? mode) => !string.Equals(Normalize(mode), Off, StringComparison.OrdinalIgnoreCase);
}