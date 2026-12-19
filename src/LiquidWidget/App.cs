using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidGlass;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget;

/// <summary>
/// 应用外壳：加载设置、托盘、恢复小组件。进程常驻，关闭窗口不退出。
/// 第二次启动会把控制中心叫出来（单实例由 Program 的 Mutex 保证）。
/// </summary>
internal sealed class App : Application
{
    public static bool Exiting { get; private set; }

    /// <summary>唯一退出入口：先置位再 Shutdown，控制中心据此不再拦截关闭。</summary>
    public static void RequestExit()
    {
        Exiting = true;
        Current?.Shutdown();
    }

    private readonly string[] _args;
    private SettingsStore? _store;
    private WidgetManager? _manager;
    private TrayIcon? _tray;
    private Thread? _listener;
    private EventWaitHandle? _showSignal;
    private HotKey? _hotkey;

    public App(string[] args)
    {
        _args = args;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            LogError(args.Exception);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => LogError(args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogError(args.Exception);
            args.SetObserved();
        };

        GlassDiagnostics.Log = message => System.Diagnostics.Debug.WriteLine("[glass] " + message);

        _store = new SettingsStore();
        var settings = _store.Load();
        if (string.IsNullOrWhiteSpace(settings.City)) settings.City = "北京";

        _manager = new WidgetManager(settings, _store);
        _tray = new TrayIcon(_manager);
        _manager.RestoreVisible();
        ApplyHotKey(settings.HotkeyEnabled);
        SessionEnding += (_, _) => _store?.Flush();

        if (settings.FirstRun)
        {
            settings.FirstRun = false;
            _store.SaveNow();
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => _manager.ShowControlCenter());
        }

        StartSignalListener();

        if (Array.Exists(_args, a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase)))
            _manager.ShowControlCenter();

        StartDiagnosticsIfRequested();
        StartPerfIfRequested();
    }

    /// <summary>--perf：显示全部窗口，采样 6 秒后打印每个玻璃层的帧率与单帧耗时。</summary>
    private void StartPerfIfRequested()
    {
        if (Array.FindIndex(_args, a => a.Equals("--perf", StringComparison.OrdinalIgnoreCase)) < 0) return;

        _manager?.ShowControlCenter();
        var snapshot = new System.Collections.Generic.Dictionary<Window, (long Frames, double Ms, long Captures, double CaptureMs, double MipMs)>();

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        bool sampled = false;
        timer.Tick += (_, _) =>
        {
            if (!sampled)
            {
                sampled = true;
                timer.Interval = TimeSpan.FromSeconds(6);
                foreach (Window window in Windows)
                {
                    if (FindGlass(window) is { } glass)
                        snapshot[window] = (glass.FrameCount, glass.TotalFrameMilliseconds,
                            glass.CaptureCount, glass.TotalCaptureMilliseconds, glass.TotalMipMilliseconds);
                }
                _perfCpuAtStart = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
                _perfWallAtStart = Environment.TickCount64;
                Console.WriteLine($"perf sample start; frameClock={Core.FrameClock.ActiveCount}");
                return;
            }

            timer.Stop();
            foreach (Window window in Windows)
            {
                var glass = FindGlass(window);
                if (glass is null) continue;
                snapshot.TryGetValue(window, out var before);
                long frames = glass.FrameCount - before.Frames;
                double ms = glass.TotalFrameMilliseconds - before.Ms;
                long captures = glass.CaptureCount - before.Captures;
                double captureMs = glass.TotalCaptureMilliseconds - before.CaptureMs;
                double mipMs = glass.TotalMipMilliseconds - before.MipMs;
                Console.WriteLine($"{window.GetType().Name,-22} frames={frames,4} avg={ms / Math.Max(1, frames),5:0.0}ms " +
                                  $"captures={captures,4} capAvg={captureMs / Math.Max(1, captures),5:0.0}ms " +
                                  $"mipAvg={mipMs / Math.Max(1, frames),5:0.0}ms luma={glass.BackdropLuminance:0.00} " +
                                  $"active={glass.IsActive} idle={glass.IdleIntervalMs}ms");
            }
            var cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - _perfCpuAtStart;
            double wall = (Environment.TickCount64 - _perfWallAtStart) / 1000.0;
            Console.WriteLine($"frameClock={Core.FrameClock.ActiveCount}  processCpu={cpu.TotalSeconds / wall * 100:0.0}% of one core over {wall:0}s");
            Shutdown();
        };
        timer.Start();
    }

    private TimeSpan _perfCpuAtStart;
    private long _perfWallAtStart;

    private static LiquidGlass.LiquidGlassLayer? FindGlass(DependencyObject root)
    {
        if (root is LiquidGlass.LiquidGlassLayer layer) return layer;
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var found = FindGlass(VisualTreeHelper.GetChild(root, i));
            if (found is not null) return found;
        }
        return null;
    }

    /// <summary>--diagnose [目录]：把当前窗口的视觉树与渲染图落盘后退出，仅用于开发自检。</summary>
    private void StartDiagnosticsIfRequested()
    {
        int index = Array.FindIndex(_args, a => a.Equals("--diagnose", StringComparison.OrdinalIgnoreCase));
        if (index < 0) return;

        string folder = index + 1 < _args.Length && !_args[index + 1].StartsWith("--", StringComparison.Ordinal)
            ? _args[index + 1]
            : Path.Combine(Path.GetTempPath(), "LiquidWidget-diag");

        // 自检一定要带上控制中心，便于核对排版。
        _manager?.ShowControlCenter();

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            try
            {
                var path = Diagnostics.UiDump.WriteAll(folder);
                Console.WriteLine("ui dump: " + path);
            }
            catch (Exception ex)
            {
                Console.WriteLine("ui dump failed: " + ex);
            }
            Shutdown();
        };
        timer.Start();

        int pageIndex = Array.FindIndex(_args, a => a.Equals("--page", StringComparison.OrdinalIgnoreCase));
        if (pageIndex >= 0 && pageIndex + 1 < _args.Length && int.TryParse(_args[pageIndex + 1], out int page))
        {
            var switchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            switchTimer.Tick += (_, _) =>
            {
                switchTimer.Stop();
                _manager?.SelectControlCenterTab(page);
            };
            switchTimer.Start();
        }
    }

    /// <summary>已有实例收到第二次启动时，把控制中心叫到前台。</summary>
    private void StartSignalListener()
    {
        try
        {
            _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
            _listener = new Thread(() =>
            {
                while (_showSignal is not null && !_showSignal.SafeWaitHandle.IsClosed)
                {
                    try
                    {
                        _showSignal.WaitOne();
                    }
                    catch
                    {
                        return;
                    }
                    Dispatcher.BeginInvoke(DispatcherPriority.Normal, () => _manager?.ShowControlCenter());
                }
            })
            {
                IsBackground = true,
                Name = "LiquidWidget.ShowListener",
            };
            _listener.Start();
        }
        catch
        {
            // 事件创建失败只影响「再次启动唤起窗口」，不阻塞主流程。
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // 先让窗口收尾（便签会在这里提交未落盘的文本），再写设置。
        try { _manager?.Shutdown(); } catch { }
        try { _store?.Flush(); } catch { }
        try { _tray?.Dispose(); } catch { }
        try { _showSignal?.Dispose(); } catch { }
        try { _hotkey?.Dispose(); } catch { }
        base.OnExit(e);
    }

    /// <summary>设置页切换全局快捷键时调用。</summary>
    public static void SetHotKeyEnabled(bool enabled)
    {
        if (Current is App app) app.ApplyHotKey(enabled);
    }

    /// <summary>当前实际可用的快捷键文案（注册失败时是首选组合，方便界面提示）。</summary>
    public static string HotKeyText
    {
        get
        {
            if (Current is App app && app._hotkey is { IsRegistered: true } hotkey && hotkey.Description.Length > 0)
                return hotkey.Description;
            return "Ctrl+Alt+Shift+L";
        }
    }

    private void ApplyHotKey(bool enabled)
    {
        if (!enabled)
        {
            _hotkey?.Unregister();
            return;
        }

        if (_hotkey is null)
        {
            _hotkey = new HotKey();
            _hotkey.Pressed += (_, _) => Dispatcher.BeginInvoke(() => _manager?.ToggleVisibility());
        }

        if (_hotkey.IsRegistered) return;
        if (!_hotkey.Register())
        {
            LogError(new InvalidOperationException("全局快捷键注册失败（候选组合均被占用）"));
        }
    }

    private static void LogError(Exception? exception)
    {
        if (exception is null) return;
        try
        {
            Directory.CreateDirectory(SettingsStore.FolderPath);
            File.AppendAllText(Path.Combine(SettingsStore.FolderPath, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {exception}{Environment.NewLine}");
        }
        catch
        {
            // 日志写不进去也不影响运行。
        }
    }
}
