using System;
using System.Collections.Generic;

namespace LiquidWidget.Shell;

/// <summary>一条玻璃菜单项：普通项、分隔线或带子菜单的项。菜单本身是自绘窗口，不是系统 ContextMenu。</summary>
public sealed class GlassMenuItem
{
    public string Text { get; init; } = "";
    public Action? Invoke { get; init; }
    public IReadOnlyList<GlassMenuItem> Children { get; init; } = Array.Empty<GlassMenuItem>();
    public bool IsSeparator { get; init; }
    public bool IsEnabled { get; init; } = true;
    public bool IsChecked { get; init; }

    public bool HasChildren => Children.Count > 0;

    public static GlassMenuItem Item(string text, Action invoke, bool enabled = true, bool isChecked = false) =>
        new() { Text = text, Invoke = invoke, IsEnabled = enabled, IsChecked = isChecked };

    public static GlassMenuItem Separator() => new() { IsSeparator = true };

    public static GlassMenuItem Sub(string text, params GlassMenuItem[] children) =>
        new() { Text = text, Children = children };
}
