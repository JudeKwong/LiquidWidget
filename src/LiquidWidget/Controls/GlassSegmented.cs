using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

/// <summary>
/// 玻璃分段栏：槽是玻璃槽，选中片是一枚会滑动的小玻璃。
/// 切换用 39/0.86 跟手、17.8/0.85 吸附；松手才提交选中，经过不提交。
/// </summary>
public class GlassSegmented : System.Windows.Controls.Control, IFrameTicker
{
    public static readonly DependencyProperty SelectedIndexProperty = DependencyProperty.Register(
        nameof(SelectedIndex), typeof(int), typeof(GlassSegmented),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedIndexChanged));

    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items), typeof(string[]), typeof(GlassSegmented),
        new FrameworkPropertyMetadata(Array.Empty<string>(), FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, OnItemsChanged));

    public static readonly DependencyProperty TextSizeProperty = DependencyProperty.Register(
        nameof(TextSize), typeof(double), typeof(GlassSegmented),
        new FrameworkPropertyMetadata(12.5, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly Spring _x = new(39, 0.86);
    private readonly Spring _width = new(39, 0.86);
    private int _hoverIndex = -1;
    private bool _dragging;
    private int _dragIndex = -1;

    public GlassSegmented()
    {
        Focusable = true;
        IsTabStop = true;
        Height = 42;
        Cursor = Cursors.Hand;
        SnapsToDevicePixels = true;
    }

    public int SelectedIndex
    {
        get => (int)GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public string[] Items
    {
        get => (string[])GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public double TextSize
    {
        get => (double)GetValue(TextSizeProperty);
        set => SetValue(TextSizeProperty, value);
    }

    public event EventHandler? SelectionChanged;

    protected override AutomationPeer OnCreateAutomationPeer() => new GlassSegmentedAutomationPeer(this);

    private static void OnItemsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (GlassSegmented)d;
        control.SnapPill();
        control.InvalidateVisual();
    }

    private static void OnSelectedIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (GlassSegmented)d;
        control.SelectionChanged?.Invoke(control, EventArgs.Empty);
        control.AnimatePill();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsNaN(Width)
            ? (double.IsInfinity(availableSize.Width) ? 360 : availableSize.Width)
            : Width;
        double height = double.IsNaN(Height) ? 42 : Height;
        if (height > availableSize.Height && !double.IsInfinity(availableSize.Height)) height = availableSize.Height;
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ink = Ink.PaletteOf(this);
        double w = ActualWidth, h = ActualHeight;
        var items = Items;
        if (w < 20 || h < 12 || items.Length == 0) return;

        GlassDraw.Plate(dc, new Rect(0, 0, w, h), h / 2, ink, 0);

        double slotWidth = w / items.Length;
        double pillWidth = Math.Max(0, _width.Value);
        double pillX = _x.Value;
        if (pillWidth > 1)
        {
            var pill = new Rect(pillX, 3, pillWidth, h - 6);
            double radius = pill.Height / 2;
            dc.DrawRoundedRectangle(ink.AccentSoft, null, pill, radius, radius);
            var accent = ink.Accent.Color;
            accent.A = 0x66;
            dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(accent), 1), pill, radius, radius);
            var gloss = new LinearGradientBrush(Color.FromArgb(0x55, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90);
            dc.DrawRoundedRectangle(gloss, null, new Rect(pill.X + 1, pill.Y + 1, Math.Max(0, pill.Width - 2), pill.Height * 0.55), radius, radius);
        }

        for (int i = 0; i < items.Length; i++)
        {
            bool selected = i == SelectedIndex;
            var brush = selected ? ink.Primary : ink.Secondary;
            if (!selected && i == _hoverIndex) brush = ink.Primary;
            var format = GlassDraw.Format(items[i], TextSize, selected ? FontWeights.SemiBold : FontWeights.Normal, brush, this);
            double x = slotWidth * i + (slotWidth - format.WidthIncludingTrailingWhitespace) / 2;
            dc.DrawText(format, new Point(x, (h - format.Height) / 2));
        }

        if (IsKeyboardFocused) GlassDraw.FocusRing(dc, new Rect(0, 0, w, h), h / 2, ink);
    }

    private (double X, double Width) SlotOf(int index)
    {
        int count = Math.Max(1, Items.Length);
        double slot = ActualWidth / count;
        return (slot * index + 3, Math.Max(0, slot - 6));
    }

    private void SnapPill()
    {
        var (x, width) = SlotOf(SelectedIndex);
        _x.Value = _x.Target = x;
        _width.Value = _width.Target = width;
    }

    private void AnimatePill()
    {
        var (x, width) = SlotOf(SelectedIndex);
        _x.Omega = 39; _x.Zeta = 0.86; _x.Target = x;
        _width.Omega = 39; _width.Zeta = 0.86; _width.Target = width;
        if (FrameClock.ReduceMotion)
        {
            SnapPill();
            InvalidateVisual();
            return;
        }
        FrameClock.Add(this);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (_width.Value <= 1) SnapPill();
        else
        {
            var (x, width) = SlotOf(SelectedIndex);
            _x.Target = x;
            _width.Target = width;
            FrameClock.Add(this);
        }
    }

    public bool Tick(double dt)
    {
        bool moving = _x.Step(dt);
        moving |= _width.Step(dt);
        InvalidateVisual();
        return moving;
    }

    private int IndexAt(Point point)
    {
        int count = Math.Max(1, Items.Length);
        double slot = ActualWidth / count;
        return Math.Clamp((int)(point.X / slot), 0, count - 1);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (Items.Length == 0) return;
        _dragging = true;
        CaptureMouse();
        _dragIndex = IndexAt(e.GetPosition(this));
        SelectedIndex = _dragIndex;
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = IndexAt(e.GetPosition(this));
        if (index != _hoverIndex)
        {
            _hoverIndex = index;
            InvalidateVisual();
        }
        if (_dragging && index != _dragIndex)
        {
            _dragIndex = index;
            SelectedIndex = index;
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _dragging = false;
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _dragging = false;
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverIndex = -1;
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int next = SelectedIndex;
        switch (e.Key)
        {
            case Key.Left: next--; break;
            case Key.Right: next++; break;
            case Key.Home: next = 0; break;
            case Key.End: next = Items.Length - 1; break;
            default:
                base.OnKeyDown(e);
                return;
        }
        SelectedIndex = Math.Clamp(next, 0, Math.Max(0, Items.Length - 1));
        e.Handled = true;
    }
}

/// <summary>分段栏的自动化入口：读屏能读到「页面切换」这个 Tab 控件。</summary>
internal sealed class GlassSegmentedAutomationPeer : FrameworkElementAutomationPeer
{
    public GlassSegmentedAutomationPeer(GlassSegmented owner) : base(owner) { }

    protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore() =>
        System.Windows.Automation.Peers.AutomationControlType.Tab;

    protected override string GetClassNameCore() => "GlassSegmented";

    protected override string GetNameCore()
    {
        var name = System.Windows.Automation.AutomationProperties.GetName(Owner);
        return string.IsNullOrEmpty(name) ? "页面切换" : name;
    }
}
