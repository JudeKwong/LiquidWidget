using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace LiquidWidget.Core;

/// <summary>
/// 全局快捷键：显示/隐藏全部卡片。
/// Ctrl+Alt+L 常被截图/聊天软件占用，所以按候选表依次尝试，注册到消息专用窗口。
/// </summary>
public sealed class HotKey : IDisposable
{
    private const int WmHotKey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;
    private const int Id = 0x4C57; // 'LW'

    private static readonly (uint Modifiers, uint VirtualKey, string Label)[] Candidates =
    {
        (ModControl | ModAlt | ModShift | ModNoRepeat, 0x4C, "Ctrl+Alt+Shift+L"),
        (ModControl | ModAlt | ModShift | ModNoRepeat, 0x57, "Ctrl+Alt+Shift+W"),
        (ModWin | ModAlt | ModNoRepeat, 0x4C, "Win+Alt+L"),
    };

    private readonly int _id;
    private readonly (uint Modifiers, uint VirtualKey, string Label)[] _candidates;
    private HwndSource? _source;
    private bool _registered;

    public HotKey() : this(Id, Candidates) { }

    /// <summary>单张卡片的快捷键：一个组合，一个独立 id。</summary>
    public HotKey(int id, uint modifiers, uint virtualKey, string label)
        : this(id, new[] { (modifiers | ModNoRepeat, virtualKey, label) }) { }

    private HotKey(int id, (uint Modifiers, uint VirtualKey, string Label)[] candidates)
    {
        _id = id;
        _candidates = candidates;
    }

    public bool IsRegistered => _registered;

    /// <summary>实际注册成功的组合；失败时为空。</summary>
    public string Description { get; private set; } = "";

    public event EventHandler? Pressed;

    public bool Register()
    {
        if (_registered) return true;

        try
        {
            var parameters = new HwndSourceParameters("LiquidWidgetHotKeyWindow")
            {
                WindowStyle = 0,
                Width = 0,
                Height = 0,
                ParentWindow = new IntPtr(-3), // HWND_MESSAGE
            };
            _source = new HwndSource(parameters);
            _source.AddHook(WndProc);
        }
        catch
        {
            DisposeSource();
            return false;
        }

        foreach (var candidate in Candidates)
        {
            if (!RegisterHotKey(_source.Handle, _id, candidate.Modifiers, candidate.VirtualKey)) continue;
            Description = candidate.Label;
            _registered = true;
            return true;
        }

        DisposeSource();
        return false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WmHotKey || wParam != (IntPtr)_id) return IntPtr.Zero;
        handled = true;
        Pressed?.Invoke(this, EventArgs.Empty);
        return IntPtr.Zero;
    }

    public void Unregister()
    {
        if (_registered && _source is not null)
        {
            try { UnregisterHotKey(_source.Handle, _id); } catch { }
        }
        _registered = false;
        Description = "";
        DisposeSource();
    }

    private void DisposeSource()
    {
        if (_source is null) return;
        try
        {
            _source.RemoveHook(WndProc);
            _source.Dispose();
        }
        catch
        {
            // 窗口已销毁时忽略。
        }
        _source = null;
    }

    public void Dispose() => Unregister();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
