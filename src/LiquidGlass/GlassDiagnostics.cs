using System;

namespace LiquidGlass;

/// <summary>
/// 库的诊断出口。默认什么都不做，宿主可以接上自己的日志：
/// <code>GlassDiagnostics.Log = message => Console.WriteLine(message);</code>
/// 库本身不依赖任何日志框架。
/// </summary>
public static class GlassDiagnostics
{
    /// <summary>非致命警告（抓屏失败、窗口无法排除出捕获等）。</summary>
    public static Action<string>? Log { get; set; }

    internal static void Warn(string message)
    {
        try
        {
            Log?.Invoke(message);
        }
        catch
        {
            // 日志实现自身的异常不能影响渲染
        }
    }
}