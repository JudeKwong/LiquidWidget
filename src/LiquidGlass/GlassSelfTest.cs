using System;
using System.Security.Cryptography;

namespace LiquidGlass;

/// <summary>
/// 可复现自检：用 SPEC.md §6 的固定输入渲染一帧，返回 SHA-256。
/// 任何实现（本库、移植版、别的语言）跑出同一个哈希，就说明逐像素一致。
/// 不依赖 WPF 窗口，可在无桌面会话里跑。
/// </summary>
public static class GlassSelfTest
{
    public const int Width = 200;
    public const int Height = 72;

    /// <summary>SPEC.md §6 冻结的基准哈希。</summary>
    public const string ExpectedHash = "09268A4DD95E087A65E4130C68B001BE6A427908A4B26D1144015B6F6B53B7FB";

    /// <summary>SPEC.md §6 的确定性背景：左右镜像的竖条纹 + 上中下三段明暗。</summary>
    public static GlassBackdrop CreateGoldenBackdrop()
    {
        var bg = new GlassBackdrop();
        bg.EnsureSize(Width, Height);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int mx = Math.Min(x, Width - 1 - x);
                int v = 40 + ((mx / 6) % 2) * 180;
                if (y < Height / 3) v = Math.Min(255, v + 40);
                if (y > Height * 2 / 3) v = Math.Max(0, v - 30);
                int o = (y * Width + x) * 4;
                bg.Base[o] = (byte)Math.Clamp(255 - v, 0, 255); // B
                bg.Base[o + 1] = (byte)v;                        // G
                bg.Base[o + 2] = (byte)v;                        // R
                bg.Base[o + 3] = 255;
            }
        }
        bg.BuildMips();
        return bg;
    }

    /// <summary>渲染基准帧，返回窗口尺寸的预乘 BGRA。</summary>
    public static byte[] RenderGolden()
    {
        var bg = CreateGoldenBackdrop();
        var spec = GlassSpec.For(GlassMaterial.Liquid(), pixelsPerDip: 1.0, cornerRadiusDip: 36, insetDip: 0);
        var pixels = new byte[Width * Height * 4];
        GlassCompositor.DrawOverlay(bg, pixels, 0, 0, Width, Height, spec);
        return pixels;
    }

    public static string Hash(byte[] pixels) => Convert.ToHexString(SHA256.HashData(pixels));

    /// <summary>跑一次自检；返回实际哈希与是否命中基准值。</summary>
    public static (string hash, bool ok) Verify()
    {
        var hash = Hash(RenderGolden());
        return (hash, string.Equals(hash, ExpectedHash, StringComparison.OrdinalIgnoreCase));
    }
}