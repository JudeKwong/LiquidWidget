using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace LiquidWidget.Services;

public readonly record struct ProcessUsage(string Name, int Pid, double CpuPercent, double MemoryMb);

/// <summary>
/// 占用进程排行：读每个进程的 TotalProcessorTime 做差分，除以采样间隔和核数。
/// 只读当前会话能访问到的进程，取不到的直接跳过。
/// </summary>
public sealed class ProcessMonitor
{
    private readonly Dictionary<int, (TimeSpan Cpu, long At)> _previous = new();

    public IReadOnlyList<ProcessUsage> Sample(int top = 4)
    {
        var result = new List<ProcessUsage>();
        long now = Environment.TickCount64;
        double cores = Math.Max(1, Environment.ProcessorCount);

        var current = new Dictionary<int, (TimeSpan Cpu, long At)>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (process.Id == Environment.ProcessId) continue;
                if (process.HasExited) continue;
                var cpu = process.TotalProcessorTime;
                current[process.Id] = (cpu, now);

                if (!_previous.TryGetValue(process.Id, out var before)) continue;
                double seconds = Math.Max(0.2, (now - before.At) / 1000.0);
                double percent = Math.Clamp((cpu - before.Cpu).TotalSeconds / (seconds * cores) * 100, 0, 100);
                if (percent < 0.5) continue;

                double memory = 0;
                try { memory = process.WorkingSet64 / 1024.0 / 1024.0; }
                catch { }

                result.Add(new ProcessUsage(process.ProcessName, process.Id, percent, memory));
            }
            catch
            {
                // 权限不足或进程已退出。
            }
            finally
            {
                process.Dispose();
            }
        }

        _previous.Clear();
        foreach (var pair in current) _previous[pair.Key] = pair.Value;
        return result.OrderByDescending(p => p.CpuPercent).Take(Math.Max(1, top)).ToList();
    }
}