using System;
using System.Runtime.InteropServices;

namespace LiquidWidget.Services;

/// <summary>
/// GPU 总占用：用 PDH 的英文计数器 "\GPU Engine(*)\Utilization Percentage"，把所有引擎实例相加并截到 100。
/// 读不到（无 GPU 计数器、驱动不支持）时返回 null，卡片不显示这一行。
/// </summary>
public sealed class GpuMonitor : IDisposable
{
    private const uint PdhFmtDouble = 0x00000200;
    private const uint PdhMoreData = 0x800007D2;

    private IntPtr _query;
    private IntPtr _counter;
    private bool _initialized;
    private bool _failed;

    public bool Available => _initialized && !_failed;

    public double? Sample()
    {
        if (_failed) return null;
        if (!_initialized) Initialize();
        if (!_initialized || _query == IntPtr.Zero) return null;

        try
        {
            if (PdhCollectQueryData(_query) != 0) return null;

            uint size = 0;
            uint count = 0;
            uint status = PdhGetFormattedCounterArray(_counter, PdhFmtDouble, ref size, ref count, IntPtr.Zero);
            if (status != PdhMoreData || size == 0) return 0;

            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                status = PdhGetFormattedCounterArray(_counter, PdhFmtDouble, ref size, ref count, buffer);
                if (status != 0) return null;

                int unit = Marshal.SizeOf<CounterValue>();
                double total = 0;
                for (int i = 0; i < count; i++)
                {
                    var value = Marshal.PtrToStructure<CounterValue>(buffer + i * unit);
                    if (value.Status == 0 || value.Status == 1) total += value.DoubleValue;
                }
                return Math.Clamp(total, 0, 100);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            _failed = true;
            return null;
        }
    }

    private void Initialize()
    {
        _initialized = true;
        try
        {
            if (PdhOpenQuery(null, UIntPtr.Zero, out _query) != 0) { _failed = true; return; }
            if (PdhAddEnglishCounter(_query, @"\GPU Engine(*)\Utilization Percentage", UIntPtr.Zero, out _counter) != 0)
            {
                _failed = true;
                CloseQuery();
                return;
            }
            PdhCollectQueryData(_query);
        }
        catch
        {
            _failed = true;
        }
    }

    private void CloseQuery()
    {
        if (_query == IntPtr.Zero) return;
        try { PdhCloseQuery(_query); } catch { }
        _query = IntPtr.Zero;
    }

    public void Dispose()
    {
        CloseQuery();
        _initialized = false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterValue
    {
        public uint Status;
        public double DoubleValue;
    }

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