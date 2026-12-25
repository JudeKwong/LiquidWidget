using System;
using System.Diagnostics;
using System.Linq;
using LiquidWidget.Core;

namespace LiquidWidget.Services;

/// <summary>
/// 智能帧率的"导演"：远程桌面、电池供电、正在开视频会议时把玻璃抓屏频率降下来，
/// 其余时候保持原样。每 3 秒评估一次，结果通过 LiquidGlassLayer.IdleMultiplier 生效。
/// </summary>
public static class PowerDirector
{
    private static readonly string[] MeetingApps =
    {
        "Teams", "ms-teams", "Zoom", "wemeetapp", "WeMeet", "Webex", "WebexMeeting", "DingTalk", "Feishu", "Lark", "TencentMeeting",
    };

    private static DateTime _evaluatedAt = DateTime.MinValue;
    private static double _factor = 1;

    public static double Factor
    {
        get
        {
            Refresh();
            return _factor;
        }
    }

    public static string Reason { get; private set; } = "";

    public static void Refresh(bool force = false)
    {
        if (!force && (DateTime.UtcNow - _evaluatedAt).TotalSeconds < 3) return;
        _evaluatedAt = DateTime.UtcNow;

        double factor = 1;
        var reasons = new System.Collections.Generic.List<string>();

        try
        {
            if (Native.IsRemoteSession) { factor *= 2; reasons.Add("远程桌面"); }
        }
        catch { }

        try
        {
            var battery = BatteryService.Read();
            if (battery.HasBattery && !battery.AcOnline) { factor *= 1.5; reasons.Add("电池供电"); }
        }
        catch { }

        try
        {
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    if (!MeetingApps.Contains(process.ProcessName, StringComparer.OrdinalIgnoreCase)) continue;
                    factor *= 1.4;
                    reasons.Add("会议程序");
                    break;
                }
            }
        }
        catch { }

        _factor = Math.Clamp(factor, 1, 4);
        Reason = reasons.Count == 0 ? "正常" : string.Join(" · ", reasons);
    }
}