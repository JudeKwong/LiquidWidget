using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>热榜卡片：Hacker News / V2EX / GitHub 或自定义 RSS，点标题用浏览器打开。</summary>
public sealed class FeedWidget : WidgetWindow
{
    private readonly FeedService _service = new();
    private readonly StackPanel _list = new();
    private readonly TextBlock _status = new();
    private readonly GlassButton _refresh = new() { Icon = IconKind.Refresh, Width = 24, Height = 24, Pad = 4, Variant = GlassButtonVariant.Ghost };
    private readonly DispatcherTimer _timer;
    private CancellationTokenSource? _cts;
    private bool _loading;
    private List<FeedItem> _items = new();

    public FeedWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Feed, settings, store, 340, 292)
    {
        Glass.IdleIntervalMs = 200;

        _status.FontSize = 10;
        _status.HorizontalAlignment = HorizontalAlignment.Right;
        _status.VerticalAlignment = VerticalAlignment.Center;

        _refresh.HorizontalAlignment = HorizontalAlignment.Right;
        _refresh.VerticalAlignment = VerticalAlignment.Center;
        _refresh.ToolTip = "刷新";
        _refresh.Click += (_, _) => _ = LoadAsync(force: true);
        System.Windows.Automation.AutomationProperties.SetName(_refresh, "刷新热榜");

        var header = new Grid { Height = 24 };
        header.Children.Add(Ui.Label("热榜", 11, Palette.Tertiary));
        header.Children.Add(_status);
        _status.Margin = new Thickness(0, 0, 30, 0);
        header.Children.Add(_refresh);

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
        ApplyInk();
        ShowPlaceholder("正在取热榜…");

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
        _timer.Tick += (_, _) => _ = LoadAsync();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { _ = LoadAsync(); _timer.Start(); }
            else _timer.Stop();
        };
    }

    private void ApplyInk()
    {
        _status.Foreground = Palette.Tertiary;
    }

    protected override void OnShown()
    {
        ApplyInk();
        _ = LoadAsync();
        _timer.Start();
    }

    protected override void OnSettingsApplied() => ApplyInk();

    private void ShowPlaceholder(string text)
    {
        _list.Children.Clear();
        var label = Ui.Label(text, 10.5, Palette.Tertiary);
        label.Margin = new Thickness(2, 8, 0, 0);
        label.TextWrapping = TextWrapping.Wrap;
        _list.Children.Add(label);
    }

    private async System.Threading.Tasks.Task LoadAsync(bool force = false)
    {
        if (_loading || string.IsNullOrWhiteSpace(Settings.FeedKind)) return;
        _loading = true;
        _status.Text = "更新中…";
        _cts?.Cancel();
        _cts = new CancellationTokenSource();

        var items = await _service.FetchAsync(Settings.FeedKind, Settings.FeedUrl, Settings.FeedCount, _cts.Token);
        _loading = false;
        if (items.Count == 0)
        {
            if (_items.Count == 0) ShowPlaceholder("没有取到内容，检查网络或换一个数据源。");
            _status.Text = "更新失败";
            return;
        }

        _items = items;
        Render();
        _status.Text = DateTime.Now.ToString("HH:mm") + " 更新";
    }

    private void Render()
    {
        _list.Children.Clear();
        for (int i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var row = new Grid { MinHeight = 44, Margin = new Thickness(0, 0, 0, 5), Cursor = Cursors.Hand };
            row.Tag = "click";
            row.Children.Add(new GlassSurface { CornerRadius = 12 });

            var index = Ui.Label((i + 1).ToString(), 10.5, Palette.Tertiary);
            index.VerticalAlignment = VerticalAlignment.Top;
            index.Margin = new Thickness(10, 11, 0, 0);

            var title = Ui.Label(item.Title, 11.5, Palette.Primary);
            title.Margin = new Thickness(28, 9, 10, 2);
            title.VerticalAlignment = VerticalAlignment.Top;
            title.TextWrapping = TextWrapping.Wrap;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.MaxHeight = 32;

            var meta = Ui.Label(item.Meta, 9.5, Palette.Tertiary);
            meta.Margin = new Thickness(28, 0, 10, 6);
            meta.VerticalAlignment = VerticalAlignment.Bottom;

            row.Children.Add(index);
            row.Children.Add(title);
            row.Children.Add(meta);
            row.MouseLeftButtonUp += (_, e) =>
            {
                Open(item.Url);
                e.Handled = true;
            };
            _list.Children.Add(row);
        }
    }

    private static void Open(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("数据源", "只用公开接口，一分钟最多请求一次。"));
        page.Children.Add(ui.Choice("来源", new[]
        {
            ("HN", "Hacker News"),
            ("V2EX", "V2EX"),
            ("GitHub", "GitHub 新库"),
            ("RSS", "自定义 RSS"),
        }, Settings.FeedKind, key =>
        {
            Settings.FeedKind = key;
            _ = LoadAsync(force: true);
        }));

        page.Children.Add(ui.Number("条数", 3, 8, Settings.FeedCount, "条", value =>
        {
            Settings.FeedCount = value;
            _ = LoadAsync(force: true);
        }));

        page.Children.Add(ui.Text("RSS 地址", Settings.FeedUrl, value =>
        {
            Settings.FeedUrl = value;
            Settings.FeedKind = "RSS";
            _ = LoadAsync(force: true);
        }, "https://example.com/feed.xml"));
    }

    public override void Shutdown()
    {
        _cts?.Cancel();
        _timer.Stop();
        base.Shutdown();
    }
}
