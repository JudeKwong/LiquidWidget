using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Controls;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>待办的子任务小窗：勾选、删除、添加，改完立即写回待办并刷新卡片。</summary>
public sealed class TodoDetailWindow : Window
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly TodoItem _item;
    private readonly Action _changed;
    private readonly GlassChrome _chrome;
    private readonly StackPanel _list = new();
    private readonly TextBox _input;
    private readonly TextBlock _count = new();

    public TodoDetailWindow(AppSettings settings, SettingsStore store, TodoItem item, Action changed)
    {
        _settings = settings;
        _store = store;
        _item = item;
        _changed = changed;
        _item.Subs ??= new System.Collections.Generic.List<TodoSub>();

        Width = 430;
        Height = 470;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = Ui.TextFont;
        Title = "Liquid Widget 子任务";

        _chrome = new GlassChrome(this, settings, 26, new Thickness(24, 18, 24, 18));
        _chrome.Glass.IdleIntervalMs = 700;
        Content = _chrome.Root;

        var title = Ui.Label("子任务 · " + (item.Text.Length > 16 ? item.Text[..16] + "…" : item.Text), 13.5, _chrome.Ink.Primary, FontWeights.SemiBold);
        title.Margin = new Thickness(0, 0, 40, 0);
        _count.FontSize = 10;
        _count.HorizontalAlignment = HorizontalAlignment.Right;
        _count.Foreground = _chrome.Ink.Tertiary;

        var close = new GlassButton { Icon = IconKind.Close, Width = 30, Height = 30, Pad = 6, Variant = GlassButtonVariant.Ghost, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        close.Click += (_, _) => Close();

        var header = new Grid { Height = 30 };
        header.Children.Add(title);
        header.Children.Add(close);

        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = _list,
            Margin = new Thickness(0, 10, 0, 8),
        };

        _input = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(12, 0, 8, 0),
            FontSize = 11.5,
            FontFamily = Ui.TextFont,
            Foreground = _chrome.Ink.Primary,
            CaretBrush = _chrome.Ink.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 58, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(_input, "新子任务");
        _input.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            Add();
            e.Handled = true;
        };

        var add = new GlassButton
        {
            Text = "添加",
            Height = 28,
            Pad = 10,
            TextSize = 10.5,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        };
        add.Click += (_, _) => Add();

        var addRow = new Grid { Height = 34 };
        addRow.Children.Add(new GlassSurface { CornerRadius = 17 });
        addRow.Children.Add(_input);
        addRow.Children.Add(add);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(scroller, 1);
        Grid.SetRow(addRow, 2);
        root.Children.Add(header);
        root.Children.Add(scroller);
        root.Children.Add(addRow);
        _chrome.Content.Children.Add(root);

        Rebuild();
        Loaded += (_, _) => { _chrome.Activate(settings); _input.Focus(); };
        Closed += (_, _) => _chrome.Deactivate();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        };
    }

    private void Add()
    {
        string text = _input.Text?.Trim() ?? "";
        if (text.Length == 0) return;
        _item.Subs.Add(new TodoSub { Text = text });
        _input.Text = "";
        Save();
    }

    private void Save()
    {
        _store.SaveSoon();
        _changed();
        Rebuild();
    }

    private void Rebuild()
    {
        _list.Children.Clear();
        if (_item.Subs.Count == 0)
        {
            var empty = Ui.Label("还没有子任务，输入后回车或点「添加」。", 10.5, _chrome.Ink.Tertiary);
            empty.Margin = new Thickness(2, 4, 0, 0);
            _list.Children.Add(empty);
            _count.Text = "";
            return;
        }

        int done = 0;
        foreach (var sub in _item.Subs.ToArray())
        {
            if (sub.Done) done++;
            var captured = sub;
            var row = new Grid { Height = 34, Margin = new Thickness(0, 0, 0, 5) };
            row.Children.Add(new GlassSurface { CornerRadius = 13 });

            var toggle = new GlassButton
            {
                Icon = sub.Done ? IconKind.Check : IconKind.Circle,
                Width = 24,
                Height = 24,
                Pad = 4,
                Variant = sub.Done ? GlassButtonVariant.Primary : GlassButtonVariant.Ghost,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0),
            };
            toggle.Click += (_, _) =>
            {
                captured.Done = !captured.Done;
                Save();
            };

            var label = Ui.Label(sub.Text, 11.5, sub.Done ? _chrome.Ink.Tertiary : _chrome.Ink.Primary);
            label.Margin = new Thickness(38, 0, 30, 0);
            label.VerticalAlignment = VerticalAlignment.Center;
            if (sub.Done) label.TextDecorations = TextDecorations.Strikethrough;

            var remove = new GlassButton
            {
                Icon = IconKind.Close,
                Width = 20,
                Height = 20,
                Pad = 3,
                Variant = GlassButtonVariant.Ghost,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
            };
            remove.Click += (_, _) =>
            {
                _item.Subs.Remove(captured);
                Save();
            };

            row.Children.Add(toggle);
            row.Children.Add(label);
            row.Children.Add(remove);
            _list.Children.Add(row);
        }
        _count.Text = $"{done}/{_item.Subs.Count} 完成";
    }
}