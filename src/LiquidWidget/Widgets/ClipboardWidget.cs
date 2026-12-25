using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 剪贴板历史：文字与图片缩略图，可固定、可搜索；默认写进本地设置，关掉持久化就只留在内存里。
/// 图片按 96px 缩略图保存，避免配置膨胀。
/// </summary>
public sealed class ClipboardWidget : WidgetWindow
{
    private readonly StackPanel _list = new();
    private readonly TextBox _search;
    private readonly TextBlock _status = new();
    private readonly DispatcherTimer _poll;
    private readonly List<ClipItem> _items = new();
    private string _lastSignature = "";
    private string _flash = "";

    public ClipboardWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Clipboard, settings, store, 340, 292)
    {
        Glass.IdleIntervalMs = 250;

        if (Settings.ClipboardPersist)
            _items.AddRange(Settings.ClipboardItems.Select(Clone));

        _status.FontSize = 10;
        _status.HorizontalAlignment = HorizontalAlignment.Right;
        _status.VerticalAlignment = VerticalAlignment.Center;

        var clear = new GlassButton
        {
            Text = "清空",
            Variant = GlassButtonVariant.Ghost,
            Height = 24,
            Pad = 9,
            TextSize = 10,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(clear, "清空剪贴板历史");
        clear.Click += (_, _) => Clear();

        var header = new Grid { Height = 24 };
        header.Children.Add(Ui.Label("剪贴板", 11, Palette.Tertiary));
        header.Children.Add(_status);
        _status.Margin = new Thickness(0, 0, 52, 0);
        header.Children.Add(clear);

        var searchRow = new Grid { Height = 30, Margin = new Thickness(0, 6, 0, 4) };
        searchRow.Children.Add(new GlassSurface { CornerRadius = 15 });
        _search = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(11, 0, 8, 0),
            FontSize = 11,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            SelectionBrush = Palette.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(_search, "搜索剪贴板");
        _search.TextChanged += (_, _) => Rebuild();
        searchRow.Children.Add(_search);

        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = _list,
            Margin = new Thickness(0, 2, 0, 0),
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(searchRow, 1);
        Grid.SetRow(scroller, 2);
        root.Children.Add(header);
        root.Children.Add(searchRow);
        root.Children.Add(scroller);

        SetContent(root);
        ApplyInk();
        Rebuild();

        _poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _poll.Tick += (_, _) => Poll();
        _poll.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Poll(); _poll.Start(); } else _poll.Stop(); };

        _lastSignature = CurrentSignature();
    }

    private static ClipItem Clone(ClipItem item) => new()
    {
        Text = item.Text,
        Kind = item.Kind,
        Image = item.Image,
        Pinned = item.Pinned,
        At = item.At,
    };

    private void ApplyInk()
    {
        _status.Foreground = Palette.Tertiary;
        _search.Foreground = Palette.Primary;
        _search.CaretBrush = Palette.Accent;
    }

    private string CurrentSignature()
    {
        try
        {
            if (Clipboard.ContainsText()) return "t:" + Clipboard.GetText();
            if (Clipboard.ContainsImage()) return "i:" + Clipboard.GetImage()?.PixelWidth;
        }
        catch { }
        return "";
    }

    private void Poll()
    {
        try
        {
            if (Clipboard.ContainsFileDropList())
            {
                var files = Clipboard.GetFileDropList();
                if (files.Count > 0)
                {
                    string joined = string.Join("\n", files.Cast<string>());
                    string fileSignature = "f:" + joined;
                    if (fileSignature == _lastSignature) return;
                    _lastSignature = fileSignature;
                    Add(new ClipItem { Text = joined, Kind = "files", At = Now() });
                    return;
                }
            }

            if (Clipboard.ContainsText())
            {
                string text = Clipboard.GetText();
                if (string.IsNullOrWhiteSpace(text)) return;
                string signature = "t:" + text;
                if (signature == _lastSignature) return;
                _lastSignature = signature;
                if (text.Length > 2000) text = text[..2000];
                Add(new ClipItem { Text = text, Kind = "text", At = Now() });
                return;
            }

            if (Clipboard.ContainsImage())
            {
                var image = Clipboard.GetImage();
                if (image is null) return;
                string signature = "i:" + image.PixelWidth + "x" + image.PixelHeight;
                if (signature == _lastSignature) return;
                _lastSignature = signature;
                string? encoded = EncodeThumbnail(image);
                if (encoded is null) return;
                Add(new ClipItem { Text = "图片", Kind = "image", Image = encoded, At = Now() });
            }
        }
        catch
        {
            // 剪贴板被其他程序占用时跳过这一轮。
        }
    }

    private static string Now() => DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);

    private void Add(ClipItem item)
    {
        _items.RemoveAll(i => i.Kind == item.Kind && string.Equals(i.Text, item.Text, StringComparison.Ordinal) && i.Image == item.Image);
        _items.Insert(0, item);
        while (_items.Count > Math.Clamp(Settings.ClipboardMax, 5, 100)) _items.RemoveAt(_items.Count - 1);
        _flash = "";
        Persist();
        Rebuild();
    }

    private void Persist()
    {
        if (!Settings.ClipboardPersist) return;
        Settings.ClipboardItems = _items.Select(Clone).ToList();
        Store.SaveSoon();
    }

    private void Clear()
    {
        _items.Clear();
        _flash = "已清空";
        Persist();
        Rebuild();
    }

    private void Rebuild()
    {
        _list.Children.Clear();
        string query = _search.Text?.Trim() ?? "";
        var visible = _items
            .Where(i => query.Length == 0 || (i.Text ?? "").Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(i => i.Pinned)
            .ToList();

        if (visible.Count == 0)
        {
            var empty = Ui.Label(query.Length > 0 ? "没有匹配记录。" : "复制一段文字或图片，它会出现在这里。", 10.5, Palette.Tertiary);
            empty.Margin = new Thickness(2, 8, 0, 0);
            empty.TextWrapping = TextWrapping.Wrap;
            _list.Children.Add(empty);
            _status.Text = "";
            return;
        }

        foreach (var item in visible)
            _list.Children.Add(BuildRow(item));

        int pinned = _items.Count(i => i.Pinned);
        _status.Text = string.IsNullOrEmpty(_flash)
            ? (pinned > 0 ? $"{_items.Count} 条 · {pinned} 固定" : $"{_items.Count} 条")
            : _flash;
    }

    private FrameworkElement BuildRow(ClipItem item)
    {
        var row = new Grid { Height = 30, Margin = new Thickness(0, 0, 0, 4), Cursor = Cursors.Hand };
        row.Tag = "click";
        row.Children.Add(new GlassSurface { CornerRadius = 12 });

        if (item.Kind == "image")
        {
            var source = Decode(item.Image);
            var thumb = new Image
            {
                Width = 20,
                Height = 20,
                Stretch = Stretch.UniformToFill,
                Source = source,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
            };
            var label = Ui.Label("图片 · " + item.At, 10.5, Palette.Secondary);
            label.Margin = new Thickness(38, 0, 8, 0);
            row.Children.Add(thumb);
            row.Children.Add(label);
        }
        else
        {
            string display = item.Kind == "files"
                ? "📁 " + item.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length + " 个文件 · " +
                  System.IO.Path.GetFileName(item.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "")
                : item.Text.Replace("\r", " ").Replace("\n", " ");
            var label = Ui.Label(display, 10.5, Palette.Secondary);
            label.Margin = new Thickness(10, 0, item.Pinned ? 30 : 8, 0);
            label.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(label);
        }

        if (item.Pinned)
        {
            var pin = new TextBlock
            {
                Text = "固定",
                FontSize = 8.5,
                FontFamily = Ui.TextFont,
                Foreground = Palette.Accent,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
            };
            row.Children.Add(pin);
        }

        System.Windows.Automation.AutomationProperties.SetName(row,
            item.Kind == "image" ? "复制图片" : (item.Text.Length > 60 ? item.Text[..60] : item.Text));
        row.MouseLeftButtonUp += (_, e) =>
        {
            Copy(item);
            e.Handled = true;
        };
        row.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount != 2) return;
            ClipPreviewWindow.ShowItem(Settings, item.Kind, item.Text, item.Image);
            e.Handled = true;
        };

        row.MouseRightButtonUp += (_, e) =>
        {
            GlassMenuWindow.Show(new List<GlassMenuItem>
            {
                GlassMenuItem.Item(item.Pinned ? "取消固定" : "固定在最前", () =>
                {
                    item.Pinned = !item.Pinned;
                    Persist();
                    Rebuild();
                }),
                GlassMenuItem.Item("删除这条", () =>
                {
                    _items.Remove(item);
                    Persist();
                    Rebuild();
                }),
            }, Native.CursorPosition());
            e.Handled = true;
        };
        return row;
    }

    private void Copy(ClipItem item)
    {
        try
        {
            if (item.Kind == "image")
            {
                var source = Decode(item.Image);
                if (source is not null) Clipboard.SetImage(source);
            }
            else if (item.Kind == "files")
            {
                var collection = new System.Collections.Specialized.StringCollection();
                foreach (var file in item.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries)) collection.Add(file);
                Clipboard.SetFileDropList(collection);
            }
            else
            {
                Clipboard.SetText(item.Text);
            }
            _lastSignature = item.Kind == "image"
                ? "i:" + Decode(item.Image)?.PixelWidth
                : item.Kind == "files" ? "f:" + item.Text : "t:" + item.Text;
            _flash = "已复制";
        }
        catch
        {
            _flash = "复制失败";
        }
        Rebuild();
    }

    private static string? EncodeThumbnail(BitmapSource source)
    {
        try
        {
            int max = 96;
            double scale = Math.Min(1.0, max / (double)Math.Max(source.PixelWidth, source.PixelHeight));
            BitmapSource target = scale < 0.999
                ? new TransformedBitmap(source, new ScaleTransform(scale, scale))
                : source;

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(target));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            if (stream.Length > 160 * 1024) return null;
            return Convert.ToBase64String(stream.ToArray());
        }
        catch
        {
            return null;
        }
    }

    private static BitmapSource? Decode(string base64)
    {
        if (string.IsNullOrWhiteSpace(base64)) return null;
        try
        {
            var bytes = Convert.FromBase64String(base64);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(bytes);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    protected override void OnSettingsApplied()
    {
        ApplyInk();
        Rebuild();
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("历史", "剪贴板内容是个人数据，只写进本机设置。"));
        page.Children.Add(ui.Toggle("保存到本地", "关掉后重启程序历史就没了，只在本次运行内有效。",
            Settings.ClipboardPersist, value =>
            {
                Settings.ClipboardPersist = value;
                if (!value)
                {
                    Settings.ClipboardItems.Clear();
                }
                else
                {
                    Persist();
                }
            }));
        page.Children.Add(ui.Number("最多保留", 5, 100, Settings.ClipboardMax, "条", value =>
        {
            Settings.ClipboardMax = value;
            while (_items.Count > value) _items.RemoveAt(_items.Count - 1);
            Persist();
            Rebuild();
        }));

        page.Children.Add(ui.Buttons(
            ("立即清空", Clear),
            ("清掉未固定的", () =>
            {
                _items.RemoveAll(i => !i.Pinned);
                Persist();
                Rebuild();
            })));
        page.Children.Add(ui.Note("右键固定/删除，双击看全文或大图；文件条目只记路径，图片按 96px 缩略图保存（超过 160KB 跳过）。"));
    }

    public override void Shutdown()
    {
        _poll.Stop();
        Persist();
        base.Shutdown();
    }
}
