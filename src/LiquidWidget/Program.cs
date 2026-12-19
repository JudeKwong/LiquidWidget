using System;
using System.Runtime.InteropServices;
using System.Threading;
using LiquidGlass;

namespace LiquidWidget;

/// <summary>
/// 进程入口。WinExe 没有控制台，自检时临时附着到父控制台，
/// 这样 CI / 终端里也能拿到哈希与退出码。
/// </summary>
internal static class Program
{
    internal const string AppDisplayName = "Liquid Widget";
    internal const string VersionText = "1.0.2beta1";
    internal const string MutexName = @"Local\LiquidWidget.SingleInstance";
    internal const string ShowEventName = @"Local\LiquidWidget.Show";

    [STAThread]
    private static int Main(string[] args)
    {
        if (HasFlag(args, "--selftest") || HasFlag(args, "--diagnose") || HasFlag(args, "--perf"))
        {
            AttachParentConsole();
        }

        if (HasFlag(args, "--selftest"))
        {
            var (hash, ok) = GlassSelfTest.Verify();
            Console.WriteLine($"golden hash : {hash}");
            Console.WriteLine($"expected    : {GlassSelfTest.ExpectedHash}");
            Console.WriteLine(ok ? "SELFTEST OK" : "SELFTEST FAILED");
            DetachConsole();
            return ok ? 0 : 1;
        }

        using var mutex = new Mutex(true, MutexName, out bool isFirst);
        if (!isFirst)
        {
            // 已有一个实例：让它把控制中心叫出来，然后自己退出。
            try
            {
                using var show = EventWaitHandle.OpenExisting(ShowEventName);
                show.Set();
            }
            catch
            {
                // 对方还没建好事件就退出，属于竞态，忽略。
            }
            return 0;
        }

        var app = new App(args);
        return app.Run();
    }

    private static bool HasFlag(string[] args, string flag)
    {
        foreach (var arg in args)
            if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeConsole();

    private const int AttachParentProcess = -1;

    private static void AttachParentConsole()
    {
        try
        {
            if (!AttachConsole(AttachParentProcess)) return;
            var stdout = new System.IO.StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
            Console.SetOut(stdout);
            var stderr = new System.IO.StreamWriter(Console.OpenStandardError()) { AutoFlush = true };
            Console.SetError(stderr);
        }
        catch
        {
            // 没有可用控制台时静默失败，退出码仍然有效。
        }
    }

    private static void DetachConsole()
    {
        try { Console.Out.Flush(); } catch { }
        try { FreeConsole(); } catch { }
    }
}
