using System;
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

/// <summary>
/// 媒体卡片：显示当前系统媒体会话的封面、标题、进度，并提供播放/上一首/下一首。
/// 没有会话时显示空状态，不影响其他卡片。
/// </summary>
public sealed class MediaWidget : WidgetWindow
{
    private readonly MediaService _service = new();
    private readonly LyricsService _lyrics = new();
    private readonly TextBlock _app = new();
    private readonly Image _art = new() { Width = 72, Height = 72, Stretch = Stretch.UniformToFill };
    private readonly Border _artFrame;
    private readonly Grid _artLayer = new();
    private readonly IconView _emptyIcon = new() { Kind = IconKind.Music, Width = 28, Height = 28 };
    private readonly TextBlock _emptyText = new();
    private readonly TextBlock _title = new();
    private readonly TextBlock _artist = new();
    private readonly GlassProgress _progress = new() { Height = 3 };
    private readonly TextBlock _elapsed = new();
    private readonly TextBlock _total = new();
    private readonly StackPanel _sessions = new() { Orientation = Orientation.Horizontal, Height = 20, Margin = new Thickness(0, 4, 0, 0) };
    private readonly GlassButton _play = new() { Icon = IconKind.Play, Width = 40, Height = 40, Pad = 8, Variant = GlassButtonVariant.Primary };
    private readonly GlassButton _previous = new() { Icon = IconKind.SkipBack, Width = 32, Height = 32, Pad = 6, Variant = GlassButtonVariant.Ghost };
    private readonly GlassButton _next = new() { Icon = IconKind.SkipForward, Width = 32, Height = 32, Pad = 6, Variant = GlassButtonVariant.Ghost };
    private readonly GlassButton _repeat = new() { Icon = IconKind.Repeat, Width = 30, Height = 30, Pad = 6, Variant = GlassButtonVariant.Ghost };
    private readonly DispatcherTimer _clock;
    private readonly DispatcherTimer _refresh;
    private readonly RectangleGeometry _artClip = new() { RadiusX = 16, RadiusY = 16 };
    private MediaSnapshot? _snapshot;
    private bool _initializing;

    public MediaWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Media, settings, store, 340, 276)
    {
        Glass.IdleIntervalMs = 250;

        _app.FontSize = 10;
        _app.HorizontalAlignment = HorizontalAlignment.Right;
        _app.VerticalAlignment = VerticalAlignment.Center;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("媒体", 11, Palette.Tertiary));
        header.Children.Add(_app);

        _artFrame = new Border
        {
            Width = 72,
            Height = 72,
            CornerRadius = new CornerRadius(16),
            ClipToBounds = true,
            Background = Brushes.Transparent,
        };
        _art.Clip = _artClip;
        _artFrame.Child = _art;

        _emptyIcon.HorizontalAlignment = HorizontalAlignment.Center;
        _emptyIcon.VerticalAlignment = VerticalAlignment.Top;
        _emptyIcon.Margin = new Thickness(0, 12, 0, 0);
        _emptyText.FontSize = 9.5;
        _emptyText.TextWrapping = TextWrapping.Wrap;
        _emptyText.TextAlignment = TextAlignment.Center;
        _emptyText.Margin = new Thickness(4, 44, 4, 0);

        _artLayer.Width = 72;
        _artLayer.Height = 72;
        _artLayer.Children.Add(new GlassSurface { CornerRadius = 16 });
        _artLayer.Children.Add(_emptyIcon);
        _artLayer.Children.Add(_emptyText);
        _artLayer.Children.Add(_artFrame);
        _artLayer.HorizontalAlignment = HorizontalAlignment.Left;

        _title.FontSize = 13.5;
        _title.FontWeight = FontWeights.SemiBold;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        _title.Cursor = Cursors.Hand;
        _title.Tag = "click";
        _title.ToolTip = "点击查看歌词";
        _title.MouseLeftButtonUp += async (_, e) =>
        {
            e.Handled = true;
            await ShowLyricsAsync();
        };
        _artist.FontSize = 10.5;
        _artist.Margin = new Thickness(0, 3, 0, 0);
        _artist.TextTrimming = TextTrimming.CharacterEllipsis;

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        info.Children.Add(_title);
        info.Children.Add(_artist);

        var body = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(_artLayer, 0);
        Grid.SetColumn(info, 1);
        body.Children.Add(_artLayer);
        body.Children.Add(info);

        _elapsed.FontSize = 9.5;
        _elapsed.VerticalAlignment = VerticalAlignment.Bottom;
        _total.FontSize = 9.5;
        _total.HorizontalAlignment = HorizontalAlignment.Right;
        _total.VerticalAlignment = VerticalAlignment.Bottom;
        _total.Margin = new Thickness(8, 0, 0, 0);

        var progressRow = new Grid { Height = 16, Margin = new Thickness(0, 10, 0, 0) };
        progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        progressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _progress.VerticalAlignment = VerticalAlignment.Center;
        _progress.Margin = new Thickness(8, 1, 0, 0);
        Grid.SetColumn(_elapsed, 0);
        Grid.SetColumn(_progress, 1);
        Grid.SetColumn(_total, 2);
        progressRow.Children.Add(_elapsed);
        progressRow.Children.Add(_progress);
        progressRow.Children.Add(_total);

        _previous.VerticalAlignment = VerticalAlignment.Center;
        _play.VerticalAlignment = VerticalAlignment.Center;
        _play.Margin = new Thickness(10, 0, 10, 0);
        _next.VerticalAlignment = VerticalAlignment.Center;
        var controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Height = 40,
            Margin = new Thickness(0, 8, 0, 0),
        };
        controls.Children.Add(_previous);
        controls.Children.Add(_play);
        controls.Children.Add(_next);
        _repeat.VerticalAlignment = VerticalAlignment.Center;
        _repeat.Margin = new Thickness(8, 0, 0, 0);
        _repeat.ToolTip = "循环模式：不循环 → 单曲 → 列表";
        System.Windows.Automation.AutomationProperties.SetName(_repeat, "循环模式");
        _repeat.Click += async (_, _) =>
        {
            await _service.CycleRepeatAsync();
            UpdateRepeatButton();
        };
        controls.Children.Add(_repeat);

        progressRow.Tag = "click";
        progressRow.MouseLeftButtonUp += async (_, e) =>
        {
            if (_progress.ActualWidth <= 0) return;
            double fraction = Math.Clamp(e.GetPosition(_progress).X / _progress.ActualWidth, 0, 1);
            await _service.SeekAsync(fraction);
            e.Handled = true;
        };

        System.Windows.Automation.AutomationProperties.SetName(_previous, "上一首");
        System.Windows.Automation.AutomationProperties.SetName(_play, "播放/暂停");
        System.Windows.Automation.AutomationProperties.SetName(_next, "下一首");

        _previous.Click += async (_, _) => await _service.SkipPreviousAsync();
        _next.Click += async (_, _) => await _service.SkipNextAsync();
        _play.Click += async (_, _) => await _service.TogglePlayPauseAsync();

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(_sessions, 1);
        Grid.SetRow(body, 2);
        Grid.SetRow(progressRow, 3);
        Grid.SetRow(controls, 4);
        root.Children.Add(header);
        root.Children.Add(_sessions);
        root.Children.Add(body);
        root.Children.Add(progressRow);
        root.Children.Add(controls);

        SetContent(root);
        ApplyInk();
        ShowEmpty("等待媒体会话…");

        _service.Updated += OnServiceUpdated;
        _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clock.Tick += (_, _) => UpdateProgress();
        _refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _refresh.Tick += async (_, _) => await _service.RefreshAsync();
        _clock.Start();
        _refresh.Start();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { _clock.Start(); _refresh.Start(); _ = EnsureServiceAsync(); }
            else { _clock.Stop(); _refresh.Stop(); }
        };

        _ = EnsureServiceAsync();
        UpdateProgress();
    }

    private async System.Threading.Tasks.Task EnsureServiceAsync()
    {
        if (_initializing) return;
        _initializing = true;
        bool ok = await _service.InitializeAsync();
        if (!ok) ShowEmpty("系统媒体会话不可用");
        else await _service.RefreshAsync();
        _initializing = false;
    }

    private void OnServiceUpdated(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            _snapshot = _service.Current;
            Render();
            RenderSessions();
        }));
    }

    /// <summary>多个播放器同时存在时，点一下切换这张卡片控制的会话。</summary>
    private void RenderSessions()
    {
        _sessions.Children.Clear();
        var sessions = _service.ListSessions();
        if (sessions.Count <= 1)
        {
            _sessions.Visibility = Visibility.Collapsed;
            return;
        }

        _sessions.Visibility = Visibility.Visible;
        for (int i = 0; i < sessions.Count && i < 4; i++)
        {
            int index = i;
            var chip = new GlassButton
            {
                Text = sessions[i].App,
                Height = 20,
                Pad = 8,
                TextSize = 9.5,
                Margin = new Thickness(0, 0, 4, 0),
                Variant = sessions[i].IsPlaying ? GlassButtonVariant.Primary : GlassButtonVariant.Ghost,
            };
            System.Windows.Automation.AutomationProperties.SetName(chip, "切换到 " + sessions[i].App);
            chip.Click += (_, _) =>
            {
                _service.SelectSession(index);
                RenderSessions();
            };
            _sessions.Children.Add(chip);
        }
    }

    private void ApplyInk()
    {
        _app.Foreground = Palette.Tertiary;
        _title.Foreground = Palette.Primary;
        _artist.Foreground = Palette.Tertiary;
        _elapsed.Foreground = Palette.Tertiary;
        _total.Foreground = Palette.Tertiary;
        _emptyIcon.Stroke = Palette.Secondary;
        _emptyText.Foreground = Palette.Tertiary;
        _progress.Fill = Palette.Accent;
        _artClip.Rect = new Rect(0, 0, 72, 72);
    }

    private void Render()
    {
        var snapshot = _snapshot;
        if (snapshot is null)
        {
            ShowEmpty("未在播放");
            return;
        }

        _artFrame.Visibility = Visibility.Visible;
        _emptyIcon.Visibility = Visibility.Collapsed;
        _emptyText.Visibility = Visibility.Collapsed;
        _art.Source = snapshot.Thumbnail;
        _art.Visibility = snapshot.Thumbnail is null ? Visibility.Collapsed : Visibility.Visible;

        _app.Text = snapshot.SourceApp;
        _title.Text = string.IsNullOrWhiteSpace(snapshot.Title) ? "未知标题" : snapshot.Title;
        _artist.Text = string.IsNullOrWhiteSpace(snapshot.Artist) ? snapshot.Album : snapshot.Artist;
        _play.Icon = snapshot.IsPlaying ? IconKind.Pause : IconKind.Play;
        _previous.IsEnabled = true;
        _next.IsEnabled = true;
        _play.IsEnabled = true;
        UpdateProgress();
        UpdateRepeatButton();
    }

    private void ShowEmpty(string message)
    {
        _artFrame.Visibility = Visibility.Collapsed;
        _emptyIcon.Visibility = Visibility.Visible;
        _emptyText.Visibility = Visibility.Visible;
        _emptyText.Text = message;
        _app.Text = "";
        _title.Text = "没有正在播放的媒体";
        _artist.Text = "打开任意播放器即可自动识别";
        _progress.Value = 0;
        _elapsed.Text = "";
        _total.Text = "";
        _play.Icon = IconKind.Play;
        _play.IsEnabled = false;
        _previous.IsEnabled = false;
        _next.IsEnabled = false;
        _repeat.IsEnabled = false;
    }

    private void UpdateProgress()
    {
        var snapshot = _snapshot;
        if (snapshot is null) return;

        var position = snapshot.Position;
        if (snapshot.IsPlaying) position += DateTime.UtcNow - snapshot.CapturedAt;
        if (position < TimeSpan.Zero) position = TimeSpan.Zero;
        if (snapshot.Duration > TimeSpan.Zero && position > snapshot.Duration) position = snapshot.Duration;

        _progress.Value = snapshot.Duration > TimeSpan.Zero ? position.TotalSeconds / snapshot.Duration.TotalSeconds : 0;
        _elapsed.Text = Format(position);
        _total.Text = snapshot.Duration > TimeSpan.Zero ? Format(snapshot.Duration) : "";
    }

    private void UpdateRepeatButton()
    {
        _repeat.IsEnabled = _service.HasSession;
        _repeat.Variant = _service.RepeatMode == "None" ? GlassButtonVariant.Ghost : GlassButtonVariant.Primary;
        _repeat.ToolTip = _service.RepeatMode switch
        {
            "Track" => "单曲循环",
            "List" => "列表循环",
            _ => "不循环",
        };
    }

    private static string Format(TimeSpan time) => $"{(int)time.TotalMinutes}:{time.Seconds:00}";

    protected override void OnSettingsApplied() => ApplyInk();

    private async System.Threading.Tasks.Task ShowLyricsAsync()
    {
        var snapshot = _snapshot;
        if (snapshot is null || !Settings.MediaLyrics) return;
        string heading = snapshot.Title + (string.IsNullOrWhiteSpace(snapshot.Artist) ? "" : " — " + snapshot.Artist);
        LyricsWindow.ShowLyrics(Settings, heading, "正在取歌词…");
        string? lyrics = await _lyrics.FetchAsync(snapshot.Artist, snapshot.Title);
        LyricsWindow.ShowLyrics(Settings, heading,
            string.IsNullOrWhiteSpace(lyrics) ? "没有找到这首歌的歌词（lyrics.ovh 未收录或网络不可用）。" : lyrics);
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("歌词", "点击卡片标题查看在线歌词。"));
        page.Children.Add(ui.Toggle("允许获取在线歌词", "把「歌手 + 歌名」发给 lyrics.ovh 取纯文本歌词，不上传其它信息。",
            Settings.MediaLyrics, value => Settings.MediaLyrics = value));
        page.Children.Add(ui.Note("歌词没有时间轴，不会逐句滚动；点击进度条可跳转，播放键右侧的循环按钮切换 不循环/单曲/列表。"));
    }

    public override void Shutdown()
    {
        _clock.Stop();
        _refresh.Stop();
        _service.Dispose();
        base.Shutdown();
    }
}
