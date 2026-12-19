using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace LiquidWidget.Core;

/// <summary>
/// 欠阻尼弹簧：a = ω²(target − x) − 2ζω·v，与液态玻璃 Skill 的数值表一致。
/// 位移单位是「控件宽度的比例」，不随像素变化。
/// </summary>
public sealed class Spring
{
    public double Value;
    public double Target;
    public double Velocity;
    public double Omega = 28;
    public double Zeta = 0.78;

    public Spring() { }

    public Spring(double omega, double zeta, double value = 0)
    {
        Omega = omega;
        Zeta = zeta;
        Value = value;
        Target = value;
    }

    /// <summary>推进一帧，返回是否仍在运动。</summary>
    public bool Step(double dt)
    {
        dt = Math.Clamp(dt, 0, 0.04);
        if (dt <= 0) return Math.Abs(Target - Value) + Math.Abs(Velocity) * 0.02 >= 0.00065;

        int steps = Math.Max(1, (int)Math.Ceiling(dt * 240));
        double h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            double a = Omega * Omega * (Target - Value) - 2 * Omega * Zeta * Velocity;
            Velocity += a * h;
            Value += Velocity * h;
        }

        if (Math.Abs(Target - Value) + Math.Abs(Velocity) * 0.02 < 0.00065)
        {
            Value = Target;
            Velocity = 0;
            return false;
        }
        return true;
    }

    public void Snap() { Value = Target; Velocity = 0; }

    public void Kick(double velocity)
    {
        Velocity = Math.Clamp(velocity, -80, 80);
    }

    public static Spring ForPress() => new(28, 0.78);
    public static Spring ForRelease() => new(20, 0.59);
    public static Spring ForPulse() => new(32, 0.325);
}

/// <summary>需要逐帧推进的对象；返回 false 表示静止，可从帧时钟摘掉。</summary>
public interface IFrameTicker
{
    bool Tick(double dt);
}

/// <summary>
/// 全局帧时钟：所有弹簧共用一个 CompositionTarget.Rendering 订阅，
/// 没有动画时完全退订，静止不烧 CPU。
/// </summary>
public static class FrameClock
{
    private static readonly List<IFrameTicker> Items = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static double _last;
    private static bool _hooked;

    public static int ActiveCount => Items.Count;

    public static void Add(IFrameTicker item)
    {
        if (Items.Contains(item)) return;
        Items.Add(item);
        Hook();
    }

    public static void Remove(IFrameTicker item) => Items.Remove(item);

    private static void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        _last = Clock.Elapsed.TotalSeconds;
        CompositionTarget.Rendering += OnRendering;
    }

    private static void OnRendering(object? sender, EventArgs e)
    {
        double now = Clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - _last, 0, 0.04);
        _last = now;
        if (dt <= 0) return;

        for (int i = Items.Count - 1; i >= 0; i--)
        {
            bool alive;
            try { alive = Items[i].Tick(dt); }
            catch { alive = false; }
            if (!alive) Items.RemoveAt(i);
        }

        if (Items.Count == 0 && _hooked)
        {
            CompositionTarget.Rendering -= OnRendering;
            _hooked = false;
        }
    }

    /// <summary>系统「显示动画」开关关闭时，所有弹簧直接到位。</summary>
    public static bool ReduceMotion => !SystemParameters.ClientAreaAnimation;
}
