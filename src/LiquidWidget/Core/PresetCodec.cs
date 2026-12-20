using System;
using System.Globalization;
using LiquidGlass;

namespace LiquidWidget.Core;

/// <summary>
/// 材质预设的存取与分享文本：一段「LWGLASS1|名字|模糊|折射|边沿|高光|色散|透明|染色」，
/// 不依赖文件，贴到聊天窗口就能给别人复刻同一块玻璃。
/// </summary>
public static class PresetCodec
{
    private const string Prefix = "LWGLASS1";

    public static MaterialPreset Capture(string name, AppSettings settings)
    {
        var material = GlassLook.Create(settings);
        return new MaterialPreset
        {
            Name = name,
            Blur = material.Blur,
            Refraction = material.Refraction,
            Edge = material.Edge,
            Highlight = material.Highlight,
            Dispersion = material.Dispersion,
            Transparency = material.Transparency,
            Tint = settings.Tint,
        };
    }

    public static void Apply(MaterialPreset preset, AppSettings settings)
    {
        settings.Custom = true;
        settings.Blur = preset.Blur;
        settings.Refraction = preset.Refraction;
        settings.Edge = preset.Edge;
        settings.Highlight = preset.Highlight;
        settings.Dispersion = preset.Dispersion;
        settings.Transparency = preset.Transparency;
        settings.Tint = string.IsNullOrWhiteSpace(preset.Tint) ? "Neutral" : preset.Tint;
        settings.WallpaperTint = false;
    }

    public static string Export(AppSettings settings)
    {
        var m = GlassLook.Create(settings);
        return string.Join('|',
            Prefix,
            Sanitize(string.IsNullOrWhiteSpace(settings.ActivePreset) ? "我的预设" : settings.ActivePreset),
            Num(m.Blur), Num(m.Refraction), Num(m.Edge), Num(m.Highlight), Num(m.Dispersion), Num(m.Transparency),
            string.IsNullOrWhiteSpace(settings.Tint) ? "Neutral" : settings.Tint);
    }

    public static bool TryImport(string text, AppSettings settings, out string message)
    {
        message = "预设文本格式不对。";
        if (string.IsNullOrWhiteSpace(text)) return false;

        var parts = text.Trim().Split('|');
        if (parts.Length < 9 || !parts[0].Trim().Equals(Prefix, StringComparison.OrdinalIgnoreCase)) return false;

        if (!TryNum(parts[2], out double blur) ||
            !TryNum(parts[3], out double refraction) ||
            !TryNum(parts[4], out double edge) ||
            !TryNum(parts[5], out double highlight) ||
            !TryNum(parts[6], out double dispersion) ||
            !TryNum(parts[7], out double transparency))
            return false;

        var preset = new MaterialPreset
        {
            Name = Sanitize(parts[1]) is { Length: > 0 } name ? name : "导入的预设",
            Blur = blur,
            Refraction = refraction,
            Edge = edge,
            Highlight = highlight,
            Dispersion = dispersion,
            Transparency = transparency,
            Tint = parts[8].Trim(),
        };

        Apply(preset, settings);
        settings.ActivePreset = preset.Name;
        settings.Presets.RemoveAll(p => string.Equals(p.Name, preset.Name, StringComparison.OrdinalIgnoreCase));
        settings.Presets.Insert(0, preset);
        if (settings.Presets.Count > 24) settings.Presets.RemoveRange(24, settings.Presets.Count - 24);
        message = "已导入预设：" + preset.Name;
        return true;
    }

    private static string Num(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static bool TryNum(string text, out double value) =>
        double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static string Sanitize(string text)
    {
        var trimmed = (text ?? "").Trim();
        return trimmed.Replace("|", "/").Length > 24 ? trimmed[..24] : trimmed;
    }
}