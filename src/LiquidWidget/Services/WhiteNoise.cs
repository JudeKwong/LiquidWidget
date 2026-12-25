using System;
using System.IO;
using System.Media;

namespace LiquidWidget.Services;

/// <summary>
/// 番茄钟白噪音：内存里生成一段 3 秒的棕噪音循环播放，不落盘、不下载。
/// 只在专注计时运行时响，暂停或进入休息自动停。
/// </summary>
public static class WhiteNoise
{
    private static SoundPlayer? _player;

    public static bool IsPlaying => _player is not null;

    public static void Start()
    {
        if (_player is not null) return;
        try
        {
            _player = new SoundPlayer(new MemoryStream(BuildWav(3)));
            _player.Load();
            _player.PlayLooping();
        }
        catch
        {
            _player?.Dispose();
            _player = null;
        }
    }

    public static void Stop()
    {
        if (_player is null) return;
        try { _player.Stop(); } catch { }
        _player.Dispose();
        _player = null;
    }

    /// <summary>16-bit 单声道 44.1kHz，棕噪音（随机游走 + 衰减），音量压得比较低。</summary>
    private static byte[] BuildWav(int seconds)
    {
        const int sampleRate = 44100;
        int samples = sampleRate * seconds;
        var data = new byte[samples * 2];
        var random = new Random(42);
        double value = 0;
        for (int i = 0; i < samples; i++)
        {
            value = (value + (random.NextDouble() - 0.5) * 0.06) * 0.995;
            value = Math.Clamp(value, -0.22, 0.22);
            short sample = (short)(value * 32767);
            data[i * 2] = (byte)(sample & 0xFF);
            data[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
        }

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + data.Length);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        writer.Write(data.Length);
        writer.Write(data);
        writer.Flush();
        return stream.ToArray();
    }
}