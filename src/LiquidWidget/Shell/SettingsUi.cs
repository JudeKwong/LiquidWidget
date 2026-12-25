using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LiquidWidget.Controls;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>
/// 设置行工厂：控制中心和每张卡片自己的设置窗口共用同一套玻璃行。
/// 每次改动只写设置并回调 persist，界面刷新由调用方负责。
/// </summary>
public sealed class SettingsUi
{
    private readonly InkPalette _ink;
    private readonly Action _persist;
    private readonly Dictionary<string, (GlassSlider Slider, TextBlock Text, Func<double, string> Format)> _sliders = new();
    private bool _syncing;

    public SettingsUi(InkPalette ink, Action persist)
    {
        _ink = ink;
        _persist = persist;
    }

    public InkPalette Ink => _ink;

    public StackPanel Section(string title, string? hint = null)
    {
        var panel = new StackPanel();
        var label = Ui.Label(title, 13, _ink.Primary, FontWeights.SemiBold);
        label.Margin = new Thickness(0, 14, 0, 2);
        panel.Children.Add(label);
        if (!string.IsNullOrWhiteSpace(hint))
        {
            var note = Ui.Label(hint!, 10, _ink.Tertiary);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(note);
        }
        return panel;
    }

    public Grid Toggle(string title, string description, bool value, Action<bool> setter)
    {
        var row = new Grid { Height = 62, Margin = new Thickness(0, 0, 0, 10) };
        row.Children.Add(new GlassSurface { CornerRadius = 18 });

        var inner = new Grid { Margin = new Thickness(16, 10, 14, 10) };
        inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(Ui.Label(title, 12.5, _ink.Primary, FontWeights.Medium));
        var desc = Ui.Label(description, 10, _ink.Tertiary);
        desc.TextWrapping = TextWrapping.Wrap;
        desc.Margin = new Thickness(0, 2, 10, 0);
        text.Children.Add(desc);

        var toggle = new GlassToggle { IsChecked = value, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(toggle, title);
        toggle.Checked += (_, _) => { if (!_syncing) Apply(() => setter(true)); };
        toggle.Unchecked += (_, _) => { if (!_syncing) Apply(() => setter(false)); };

        Grid.SetColumn(text, 0);
        Grid.SetColumn(toggle, 1);
        inner.Children.Add(text);
        inner.Children.Add(toggle);
        row.Children.Add(inner);
        return row;
    }

    public Grid Slider(string label, double min, double max, double value, Func<double, string> format, Action<double> setter)
        => Slider(label, label, min, max, value, format, setter);

    public Grid Slider(string key, string label, double min, double max, double value, Func<double, string> format, Action<double> setter)
    {
        var panel = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });

        var name = Ui.Label(label, 11, _ink.Secondary);
        var valueText = Ui.Label(format(Math.Clamp(value, min, max)), 11, _ink.Primary, FontWeights.Medium);
        valueText.HorizontalAlignment = HorizontalAlignment.Right;

        var top = new Grid();
        top.Children.Add(name);
        top.Children.Add(valueText);

        var slider = new GlassSlider
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            SmallChange = (max - min) / 100,
            LargeChange = (max - min) / 10,
            Height = 28,
        };
        System.Windows.Automation.AutomationProperties.SetName(slider, label);
        slider.ValueChanged += (_, e) =>
        {
            valueText.Text = format(e.NewValue);
            if (_syncing) return;
            Apply(() => setter(e.NewValue));
        };

        Grid.SetRow(top, 0);
        Grid.SetRow(slider, 1);
        panel.Children.Add(top);
        panel.Children.Add(slider);
        _sliders[key] = (slider, valueText, format);
        return panel;
    }

    /// <summary>批量同步滑杆（换搭配、套预设后调用），不触发写盘。</summary>
    public void SetSlider(string key, double value)
    {
        if (!_sliders.TryGetValue(key, out var entry)) return;
        var (slider, text, format) = entry;
        using (Silent())
        {
            slider.Value = Math.Clamp(value, slider.Minimum, slider.Maximum);
            text.Text = format(slider.Value);
        }
    }

    public Grid Number(string label, int min, int max, int value, string suffix, Action<int> setter) =>
        Slider(label, min, max, value, v => $"{(int)Math.Round(v)} {suffix}".Trim(), v => setter((int)Math.Round(v)));

    /// <summary>一组并排的小按钮，用于二选一/三选一。</summary>
    public Grid Choice(string label, IReadOnlyList<(string Key, string Text)> options, string selected, Action<string> setter)
    {
        var panel = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });

        var name = Ui.Label(label, 11, _ink.Secondary);
        Grid.SetRow(name, 0);
        panel.Children.Add(name);

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (key, text) in options)
        {
            var button = new GlassButton
            {
                Text = text,
                Height = 32,
                Pad = 12,
                TextSize = 11.5,
                Margin = new Thickness(0, 0, 8, 0),
                Variant = string.Equals(key, selected, StringComparison.OrdinalIgnoreCase)
                    ? GlassButtonVariant.Primary
                    : GlassButtonVariant.Default,
            };
            button.Click += (_, _) =>
            {
                foreach (var child in row.Children)
                    if (child is GlassButton other) other.Variant = GlassButtonVariant.Default;
                button.Variant = GlassButtonVariant.Primary;
                Apply(() => setter(key));
            };
            row.Children.Add(button);
        }

        Grid.SetRow(row, 1);
        panel.Children.Add(row);
        return panel;
    }

    public Grid Text(string label, string value, Action<string> commit, string placeholder = "")
    {
        var panel = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });

        var name = Ui.Label(label, 11, _ink.Secondary);
        Grid.SetRow(name, 0);
        panel.Children.Add(name);

        var row = new Grid { Height = 38 };
        row.Children.Add(new GlassSurface { CornerRadius = 19 });
        var box = new TextBox
        {
            Text = value,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 0, 8, 0),
            FontSize = 12.5,
            FontFamily = Ui.TextFont,
            Foreground = _ink.Primary,
            CaretBrush = _ink.Accent,
            SelectionBrush = _ink.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 70, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(box, label);
        if (!string.IsNullOrEmpty(placeholder)) box.ToolTip = placeholder;

        var button = new GlassButton
        {
            Text = "保存",
            Height = 30,
            Pad = 12,
            TextSize = 11,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(button, label + " 保存");
        button.Click += (_, _) => Apply(() => commit(box.Text.Trim()));
        box.KeyDown += (_, e) =>
        {
            if (e.Key != System.Windows.Input.Key.Enter) return;
            Apply(() => commit(box.Text.Trim()));
            e.Handled = true;
        };

        row.Children.Add(box);
        row.Children.Add(button);
        Grid.SetRow(row, 1);
        panel.Children.Add(row);
        return panel;
    }

    /// <summary>多行文本（每行一个来源/地址），带「保存」按钮。</summary>
    public Grid Multiline(string label, string value, Action<string> commit, double height = 70)
    {
        var panel = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(height) });
        panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var name = Ui.Label(label, 11, _ink.Secondary);
        Grid.SetRow(name, 0);
        panel.Children.Add(name);

        var box = new TextBox
        {
            Text = value,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 6, 10, 6),
            FontSize = 11,
            FontFamily = Ui.TextFont,
            Foreground = _ink.Primary,
            CaretBrush = _ink.Accent,
            SelectionBrush = _ink.Accent,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        System.Windows.Automation.AutomationProperties.SetName(box, label);

        var host = new Grid();
        host.Children.Add(new GlassSurface { CornerRadius = 14 });
        host.Children.Add(box);
        Grid.SetRow(host, 1);
        panel.Children.Add(host);

        var button = new GlassButton
        {
            Text = "保存",
            Height = 28,
            Pad = 12,
            TextSize = 10.5,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 6, 0, 0),
        };
        button.Click += (_, _) => Apply(() => commit(box.Text.Trim()));
        Grid.SetRow(button, 2);
        panel.Children.Add(button);
        return panel;
    }

    public StackPanel Buttons(params (string Text, Action Click)[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        for (int i = 0; i < buttons.Length; i++)
        {
            var (text, click) = buttons[i];
            var button = new GlassButton
            {
                Text = text,
                Height = 32,
                Pad = 12,
                TextSize = 11.5,
                Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0),
                Variant = i == 0 ? GlassButtonVariant.Default : GlassButtonVariant.Ghost,
            };
            button.Click += (_, _) => Apply(click);
            row.Children.Add(button);
        }
        return row;
    }

    public TextBlock Note(string text)
    {
        var note = Ui.Label(text, 10, _ink.Tertiary);
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 6, 0, 0);
        return note;
    }

    public TextBlock Label(string text, double size = 11, FontWeight? weight = null) =>
        Ui.Label(text, size, _ink.Secondary, weight);

    /// <summary>外部批量改设置时用它同步控件，不触发写盘。</summary>
    public IDisposable Silent() => new SyncScope(this);

    private void Apply(Action action)
    {
        if (_syncing) return;
        action();
        _persist();
    }

    private sealed class SyncScope : IDisposable
    {
        private readonly SettingsUi _owner;

        public SyncScope(SettingsUi owner)
        {
            _owner = owner;
            _owner._syncing = true;
        }

        public void Dispose() => _owner._syncing = false;
    }
}
