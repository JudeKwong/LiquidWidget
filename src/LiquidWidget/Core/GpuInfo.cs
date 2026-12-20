using System;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Interop;

namespace LiquidWidget.Core;

/// <summary>
/// 渲染后端信息与开关。WPF 的界面合成、模糊与缩放默认走 D3D（硬件），
/// 关掉后强制 SoftwareOnly，适合远程桌面、虚拟机或显卡驱动异常的机器。
/// 玻璃的逐像素折射公式仍由 CPU 合成（金色哈希锁定的就是这条路径），
/// 这里控制的是 WPF 渲染管线与最终的 GPU 上屏。
/// </summary>
public static class GpuInfo
{
    private static bool _requested = true;
    private static string? _adapter;

    /// <summary>用户设置里的开关（默认开）。</summary>
    public static bool Requested => _requested;

    /// <summary>WPF 渲染层：0 = 软件，1 = 部分硬件，2 = 完整硬件。</summary>
    public static int Tier => (int)(RenderCapability.Tier >> 16);

    /// <summary>当前进程的实际状态：设置开着、没被强制软件渲染，且渲染层不是 0。</summary>
    public static bool Active => _requested
                                 && RenderOptions.ProcessRenderMode != RenderMode.SoftwareOnly
                                 && Tier > 0;

    public static string AdapterName => _adapter ??= QueryAdapterName();

    /// <summary>设置并（可选）立刻作用到 WPF 进程。已存在的窗口不会换后端，需要重启。</summary>
    public static void SetEnabled(bool enabled, bool applyToProcess)
    {
        _requested = enabled;
        if (!applyToProcess) return;
        try
        {
            RenderOptions.ProcessRenderMode = enabled ? RenderMode.Default : RenderMode.SoftwareOnly;
        }
        catch
        {
            // 极老系统没有 ProcessRenderMode，按默认处理。
        }
    }

    public static string Describe()
    {
        string adapter = string.IsNullOrWhiteSpace(AdapterName) ? "未识别显卡" : AdapterName;
        string tier = Tier switch
        {
            2 => "完整硬件加速",
            1 => "部分硬件加速",
            _ => "软件渲染",
        };
        string mode = _requested
            ? (RenderOptions.ProcessRenderMode == RenderMode.SoftwareOnly ? " · 进程已锁定软件渲染" : "")
            : " · 已关闭硬件加速";
        return $"{adapter} · Tier {Tier}（{tier}）{mode}";
    }

    private static string QueryAdapterName()
    {
        IntPtr direct3D = IntPtr.Zero;
        try
        {
            direct3D = Direct3DCreate9(32); // D3D_SDK_VERSION
            if (direct3D == IntPtr.Zero) return "";
            var api = (IDirect3D9)Marshal.GetObjectForIUnknown(direct3D);
            if (api.GetAdapterCount() == 0) return "";
            if (api.GetAdapterIdentifier(0, 2, out var identifier) != 0) return "";
            string name = identifier.Description?.Trim() ?? "";
            return name.Length == 0 ? identifier.DeviceName?.Trim() ?? "" : name;
        }
        catch
        {
            return "";
        }
        finally
        {
            if (direct3D != IntPtr.Zero)
            {
                try { Marshal.Release(direct3D); } catch { }
            }
        }
    }

    [ComImport]
    [Guid("81BDCBCA-64D4-426D-AE8D-AD0147F4275C")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDirect3D9
    {
        [PreserveSig] int RegisterSoftwareDevice(IntPtr initializeFunction);
        [PreserveSig] uint GetAdapterCount();
        [PreserveSig] int GetAdapterIdentifier(uint adapter, uint flags, out AdapterIdentifier identifier);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    private struct AdapterIdentifier
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 512)] public string Driver;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 512)] public string Description;
        public long DriverVersion;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public Guid DeviceIdentifier;
        public uint WHQLLevel;
    }

    [DllImport("d3d9.dll", EntryPoint = "Direct3DCreate9")]
    private static extern IntPtr Direct3DCreate9(uint sdkVersion);
}
