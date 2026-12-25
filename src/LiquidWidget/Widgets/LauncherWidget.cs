using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 快捷启动：3×2 个玻璃格子，点空位选程序，点图标启动，右键移除，
/// 也可以把文件直接拖到格子上；开了搜索后按名字过滤。
/// </summary>
public sealed class LauncherWidget : WidgetWindow
{
    private const int MaxItems = 36;
    private const int PageSize = 6;

    private readonly UniformGrid _grid = new() { Columns = 3, Rows = 2 };
    private readonly List<string> _items;
    private Grid _searchRow = new();
    private TextBox? _search;
    private string _filter = "";
    private readonly StackPanel _pager = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _pageLabel = new();

    public LauncherWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Launcher, settings, store, 340, 268)
    {
        Glass.IdleIntervalMs = 250;
        _items = new List<string>();
        foreach (var path in settings.LauncherItems ?? Array.Empty<string>())
        {
            if (_items.Count >= MaxItems) break;
            if (!string.IsNullOrWhiteSpace(path)) _items.Add(path);
        }

        var hint = Ui.Label("右键移除", 10, Palette.Tertiary);
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("快捷启动", 11, Palette.Tertiary));
        header.Children.Add(hint);
        hint.Visibility = Visibility.Collapsed;

        var prev = new GlassButton { Icon = IconKind.ChevronLeft, Width = 20, Height = 20, Pad = 2, Variant = GlassButtonVariant.Ghost };
        prev.Click += (_, _) => ChangePage(-1);
        _pageLabel.FontSize = 9.5;
        _pageLabel.VerticalAlignment = VerticalAlignment.Center;
        _pageLabel.Margin = new Thickness(4, 0, 4, 0);
        var next = new GlassButton { Icon = IconKind.ChevronRight, Width = 20, Height = 20, Pad = 2, Variant = GlassButtonVariant.Ghost };
        next.Click += (_, _) => ChangePage(1);
        _pager.Children.Add(prev);
        _pager.Children.Add(_pageLabel);
        _pager.Children.Add(next);
        header.Children.Add(_pager);

        _grid.Height = 168;
        _grid.Margin = new Thickness(0, 6, 0, 0);

        var stack = new StackPanel();
        stack.Children.Add(header);
        if (Settings.LauncherSearch) stack.Children.Add(BuildSearchRow());
        stack.Children.Add(_grid);

        SetContent(stack);
        BuildTiles();
    }

    private Grid BuildSearchRow()
    {
        var row = new Grid { Height = 30, Margin = new Thickness(0, 6, 0, 0) };
        row.Children.Add(new GlassSurface { CornerRadius = 15 });

        _search = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(11, 0, 8, 0),
            FontSize = 11.5,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            SelectionBrush = Palette.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(_search, "搜索快捷启动");
        _search.TextChanged += (_, _) =>
        {
            _filter = _search.Text?.Trim() ?? "";
            BuildTiles();
        };
        row.Children.Add(_search);
        _searchRow = row;
        return row;
    }

    private IEnumerable<string> VisibleItems()
    {
        IEnumerable<string> source = _items;
        if (_filter.Length > 0)
        {
            source = source.Where(p => Path.GetFileNameWithoutExtension(p)
                .Contains(_filter, StringComparison.OrdinalIgnoreCase));
            return source;
        }

        if (Settings.LauncherRecent is { Count: > 0 })
        {
            source = source.OrderBy(p =>
            {
                int index = Settings.LauncherRecent.IndexOf(p);
                return index < 0 ? int.MaxValue : index;
            });
        }

        int page = Math.Clamp(Settings.LauncherPage, 0, Math.Max(0, (source.Count() - 1) / PageSize));
        return source.Skip(page * PageSize).Take(PageSize);
    }

    private void BuildTiles()
    {
        _grid.Children.Clear();
        var visible = VisibleItems().ToList();
        int pages = Math.Max(1, (int)Math.Ceiling(_items.Count / (double)PageSize));
        if (_filter.Length > 0) pages = 1;
        _pageLabel.Text = $"{Math.Min(pages, Math.Max(1, Settings.LauncherPage + 1))}/{pages}";
        _pager.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
        for (int i = 0; i < MaxItems; i++)
        {
            if (i > PageSize - 1) break;
            _grid.Children.Add(BuildTile(i < visible.Count ? visible[i] : null, allowAdd: _filter.Length == 0));
        }
    }

    private void ChangePage(int delta)
    {
        int pages = Math.Max(1, (int)Math.Ceiling(_items.Count / (double)PageSize));
        Settings.LauncherPage = ((Settings.LauncherPage + delta) % pages + pages) % pages;
        Store.SaveSoon();
        BuildTiles();
    }

    private FrameworkElement BuildTile(string? path, bool allowAdd)
    {
        var tile = new LauncherTile
        {
            Margin = new Thickness(4),
            Caption = path is null ? (allowAdd ? "添加" : "") : Path.GetFileNameWithoutExtension(path),
            IsEmpty = path is null,
            IconSource = path is null ? null : ShellIcons.Get(path),
            ToolTip = path is null ? "选择一个程序或快捷方式，也可以把文件拖进来" : path + "\n右键移除",
        };
        System.Windows.Automation.AutomationProperties.SetName(tile,
            path is null ? "添加程序" : Path.GetFileNameWithoutExtension(path));

        tile.AllowDrop = true;
        tile.DragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effects = DragDropEffects.Copy;
        };
        tile.Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;
            foreach (var dropped in paths)
            {
                if (_items.Count >= MaxItems) break;
                if (_items.Contains(dropped, StringComparer.OrdinalIgnoreCase)) continue;
                _items.Add(dropped);
            }
            Save();
            BuildTiles();
        };

        tile.Click += (_, _) =>
        {
            if (path is null)
            {
                if (allowAdd) AddItem();
            }
            else
            {
                Launch(path);
            }
        };

        tile.MouseRightButtonUp += (_, e) =>
        {
            if (path is null) return;
            _items.Remove(path);
            Save();
            BuildTiles();
            e.Handled = true;
        };

        return tile;
    }

    private void AddItem()
    {
        if (_items.Count >= MaxItems) return;

        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "添加快捷启动",
            Filter = "程序或快捷方式|*.exe;*.lnk;*.bat;*.cmd;*.url|所有文件|*.*",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) != true) return;

        if (!_items.Contains(dialog.FileName, StringComparer.OrdinalIgnoreCase))
            _items.Add(dialog.FileName);
        Save();
        BuildTiles();
    }

    private void Save()
    {
        Settings.LauncherItems = _items.ToArray();
        Store.SaveSoon();
    }

    private void Launch(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            Settings.LauncherRecent.Remove(path);
            Settings.LauncherRecent.Insert(0, path);
            if (Settings.LauncherRecent.Count > 12) Settings.LauncherRecent.RemoveRange(12, Settings.LauncherRecent.Count - 12);
            Store.SaveSoon();
            BuildTiles();
        }
        catch (Exception ex)
        {
            TrayIcon.Current?.Notify("快捷启动", "无法启动：" + ex.Message);
            App.Notify("快捷启动", "无法启动：" + ex.Message);
        }
    }

    private static List<(string Name, string Path)> ScanStartMenu()
    {
        var results = new List<(string Name, string Path)>();
        var folders = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs"),
        };

        foreach (var folder in folders)
        {
            try
            {
                if (!Directory.Exists(folder)) continue;
                foreach (var file in Directory.EnumerateFiles(folder, "*.lnk", SearchOption.AllDirectories))
                    results.Add((Path.GetFileNameWithoutExtension(file), file));
            }
            catch
            {
                // 受保护目录跳过。
            }
        }

        results.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        return results;
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("外观与内容", "格子固定 3×2，最多 6 个。"));
        page.Children.Add(ui.Toggle("显示搜索框", "项目多的时候按名字过滤，搜索不会删东西。",
            Settings.LauncherSearch, value =>
            {
                Settings.LauncherSearch = value;
                if (_search is null) return;
                _searchRow.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }));

        page.Children.Add(ui.Section("批量导入", "从开始菜单挑前几个程序填进空格子，可随后右键移除。"));
        page.Children.Add(ui.Buttons(
            ("导入开始菜单", () =>
            {
                foreach (var app in ScanStartMenu())
                {
                    if (_items.Count >= MaxItems) break;
                    if (_items.Contains(app.Path, StringComparer.OrdinalIgnoreCase)) continue;
                    _items.Add(app.Path);
                }
                Save();
                BuildTiles();
            }),
            ("清空全部", () =>
            {
                _items.Clear();
                Save();
                BuildTiles();
            })));

        page.Children.Add(ui.Note("也可以直接把 exe / 快捷方式拖到格子上。路径只写进本机设置，不进发布包。"));
    }

    public override void Refresh()
    {
        _items.Clear();
        foreach (var path in Settings.LauncherItems ?? Array.Empty<string>())
        {
            if (_items.Count >= MaxItems) break;
            if (!string.IsNullOrWhiteSpace(path)) _items.Add(path);
        }
        BuildTiles();
    }
}
