using System;
using System.Runtime.InteropServices;

namespace LiquidWidget.Services;

public readonly record struct BatterySample(int Percent, bool AcOnline, bool Charging, int MinutesRemaining)
{
    public bool HasBattery => Percent >= 0;

    public string RemainingText()
    {
        if (!HasBattery) return "无电池";
        if (AcOnline && !Charging) return "已充满";
        if (MinutesRemaining <= 0) return AcOnline ? "正在充电" : "剩余时间未知";
        return $"约 {MinutesRemaining / 60} 小时 {MinutesRemaining % 60:00} 分";
    }
}

/// <summary>电池与供电状态：GetSystemPowerStatus，笔记本和台式机都能用（台式机返回无电池）。</summary>
public static class BatteryService
{
    public static BatterySample Read()
    {
        try
        {
            if (!GetSystemPowerStatus(out var status)) return new BatterySample(-1, true, false, -1);
            int percent = status.BatteryLifePercent == 255 ? -1 : status.BatteryLifePercent;
            bool ac = status.ACLineStatus == 1;
            bool charging = status.BatteryFlag != 255 && (status.BatteryFlag & 8) != 0;
            int minutes = status.BatteryLifeTime == -1 ? -1 : status.BatteryLifeTime / 60;
            return new BatterySample(percent, ac, charging, minutes);
        }
        catch
        {
            return new BatterySample(-1, true, false, -1);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemPowerStatus(out PowerStatus status);
}