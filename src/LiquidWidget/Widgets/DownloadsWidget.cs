using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>下载进度：扫描下载目录里扩展名像"未完成"的文件，显示大小与最后修改时间。</summary>
public sealed class DownloadsWidget : WidgetWindow
{
    private readonly StackPanel _list = new();
    private readonly TextBlock _summary = new();
    private readonly DispatcherTimer _timer;
    private static readonly string[] DefaultExtensions = { ".crdownload", ".part", ".tmp", ".download", ".opdownload" };

    public DownloadsWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Downloads, settings, store, 340, 218)
    {
        Glass.IdleIntervalMs = 400;

        _summary.FontSize = 10;
        _summary.HorizontalAlignment = HorizontalAlignment.Right;
        _summary.VerticalAlignment = VerticalAlignment.Center;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("下载进度", 11, Palette.Tertiary));
        header.Children.Add(_summary);

        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = _list,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(scroller, 1);
        root.Children.Add(header);
        root.Children.Add(scroller);

        SetContent(root);
        Scan();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _timer.Tick += (_, _) => Scan();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Scan(); _timer.Start(); } else _timer.Stop(); };
    }

    private string Folder => string.IsNullOrWhiteSpace(Settings.DownloadsFolder)
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")
        : Settings.DownloadsFolder;

    private string[] Extensions
    {
        get
        {
            var parts = (Settings.DownloadsExtensions ?? "").Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var result = parts.Select(p => p.StartsWith('.') ? p : "." + p).ToArray();
            return result.Length == 0 ? DefaultExtensions : result;
        }
    }

    private void Scan()
    {
        _list.Children.Clear();
        var files = new List<(FileInfo File, long Size)>();
        try
        {
            if (Directory.Exists(Folder))
            {
                foreach (var file in new DirectoryInfo(Folder).EnumerateFiles())
                {
                    if (!Extensions.Any(e => file.Extension.Equals(e, StringComparison.OrdinalIgnoreCase))) continue;
                    files.Add((file, file.Length));
                }
            }
        }
        catch
        {
            // 目录不可读时显示占位提示。
        }

        if (files.Count == 0)
        {
            _summary.Text = "";
            var empty = Ui.Label($"没有发现进行中的下载（{Folder}）。", 10, Palette.Tertiary);
            empty.TextWrapping = TextWrapping.Wrap;
            empty.Margin = new Thickness(2, 8, 0, 0);
            _list.Children.Add(empty);
            return;
        }

        long total = 0;
        files.Sort((a, b) => b.File.LastWriteTime.CompareTo(a.File.LastWriteTime));
        _summary.Text = $"{files.Count} 个进行中";
        _summary.Foreground = Palette.Tertiary;

        foreach (var (file, size) in files.Take(4))
        {
            total += size;
            var row = new Grid { Height = 38, Margin = new Thickness(0, 0, 0, 5), Cursor = Cursors.Hand };
            row.Children.Add(new GlassSurface { CornerRadius = 13 });

            var name = Ui.Label(Path.GetFileNameWithoutExtension(file.Name), 11.5, Palette.Primary);
            name.Margin = new Thickness(12, 0, 90, 0);
            name.VerticalAlignment = VerticalAlignment.Center;

            var info = Ui.Label(FormatSize(size) + " · " + file.LastWriteTime.ToString("HH:mm", CultureInfo.InvariantCulture), 9.5, Palette.Tertiary);
            info.HorizontalAlignment = HorizontalAlignment.Right;
            info.VerticalAlignment = VerticalAlignment.Center;
            info.Margin = new Thickness(0, 0, 12, 0);

            var path = file.FullName;
            row.MouseLeftButtonUp += (_, e) =>
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true }); } catch { }
                e.Handled = true;
            };
            row.Children.Add(name);
            row.Children.Add(info);
            _list.Children.Add(row);
        }
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB";
        if (bytes < 1024L * 1024 * 1024) return (bytes / 1024.0 / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        return (bytes / 1024.0 / 1024 / 1024).ToString("0.00", CultureInfo.InvariantCulture) + " GB";
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("监视目录", "默认是当前用户的 Downloads，匹配扩展名的文件算作进行中。"));
        page.Children.Add(ui.Text("下载目录", Settings.DownloadsFolder, value =>
        {
            Settings.DownloadsFolder = value;
            Scan();
        }, Folder));
        page.Children.Add(ui.Buttons(("选择目录…", () =>
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "选择下载目录",
                InitialDirectory = Directory.Exists(Folder) ? Folder : null,
            };
            if (dialog.ShowDialog(this) != true) return;
            Settings.DownloadsFolder = dialog.FolderName;
            Store.SaveSoon();
            Scan();
        })));
        page.Children.Add(ui.Text("未完成扩展名", Settings.DownloadsExtensions, value =>
        {
            Settings.DownloadsExtensions = value;
            Scan();
        }, ".crdownload;.part;.tmp"));
        page.Children.Add(ui.Note("这是目录扫描方案，不依赖浏览器插件；浏览器改扩展名后可能识别不到。"));
    }

    public override void Shutdown()
    {
        _timer.Stop();
        base.Shutdown();
    }

    public override void Refresh() => Scan();
}
