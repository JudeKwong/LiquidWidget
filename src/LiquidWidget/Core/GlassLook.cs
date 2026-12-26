using System;
using LiquidGlass;

namespace LiquidWidget.Core;

/// <summary>
/// 三套视觉搭配（Skill 的表格）+ 自定义覆盖 + 染色，合并成一份 GlassMaterial。
/// 反光、显现、材质、手感四维独立：这里只管材质，不碰动效。
/// </summary>
public static class GlassLook
{
    public static GlassMaterial Preset(int style)
    {
        var m = GlassMaterial.Liquid();
        switch (style)
        {
            case 2: // 低调微光
                m.Highlight = 0.45;
                m.Blur = 0.70;
                m.Refraction = 14;
                m.Edge = 14;
                m.Dispersion = 0.10;
                break;
            case 3: // 晶莹通透
                m.Highlight = 0.95;
                m.Refraction = 34;
                m.Edge = 26;
                m.Dispersion = 0.40;
                m.Blur = 0.10;
                break;
            default: // 自然融合
                m.Highlight = 0.62;
                m.Refraction = 26;
                m.Edge = 22;
                m.Dispersion = 0.30;
                m.Blur = 0.50;
                break;
        }
        m.Shadow = 0; // 卡片式用法：留白为 0，投影只会变成边沿黑圈
        m.Normalize();
        return m;
    }

    public static GlassMaterial Create(AppSettings s)
    {
        var m = Preset(s.Style);
        if (s.Custom)
        {
            m.Transparency = s.Transparency;
            m.Blur = s.Blur;
            m.Refraction = s.Refraction;
            m.Edge = s.Edge;
            m.Dispersion = s.Dispersion;
            m.Highlight = s.Highlight;
        }
        m.Tint = TintValue(s.Tint);
        m.Shadow = Math.Clamp(s.GlassShadow, 0, 0.25);
        // 跟随时间：夜里把反光收一点，其他维度不动。
        if (s.ThemeFollow)
        {
            bool night = DateTime.Now.Hour >= 19 || DateTime.Now.Hour < 7;
            if (night) m.Highlight = Math.Clamp(m.Highlight - 0.12, 0, 1.5);
        }
        m.Normalize();
        return m;
    }

    /// <summary>
    /// 设置窗口固定使用的轻量液态玻璃：低折射、低色散、较低高光与更高磨砂。
    /// 不读取外观页的三套材质、滑杆、染色或噪点/暗角/渐变，让大面板保持可读且不晕。
    /// </summary>
    public static GlassMaterial SettingsWindow()
    {
        var m = GlassMaterial.Liquid();
        m.Preset = "Settings";
        m.Transparency = 0.86;
        m.Blur = 0.76;
        m.Refraction = 12;
        m.Edge = 14;
        m.Dispersion = 0.05;
        m.Highlight = 0.42;
        m.Shadow = 0;
        m.Tint = 0xFFFFFF;
        m.Normalize();
        return m;
    }

    public static string StyleName(int style) => style switch
    {
        2 => "低调微光",
        3 => "晶莹通透",
        _ => "自然融合",
    };

    public static string StyleCaption(int style) => style switch
    {
        2 => "静止接近原样，按住才浮起",
        3 => "强方向高光，边沿色散明显",
        _ => "柔和亮边，常驻玻璃",
    };

    public static uint TintValue(string? name) => (name ?? "").Trim() switch
    {
        "Cool" or "冷调" => 0xEAF2FF,
        "Warm" or "暖调" => 0xFFF1E2,
        _ => 0xFFFFFF,
    };

    public static string TintName(string? name) => (name ?? "").Trim() switch
    {
        "Cool" => "冷调",
        "Warm" => "暖调",
        _ => "中性",
    };
}
