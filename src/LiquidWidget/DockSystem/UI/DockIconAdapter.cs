using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LiquidWidget.DockSystem.UI;

/// <summary>
/// 让 Dock / 启动台 / 后台应用里的图标都呈现圆角矩形外观。
/// 只分析一次图标像素（按 ImageSource 弱引用缓存）：
///   • 四角不透明 → 按容器尺寸做圆角裁剪；
///   • 四角透明且主体铺满 → 图标已经自带圆角 / 异形轮廓，原样显示；
///   • 四角透明但主体明显偏小 → 裁掉透明留白，放到中性灰圆角底板上。
/// 所有返回元素固定为 size × size 且不参与命中测试，不影响现有布局与点击区域。
/// </summary>
internal static class DockIconAdapter
{
    private sealed record ShapeInfo(bool TransparentCorners, double MinCoverage, Int32Rect? CropRect = null);

    private static readonly ConditionalWeakTable<ImageSource, ShapeInfo> Shapes = new();
    private static readonly Brush TileBrush = CreateTileBrush();

    public static FrameworkElement Create(ImageSource source, double size, double radiusRatio = 0.22)
    {
        var info = Analyze(source, out var crop);
        if (info is null) return Bare(source, size);

        if (!info.TransparentCorners)
        {
            var image = Bare(source, size);
            var radius = Math.Max(1.0, size * radiusRatio);
            var clip = new RectangleGeometry(new Rect(0, 0, size, size), radius, radius);
            clip.Freeze();
            image.Clip = clip;
            return image;
        }

        if (info.MinCoverage >= 0.78 || crop is null)
            return Bare(source, size);

        var inset = size * 0.76;
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(Math.Max(1.0, size * radiusRatio)),
            Background = TileBrush,
            IsHitTestVisible = false,
            SnapsToDevicePixels = false,
            Child = new Image
            {
                Source = crop,
                Width = inset,
                Height = inset,
                Stretch = Stretch.Uniform,
                IsHitTestVisible = false,
                SnapsToDevicePixels = false,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
    }

    private static Image Bare(ImageSource source, double size) => new()
    {
        Source = source,
        Width = size,
        Height = size,
        Stretch = Stretch.Uniform,
        IsHitTestVisible = false,
        SnapsToDevicePixels = false,
    };

    private static Brush CreateTileBrush()
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0xEE, 0x50, 0x54, 0x5E), 0.0),
                new GradientStop(Color.FromArgb(0xEE, 0x2C, 0x2F, 0x37), 1.0),
            },
        };
        brush.Freeze();
        return brush;
    }

    private static ShapeInfo? Analyze(ImageSource source, out BitmapSource? crop)
    {
        crop = null;
        if (source is not BitmapSource bitmap) return null;
        if (Shapes.TryGetValue(source, out var cached))
        {
            crop = CreateCrop(bitmap, cached);
            return cached;
        }

        try
        {
            var readable = bitmap;
            if (readable.Format != PixelFormats.Bgra32)
            {
                var converted = new FormatConvertedBitmap(readable, PixelFormats.Bgra32, null, 0);
                converted.Freeze();
                readable = converted;
            }
            var width = readable.PixelWidth;
            var height = readable.PixelHeight;
            if (width < 2 || height < 2) return null;

            var stride = width * 4;
            var pixels = new byte[stride * height];
            readable.CopyPixels(pixels, stride, 0);

            static int CornerMax(byte[] px, int w, int h, int originX, int originY, int block)
            {
                var max = 0;
                for (var dy = 0; dy < block && originY + dy < h; dy++)
                    for (var dx = 0; dx < block && originX + dx < w; dx++)
                    {
                        var a = px[((originY + dy) * w + originX + dx) * 4 + 3];
                        if (a > max) max = a;
                    }
                return max;
            }

            var block = Math.Max(1, Math.Min(2, Math.Min(width, height) / 16));
            var transparentCorners =
                CornerMax(pixels, width, height, 0, 0, block) < 32
                && CornerMax(pixels, width, height, width - block, 0, block) < 32
                && CornerMax(pixels, width, height, 0, height - block, block) < 32
                && CornerMax(pixels, width, height, width - block, height - block, block) < 32;

            var minX = width;
            var minY = height;
            var maxX = -1;
            var maxY = -1;
            for (var y = 0; y < height; y++)
            {
                var row = y * stride;
                for (var x = 0; x < width; x++)
                {
                    if (pixels[row + x * 4 + 3] < 24) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxX < minX || maxY < minY) return null;

            var coverage = Math.Min((maxX - minX + 1) / (double)width, (maxY - minY + 1) / (double)height);
            var info = new ShapeInfo(transparentCorners, coverage,
                new Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1));
            Shapes.Add(source, info);
            crop = CreateCrop(bitmap, info);
            return info;
        }
        catch
        {
            return null;
        }
    }

    private static BitmapSource? CreateCrop(BitmapSource source, ShapeInfo info)
    {
        if (info.CropRect is not Int32Rect rect) return null;
        try
        {
            if (rect.X == 0 && rect.Y == 0 && rect.Width == source.PixelWidth && rect.Height == source.PixelHeight)
                return source;
            var cropped = new CroppedBitmap(source, rect);
            cropped.Freeze();
            return cropped;
        }
        catch
        {
            return null;
        }
    }
}
