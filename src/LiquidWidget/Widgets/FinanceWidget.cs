using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>汇率与加密行情：Frankfurter 汇率 + CoinGecko 加密，两个源各取各的。</summary>
public sealed class FinanceWidget : WidgetWindow
{
    private readonly FinanceService _service = new();
    private readonly StackPanel _rows = new();
    private readonly TextBlock _status = new();
    private readonly GlassButton _refresh = new() { Icon = IconKind.Refresh, Width = 24, Height = 24, Pad = 4, Variant = GlassButtonVariant.Ghost };
    private readonly DispatcherTimer _timer;
    private CancellationTokenSource? _cts;
    private bool _loading;

    public FinanceWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Finance, settings, store, 340, 226)
    {
        Glass.IdleIntervalMs = 200;

        _status.FontSize = 10;
        _status.HorizontalAlignment = HorizontalAlignment.Right;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.Margin = new Thickness(0, 0, 30, 0);

        _refresh.HorizontalAlignment = HorizontalAlignment.Right;
        _refresh.VerticalAlignment = VerticalAlignment.Center;
        _refresh.ToolTip = "刷新行情";
        _refresh.Click += (_, _) => _ = LoadAsync();
        System.Windows.Automation.AutomationProperties.SetName(_refresh, "刷新行情");

        var header = new Grid { Height = 24 };
        header.Children.Add(Ui.Label("汇率行情", 11, Palette.Tertiary));
        header.Children.Add(_status);
        header.Children.Add(_refresh);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(_rows, 1);
        root.Children.Add(header);
        root.Children.Add(_rows);

        SetContent(root);
        ApplyInk();
        ShowPlaceholder("正在取行情…");

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
        _timer.Tick += (_, _) => _ = LoadAsync();
        IsVisibleChanged += (_, _) => { if (IsVisible) { _ = LoadAsync(); _timer.Start(); } else _timer.Stop(); };
    }

    private void ApplyInk() => _status.Foreground = Palette.Tertiary;

    protected override void OnShown()
    {
        ApplyInk();
        _ = LoadAsync();
        _timer.Start();
    }

    protected override void OnSettingsApplied() => ApplyInk();

    private void ShowPlaceholder(string text)
    {
        _rows.Children.Clear();
        var label = Ui.Label(text, 10.5, Palette.Tertiary);
        label.Margin = new Thickness(2, 8, 0, 0);
        label.TextWrapping = TextWrapping.Wrap;
        _rows.Children.Add(label);
    }

    private async System.Threading.Tasks.Task LoadAsync()
    {
        if (_loading) return;
        _loading = true;
        _status.Text = "更新中…";
        _cts?.Cancel();
        _cts = new CancellationTokenSource();

        var quotes = await _service.FetchAsync(Settings.FinanceBase, Settings.FinanceTargets, Settings.FinanceCrypto, _cts.Token);
        _loading = false;
        if (quotes.Count == 0)
        {
            _status.Text = "更新失败";
            if (_rows.Children.Count == 0) ShowPlaceholder("取不到行情，检查网络后点刷新。");
            return;
        }

        _rows.Children.Clear();
        foreach (var quote in quotes)
        {
            var row = new Grid { Height = 38, Margin = new Thickness(0, 0, 0, 5) };
            row.Children.Add(new GlassSurface { CornerRadius = 12 });

            var label = Ui.Label(quote.Label, 11.5, Palette.Secondary);
            label.Margin = new Thickness(12, 0, 0, 0);
            label.VerticalAlignment = VerticalAlignment.Center;

            var value = new TextBlock
            {
                Text = quote.Value,
                FontFamily = Ui.DisplayFont,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Palette.Primary,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0),
            };

            row.Children.Add(label);
            row.Children.Add(value);

            if (Math.Abs(quote.ChangePercent) > 0.001)
            {
                var change = Ui.Label((quote.ChangePercent >= 0 ? "▲ " : "▼ ") + Math.Abs(quote.ChangePercent).ToString("0.0", CultureInfo.InvariantCulture) + "%",
                    9.5, quote.ChangePercent >= 0 ? Palette.Accent : Palette.Danger);
                change.HorizontalAlignment = HorizontalAlignment.Right;
                change.VerticalAlignment = VerticalAlignment.Center;
                change.Margin = new Thickness(0, 0, 96, 0);
                row.Children.Add(change);
            }

            _rows.Children.Add(row);
        }

        _status.Text = DateTime.Now.ToString("HH:mm") + " 更新";
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("行情", "汇率来自 Frankfurter（ECB），加密来自 CoinGecko。"));
        page.Children.Add(ui.Text("基准货币", Settings.FinanceBase, value =>
        {
            Settings.FinanceBase = value.Length == 0 ? "USD" : value.ToUpperInvariant();
            _ = LoadAsync();
        }, "USD / CNY / EUR"));
        page.Children.Add(ui.Text("换算目标", Settings.FinanceTargets, value =>
        {
            Settings.FinanceTargets = value.ToUpperInvariant();
            _ = LoadAsync();
        }, "CNY,EUR,JPY"));
        page.Children.Add(ui.Toggle("显示 BTC / ETH", "用 CoinGecko 取美元价与 24 小时涨跌。",
            Settings.FinanceCrypto, value =>
            {
                Settings.FinanceCrypto = value;
                _ = LoadAsync();
            }));
    }

    public override void Shutdown()
    {
        _cts?.Cancel();
        _timer.Stop();
        base.Shutdown();
    }
}