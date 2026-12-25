using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>截图卡片：可设延时，截主屏到剪贴板，也可以再存一份 PNG 到图片目录。</summary>
public sealed class ScreenshotWidget : WidgetWindow
{
    private readonly ShadowText _status = new() { TextSize = 22, Weight = FontWeights.Medium };
    private readonly TextBlock _detail = new();
    private readonly GlassButton _shoot = new() { Text = "截取全屏", Height = 36, Pad = 18, TextSize = 12.5, Variant = GlassButtonVariant.Primary };
    private readonly DispatcherTimer _countdown;
    private int _remaining;

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    public ScreenshotWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Screenshot, settings, store, 340, 190)
    {
        Glass.IdleIntervalMs = 500;

        _status.Text = "准备好了";
        _status.HorizontalAlignment = HorizontalAlignment.Left;
        _status.VerticalAlignment = VerticalAlignment.Center;

        _detail.FontSize = 10;
        _detail.VerticalAlignment = VerticalAlignment.Top;
        _detail.Margin = new Thickness(0, 0, 0, 0);

        _shoot.HorizontalAlignment = HorizontalAlignment.Left;
        _shoot.VerticalAlignment = VerticalAlignment.Bottom;
        _shoot.Click += (_, _) => BeginCapture();
        System.Windows.Automation.AutomationProperties.SetName(_shoot, "截取全屏");

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("截图", 11, Palette.Tertiary));

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(_status, 1);
        Grid.SetRow(_shoot, 2);
        root.Children.Add(header);
        root.Children.Add(_status);
        root.Children.Add(_shoot);

        SetContent(root);
        ApplyInk();
        UpdateDetail();

        _countdown = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _countdown.Tick += (_, _) => OnCountdown();
    }

    private void ApplyInk()
    {
        _status.Foreground = Palette.Primary;
        _status.Shadow = Palette.Shadow;
        _detail.Foreground = Palette.Tertiary;
    }

    private void UpdateDetail()
    {
        _detail.Text = $"延时 {Settings.ScreenshotDelay} 秒 · " + (Settings.ScreenshotSaveFile ? "同时保存到 图片\\LiquidWidget" : "只复制到剪贴板");
    }

    private void BeginCapture()
    {
        if (_countdown.IsEnabled) return;
        if (Settings.ScreenshotDelay <= 0)
        {
            Capture();
            return;
        }
        _remaining = Settings.ScreenshotDelay;
        _status.Text = _remaining + " 秒后截图…";
        _countdown.Start();
    }

    private void OnCountdown()
    {
        _remaining--;
        if (_remaining > 0)
        {
            _status.Text = _remaining + " 秒后截图…";
            return;
        }
        _countdown.Stop();
        Capture();
    }

    private void Capture()
    {
        try
        {
            var bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds
                         ?? new System.Drawing.Rectangle(0, 0, (int)SystemParameters.PrimaryScreenWidth, (int)SystemParameters.PrimaryScreenHeight);

            using var bitmap = new System.Drawing.Bitmap(bounds.Width, bounds.Height);
            using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, System.Drawing.CopyPixelOperation.SourceCopy);

            var handle = bitmap.GetHbitmap();
            System.Windows.Media.Imaging.BitmapSource source;
            try
            {
                source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                    handle, IntPtr.Zero, Int32Rect.Empty,
                    System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
            }
            finally
            {
                DeleteObject(handle);
            }

            Clipboard.SetImage(source);
            _status.Text = "已复制 " + bounds.Width + "×" + bounds.Height;
            _detail.Text = "剪贴板 · " + DateTime.Now.ToString("HH:mm:ss");

            if (Settings.ScreenshotSaveFile)
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "LiquidWidget");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, "LiquidWidget-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png");
                bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                _detail.Text = "已保存 " + path;
            }
        }
        catch (Exception ex)
        {
            _status.Text = "截图失败";
            _detail.Text = ex.Message;
        }
    }

    protected override void OnSettingsApplied()
    {
        ApplyInk();
        UpdateDetail();
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("截图", "截取主屏全部区域，写入剪贴板。"));
        page.Children.Add(ui.Number("延时", 0, 15, Settings.ScreenshotDelay, "秒", value =>
        {
            Settings.ScreenshotDelay = value;
            UpdateDetail();
        }));
        page.Children.Add(ui.Toggle("同时保存 PNG", "存到 图片\\LiquidWidget\\LiquidWidget-yyyyMMdd-HHmmss.png。",
            Settings.ScreenshotSaveFile, value =>
            {
                Settings.ScreenshotSaveFile = value;
                UpdateDetail();
            }));
        page.Children.Add(ui.Note("多显示器只截主屏；远程桌面下 CopyFromScreen 可能拿不到画面。"));
    }

    public override void Shutdown()
    {
        _countdown.Stop();
        base.Shutdown();
    }
}