using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Controls;
using LiquidWidget.Core;

namespace LiquidWidget.Widgets;

/// <summary>待办卡片：输入回车添加，点圆圈勾选，右侧 × 删除；最多保留 200 条。</summary>
public sealed class TodoWidget : WidgetWindow
{
    private readonly StackPanel _list = new() { Margin = new Thickness(0, 2, 0, 0) };
    private readonly ScrollViewer _scroller;
    private readonly TextBox _input;
    private readonly TextBlock _counter = new();

    public TodoWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Todo, settings, store, 340, 300)
    {
        Glass.IdleIntervalMs = 200;

        _counter.FontSize = 10;
        _counter.HorizontalAlignment = HorizontalAlignment.Right;
        _counter.VerticalAlignment = VerticalAlignment.Center;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("待办", 11, Palette.Tertiary));
        header.Children.Add(_counter);

        _input = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(12, 0, 4, 0),
            FontSize = 12,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            SelectionBrush = Palette.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 38, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(_input, "新待办");
        _input.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            AddFromInput();
            e.Handled = true;
        };

        var add = new GlassButton
        {
            Icon = IconKind.Plus,
            Variant = GlassButtonVariant.Ghost,
            Width = 30,
            Height = 30,
            Pad = 5,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 3, 0),
            ToolTip = "添加",
        };
        System.Windows.Automation.AutomationProperties.SetName(add, "添加待办");
        add.Click += (_, _) => AddFromInput();

        var addRow = new Grid { Height = 34, Margin = new Thickness(0, 8, 0, 4) };
        addRow.Children.Add(new GlassSurface { CornerRadius = 17 });
        addRow.Children.Add(_input);
        addRow.Children.Add(add);

        _scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _list,
            Margin = new Thickness(0, 2, 0, 0),
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(addRow, 1);
        Grid.SetRow(_scroller, 2);
        root.Children.Add(header);
        root.Children.Add(addRow);
        root.Children.Add(_scroller);

        SetContent(root);
        ApplyInk();
        Rebuild();
    }

    private void ApplyInk()
    {
        _input.Foreground = Palette.Primary;
        _input.CaretBrush = Palette.Accent;
        _input.SelectionBrush = Palette.Accent;
        _counter.Foreground = Palette.Tertiary;
    }

    private void AddFromInput()
    {
        string text = _input.Text?.Trim() ?? "";
        if (text.Length == 0) return;

        Settings.Todos.Insert(0, new TodoItem { Text = text });
        if (Settings.Todos.Count > 200) Settings.Todos.RemoveRange(200, Settings.Todos.Count - 200);
        _input.Text = "";
        Save();
        Rebuild();
    }

    private void Save() => Store.SaveSoon();

    private void Rebuild()
    {
        _list.Children.Clear();
        int done = 0;

        foreach (var item in Settings.Todos)
        {
            if (item.Done) done++;
            _list.Children.Add(BuildRow(item));
        }

        if (Settings.Todos.Count == 0)
        {
            var empty = Ui.Label("还没有待办，输入后按回车添加。", 10.5, Palette.Tertiary);
            empty.Margin = new Thickness(2, 8, 0, 0);
            _list.Children.Add(empty);
        }

        _counter.Text = Settings.Todos.Count == 0 ? "" : $"{done}/{Settings.Todos.Count} 完成";
        _counter.Foreground = Palette.Tertiary;
    }

    private FrameworkElement BuildRow(TodoItem item)
    {
        var row = new Grid { Height = 30, Margin = new Thickness(0, 0, 0, 4) };
        row.Children.Add(new GlassSurface { CornerRadius = 12 });

        var check = new GlassButton
        {
            Width = 22,
            Height = 22,
            Pad = 3,
            Variant = GlassButtonVariant.Ghost,
            Icon = item.Done ? IconKind.Check : IconKind.Circle,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(5, 0, 0, 0),
            ToolTip = item.Done ? "标记未完成" : "标记完成",
        };
        System.Windows.Automation.AutomationProperties.SetName(check, item.Text);
        check.Click += (_, _) =>
        {
            item.Done = !item.Done;
            Save();
            Rebuild();
        };

        var text = Ui.Label(item.Text, 11.5, item.Done ? Palette.Tertiary : Palette.Primary);
        text.Margin = new Thickness(32, 0, 30, 0);
        text.VerticalAlignment = VerticalAlignment.Center;
        if (item.Done) text.TextDecorations = TextDecorations.Strikethrough;

        var remove = new GlassButton
        {
            Icon = IconKind.Close,
            Width = 20,
            Height = 20,
            Pad = 3,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 5, 0),
            ToolTip = "删除",
        };
        System.Windows.Automation.AutomationProperties.SetName(remove, "删除 " + item.Text);
        remove.Click += (_, _) =>
        {
            Settings.Todos.Remove(item);
            Save();
            Rebuild();
        };

        row.Children.Add(check);
        row.Children.Add(text);
        row.Children.Add(remove);
        return row;
    }

    protected override void OnSettingsApplied() => ApplyInk();
}