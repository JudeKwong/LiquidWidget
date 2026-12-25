using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 天气卡片：当前温度、体感、高低温和未来四小时。
/// 刷新失败时保留上一次成功的数据，状态行提示可点击重试。
/// </summary>
public sealed class WeatherWidget : WidgetWindow
{
    private readonly WeatherService _service = new();
    private readonly TextBlock _city = new();
    private readonly TextBlock _status = new();
    private readonly IconView _icon = new() { Width = 44, Height = 44, Thickness = 1.7 };
    private readonly ShadowText _temperature = new() { TextSize = 42, Weight = FontWeights.Light };
    private readonly TextBlock _condition = new();
    private readonly TextBlock _detail = new();
    private readonly TextBlock _detail2 = new();
    private readonly TextBlock _highLow = new();
    private readonly UniformGrid _hours = new() { Columns = 4 };
    private readonly UniformGrid _precip = new() { Columns = 4, Height = 12 };
    private readonly TextBlock _sun = new();
    private readonly StackPanel _hourHost = new();
    private readonly DispatcherTimer _refreshTimer;
    private CancellationTokenSource? _cts;
    private bool _loading;
    private DateTime _lastFetch = DateTime.MinValue;

    public WeatherWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Weather, settings, store, 340, 252)
    {
        _city.FontSize = 12.5;
        _city.FontWeight = FontWeights.SemiBold;
        _city.VerticalAlignment = VerticalAlignment.Center;
        _city.Cursor = Cursors.Hand;
        _city.ToolTip = "点击切换城市";
        _city.MouseLeftButtonUp += (_, e) => { CycleCity(); e.Handled = true; };

        _status.FontSize = 10;
        _status.HorizontalAlignment = HorizontalAlignment.Right;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.Cursor = Cursors.Hand;
        _status.MouseLeftButtonUp += (_, e) => { _ = RefreshAsync(force: true); e.Handled = true; };

        var header = new Grid { Height = 18 };
        header.Children.Add(_city);
        header.Children.Add(_status);

        _temperature.VerticalAlignment = VerticalAlignment.Center;
        _condition.FontSize = 12.5;
        _detail.FontSize = 10.5;
        _detail.Margin = new Thickness(0, 3, 0, 0);
        _detail2.FontSize = 10;
        _detail2.Margin = new Thickness(0, 1, 0, 0);
        _highLow.FontSize = 10.5;
        _highLow.Margin = new Thickness(0, 2, 0, 0);

        var tempColumn = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        tempColumn.Children.Add(_condition);
        tempColumn.Children.Add(_highLow);

        var main = new Grid { Height = 62, Margin = new Thickness(0, 2, 0, 0) };
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _icon.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_icon, 0);
        main.Children.Add(_icon);

        _temperature.Margin = new Thickness(6, 0, 0, 0);
        Grid.SetColumn(_temperature, 1);
        main.Children.Add(_temperature);

        Grid.SetColumn(tempColumn, 2);
        main.Children.Add(tempColumn);

        _hours.Height = 44;
        _hours.Margin = new Thickness(0, 6, 0, 0);
        _hours.VerticalAlignment = VerticalAlignment.Bottom;

        _precip.Margin = new Thickness(0, 2, 0, 0);
        _sun.FontSize = 9.5;
        _sun.Margin = new Thickness(0, 3, 0, 0);

        _hourHost.VerticalAlignment = VerticalAlignment.Bottom;
        _hourHost.Children.Add(_hours);
        _hourHost.Children.Add(_precip);
        _hourHost.Children.Add(_sun);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(main, 1);
        Grid.SetRow(_detail, 2);
        Grid.SetRow(_detail2, 3);
        Grid.SetRow(_hourHost, 4);
        root.Children.Add(header);
        root.Children.Add(main);
        root.Children.Add(_detail);
        root.Children.Add(_detail2);
        root.Children.Add(_hourHost);

        SetContent(root);
        ApplyInk();
        ShowSnapshot(Settings.Weather);

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
        _refreshTimer.Tick += async (_, _) => await RefreshAsync();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) _ = RefreshAsync();
            else _refreshTimer.Stop();
        };
    }

    protected override void OnShown()
    {
        ApplyInk();
        ShowSnapshot(Settings.Weather);
        _ = RefreshAsync();
        _refreshTimer.Start();
    }

    protected override void OnSettingsApplied()
    {
        ApplyInk();
        _hourHost.Visibility = Settings.WeatherHourly ? Visibility.Visible : Visibility.Collapsed;
        if (Settings.Weather is not null) ShowSnapshot(Settings.Weather);
    }

    /// <summary>城市变更后由管理器显式触发一次刷新。</summary>
    public void RefreshWeather() => _ = RefreshAsync(force: true);

    /// <summary>点击城市名在已保存的城市之间循环。</summary>
    private void CycleCity()
    {
        var cities = Settings.Cities;
        if (cities.Length <= 1)
        {
            SetStatus("在卡片设置里添加城市");
            return;
        }

        int index = Array.FindIndex(cities, c => string.Equals(c, Settings.City, StringComparison.OrdinalIgnoreCase));
        string next = cities[(index + 1) % cities.Length];
        Settings.City = next;
        Settings.Latitude = null;
        Settings.Longitude = null;
        Settings.Weather = null;
        Store.SaveSoon();
        _city.Text = next;
        _ = RefreshAsync(force: true);
    }

    private void ApplyInk()
    {
        _city.Foreground = Palette.Primary;
        _status.Foreground = Palette.Tertiary;
        _temperature.Foreground = Palette.Primary;
        _temperature.Shadow = Palette.Shadow;
        _condition.Foreground = Palette.Primary;
        _detail.Foreground = Palette.Tertiary;
        _detail2.Foreground = Palette.Tertiary;
        _highLow.Foreground = Palette.Secondary;
        _icon.Stroke = Palette.Primary;
        _sun.Foreground = Palette.Tertiary;
    }

    private async Task RefreshAsync(bool force = false)
    {
        if (_loading) return;
        if (!force && DateTime.Now - _lastFetch < TimeSpan.FromMinutes(2)) return;
        _loading = true;
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        SetStatus("更新中…");

        try
        {
            var result = await _service.FetchAsync(Settings.City, Settings.Latitude, Settings.Longitude, _cts.Token);
            if (result is null)
            {
                SetStatus("更新失败 · 点击重试");
                return;
            }

            var snapshot = new WeatherSnapshot
            {
                Label = result.Label,
                Temperature = result.Temperature,
                Apparent = result.Apparent,
                High = result.High,
                Low = result.Low,
                Humidity = result.Humidity,
                Wind = result.Wind,
                Code = result.Code,
                IsDay = result.IsDay,
                Aqi = result.Aqi,
                AqiLabel = result.AqiLabel,
                PrecipProbability = result.PrecipProbability,
                UvIndex = result.UvIndex,
                UpdatedAt = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture),
                HourTemperatures = result.HourTemperatures,
                HourCodes = result.HourCodes,
                HourTimes = result.HourTimes,
                HourPrecip = result.HourPrecip ?? Array.Empty<double>(),
                Sunrise = result.Sunrise,
                Sunset = result.Sunset,
                MinutelyPrecip = result.MinutelyPrecip ?? Array.Empty<double>(),
                MinutelyTimes = result.MinutelyTimes ?? Array.Empty<string>(),
            };

            Settings.City = result.Label;
            var cities = new System.Collections.Generic.List<string>(Settings.Cities);
            if (!cities.Exists(c => string.Equals(c, result.Label, StringComparison.OrdinalIgnoreCase)))
            {
                cities.Add(result.Label);
                if (cities.Count > 8) cities.RemoveAt(0);
                Settings.Cities = cities.ToArray();
            }
            Settings.Latitude = result.Latitude;
            Settings.Longitude = result.Longitude;
            Settings.Weather = snapshot;
            Store.SaveSoon();
            _lastFetch = DateTime.Now;

            ShowSnapshot(snapshot);
            SetStatus(snapshot.UpdatedAt + " 更新");
        }
        catch (OperationCanceledException)
        {
            SetStatus("已取消");
        }
        catch
        {
            SetStatus("网络不可用 · 点击重试");
        }
        finally
        {
            _loading = false;
        }
    }

    private void ShowSnapshot(WeatherSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            _city.Text = string.IsNullOrWhiteSpace(Settings.City) ? "未设置城市" : Settings.City;
            _temperature.Text = "—";
            _condition.Text = "等待天气数据";
            _detail.Text = "右键卡片 → 设置 → 填写城市";
            _detail2.Text = "";
            _highLow.Text = "";
            _hours.Children.Clear();
            _precip.Children.Clear();
            _sun.Text = "";
            _hourHost.Visibility = Settings.WeatherHourly ? Visibility.Visible : Visibility.Collapsed;
            _icon.Kind = IconKind.CloudSun;
            return;
        }

        _city.Text = snapshot.Label;
        _temperature.Text = Ui.Temperature(snapshot.Temperature);
        _condition.Text = WeatherCodes.Describe(snapshot.Code);
        _detail.Text = $"体感 {Ui.Temperature(snapshot.Apparent)} · 湿度 {snapshot.Humidity:0}% · 风 {snapshot.Wind:0} km/h";
        _detail.ToolTip = "数据来源 Open-Meteo，每 15 分钟刷新";
        var second = new System.Collections.Generic.List<string>();
        if (snapshot.Aqi > 0) second.Add($"AQI {snapshot.Aqi} {snapshot.AqiLabel}");
        second.Add($"降水 {snapshot.PrecipProbability:0}%");
        if (snapshot.UvIndex > 0) second.Add($"UV {snapshot.UvIndex:0.#}");
        _detail2.Text = string.Join(" · ", second);
        _highLow.Text = "高 " + Ui.Temperature(snapshot.High) + " · 低 " + Ui.Temperature(snapshot.Low);
        _highLow.TextAlignment = TextAlignment.Left;
        _icon.Kind = WeatherCodes.Icon(snapshot.Code, snapshot.IsDay);

        _hours.Children.Clear();
        int count = Math.Min(4, snapshot.HourTemperatures.Length);
        for (int i = 0; i < count; i++)
        {
            var cell = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var time = Ui.Label(i == 0 ? "现在" : snapshot.HourTimes[i], 10, Palette.Tertiary);
            time.HorizontalAlignment = HorizontalAlignment.Center;
            var icon = new IconView
            {
                Kind = WeatherCodes.Icon(snapshot.HourCodes[i], snapshot.IsDay),
                Width = 17,
                Height = 17,
                Stroke = Palette.Primary,
                Margin = new Thickness(0, 2, 0, 1),
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            var temp = Ui.Label(Ui.Temperature(snapshot.HourTemperatures[i]), 11.5, Palette.Primary, FontWeights.Medium);
            temp.HorizontalAlignment = HorizontalAlignment.Center;
            cell.Children.Add(time);
            cell.Children.Add(icon);
            cell.Children.Add(temp);
            _hours.Children.Add(cell);
        }

        _precip.Children.Clear();
        var precip = snapshot.HourPrecip ?? Array.Empty<double>();
        for (int i = 0; i < count; i++)
        {
            double probability = i < precip.Length ? Math.Clamp(precip[i], 0, 100) : 0;
            var bar = new Border
            {
                Width = 14,
                Height = Math.Max(1, 10 * probability / 100),
                CornerRadius = new CornerRadius(3),
                Background = Palette.AccentSoft,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                ToolTip = $"降水 {probability:0}%",
            };
            _precip.Children.Add(bar);
        }

        if (!string.IsNullOrEmpty(snapshot.Sunrise) || !string.IsNullOrEmpty(snapshot.Sunset))
            _sun.Text = $"日出 {snapshot.Sunrise} · 日落 {snapshot.Sunset}";
        else
            _sun.Text = "";

        double peak = 0;
        foreach (double value in snapshot.MinutelyPrecip ?? Array.Empty<double>()) peak = Math.Max(peak, value);
        if (peak > 0.05)
            _sun.Text = (_sun.Text.Length > 0 ? _sun.Text + " · " : "") + $"1h 降水 {peak:0.0} mm";

        _hourHost.Visibility = Settings.WeatherHourly ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetStatus(string text)
    {
        _status.Text = text;
        _status.Foreground = Palette.Tertiary;
    }

    private async System.Threading.Tasks.Task LocateAsync()
    {
        SetStatus("定位中…");
        var located = await _service.LocateAsync(CancellationToken.None);
        if (located is null)
        {
            SetStatus("定位失败");
            return;
        }
        Settings.City = located.Value.City;
        Settings.Latitude = located.Value.Lat;
        Settings.Longitude = located.Value.Lon;
        Store.SaveSoon();
        await RefreshAsync(force: true);
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("城市", "数据来自 Open-Meteo，免密钥；首次输入城市名会自动地理编码。"));
        page.Children.Add(ui.Text("当前城市", string.IsNullOrWhiteSpace(Settings.City) ? "北京" : Settings.City, value =>
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            Settings.City = value;
            Settings.Latitude = null;
            Settings.Longitude = null;
            Settings.Weather = null;
            Store.SaveSoon();
            _ = RefreshAsync(force: true);
        }, "例如 上海 / Tokyo"));
        page.Children.Add(ui.Buttons(("用当前网络位置", () =>
        {
            _ = LocateAsync();
        })));

        page.Children.Add(ui.Toggle("显示逐小时与降水", "未来四小时的温度、天气图标、降水概率与日出日落。",
            Settings.WeatherHourly, value =>
            {
                Settings.WeatherHourly = value;
                _hourHost.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }));

        if (Settings.Cities.Length > 1)
        {
            page.Children.Add(ui.Section("已保存的城市", "点一下直接切过去，卡片上的城市名也用来轮换。"));
            var row = new WrapPanel();
            foreach (var city in Settings.Cities)
            {
                var name = city;
                var button = new GlassButton
                {
                    Text = name,
                    Height = 30,
                    Pad = 12,
                    TextSize = 11,
                    Margin = new Thickness(0, 0, 8, 8),
                    Variant = string.Equals(name, Settings.City, StringComparison.OrdinalIgnoreCase)
                        ? GlassButtonVariant.Primary
                        : GlassButtonVariant.Default,
                };
                button.Click += (_, _) =>
                {
                    Settings.City = name;
                    Settings.Latitude = null;
                    Settings.Longitude = null;
                    Settings.Weather = null;
                    Store.SaveSoon();
                    _ = RefreshAsync(force: true);
                };
                row.Children.Add(button);
            }
            page.Children.Add(row);
        }
    }

    public override void Shutdown()
    {
        _cts?.Cancel();
        _refreshTimer.Stop();
        base.Shutdown();
    }
}
