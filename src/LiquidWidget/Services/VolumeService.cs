using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace LiquidWidget.Services;

/// <summary>系统主音量：CoreAudio 的 IAudioEndpointVolume，无需第三方库。</summary>
public sealed class VolumeService
{
    private IAudioEndpointVolume? _volume;
    private Guid _eventContext = Guid.Empty;

    public bool IsAvailable => _volume is not null;

    public bool TryInitialize()
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out var device);
            var iid = typeof(IAudioEndpointVolume).GUID;
            device.Activate(ref iid, ClsCtx, IntPtr.Zero, out var obj);
            _volume = obj as IAudioEndpointVolume;
            return _volume is not null;
        }
        catch
        {
            _volume = null;
            return false;
        }
    }

    public double GetVolume()
    {
        try
        {
            if (_volume is null) return 0;
            _volume.GetMasterVolumeLevelScalar(out float level);
            return Math.Clamp(level, 0, 1);
        }
        catch
        {
            return 0;
        }
    }

    public bool GetMute()
    {
        try
        {
            if (_volume is null) return false;
            _volume.GetMute(out bool mute);
            return mute;
        }
        catch
        {
            return false;
        }
    }

    public void SetVolume(double value)
    {
        try { _volume?.SetMasterVolumeLevelScalar((float)Math.Clamp(value, 0, 1), ref _eventContext); }
        catch { }
    }

    public void SetMute(bool mute)
    {
        try { _volume?.SetMute(mute, ref _eventContext); }
        catch { }
    }

    public sealed record AudioEndpoint(string Id, string Name, bool IsDefault);

    /// <summary>当前可用的播放输出设备（最多 8 个），带默认标记。</summary>
    public List<AudioEndpoint> Endpoints()
    {
        var list = new List<AudioEndpoint>();
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            string defaultId = "";
            if (enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out var def) == 0 && def is not null)
                def.GetId(out defaultId);
            if (enumerator.EnumAudioEndpoints((int)EDataFlow.Render, 1, out IntPtr collectionPointer) != 0) return list;
            var collection = (IMMDeviceCollection)Marshal.GetObjectForIUnknown(collectionPointer);
            if (collection.GetCount(out uint count) != 0) return list;
            for (uint i = 0; i < count && i < 8; i++)
            {
                if (collection.Item(i, out var device) != 0 || device is null) continue;
                if (device.GetId(out string id) != 0 || string.IsNullOrEmpty(id)) continue;
                list.Add(new AudioEndpoint(id, FriendlyName(id, (int)i), id == defaultId));
            }
        }
        catch
        {
            // 枚举失败按没有输出设备处理。
        }
        return list;
    }

    /// <summary>把默认输出切到下一个可用设备（三个角色一起设）。成功返回新设备名。</summary>
    public string? CycleDefault()
    {
        var endpoints = Endpoints();
        if (endpoints.Count < 2) return null;
        int index = endpoints.FindIndex(e => e.IsDefault);
        var next = endpoints[(index < 0 ? 0 : index + 1) % endpoints.Count];
        try
        {
            var policy = (IPolicyConfig)new PolicyConfigClient();
            policy.SetDefaultEndpoint(next.Id, ERole.Console);
            policy.SetDefaultEndpoint(next.Id, ERole.Multimedia);
            policy.SetDefaultEndpoint(next.Id, ERole.Communications);
            _volume = null;
            TryInitialize();
            return next.Name;
        }
        catch
        {
            return null;
        }
    }

    private static string FriendlyName(string id, int index)
    {
        try
        {
            int dot = id.LastIndexOf("}.", StringComparison.Ordinal);
            if (dot > 0)
            {
                string guid = id[(dot + 2)..];
                using var key = Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\" + guid + @"\Properties");
                if (key?.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},14") is string name && name.Length > 0)
                    return name;
            }
        }
        catch
        {
            // 注册表不可读时退回序号。
        }
        return "输出设备 " + (index + 1);
    }

    private enum EDataFlow { Render, Capture, All }
    private enum ERole { Console, Multimedia, Communications }
    private const int ClsCtx = 23; // CLSCTX_ALL

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice device);
        [PreserveSig] int GetDevice(string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        [PreserveSig] int OpenPropertyStore(int access, out IntPtr store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class PolicyConfigClient { }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out IntPtr ppFormat);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, bool bDefault, out IntPtr ppFormat);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pEndpointFormat, IntPtr mixFormat);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, bool bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pmftPeriod);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pMode);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr mode);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bFxStore, IntPtr key, IntPtr pv);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bFxStore, IntPtr key, IntPtr pv);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string wszDeviceId, ERole eRole);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, bool bVisible);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
