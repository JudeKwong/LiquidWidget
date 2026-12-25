using System;
using System.Runtime.InteropServices;

namespace LiquidWidget.Services;

/// <summary>温度：PDH 的 "\Thermal Zone Information(*)\Temperature"（开尔文）；没有该计数器时返回 null。</summary>
public sealed class ThermalMonitor : IDisposable
{
    private const uint PdhFmtDouble = 0x00000200;
    private const uint PdhMoreData = 0x800007D2;
    private IntPtr _query;
    private IntPtr _counter;
    private bool _initialized;
    private bool _failed;

    public double? Sample()
    {
        if (_failed) return null;
        if (!_initialized) Initialize();
        if (_query == IntPtr.Zero) return null;
        try
        {
            if (PdhCollectQueryData(_query) != 0) return null;
            uint size = 0, count = 0;
            uint status = PdhGetFormattedCounterArray(_counter, PdhFmtDouble, ref size, ref count, IntPtr.Zero);
            if (status != PdhMoreData || size == 0) return null;
            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                status = PdhGetFormattedCounterArray(_counter, PdhFmtDouble, ref size, ref count, buffer);
                if (status != 0) return null;
                int unit = Marshal.SizeOf<CounterValue>();
                double max = double.MinValue;
                for (int i = 0; i < count; i++)
                {
                    var value = Marshal.PtrToStructure<CounterValue>(buffer + i * unit);
                    if (value.Status != 0 && value.Status != 1) continue;
                    double celsius = value.DoubleValue - 273.15;
                    if (celsius > -40 && celsius < 150 && celsius > max) max = celsius;
                }
                return max > double.MinValue ? max : null;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        catch { _failed = true; return null; }
    }

    private void Initialize()
    {
        _initialized = true;
        try
        {
            if (PdhOpenQuery(null, UIntPtr.Zero, out _query) != 0) { _failed = true; return; }
            if (PdhAddEnglishCounter(_query, @"\Thermal Zone Information(*)\Temperature", UIntPtr.Zero, out _counter) != 0)
            {
                _failed = true;
                if (_query != IntPtr.Zero) { PdhCloseQuery(_query); _query = IntPtr.Zero; }
                return;
            }
            PdhCollectQueryData(_query);
        }
        catch { _failed = true; }
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero) { try { PdhCloseQuery(_query); } catch { } _query = IntPtr.Zero; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterValue { public uint Status; public double DoubleValue; }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, UIntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string fullCounterPath, UIntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bufferSize, ref uint itemCount, IntPtr buffer);
    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}