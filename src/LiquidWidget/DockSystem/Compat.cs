using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.DockSystem.Services
{
    /// <summary>Dock / 菜单栏迁移代码的设置适配层：读写 LiquidWidget 的同一份 settings.json。</summary>
    public sealed class SettingsService
    {
        private readonly SettingsStore _store;

        public SettingsService(SettingsStore store) => _store = store;

        public AppSettings Current => _store.Settings;

        public event EventHandler<AppSettings>? Changed;

        public void Update(Action<AppSettings> change)
        {
            change(Current);
            _store.SaveSoon();
            Changed?.Invoke(this, Current);
        }

        public void NotifyChanged() => Changed?.Invoke(this, Current);
    }

    /// <summary>Dock / 菜单栏迁移代码的主题适配层（墨色 + 蓝色强调色）。</summary>
    public sealed class ThemeService
    {
        private readonly SolidColorBrush _accent = new(Color.FromRgb(0x0A, 0x84, 0xFF));
        private readonly SolidColorBrush _white = new(Colors.White);
        private readonly SolidColorBrush _black = new(Color.FromRgb(0x1D, 0x1D, 0x1F));

        public ThemeService() => TextPrimary = IsLightSystemTheme() ? _black : _white;

        public Brush AccentBrush => _accent;

        public Brush TextPrimary { get; private set; }

        public event EventHandler? ThemeChanged;

        public void Refresh()
        {
            var next = IsLightSystemTheme() ? _black : _white;
            if (ReferenceEquals(next, TextPrimary)) return;
            TextPrimary = next;
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }

        private static bool IsLightSystemTheme()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch { return false; }
        }
    }

    /// <summary>性能画像占位：迁移后的 Dock / 菜单栏始终允许液态玻璃（可通过 ReduceMotion 关闭动效）。</summary>
    public static class PerformanceProfile
    {
        public static bool PreferReducedEffects => false;
    }

    /// <summary>日志适配：迁移代码的诊断信息写到调试输出。</summary>
    public static class AppLogger
    {
        public static void Info(string message) => Debug.WriteLine("[Dock] " + message);
        public static void Warn(string message) => Debug.WriteLine("[Dock][warn] " + message);
        public static void Error(string message, Exception? ex = null) => Debug.WriteLine("[Dock][error] " + message + (ex is null ? "" : " " + ex));
    }
}

namespace LiquidWidget.DockSystem.UI
{
    /// <summary>语言适配：LiquidWidget 仅中文界面。</summary>
    public static class Localization
    {
        public static string CurrentLanguage => "zh-CN";
    }
}
