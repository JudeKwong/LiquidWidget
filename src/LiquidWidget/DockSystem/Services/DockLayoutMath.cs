using System;
using System.Collections.Generic;

namespace LiquidWidget.DockSystem.Services;

/// <summary>
/// Dock 的纯几何 / 放大曲线（与 WPF 解耦，便于单元测试）。
/// 交互参考 MyDockFinder 的 Dock 行为（图标基准 45、最大 128、间距 3、底边距 -5）：
/// 指针下方的图标放大到 <see cref="NormalizeMagnification"/> 倍，向两侧按余弦钟形衰减。
/// </summary>
public static class DockLayoutMath
{
    // 初版沿用了 MyDockFinder config 的 45 / 128 / 3，但实际桌面观感偏大；
    // 现在改为默认（图标 34 / 1.55× / 间距 6 / 范围 112），用户仍可在 Dock 设置里自由调整。
    public const double DefaultIconSize = 34.0;
    public const double MinIconSize = 24.0;
    public const double MaxIconSize = 96.0;
    public const double DefaultMagnification = 1.55;
    public const double MinMagnification = 1.0;
    public const double MaxMagnification = 3.2;
    public const double DefaultRange = 112.0;
    public const double MinRange = 50.0;
    public const double MaxRange = 320.0;
    public const double DefaultSpacing = 6.0;
    public const double MinSpacing = 0.0;
    public const double MaxSpacing = 24.0;
    public const double DefaultBottomMargin = -5.0;
    public const double MinBottomMargin = -12.0;
    public const double MaxBottomMargin = 40.0;

    /// <summary>程序坞背景条左右内边距（DIP）。</summary>
    public const double BarPaddingX = 10.0;

    /// <summary>程序坞背景条上下内边距（DIP）。</summary>
    public const double BarPaddingY = 8.0;

    public static double NormalizeIconSize(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinIconSize, MaxIconSize) : DefaultIconSize;

    public static double NormalizeMagnification(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinMagnification, MaxMagnification) : DefaultMagnification;

    public static double NormalizeRange(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinRange, MaxRange) : DefaultRange;

    public static double NormalizeSpacing(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinSpacing, MaxSpacing) : DefaultSpacing;

    public static double NormalizeBottomMargin(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, MinBottomMargin, MaxBottomMargin) : DefaultBottomMargin;

    /// <summary>MyDockFinder 的六档 Dock 图标效果：无、放大、光照、放大+光照、选择、选择+光照。</summary>
    public static string NormalizeIconEffect(string? value)
    {
        var v = (value ?? string.Empty).Trim();
        return v.ToLowerInvariant() switch
        {
            "none" or "无" => "None",
            "light" or "光照" => "Light",
            "scaleandlight" or "放大和光照" or "放大 + 光照" => "ScaleAndLight",
            "select" or "选择" => "Select",
            "selectandlight" or "选择和光照" or "选择 + 光照" => "SelectAndLight",
            _ => "Scale",
        };
    }

    public static bool EffectScales(string? value) =>
        NormalizeIconEffect(value) is "Scale" or "ScaleAndLight";

    public static bool EffectLights(string? value) =>
        NormalizeIconEffect(value) is "Light" or "ScaleAndLight" or "SelectAndLight";

    public static bool EffectSelects(string? value) =>
        NormalizeIconEffect(value) is "Select" or "SelectAndLight";

    /// <summary>
    /// 放大曲线（悬停波峰）：
    /// 距离 0 → <paramref name="maxScale"/>，距离 ≥ <paramref name="range"/> → 1，
    /// 中间为 cos⁴(π·d/(2R)) —— 指针下最高，向两侧快速但平滑地衰减，
    /// 形成一道连续而不过分扩散的波峰，而不是硬边。
    /// </summary>
    public static double ScaleForDistance(double distance, double range, double maxScale)
    {
        var max = NormalizeMagnification(maxScale);
        if (max <= 1.0 || !double.IsFinite(distance)) return 1.0;
        if (!(range > 0.0) || double.IsNaN(range)) return 1.0;
        var t = Math.Clamp(distance / range, 0.0, 1.0);
        var c = Math.Cos(Math.PI * t * 0.5);
        var bell = c * c;
        bell *= bell;
        return 1.0 + (max - 1.0) * bell;
    }

    /// <summary>对每个基准中心计算当前指针下的目标缩放（指针在窗口坐标系 X）。</summary>
    public static double[] ComputeScaleTargets(IReadOnlyList<double> baseCenters, double pointerX,
        double range, double maxScale)
    {
        var n = baseCenters?.Count ?? 0;
        var result = new double[n];
        FillScaleTargets(baseCenters!, pointerX, range, maxScale, result);
        return result;
    }

    /// <summary>写入已有数组，避免 60fps 悬停动画每帧分配 GC。</summary>
    public static void FillScaleTargets(IReadOnlyList<double> baseCenters, double pointerX,
        double range, double maxScale, double[] result)
    {
        var n = Math.Min(baseCenters?.Count ?? 0, result.Length);
        for (var i = 0; i < n; i++)
        {
            var distance = double.IsFinite(pointerX) ? Math.Abs(pointerX - baseCenters![i]) : double.PositiveInfinity;
            result[i] = ScaleForDistance(distance, range, maxScale);
        }
    }

    /// <summary>程序坞在基准（未放大）状态下的总宽度。</summary>
    public static double ComputeBaseBarWidth(int count, double iconSize, double spacing, double paddingX = BarPaddingX)
    {
        if (count <= 0) return 2.0 * Math.Max(0.0, paddingX);
        return 2.0 * Math.Max(0.0, paddingX) + count * iconSize + (count - 1) * Math.Max(0.0, spacing);
    }

    /// <summary>按每个图标的缩放计算当前程序坞总宽度（放大的图标会撑开胶囊）。</summary>
    public static double ComputeBarWidth(IReadOnlyList<double> scales, double iconSize, double spacing,
        double paddingX = BarPaddingX)
    {
        var n = scales?.Count ?? 0;
        if (n <= 0) return 2.0 * Math.Max(0.0, paddingX);
        var total = 2.0 * Math.Max(0.0, paddingX) + (n - 1) * Math.Max(0.0, spacing);
        for (var i = 0; i < n; i++)
        {
            var s = scales![i];
            if (!double.IsFinite(s) || s < 0.0) s = 1.0;
            total += iconSize * s;
        }
        return total;
    }

    /// <summary>基准（全部 scale=1）时每个图标的中心 X：程序坞默认在窗口水平居中。</summary>
    public static double[] ComputeBaseCenters(int count, double windowWidth, double iconSize, double spacing,
        double paddingX = BarPaddingX)
    {
        if (count <= 0) return Array.Empty<double>();
        var baseWidth = ComputeBaseBarWidth(count, iconSize, spacing, paddingX);
        var left = (windowWidth - baseWidth) / 2.0 + paddingX;
        var centers = new double[count];
        for (var i = 0; i < count; i++)
        {
            centers[i] = left + iconSize / 2.0 + i * (iconSize + spacing);
        }
        return centers;
    }

    /// <summary>
    /// 给定每个图标的当前缩放与程序坞左边缘，计算每个图标的中心 X（放大的图标占更宽的槽位，
    /// 相邻图标被顺序推开）。返回数组长度 = scales.Count。
    /// </summary>
    public static double[] ComputeCenters(IReadOnlyList<double> scales, double barLeft, double iconSize,
        double spacing, double paddingX = BarPaddingX)
    {
        var n = scales?.Count ?? 0;
        var centers = new double[n];
        FillCenters(scales!, barLeft, iconSize, spacing, paddingX, centers);
        return centers;
    }

    /// <summary>写入已有 centers 数组，供 Dock 帧循环零分配复用。</summary>
    public static void FillCenters(IReadOnlyList<double> scales, double barLeft, double iconSize,
        double spacing, double paddingX, double[] centers)
    {
        var n = Math.Min(scales?.Count ?? 0, centers.Length);
        var x = barLeft + paddingX;
        for (var i = 0; i < n; i++)
        {
            var s = scales![i];
            if (!double.IsFinite(s) || s < 0.0) s = 1.0;
            var width = iconSize * s;
            centers[i] = x + width / 2.0;
            x += width + spacing;
        }
    }

    /// <summary>窗口高度：最大放大图标的高度 + 上下留白 + 底边距 + 一点阴影余量。</summary>
    public static double ComputeWindowHeight(double iconSize, double maxScale, double barPaddingY,
        double bottomMargin)
    {
        var maxIcon = iconSize * NormalizeMagnification(maxScale);
        // 放大后的图标会向上越过 Dock 胶囊；窗口顶部额外留出 40 DIP 给应用名气泡和阴影，
        // 否则最大倍率时标签会被窗口裁掉。工作区预留仍只按胶囊高度计算，不占额外桌面空间。
        return Math.Ceiling(maxIcon + barPaddingY * 2 + Math.Max(0, bottomMargin) + 40.0);
    }
}
