using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace LiquidWidget.Services;

public readonly record struct SystemSample(
    double Cpu,
    double Memory,
    double Disk,
    double NetDownBytesPerSecond,
    double NetUpBytesPerSecond,
    long UptimeSeconds);

/// <summary>
/// 一次采样：CPU 用 GetSystemTimes 差分，内存用 GlobalMemoryStatusEx，
/// 磁盘读系统盘占用（30 秒缓存），网络读各网卡的累计字节再求速率。
/// 全部在 UI 线程调用，耗时在微秒级，不需要后台线程。
/// </summary>
public sealed class SystemMonitor
{
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private long _prevNetIn;
    private long _prevNetOut;
    private double _prevSeconds;
    private bool _primed;

    private double _diskUsage;
    private DateTime _diskSampledAt = DateTime.MinValue;

    public SystemSample Sample()
    {
        double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

        double cpu = 0;
        if (GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
        {
            ulong idle = ToUInt64(idleTime);
            ulong kernel = ToUInt64(kernelTime);
            ulong user = ToUInt64(userTime);
            if (_primed)
            {
                ulong deltaIdle = idle - _prevIdle;
                ulong deltaKernel = kernel - _prevKernel;
                ulong deltaUser = user - _prevUser;
                ulong total = deltaKernel + deltaUser;
                if (total > 0)
                    cpu = Math.Clamp(1.0 - (double)deltaIdle / total, 0, 1);
            }
            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;
        }

        double memory = 0;
        var status = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (GlobalMemoryStatusEx(ref status))
            memory = Math.Clamp(status.dwMemoryLoad / 100.0, 0, 1);

        double disk = DiskUsage();

        double down = 0, up = 0;
        long netIn = 0, netOut = 0;
        TryGetNetworkTotals(ref netIn, ref netOut);
        if (_primed)
        {
            double elapsed = Math.Max(0.2, now - _prevSeconds);
            down = Math.Max(0, netIn - _prevNetIn) / elapsed;
            up = Math.Max(0, netOut - _prevNetOut) / elapsed;
        }
        _prevNetIn = netIn;
        _prevNetOut = netOut;
        _prevSeconds = now;
        _primed = true;

        long uptime = Environment.TickCount64 / 1000;
        return new SystemSample(cpu, memory, disk, down, up, uptime);
    }

    private double DiskUsage()
    {
        var now = DateTime.UtcNow;
        if ((now - _diskSampledAt).TotalSeconds < 30) return _diskUsage;
        _diskSampledAt = now;
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = DriveInfo.GetDrives()
                .FirstOrDefault(d => d.IsReady && string.Equals(d.RootDirectory.FullName, root, StringComparison.OrdinalIgnoreCase));
            if (drive is not null && drive.TotalSize > 0)
                _diskUsage = Math.Clamp(1.0 - (double)drive.AvailableFreeSpace / drive.TotalSize, 0, 1);
        }
        catch
        {
            // 某些受限环境读不到磁盘信息，保留上一次的值。
        }
        return _diskUsage;
    }

    private static void TryGetNetworkTotals(ref long bytesIn, ref long bytesOut)
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var stats = nic.GetIPStatistics();
                bytesIn += stats.BytesReceived;
                bytesOut += stats.BytesSent;
            }
        }
        catch
        {
            // 网卡枚举失败时按 0 处理，监控其他项仍然可用。
        }
    }

    private static ulong ToUInt64(FileTime time) => ((ulong)(uint)time.dwHighDateTime << 32) | time.dwLowDateTime;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}