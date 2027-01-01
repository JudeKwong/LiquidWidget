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
        if (Current is App app) app.CloseDockWindows();
        Current?.Shutdown();
    }

    private readonly string[] _args;
    private SettingsStore? _store;
    private WidgetManager? _manager;
    private TrayIcon? _tray;
    private Thread? _listener;
    private EventWaitHandle? _showSignal;
    private HotKey? _hotkey;
    private LiquidWidget.DockSystem.Services.SettingsService? _dockSettings;
    private LiquidWidget.DockSystem.Services.ThemeService? _dockTheme;
    private LiquidWidget.DockSystem.UI.DockWindow? _dockWindow;
    private LiquidWidget.DockSystem.UI.MenuBarWindow? _menuBarWindow;
    private OnboardingWindow? _onboarding;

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
        LiquidWidget.DockSystem.Services.DockAppInfo.SetCustomIcons(settings.DockCustomIcons);
        GlassMenuWindow.Settings = settings;
        GlassTextMenu.Install();
        _dockSettings = new LiquidWidget.DockSystem.Services.SettingsService(_store);
        _dockTheme = new LiquidWidget.DockSystem.Services.ThemeService();
        _store.Saved += OnStoreSaved;
        _manager = new WidgetManager(settings, _store);
        _tray = new TrayIcon(_manager);
        var firstRun = settings.FirstRun;
        if (!firstRun)
        {
            _manager.RestoreVisible();
            SyncDockWindows();
        }
        ApplyHotKey(settings.HotkeyEnabled);
        SessionEnding += (_, _) => _store?.Flush();
        SubscribeSessionEvents();

        if (firstRun)
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, ShowOnboarding);

        StartSignalListener();

        if (!firstRun && Array.Exists(_args, a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase)))
            _manager.ShowControlCenter();

        StartDiagnosticsIfRequested();
        StartPerfIfRequested();
    }

    private void OnStoreSaved(object? sender, EventArgs e)
    {
        if (_store is not null)
            LiquidWidget.DockSystem.Services.DockAppInfo.SetCustomIcons(_store.Settings.DockCustomIcons);
        _dockTheme?.Refresh();
        _dockSettings?.NotifyChanged();
        SyncDockWindows();
    }

    /// <summary>首次启动：先询问 Dock / 顶部菜单栏 / 桌面小组件是否开启，确认后再创建对应窗口。</summary>
    private void ShowOnboarding()
    {
        if (_store is null || _manager is null) return;
        if (_onboarding is { IsLoaded: true })
        {
            _onboarding.Activate();
            return;
        }
        var window = new OnboardingWindow(_store.Settings, _store, () => _manager?.RestoreVisible());
        _onboarding = window;
        window.Closed += (_, _) => { if (ReferenceEquals(_onboarding, window)) _onboarding = null; };
        window.Show();
        window.Activate();
    }

    /// <summary>Dock / 顶部菜单栏：按设置创建或关闭配套窗口（默认都关闭）。</summary>
    private void SyncDockWindows()
    {
        if (_dockSettings is null || _dockTheme is null) return;
        var s = _dockSettings.Current;
        if (s.DockEnabled)
        {
            if (_dockWindow is null)
            {
                var w = new LiquidWidget.DockSystem.UI.DockWindow(_dockSettings, _dockTheme, () =>
                {
                    _manager?.ShowControlCenter();
                    _manager?.SelectControlCenterTab(5);
                });
                _dockWindow = w;
                w.Closed += (_, _) => { if (ReferenceEquals(_dockWindow, w)) _dockWindow = null; };
                w.Show();
            }
        }
        else if (_dockWindow is { } oldDock)
        {
            _dockWindow = null;
            try { oldDock.Close(); } catch { }
        }

        if (s.MenuBarEnabled)
        {
            if (_menuBarWindow is null)
            {
                var actions = new LiquidWidget.DockSystem.UI.MenuBarActions
                {
                    OpenSettings = () => _manager?.ShowControlCenter(),
                    ToggleDockEnabled = () => _dockSettings?.Update(x => x.DockEnabled = !x.DockEnabled),
                    ToggleMenuBarEnabled = () => _dockSettings?.Update(x => x.MenuBarEnabled = !x.MenuBarEnabled),
                    ExitApplication = RequestExit,
                    IsIslandVisible = () => false,
                    GetIslandCard = null,
                };
                var w = new LiquidWidget.DockSystem.UI.MenuBarWindow(_dockSettings, _dockTheme, actions);
                _menuBarWindow = w;
                w.Closed += (_, _) => { if (ReferenceEquals(_menuBarWindow, w)) _menuBarWindow = null; };
                w.Show();
            }
        }
        else if (_menuBarWindow is { } oldBar)
        {
            _menuBarWindow = null;
            try { oldBar.Close(); } catch { }
        }
    }

    private void CloseDockWindows()
    {
        var dock = _dockWindow;
        _dockWindow = null;
        try { dock?.Close(); } catch { }
        var bar = _menuBarWindow;
        _menuBarWindow = null;
        try { bar?.Close(); } catch { }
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
        if (Array.Exists(_args, a => a.Equals("--launchpad", StringComparison.OrdinalIgnoreCase))
            && _dockSettings is not null && _dockTheme is not null)
        {
            var launchpad = new LiquidWidget.DockSystem.UI.LaunchpadWindow(_dockSettings, _dockTheme);
            launchpad.Show();
            launchpad.Activate();
            launchpad.FocusSearch();
        }
        if (Array.Exists(_args, a => a.Equals("--background-apps", StringComparison.OrdinalIgnoreCase))
            && _menuBarWindow is not null)
            Console.WriteLine("background apps: " + _menuBarWindow.ProbeBackgroundApps());
        if (Array.Exists(_args, a => a.Equals("--onboarding-accept", StringComparison.OrdinalIgnoreCase)))
        {
            var acceptTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            acceptTimer.Tick += (_, _) =>
            {
                acceptTimer.Stop();
                _onboarding?.ConfirmForTest();
            };
            acceptTimer.Start();
        }
        Console.WriteLine($"render: {Core.GpuInfo.Describe()} · 硬件加速={(Core.GpuInfo.Active ? "开" : "关")}");
        if (_dockSettings is not null)
        {
            var ds = _dockSettings.Current;
            Console.WriteLine($"dock: icon={ds.DockIconSize:0.##} spacing={ds.DockIconSpacing:0.##} customIcons={ds.DockCustomIcons?.Count ?? 0}");
        }
        if (Array.Exists(_args, a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase)))
            Dispatcher.BeginInvoke(new Action(() => _tray?.OpenMenuForTest()));

        // --overlap：把控制中心压到时钟卡片上，验证"下层玻璃补回背景"的补丁确实生效。
        if (Array.Exists(_args, a => a.Equals("--overlap", StringComparison.OrdinalIgnoreCase)) && _manager is not null)
        {
            var overlapTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            overlapTimer.Tick += (_, _) =>
            {
                overlapTimer.Stop();
                if (!_manager.Windows.TryGetValue(Core.WidgetId.Clock, out var card)) return;
                foreach (Window open in Windows)
                {
                    if (open is not Shell.ControlCenterWindow center) continue;
                    center.Left = card.Left + 40;
                    center.Top = card.Top + 30;
                }
            };
            overlapTimer.Start();
        }
        // 右键菜单自检：确认菜单项模型能组装；带 --menu 时真的弹一个供截图核对玻璃与圆角。
        try
        {
            var items = new System.Collections.Generic.List<Shell.GlassMenuItem>
            {
                Shell.GlassMenuItem.Item("自检项", () => { }),
                Shell.GlassMenuItem.Separator(),
                Shell.GlassMenuItem.Sub("子菜单", Shell.GlassMenuItem.Item("子项", () => { })),
            };
            Console.WriteLine("menu items: " + items.Count);
            if (Array.Exists(_args, a => a.Equals("--menu", StringComparison.OrdinalIgnoreCase)))
            {
                var area = Core.Native.PrimaryMonitor().Work;
                var point = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
                Dispatcher.BeginInvoke(new Action(() => Shell.GlassMenuWindow.ShowWithSubmenu(items, point, 2)));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("menu failed: " + ex.Message);
        }

        // --cards：把全部卡片都打开一次，验证 18 张卡片的构造与排版。
        // 设置窗口同时开几十块玻璃会拖慢自检，用 --only <卡片名> 逐张看。
        bool withCards = Array.Exists(_args, a => a.Equals("--cards", StringComparison.OrdinalIgnoreCase));
        // --only 天气：只打开一张卡片与它的设置窗口，逐张核对排版（避免同时开几十块玻璃）。
        int onlyIndex = Array.FindIndex(_args, a => a.Equals("--only", StringComparison.OrdinalIgnoreCase));
        if (onlyIndex >= 0 && onlyIndex + 1 < _args.Length && _manager is not null)
        {
            string name = _args[onlyIndex + 1];
            foreach (var id in Shell.WidgetInfo.Order)
            {
                if (!string.Equals(Shell.WidgetInfo.Name(id), name, StringComparison.OrdinalIgnoreCase)) continue;
                var window = _manager.EnsureWindow(id);
                window.Show();
                window.OpenSettings();
                break;
            }
        }

        if (withCards && _manager is not null)
        {
            var cardsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            cardsTimer.Tick += (_, _) =>
            {
                cardsTimer.Stop();
                foreach (var id in Shell.WidgetInfo.Order)
                {
                    try
                    {
                        var window = _manager.EnsureWindow(id);
                        window.Show();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"card {id} failed: {ex.Message}");
                    }
                }
            };
            cardsTimer.Start();
        }

        // 高优先级：同时开着十几块玻璃时，Background 级定时器会被渲染队列饿死。
        var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(withCards ? 7 : 3) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            try
            {
                if (Array.Exists(_args, a => a.Equals("--probe-flyouts", StringComparison.OrdinalIgnoreCase))
                    && _menuBarWindow is not null)
                    Console.WriteLine("flyouts: " + _menuBarWindow.ProbeFlyouts());
                if (Array.Exists(_args, a => a.Equals("--probe-dock", StringComparison.OrdinalIgnoreCase))
                    && _dockWindow is not null)
                    Console.WriteLine("dock layout: " + _dockWindow.ProbeLayout());
                if (Array.Exists(_args, a => a.Equals("--probe-menus", StringComparison.OrdinalIgnoreCase))
                    && _menuBarWindow is not null)
                {
                    var opened = _menuBarWindow.ProbeOpenNetworkFlyout();
                    var barHandle = new System.Windows.Interop.WindowInteropHelper(_menuBarWindow).Handle;
                    var dockHandle = _dockWindow is null ? IntPtr.Zero
                        : new System.Windows.Interop.WindowInteropHelper(_dockWindow).Handle;
                    Console.WriteLine($"menu probe: opened={opened} onBarDismiss={LiquidWidget.DockSystem.UI.MenuDismissMonitor.ShouldDismissForRoot(barHandle)} onDockDismiss={LiquidWidget.DockSystem.UI.MenuDismissMonitor.ShouldDismissForRoot(dockHandle)}");
                    LiquidWidget.DockSystem.UI.MenuDismissMonitor.DismissAllForTest();
                    Console.WriteLine($"menu probe: activeOpenAfterOutside={_menuBarWindow.ProbeActiveMenuOpen}");
                }
                var path = Diagnostics.UiDump.WriteAll(folder);
                Console.WriteLine("ui dump: " + path);
                Console.WriteLine($"backdrop patches: {Shell.GlassChrome.PatchCount}");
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
        try { _store!.Saved -= OnStoreSaved; } catch { }
        CloseDockWindows();
        // 先让窗口收尾（便签会在这里提交未落盘的文本），再写设置。
        try { _manager?.Shutdown(); } catch { }
        try { GlassMenuWindow.Shutdown(); } catch { }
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

    /// <summary>锁屏、休眠时停掉抓屏，回来再恢复；避免对着黑屏做合成。</summary>
    private void SubscribeSessionEvents()
    {
        try
        {
            Microsoft.Win32.SystemEvents.SessionSwitch += (_, e) =>
            {
                if (e.Reason is Microsoft.Win32.SessionSwitchReason.SessionLock
                    or Microsoft.Win32.SessionSwitchReason.SessionLogoff
                    or Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect)
                    Dispatcher.BeginInvoke(() => _manager?.SuspendCapture());
                else
                    Dispatcher.BeginInvoke(() => _manager?.ResumeCapture());
            };
            Microsoft.Win32.SystemEvents.PowerModeChanged += (_, e) =>
            {
                if (e.Mode == Microsoft.Win32.PowerModes.Suspend) Dispatcher.BeginInvoke(() => _manager?.SuspendCapture());
                else if (e.Mode == Microsoft.Win32.PowerModes.Resume) Dispatcher.BeginInvoke(() => _manager?.ResumeCapture());
            };
        }
        catch
        {
            // 某些精简系统没有会话事件，忽略即可。
        }
    }

    /// <summary>窗口之外也能发一条玻璃通知（计时器、番茄钟、更新）。</summary>
    public static void Notify(string title, string text)
    {
        if (Current is App app) app._manager?.Notify(title, text);
    }

    /// <summary>换渲染后端必须重启：先退出，再等 2 秒启动新实例（避免撞上单实例互斥）。</summary>
    public static void Restart()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe))
            {
                var script = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "LiquidWidget-restart.cmd");
                System.IO.File.WriteAllText(script, string.Join("\r\n",
                    "@echo off",
                    "timeout /t 2 /nobreak > nul",
                    "start \"\" \"" + exe + "\"",
                    "del \"%~f0\""));
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c \"" + script + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
                });
            }
        }
        catch
        {
            // 启动脚本失败时仍然退出，用户可以手动再打开。
        }
        RequestExit();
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
