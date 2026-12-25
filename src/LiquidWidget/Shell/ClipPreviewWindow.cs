using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiquidWidget.Controls;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>剪贴板条目的大图/全文预览：复用一块玻璃小窗，Esc 关闭。</summary>
public sealed class ClipPreviewWindow : Window
{
    private static ClipPreviewWindow? _instance;
    private readonly GlassChrome _chrome;
    private readonly ScrollViewer _scroller = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly TextBlock _title = new();

    private ClipPreviewWindow(AppSettings settings)
    {
        Width = 500;
        Height = 420;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = Ui.TextFont;
        Title = "Liquid Widget 剪贴板预览";

        _chrome = new GlassChrome(this, settings, 26, new Thickness(24, 18, 24, 18));
        _chrome.Glass.IdleIntervalMs = 800;
        Content = _chrome.Root;

        _title.FontSize = 13;
        _title.FontWeight = FontWeights.SemiBold;
        _title.Foreground = _chrome.Ink.Primary;
        _title.Margin = new Thickness(0, 0, 64, 8);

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

    public static void ShowItem(AppSettings settings, string kind, string text, string imageBase64)
    {
        _instance ??= new ClipPreviewWindow(settings);
        _instance.Render(kind, text, imageBase64);
        if (!_instance.IsVisible) _instance.Show();
        _instance.Activate();
    }

    private void Render(string kind, string text, string imageBase64)
    {
        _title.Text = kind == "image" ? "图片预览" : kind == "files" ? "文件列表" : "文本预览";
        _scroller.Content = null;
        if (kind == "image")
        {
            try
            {
                var bytes = Convert.FromBase64String(imageBase64);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = new System.IO.MemoryStream(bytes);
                bitmap.EndInit();
                bitmap.Freeze();
                _scroller.Content = new Image { Source = bitmap, Stretch = Stretch.Uniform, MaxHeight = 430, HorizontalAlignment = HorizontalAlignment.Center };
            }
            catch
            {
                _scroller.Content = Ui.Label("图片无法解码", 12, _chrome.Ink.Tertiary);
            }
        }
        else
        {
            var block = new TextBlock
            {
                Text = text ?? "",
                FontFamily = Ui.TextFont,
                FontSize = 12.5,
                Foreground = _chrome.Ink.Primary,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19,
            };
            _scroller.Content = block;
        }
    }

    protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape) { Hide(); e.Handled = true; }
        base.OnKeyDown(e);
    }
}