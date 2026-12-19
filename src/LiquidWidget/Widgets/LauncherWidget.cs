using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
/// 快捷启动：3×2 个玻璃格子，点空位选程序，点图标启动，右键移除。
/// 路径只写进本机设置，不参与发布。
/// </summary>
public sealed class LauncherWidget : WidgetWindow
{
    private const int MaxItems = 6;

    private readonly UniformGrid _grid = new() { Columns = 3, Rows = 2 };
    private readonly List<string> _items;

    public LauncherWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Launcher, settings, store, 340, 248)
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

        _grid.Height = 178;
        _grid.Margin = new Thickness(0, 6, 0, 0);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(_grid, 1);
        root.Children.Add(header);
        root.Children.Add(_grid);

        SetContent(root);
        BuildTiles();
    }

    private void BuildTiles()
    {
        _grid.Children.Clear();
        for (int i = 0; i < MaxItems; i++)
            _grid.Children.Add(BuildTile(i < _items.Count ? _items[i] : null));
    }

    private FrameworkElement BuildTile(string? path)
    {
        var tile = new LauncherTile
        {
            Margin = new Thickness(4),
            Caption = path is null ? "添加" : Path.GetFileNameWithoutExtension(path),
            IsEmpty = path is null,
            IconSource = path is null ? null : ShellIcons.Get(path),
            ToolTip = path is null ? "选择一个程序或快捷方式" : path + "\n右键移除",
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
            if (path is null) AddItem();
            else Launch(path);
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
        }
        catch (Exception ex)
        {
            TrayIcon.Current?.Notify("快捷启动", "无法启动：" + ex.Message);
        }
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
