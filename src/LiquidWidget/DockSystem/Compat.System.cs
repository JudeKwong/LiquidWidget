using System;
using System.Linq;
using System.Threading.Tasks;
using LiquidWidget.Services;
using Windows.Devices.Radios;

namespace LiquidWidget.DockSystem.Services
{
    /// <summary>菜单栏控制中心用的系统音量适配：转接到 LiquidWidget 的 VolumeService（CoreAudio）。</summary>
    public static class SystemVolume
    {
        private static readonly VolumeService Volume = new();
        private static bool _init;

        private static void EnsureInit()
        {
            if (_init) return;
            _init = true;
            try { Volume.TryInitialize(); } catch { }
        }

        public static double? GetVolume()
        {
            try { EnsureInit(); return Volume.GetVolume(); }
            catch { return null; }
        }

        public static void SetVolume(double value01)
        {
            try { EnsureInit(); Volume.SetVolume(Math.Clamp(value01, 0, 1)); }
            catch { }
        }

        public static bool IsMuted()
        {
            try { EnsureInit(); return Volume.GetMute(); }
            catch { return false; }
        }

        public static void SetMute(bool muted)
        {
            try { EnsureInit(); Volume.SetMute(muted); }
            catch { }
        }

        public static System.Collections.Generic.List<VolumeService.AudioEndpoint> Endpoints()
        {
            try { EnsureInit(); return Volume.Endpoints(); }
            catch { return new System.Collections.Generic.List<VolumeService.AudioEndpoint>(); }
        }

        public static string? CycleDefaultOutput()
        {
            try { EnsureInit(); return Volume.CycleDefault(); }
            catch { return null; }
        }
    }

    /// <summary>菜单栏控制中心用的快捷开关适配：无线电（Windows.Devices.Radios）+ 系统夜间模式 + 静音。</summary>
    public static class QuickSwitchService
    {
        private static bool _wifiPresent, _btPresent;
        private static RadioState _wifiState = RadioState.Unknown, _btState = RadioState.Unknown;
        private static DateTime _lastRefresh = DateTime.MinValue;
        private static bool _switching;

        public static bool IsWifiOn => _wifiState == RadioState.On;
        public static bool IsBluetoothOn => _btState == RadioState.On;

        public static async Task RefreshRadiosAsync()
        {
            if ((DateTime.UtcNow - _lastRefresh).TotalSeconds < 2) return;
            try
            {
                var radios = await Radio.GetRadiosAsync();
                _wifiPresent = false; _btPresent = false;
                _wifiState = RadioState.Unknown; _btState = RadioState.Unknown;
                foreach (var r in radios)
                {
                    if (r.Kind == RadioKind.WiFi) { _wifiPresent = true; _wifiState = r.State; }
                    else if (r.Kind == RadioKind.Bluetooth) { _btPresent = true; _btState = r.State; }
                }
                _lastRefresh = DateTime.UtcNow;
            }
            catch { }
        }

        public static async Task<bool> SetRadioAsync(bool bluetooth, bool on)
        {
            if (_switching) return true;
            _switching = true;
            try
            {
                _lastRefresh = DateTime.MinValue;
                await RefreshRadiosAsync();
                var radios = await Radio.GetRadiosAsync();
                foreach (var r in radios)
                {
                    if (r.Kind != (bluetooth ? RadioKind.Bluetooth : RadioKind.WiFi)) continue;
                    if (r.State == RadioState.Disabled) return false;
                    var target = on ? RadioState.On : RadioState.Off;
                    if (r.State == target) return true;
                    var access = await r.SetStateAsync(target);
                    _lastRefresh = DateTime.MinValue;
                    return access == RadioAccessStatus.Allowed;
                }
                return false;
            }
            catch { return false; }
            finally { _switching = false; }
        }

        private static bool NightMode()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch { return false; }
        }

        private static void SetNightMode(bool on)
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", writable: true);
                if (key is null) return;
                key.SetValue("AppsUseLightTheme", on ? 0 : 1, Microsoft.Win32.RegistryValueKind.DWord);
                key.SetValue("SystemUsesLightTheme", on ? 0 : 1, Microsoft.Win32.RegistryValueKind.DWord);
            }
            catch { }
        }

        public static bool IsNightMode => NightMode();
        public static void ToggleNightMode() => SetNightMode(!NightMode());
        public static bool IsMuted => SystemVolume.IsMuted();
        public static void ToggleMute() => SystemVolume.SetMute(!SystemVolume.IsMuted());
    }
}
