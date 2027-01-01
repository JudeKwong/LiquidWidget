using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LiquidWidget.Diagnostics;

/// <summary>
/// 开发期自检：把所有可见窗口的视觉树、边界、文字与是否被裁切写成文本，
/// 并把窗口渲染成 PNG。只在 --diagnose 下运行，不参与正常启动。
/// </summary>
internal static class UiDump
{
    public static string WriteAll(string folder)
    {
        Directory.CreateDirectory(folder);
        var report = new StringBuilder();
        report.AppendLine("LiquidWidget UI dump " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        report.AppendLine("windows=" + Application.Current.Windows.Count);

        int index = 0;
        foreach (Window window in Application.Current.Windows)
        {
            if (!window.IsVisible) continue;
            // 先跑一轮布局，避免刚重建的 Dock 图标 / 弹出面板在视觉树里仍报告 0,0。
            window.UpdateLayout();
            var dpi = VisualTreeHelper.GetDpi(window);
            report.AppendLine();
            report.AppendLine($"WINDOW {window.GetType().Name} title='{window.Title}' left={window.Left:0.#} top={window.Top:0.#} " +
                              $"size={window.ActualWidth:0.#}x{window.ActualHeight:0.#} dpi={dpi.DpiScaleX:0.##} topmost={window.Topmost}");
            Walk(window, window, report, 0);

            try
            {
                SavePng(window, Path.Combine(folder, $"window{index}-{window.GetType().Name}.png"));
            }
            catch (Exception ex)
            {
                report.AppendLine("  PNG-FAIL " + ex.Message);
            }
            index++;
        }

        var path = Path.Combine(folder, "ui.txt");
        File.WriteAllText(path, report.ToString(), new UTF8Encoding(false));
        return path;
    }

    private static void Walk(DependencyObject parent, Window window, StringBuilder report, int depth)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is not FrameworkElement element) continue;
            if (element.Visibility != Visibility.Visible) continue;

            var point = new Point(double.NaN, double.NaN);
            try { point = element.TransformToAncestor(window).Transform(new Point(0, 0)); }
            catch { }

            var type = element.GetType().Name;
            var text = element switch
            {
                TextBlock block => block.Text,
                TextBox box => box.Text,
                AccessText access => access.Text,
                _ => null,
            };
            if (text is not null && text.Length > 80) text = text[..80] + "…";

            var automationName = AutomationProperties.GetName(element);
            var flags = new List<string>();
            if (!element.IsHitTestVisible) flags.Add("noHit");
            if (!element.IsEnabled) flags.Add("disabled");
            if (element.ActualWidth < 0.5 || element.ActualHeight < 0.5) flags.Add("zero");

            bool clipped = false;
            bool hasText = !string.IsNullOrEmpty(text);
            double wantedWidth = element.DesiredSize.Width - element.Margin.Left - element.Margin.Right;
            double wantedHeight = element.DesiredSize.Height - element.Margin.Top - element.Margin.Bottom;
            if (hasText && element.ActualWidth + 2 < wantedWidth &&
                (element is not TextBlock tb || tb.TextWrapping == TextWrapping.NoWrap))
                clipped = true;
            if (hasText && element.ActualHeight + 2 < wantedHeight) clipped = true;
            if (clipped) flags.Add("CLIPPED");

            if (point.X + element.ActualWidth > window.ActualWidth + 0.8 || point.Y + element.ActualHeight > window.ActualHeight + 0.8 ||
                point.X < -0.8 || point.Y < -0.8)
                flags.Add("outside");

            bool interesting = text is not null || automationName is not null || element is TextBox ||
                               flags.Count > 0 || type.StartsWith("Glass", StringComparison.Ordinal) ||
                               type is "Window" or "Border" or "Grid";
            if (interesting)
            {
                report.Append(' ', depth * 2);
                report.Append(type);
                if (point.X is not double.NaN)
                    report.Append($" @{point.X:0.#},{point.Y:0.#} {element.ActualWidth:0.#}x{element.ActualHeight:0.#}");
                if (!string.IsNullOrEmpty(automationName)) report.Append($" name='{automationName}'");
                if (element is TextBlock block) report.Append($" fs={block.FontSize:0.#} wrap={block.TextWrapping}");
                if (text is not null) report.Append($" text='{text.Replace("\r", " ").Replace("\n", "⏎")}'");
                if (flags.Count > 0) report.Append(" [" + string.Join(",", flags) + "]");
                if (clipped) report.Append($" desired={wantedWidth:0.#}x{wantedHeight:0.#}");
                report.AppendLine();
            }

            // WinIsland 式控件（复选框 / 滑杆 / 下拉框）模板嵌套更深，留到 26 层才能看到控件本身。
            if (depth < 26) Walk(element, window, report, depth + 1);
        }
    }

    private static void SavePng(Window window, string path)
    {
        window.UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(window);
        int width = (int)Math.Ceiling(window.ActualWidth * dpi.DpiScaleX);
        int height = (int)Math.Ceiling(window.ActualHeight * dpi.DpiScaleY);
        if (width < 2 || height < 2) return;

        var bitmap = new RenderTargetBitmap(width, height, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }
}
