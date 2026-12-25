using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 便签：最多 8 个页签，可固定、可搜索；每个页签可切 Markdown 预览；正文自动保存，可把文件拖进来。
/// </summary>
public sealed class NotesWidget : WidgetWindow
{
    private readonly TextBox _editor;
    private readonly TextBlock _placeholder;
    private readonly TextBlock _status;
    private readonly TextBlock _count;
    private readonly StackPanel _tabs = new();
    private readonly StackPanel _previewHost = new();
    private readonly TextBox _search;
    private readonly GlassButton _previewButton = new() { Height = 22, Pad = 7, TextSize = 9.5, Variant = GlassButtonVariant.Ghost, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 28, 0) };
    private readonly DispatcherTimer _saveTimer;
    private bool _loaded;
    private bool _switching;
    private bool _previewVisible;

    public NotesWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Notes, settings, store, 340, 300)
    {
        var title = Ui.Label("便签", 11.5, Palette.Secondary);
        _status = Ui.Label("", 10, Palette.Tertiary);
        _status.HorizontalAlignment = HorizontalAlignment.Right;

        var header = new Grid { Height = 18 };
        header.Children.Add(title);
        header.Children.Add(_status);

        var searchRow = new Grid { Height = 26, Margin = new Thickness(0, 4, 0, 0) };
        searchRow.Children.Add(new GlassSurface { CornerRadius = 13 });
        _search = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 0, 8, 0),
            FontSize = 10.5,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            SelectionBrush = Palette.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(_search, "搜索便签");
        _search.TextChanged += (_, _) => BuildTabs();
        searchRow.Children.Add(_search);

        var tabRow = new Grid { Height = 26, Margin = new Thickness(0, 4, 0, 0) };
        var tabScroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = _tabs,
            Margin = new Thickness(0, 0, 64, 0),
        };
        _tabs.Orientation = Orientation.Horizontal;
        tabRow.Children.Add(tabScroller);

        _previewButton.Click += (_, _) => TogglePreview();
        System.Windows.Automation.AutomationProperties.SetName(_previewButton, "切换 Markdown 预览");
        tabRow.Children.Add(_previewButton);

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
            Text = "记点什么…（自动保存，可拖文件进来；支持 # 标题、**粗体**、- 列表）",
            FontSize = 11,
            Foreground = Palette.Tertiary,
            Margin = new Thickness(2, 7, 0, 0),
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Top,
            TextWrapping = TextWrapping.Wrap,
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
        editorLayer.Children.Add(_previewHost);
        _previewHost.Visibility = Visibility.Collapsed;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(searchRow, 1);
        Grid.SetRow(tabRow, 2);
        Grid.SetRow(editorLayer, 3);
        Grid.SetRow(_count, 4);
        root.Children.Add(header);
        root.Children.Add(searchRow);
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
        _search.Foreground = Palette.Primary;
        _search.CaretBrush = Palette.Accent;
    }

    private void BuildTabs()
    {
        _tabs.Children.Clear();
        string query = _search.Text?.Trim() ?? "";
        for (int i = 0; i < Settings.NotesTabs.Count; i++)
        {
            var tab = Settings.NotesTabs[i];
            if (query.Length > 0 &&
                !(tab.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                  (tab.Text ?? "").Contains(query, StringComparison.OrdinalIgnoreCase))) continue;

            var captured = tab;
            var button = new GlassButton
            {
                Text = tab.Title,
                Height = 24,
                Pad = 9,
                TextSize = 10.5,
                Margin = new Thickness(0, 0, 4, 0),
                Variant = ReferenceEquals(tab, Active) ? GlassButtonVariant.Primary : GlassButtonVariant.Ghost,
            };
            System.Windows.Automation.AutomationProperties.SetName(button, "便签页签 " + tab.Title);
            button.Click += (_, _) => SwitchTo(captured);
            _tabs.Children.Add(button);
        }

        if (query.Length > 0 && _tabs.Children.Count == 0)
        {
            _tabs.Children.Add(Ui.Label("没有匹配的页签", 10, Palette.Tertiary));
        }
    }

    private void SwitchTo(NoteTab tab)
    {
        int index = Settings.NotesTabs.IndexOf(tab);
        if (index < 0 || index == Settings.NotesActive) return;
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
        UpdatePreviewMode();
    }

    private void UpdatePreviewMode()
    {
        _previewVisible = Active.Preview;
        _previewButton.Text = _previewVisible ? "编辑" : "预览";
        _editor.Visibility = _previewVisible ? Visibility.Collapsed : Visibility.Visible;
        _placeholder.Visibility = Visibility.Collapsed;
        _previewHost.Visibility = _previewVisible ? Visibility.Visible : Visibility.Collapsed;
        _count.Text = _previewVisible ? "" : (string.IsNullOrEmpty(_editor.Text) ? "" : $"{_editor.Text.Length} 字");
        if (!_previewVisible)
        {
            UpdatePlaceholder();
            return;
        }

        _previewHost.Children.Clear();
        _previewHost.Children.Add(RenderMarkdown(Active.Text ?? ""));
    }

    private void TogglePreview()
    {
        Commit();
        Active.Preview = !Active.Preview;
        Store.SaveSoon();
        UpdatePreviewMode();
    }

    private TextBlock RenderMarkdown(string text)
    {
        var block = new TextBlock
        {
            FontFamily = Ui.TextFont,
            FontSize = 12.5,
            Foreground = Palette.Primary,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 19,
            Margin = new Thickness(0, 4, 0, 0),
        };
        var lines = text.Replace("\r", "").Split('\n');
        foreach (var raw in lines)
        {
            string line = raw.TrimEnd();
            bool heading = line.StartsWith("# ", StringComparison.Ordinal);
            bool sub = line.StartsWith("## ", StringComparison.Ordinal);
            bool bullet = line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal);
            if (heading) line = line[2..];
            else if (sub) line = line[3..];
            else if (bullet) line = "• " + line[2..];

            var paragraph = new Span();
            AddInline(paragraph, line, heading || sub, heading ? 16 : sub ? 13.5 : 12.5);
            if (heading || sub) paragraph.FontWeight = FontWeights.SemiBold;
            if (heading) paragraph.FontSize = 16;
            block.Inlines.Add(paragraph);
            block.Inlines.Add(new LineBreak());
        }
        return block;
    }

    private void AddInline(Span target, string text, bool large, double size)
    {
        int index = 0;
        while (index < text.Length)
        {
            int bold = text.IndexOf("**", index, StringComparison.Ordinal);
            if (bold < 0)
            {
                target.Inlines.Add(new Run(text[index..]) { FontSize = large ? size : 12.5 });
                break;
            }
            if (bold > index) target.Inlines.Add(new Run(text[index..bold]) { FontSize = large ? size : 12.5 });
            int close = text.IndexOf("**", bold + 2, StringComparison.Ordinal);
            if (close < 0)
            {
                target.Inlines.Add(new Run(text[bold..]) { FontSize = large ? size : 12.5 });
                break;
            }
            target.Inlines.Add(new Bold(new Run(text[(bold + 2)..close]) { FontSize = large ? size : 12.5 }));
            index = close + 2;
        }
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
        _placeholder.Visibility = empty && !_editor.IsKeyboardFocused && !_previewVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateCount()
    {
        if (_previewVisible) return;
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
        page.Children.Add(ui.Section("页签", "最多 8 个，各自保存。搜索框按名称或正文过滤页签。"));
        page.Children.Add(ui.Text("当前页签名称", Active.Title, value =>
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            Active.Title = value.Length > 12 ? value[..12] : value;
            BuildTabs();
        }, "例如 工作 / 购物"));

        page.Children.Add(ui.Toggle("固定当前页签", "固定的页签会挪到最前面。",
            Active.Pinned, value =>
            {
                Active.Pinned = value;
                if (value)
                {
                    var tab = Active;
                    Settings.NotesTabs.Remove(tab);
                    Settings.NotesTabs.Insert(0, tab);
                    Settings.NotesActive = 0;
                }
                Store.SaveSoon();
                BuildTabs();
            }));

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
            }),
            ("导出当前页签", () =>
            {
                Commit();
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "导出便签",
                    FileName = Active.Title + ".md",
                    Filter = "Markdown|*.md|文本|*.txt",
                };
                if (dialog.ShowDialog(this) != true) return;
                try
                {
                    File.WriteAllText(dialog.FileName, Active.Text ?? "", new UTF8Encoding(false));
                    Store.SaveSoon();
                }
                catch { }
            })));

        page.Children.Add(ui.Note("页签右上角的「预览」按钮切换 Markdown 预览（# 标题、**粗体**、- 列表）；把文件拖进编辑器会写入文件名。"));
    }
}