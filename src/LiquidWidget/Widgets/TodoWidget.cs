using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 待办：回车添加，点圆圈勾选，右侧 × 删除。
/// 右键一行可以设优先级、截止日期、重复规则，或归档。
/// </summary>
public sealed class TodoWidget : WidgetWindow
{
    private readonly StackPanel _list = new() { Margin = new Thickness(0, 2, 0, 0) };
    private readonly ScrollViewer _scroller;
    private readonly TextBox _input;
    private readonly TextBlock _counter = new();

    public TodoWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Todo, settings, store, 340, 316)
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
        Trim();
        _input.Text = "";
        Save();
        Rebuild();
    }

    private void Trim()
    {
        if (Settings.Todos.Count > 200) Settings.Todos.RemoveRange(200, Settings.Todos.Count - 200);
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
            bool completing = !item.Done;
            item.Done = !item.Done;
            if (completing) AdvanceRepeat(item);
            Save();
            Rebuild();
        };

        var text = Ui.Label(item.Text, 11.5, item.Done ? Palette.Tertiary : Palette.Primary);
        text.Margin = new Thickness(32, 0, 58, 0);
        text.VerticalAlignment = VerticalAlignment.Center;
        if (item.Done) text.TextDecorations = TextDecorations.Strikethrough;

        var meta = new TextBlock
        {
            FontSize = 9,
            FontFamily = Ui.TextFont,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 0, 28, 0),
            Foreground = Palette.Tertiary,
        };
        meta.Text = MetaText(item);
        if (IsOverdue(item)) meta.Foreground = Palette.Danger;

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
        row.Children.Add(meta);
        row.Children.Add(remove);
        row.MouseRightButtonUp += (_, e) =>
        {
            GlassMenuWindow.Show(BuildMenu(item), Native.CursorPosition());
            e.Handled = true;
        };
        return row;
    }

    private List<GlassMenuItem> BuildMenu(TodoItem item)
    {
        return new List<GlassMenuItem>
        {
            GlassMenuItem.Sub("优先级",
                GlassMenuItem.Item("高", () => { item.Priority = 2; Save(); Rebuild(); }),
                GlassMenuItem.Item("中", () => { item.Priority = 1; Save(); Rebuild(); }),
                GlassMenuItem.Item("普通", () => { item.Priority = 0; Save(); Rebuild(); })),
            GlassMenuItem.Sub("截止",
                GlassMenuItem.Item("今天", () => SetDue(item, 0)),
                GlassMenuItem.Item("明天", () => SetDue(item, 1)),
                GlassMenuItem.Item("一周后", () => SetDue(item, 7)),
                GlassMenuItem.Item("清除", () => SetDue(item, -1))),
            GlassMenuItem.Sub("重复",
                GlassMenuItem.Item("不重复", () => SetRepeat(item, "None")),
                GlassMenuItem.Item("每天", () => SetRepeat(item, "Daily")),
                GlassMenuItem.Item("每周", () => SetRepeat(item, "Weekly")),
                GlassMenuItem.Item("每月", () => SetRepeat(item, "Monthly"))),
            GlassMenuItem.Separator(),
            GlassMenuItem.Item("归档这条", () =>
            {
                Settings.Todos.Remove(item);
                item.Done = true;
                Settings.TodoArchive.Insert(0, item);
                if (Settings.TodoArchive.Count > 200) Settings.TodoArchive.RemoveRange(200, Settings.TodoArchive.Count - 200);
                Save();
                Rebuild();
            }),
        };
    }

    private void SetDue(TodoItem item, int days)
    {
        item.Due = days < 0 ? "" : DateTime.Today.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Save();
        Rebuild();
    }

    private void SetRepeat(TodoItem item, string repeat)
    {
        item.Repeat = repeat;
        Save();
        Rebuild();
    }

    /// <summary>勾选完成时，按重复规则生成下一次。</summary>
    private void AdvanceRepeat(TodoItem item)
    {
        if (item.Repeat is "None" or "") return;
        var next = item.Clone();
        next.Done = false;
        var baseDate = DateTime.TryParse(item.Due, out var due) ? due : DateTime.Today;
        next.Due = item.Repeat switch
        {
            "Daily" => baseDate.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            "Weekly" => baseDate.AddDays(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            "Monthly" => baseDate.AddMonths(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => item.Due,
        };
        Settings.Todos.Insert(Settings.Todos.IndexOf(item) + 1, next);
        Trim();
    }

    private static bool IsOverdue(TodoItem item) =>
        !item.Done && DateTime.TryParse(item.Due, out var due) && due.Date < DateTime.Today;

    private static string MetaText(TodoItem item)
    {
        var parts = new System.Collections.Generic.List<string>();
        if (item.Priority == 2) parts.Add("高");
        else if (item.Priority == 1) parts.Add("中");
        if (DateTime.TryParse(item.Due, out var due)) parts.Add(due.ToString("M/d", CultureInfo.InvariantCulture));
        if (item.Repeat is "Daily" or "Weekly" or "Monthly") parts.Add("↻");
        return string.Join(" ", parts);
    }

    protected override void OnSettingsApplied() => ApplyInk();

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("整理", "已完成的条目可以在行内右键归档，这里做批量清理。"));
        page.Children.Add(ui.Buttons(
            ("清理已完成", () =>
            {
                foreach (var item in Settings.Todos.Where(t => t.Done).ToList())
                {
                    Settings.Todos.Remove(item);
                    Settings.TodoArchive.Insert(0, item);
                    if (Settings.TodoArchive.Count > 200) Settings.TodoArchive.RemoveRange(200, Settings.TodoArchive.Count - 200);
                }
                Save();
                Rebuild();
            }),
            ("清空归档", () =>
            {
                Settings.TodoArchive.Clear();
                Save();
            })));

        page.Children.Add(ui.Note($"当前 {Settings.Todos.Count} 条待办，{Settings.TodoArchive.Count} 条归档。右键一行可以设置优先级、截止日期与重复规则。"));
    }
}
