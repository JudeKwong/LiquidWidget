using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 便签：最多 8 个页签，各自自动保存；文本里的文件拖进来会记下路径。
/// 页签名称在卡片设置里改，新增/删除也在那里。
/// </summary>
public sealed class NotesWidget : WidgetWindow
{
    private readonly TextBox _editor;
    private readonly TextBlock _placeholder;
    private readonly TextBlock _status;
    private readonly TextBlock _count;
    private readonly StackPanel _tabs = new();
    private readonly DispatcherTimer _saveTimer;
    private bool _loaded;
    private bool _switching;

    public NotesWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Notes, settings, store, 340, 268)
    {
        var title = Ui.Label("便签", 11.5, Palette.Secondary);
        _status = Ui.Label("", 10, Palette.Tertiary);
        _status.HorizontalAlignment = HorizontalAlignment.Right;

        var header = new Grid { Height = 18 };
        header.Children.Add(title);
        header.Children.Add(_status);

        var tabRow = new Grid { Height = 26, Margin = new Thickness(0, 4, 0, 0) };
        var tabScroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = _tabs,
            Margin = new Thickness(0, 0, 28, 0),
        };
        _tabs.Orientation = Orientation.Horizontal;
        tabRow.Children.Add(tabScroller);

        var addTab = new GlassButton
        {
            Icon = IconKind.Plus,
            Width = 22,
            Height = 22,
            Pad = 3,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "新建页签",
        };
        System.Windows.Automation.AutomationProperties.SetName(addTab, "新建页签");
        addTab.Click += (_, _) => AddTab();
        tabRow.Children.Add(addTab);

        _editor = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            FontFamily = Ui.TextFont,
            FontSize = 12.5,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            SelectionBrush = Palette.Accent,
            SelectionOpacity = 0.35,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            AcceptsTab = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(0, 4, 0, 0),
        };
        SpellCheck.SetIsEnabled(_editor, false);
        _editor.AllowDrop = true;
        _editor.Drop += OnDrop;
        _editor.DragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effects = DragDropEffects.Copy;
        };

        _placeholder = new TextBlock
        {
            Text = "记点什么…（自动保存，可拖文件进来）",
            FontSize = 12.5,
            Foreground = Palette.Tertiary,
            Margin = new Thickness(2, 7, 0, 0),
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Top,
        };

        _editor.TextChanged += OnTextChanged;
        _editor.GotKeyboardFocus += (_, _) => _placeholder.Visibility = Visibility.Collapsed;
        _editor.LostKeyboardFocus += (_, _) => UpdatePlaceholder();

        _count = Ui.Label("", 10, Palette.Tertiary);
        _count.HorizontalAlignment = HorizontalAlignment.Right;
        _count.Margin = new Thickness(0, 4, 0, 0);

        var editorLayer = new Grid();
        editorLayer.Children.Add(_placeholder);
        editorLayer.Children.Add(_editor);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(tabRow, 1);
        Grid.SetRow(editorLayer, 2);
        Grid.SetRow(_count, 3);
        root.Children.Add(header);
        root.Children.Add(tabRow);
        root.Children.Add(editorLayer);
        root.Children.Add(_count);

        SetContent(root);
        ApplyInk();
        BuildTabs();
        LoadActive();
        UpdateCount();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        _saveTimer.Tick += (_, _) => Commit();
        _loaded = true;
    }

    private NoteTab Active => Settings.NotesTabs[Math.Clamp(Settings.NotesActive, 0, Settings.NotesTabs.Count - 1)];

    private void ApplyInk()
    {
        _editor.Foreground = Palette.Primary;
        _editor.CaretBrush = Palette.Accent;
        _editor.SelectionBrush = Palette.Accent;
        _placeholder.Foreground = Palette.Tertiary;
        _status.Foreground = Palette.Tertiary;
        _count.Foreground = Palette.Tertiary;
    }

    private void BuildTabs()
    {
        _tabs.Children.Clear();
        for (int i = 0; i < Settings.NotesTabs.Count; i++)
        {
            int index = i;
            var tab = Settings.NotesTabs[i];
            var button = new GlassButton
            {
                Text = tab.Title,
                Height = 24,
                Pad = 9,
                TextSize = 10.5,
                Margin = new Thickness(0, 0, 4, 0),
                Variant = i == Settings.NotesActive ? GlassButtonVariant.Primary : GlassButtonVariant.Ghost,
            };
            System.Windows.Automation.AutomationProperties.SetName(button, "便签页签 " + tab.Title);
            button.Click += (_, _) => SwitchTo(index);
            _tabs.Children.Add(button);
        }
    }

    private void SwitchTo(int index)
    {
        if (index == Settings.NotesActive) return;
        Commit();
        _switching = true;
        Settings.NotesActive = index;
        LoadActive();
        BuildTabs();
        _switching = false;
    }

    private void LoadActive()
    {
        _editor.Text = Active.Text ?? "";
        UpdatePlaceholder();
        UpdateCount();
    }

    private void AddTab()
    {
        if (Settings.NotesTabs.Count >= 8) return;
        Commit();
        int n = Settings.NotesTabs.Count + 1;
        Settings.NotesTabs.Add(new NoteTab { Title = "便签 " + n, Text = "" });
        Settings.NotesActive = Settings.NotesTabs.Count - 1;
        LoadActive();
        BuildTabs();
        Store.SaveSoon();
        _editor.Focus();
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_loaded || _switching) return;
        _status.Text = "编辑中…";
        UpdatePlaceholder();
        UpdateCount();
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;
        var text = string.Join(Environment.NewLine, paths.Select(Path.GetFileName));
        int caret = _editor.CaretIndex;
        _editor.Text = _editor.Text.Insert(caret, text);
        _editor.CaretIndex = caret + text.Length;
        e.Handled = true;
    }

    private void Commit()
    {
        _saveTimer.Stop();
        if (Settings.NotesTabs.Count == 0) return;
        Active.Text = _editor.Text;
        Settings.Notes = Active.Text;
        Store.SaveSoon();
        _status.Text = "已保存 " + DateTime.Now.ToString("HH:mm");
    }

    private void UpdatePlaceholder()
    {
        bool empty = string.IsNullOrEmpty(_editor.Text);
        _placeholder.Visibility = empty && !_editor.IsKeyboardFocused ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateCount()
    {
        int count = _editor.Text?.Length ?? 0;
        _count.Text = count == 0 ? "" : $"{count} 字";
    }

    public override void Refresh()
    {
        if (!_loaded) return;
        BuildTabs();
        if (_editor.Text != Active.Text) LoadActive();
    }

    public override void Shutdown()
    {
        Commit();
        base.Shutdown();
    }

    protected override void OnSettingsApplied()
    {
        ApplyInk();
        BuildTabs();
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("页签", "最多 8 个，各自保存。"));
        page.Children.Add(ui.Text("当前页签名称", Active.Title, value =>
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            Active.Title = value.Length > 12 ? value[..12] : value;
            BuildTabs();
        }, "例如 工作 / 购物"));

        page.Children.Add(ui.Buttons(
            ("新建页签", AddTab),
            ("删除当前页签", () =>
            {
                if (Settings.NotesTabs.Count <= 1) return;
                Settings.NotesTabs.RemoveAt(Settings.NotesActive);
                Settings.NotesActive = Math.Clamp(Settings.NotesActive, 0, Settings.NotesTabs.Count - 1);
                LoadActive();
                BuildTabs();
                Store.SaveSoon();
            })));

        page.Children.Add(ui.Note("把文件拖进编辑器会写入文件名；正文过长时滚动条自动隐藏，键盘仍可翻页。"));
    }
}