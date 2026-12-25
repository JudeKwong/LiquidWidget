using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LiquidWidget.Controls;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>歌词预览：一块复用的玻璃窗口，内容是可滚动的纯文本歌词。</summary>
public sealed class LyricsWindow : Window
{
    private static LyricsWindow? _instance;
    private readonly GlassChrome _chrome;
    private readonly TextBlock _title = new();
    private readonly TextBlock _body = new();
    private readonly ScrollViewer _scroller;

    private LyricsWindow(AppSettings settings)
    {
        Width = 460;
        Height = 480;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = Ui.TextFont;
        Title = "Liquid Widget 歌词";

        _chrome = new GlassChrome(this, settings, 26, new Thickness(24, 18, 24, 18));
        _chrome.Glass.IdleIntervalMs = 800;
        Content = _chrome.Root;

        _title.FontSize = 14;
        _title.FontWeight = FontWeights.SemiBold;
        _title.Foreground = _chrome.Ink.Primary;
        _title.Margin = new Thickness(0, 0, 40, 8);
        _title.TextTrimming = TextTrimming.CharacterEllipsis;

        _body.FontSize = 12.5;
        _body.Foreground = _chrome.Ink.Secondary;
        _body.TextWrapping = TextWrapping.Wrap;
        _body.LineHeight = 20;
        _body.Margin = new Thickness(0, 0, 12, 0);

        _scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _body,
        };

        var close = new GlassButton { Icon = IconKind.Close, Width = 30, Height = 30, Pad = 6, Variant = GlassButtonVariant.Ghost, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        close.Click += (_, _) => Hide();

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(_title, 0);
        Grid.SetRow(close, 0);
        Grid.SetRow(_scroller, 1);
        grid.Children.Add(_title);
        grid.Children.Add(close);
        grid.Children.Add(_scroller);
        _chrome.Content.Children.Add(grid);

        Loaded += (_, _) => _chrome.Activate(settings);
        Closed += (_, _) => { _chrome.Deactivate(); _instance = null; };
        MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) Hide(); };
    }

    public static void ShowLyrics(AppSettings settings, string heading, string text)
    {
        _instance ??= new LyricsWindow(settings);
        _instance._title.Text = heading;
        _instance._body.Text = text;
        _instance._scroller.ScrollToTop();
        if (!_instance.IsVisible) _instance.Show();
        _instance.Activate();
    }
}