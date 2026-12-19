using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;

namespace LiquidWidget.Widgets;

/// <summary>
/// 剪贴板历史：只保存在内存里（最多 12 条），复制文字后自动出现，点击回写剪贴板。
/// 默认关闭，可在控制中心打开。
/// </summary>
public sealed class ClipboardWidget : WidgetWindow
{
    private const int MaxItems = 12;
    private readonly List<string> _items = new();
    private readonly StackPanel _list = new();
    private readonly ScrollViewer _scroller;
    private readonly TextBlock _status = new();
    private readonly DispatcherTimer _poll;
    private string? _lastText;
    private string _flash = "";

    public ClipboardWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Clipboard, settings, store, 340, 260)
    {
        Glass.IdleIntervalMs = 250;

        _status.FontSize = 10;
        _status.HorizontalAlignment = HorizontalAlignment.Right;
        _status.VerticalAlignment = VerticalAlignment.Center;

        var clear = new GlassButton
        {
            Text = "清空",
            Variant = GlassButtonVariant.Ghost,
            Height = 26,
            Pad = 10,
            TextSize = 10,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(clear, "清空剪贴板历史");
        clear.Click += (_, _) =>
        {
            _items.Clear();
            _flash = "已清空";
            Rebuild();
        };

        var header = new Grid { Height = 26 };
        header.Children.Add(Ui.Label("剪贴板", 11, Palette.Tertiary));
        header.Children.Add(_status);
        header.Children.Add(clear);

        _scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _list,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(_scroller, 1);
        root.Children.Add(header);
        root.Children.Add(_scroller);

        SetContent(root);
        ApplyInk();
        Rebuild();

        _poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _poll.Tick += (_, _) => Poll();
        _poll.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Poll(); _poll.Start(); } else _poll.Stop(); };

        try
        {
            if (Clipboard.ContainsText()) _lastText = Clipboard.GetText();
        }
        catch
        {
            // 剪贴板被其他程序占用时忽略。
        }
    }

    private void ApplyInk()
    {
        _status.Foreground = Palette.Tertiary;
    }

    private void Poll()
    {
        try
        {
            if (!Clipboard.ContainsText()) return;
            string text = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(text) || text == _lastText) return;
            _lastText = text;
            if (text.Length > 4000) text = text[..4000];

            _items.RemoveAll(t => string.Equals(t, text, StringComparison.Ordinal));
            _items.Insert(0, text);
            while (_items.Count > MaxItems) _items.RemoveAt(_items.Count - 1);
            _flash = "";
            Rebuild();
        }
        catch
        {
            // 剪贴板暂时不可读时跳过这一轮。
        }
    }

    private void Rebuild()
    {
        _list.Children.Clear();

        if (_items.Count == 0)
        {
            var empty = Ui.Label("复制一段文字，它会出现在这里。", 10.5, Palette.Tertiary);
            empty.Margin = new Thickness(2, 8, 0, 0);
            _list.Children.Add(empty);
            _status.Text = "";
            return;
        }

        foreach (var item in _items)
            _list.Children.Add(BuildRow(item));

        _status.Text = string.IsNullOrEmpty(_flash) ? $"{_items.Count} 条" : _flash;
        _status.Foreground = Palette.Tertiary;
    }

    private FrameworkElement BuildRow(string text)
    {
        var row = new Grid { Height = 30, Margin = new Thickness(0, 0, 0, 4), Cursor = Cursors.Hand };
        row.Children.Add(new GlassSurface { CornerRadius = 12 });

        var label = Ui.Label(text.Replace("\r", " ").Replace("\n", " "), 10.5, Palette.Secondary);
        label.Margin = new Thickness(10, 0, 8, 0);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(label);

        System.Windows.Automation.AutomationProperties.SetName(row, text.Length > 60 ? text[..60] : text);
        row.MouseLeftButtonUp += (_, e) =>
        {
            try
            {
                Clipboard.SetText(text);
                _lastText = text;
                _flash = "已复制";
                Rebuild();
            }
            catch
            {
                _flash = "复制失败";
                Rebuild();
            }
            e.Handled = true;
        };

        return row;
    }

    protected override void OnSettingsApplied() => ApplyInk();

    public override void Shutdown()
    {
        _poll.Stop();
        base.Shutdown();
    }
}