using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LiquidWidget.Services;

public sealed class AppVolume
{
    public string Name { get; init; } = "";
    public int Pid { get; init; }
    public double Volume { get; set; }
    public bool Muted { get; set; }
    internal AppVolumeService.ISimpleAudioVolume? Control { get; init; }
}

/// <summary>
/// 按应用音量：CoreAudio 的 IAudioSessionManager2，枚举每个会话的 ISimpleAudioVolume。
/// 会话名多数播放器会给；拿不到名字就退回进程名。全部失败时返回空列表，卡片显示不可用。
/// </summary>
public sealed class AppVolumeService
{
    private (IAudioSessionManager2 Manager, IntPtr Device) _state;

    public bool TryInitialize()
    {
        try
        {
            if (_state.Manager is not null) return true;
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out var device);
            var iid = typeof(IAudioSessionManager2).GUID;
            device.Activate(ref iid, 23, IntPtr.Zero, out var obj);
            var manager = obj as IAudioSessionManager2;
            if (manager is null) return false;
            _state = (manager, IntPtr.Zero);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public List<AppVolume> List()
    {
        var result = new List<AppVolume>();
        if (!TryInitialize()) return result;

        try
        {
            if (_state.Manager.GetSessionEnumerator(out var sessions) != 0) return result;
            if (sessions.GetCount(out int count) != 0) return result;

            for (int i = 0; i < count && i < 12; i++)
            {
                if (sessions.GetSession(i, out var control) != 0 || control is null) continue;

                string? name = null;
                int pid = 0;
                try
                {
                    if (control is IAudioSessionControl2 control2 && control2.GetProcessId(out pid) == 0 && pid > 0)
                    {
                        try
                        {
                            using var process = Process.GetProcessById(pid);
                            name = process.ProcessName;
                        }
                        catch { }
                    }
                }
                catch { }

                if (string.IsNullOrWhiteSpace(name)) name = "应用 " + (i + 1);

                if (control is not ISimpleAudioVolume simple) continue;
                float volume = 0;
                bool muted = false;
                simple.GetMasterVolume(out volume);
                simple.GetMute(out muted);

                result.Add(new AppVolume
                {
                    Name = name!,
                    Pid = pid,
                    Volume = Math.Clamp(volume, 0, 1),
                    Muted = muted,
                    Control = simple,
                });
            }
        }
        catch
        {
            // 枚举失败按没有会话处理。
        }

        return result;
    }

    public void SetVolume(AppVolume app, double value)
    {
        try
        {
            var context = Guid.Empty;
            app.Control?.SetMasterVolume((float)Math.Clamp(value, 0, 1), ref context);
        }
        catch { }
    }

    public static string Label(AppVolume app) => app.Name.Length > 14 ? app.Name[..14] : app.Name;

    private enum EDataFlow { Render, Capture, All }
    private enum ERole { Console, Multimedia, Communications }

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

    [ComImport, Guid("77AA99A0-1A00-4840-8AB4-25E9B0E0B4E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(ref Guid sessionGuid, int streamFlags, out IAudioSessionControl sessionControl);
        [PreserveSig] int GetSimpleAudioVolume(ref Guid sessionGuid, int streamFlags, out ISimpleAudioVolume volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessionEnumerator);
        [PreserveSig] int RegisterSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterSessionNotification(IntPtr notification);
        [PreserveSig] int RegisterDuckNotification(IntPtr sessionId, IntPtr notification);
        [PreserveSig] int UnregisterDuckNotification(IntPtr notification);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl session);
    }

    [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);
        [PreserveSig] int GetGroupingParam(out Guid grouping);
        [PreserveSig] int SetGroupingParam(ref Guid grouping, ref Guid context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notification);
    }

    [ComImport, Guid("BF448BEF-5048-4FC8-914B-1C7F40A1F0B9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        // IAudioSessionControl
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);
        [PreserveSig] int GetGroupingParam(out Guid grouping);
        [PreserveSig] int SetGroupingParam(ref Guid grouping, ref Guid context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notification);
        // IAudioSessionControl2
        [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetProcessId(out int pid);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference(bool optOut);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid context);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
