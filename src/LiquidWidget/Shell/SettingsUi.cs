using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>
/// 设置行工厂：按 WinIsland 的表单样式产出复选框行、滑杆行、输入框与按钮。
/// 控制中心与每张卡片的设置窗口共用；每次改动只写设置并回调 persist。
/// </summary>
public sealed class SettingsUi
{
    private readonly InkPalette _ink;
    private readonly Action _persist;
    private readonly Dictionary<string, WinUi.SliderRow> _sliders = new();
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
        panel.Children.Add(WinUi.Label(title, _ink));
        if (!string.IsNullOrWhiteSpace(hint))
            panel.Children.Add(WinUi.Hint(hint!, _ink));
        return panel;
    }

    public FrameworkElement Toggle(string title, string description, bool value, Action<bool> setter)
    {
        return WinUi.ToggleRow(title, description, value, v =>
        {
            if (_syncing) return;
            Apply(() => setter(v));
        }, _ink);
    }

    public FrameworkElement Slider(string label, double min, double max, double value, Func<double, string> format, Action<double> setter)
        => Slider(label, label, min, max, value, format, setter);

    public FrameworkElement Slider(string key, string label, double min, double max, double value, Func<double, string> format, Action<double> setter)
    {
        var row = WinUi.Slider(label, min, max, value, format, v =>
        {
            if (_syncing) return;
            Apply(() => setter(v));
        }, _ink);
        _sliders[key] = row;
        return row.Root;
    }

    /// <summary>批量同步滑杆（换搭配、套预设后调用），不触发写盘。</summary>
    public void SetSlider(string key, double value)
    {
        if (!_sliders.TryGetValue(key, out var row)) return;
        using (Silent())
        {
            row.Slider.Value = Math.Clamp(value, row.Slider.Minimum, row.Slider.Maximum);
            row.ValueText.Text = row.Format(row.Slider.Value);
        }
    }

    public FrameworkElement Number(string label, int min, int max, int value, string suffix, Action<int> setter) =>
        Slider(label, min, max, value, v => $"{(int)Math.Round(v)} {suffix}".Trim(), v => setter((int)Math.Round(v)));

    /// <summary>下拉框（WinIsland 的 ComboBox）：二选一 / 三选一。</summary>
    public FrameworkElement Choice(string label, IReadOnlyList<(string Key, string Text)> options, string selected, Action<string> setter)
    {
        var panel = new StackPanel();
        panel.Children.Add(WinUi.Label(label, _ink));
        var texts = new List<string>();
        int selectedIndex = 0;
        for (int i = 0; i < options.Count; i++)
        {
            texts.Add(options[i].Text);
            if (string.Equals(options[i].Key, selected, StringComparison.OrdinalIgnoreCase)) selectedIndex = i;
        }
        var combo = WinUi.Combo(texts, selectedIndex, index =>
        {
            if (_syncing || index < 0 || index >= options.Count) return;
            Apply(() => setter(options[index].Key));
        }, _ink, 220);
        panel.Children.Add(combo);
        return panel;
    }

    public FrameworkElement Text(string label, string value, Action<string> commit, string placeholder = "")
    {
        var panel = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
        panel.Children.Add(WinUi.Label(label, _ink));
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var box = WinUi.Box(value, _ink);
        System.Windows.Automation.AutomationProperties.SetName(box, label);
        if (!string.IsNullOrEmpty(placeholder)) box.ToolTip = placeholder;
        var button = WinUi.Button("保存", () => Apply(() => commit(box.Text.Trim())), _ink);
        button.Margin = new Thickness(8, 0, 0, 0);
        box.KeyDown += (_, e) =>
        {
            if (e.Key != System.Windows.Input.Key.Enter) return;
            Apply(() => commit(box.Text.Trim()));
            e.Handled = true;
        };
        row.Children.Add(box);
        row.Children.Add(button);
        panel.Children.Add(row);
        return panel;
    }

    /// <summary>多行文本（每行一个来源/地址），带「保存」按钮。</summary>
    public FrameworkElement Multiline(string label, string value, Action<string> commit, double height = 70)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 6, 0, 10) };
        panel.Children.Add(WinUi.Label(label, _ink));
        var box = WinUi.Box(value, _ink);
        box.AcceptsReturn = true;
        box.TextWrapping = TextWrapping.Wrap;
        box.VerticalContentAlignment = VerticalAlignment.Top;
        box.Height = height;
        box.Padding = new Thickness(11, 8, 10, 8);
        box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        System.Windows.Automation.AutomationProperties.SetName(box, label);
        panel.Children.Add(box);

        var button = WinUi.Button("保存", () => Apply(() => commit(box.Text.Trim())), _ink);
        button.HorizontalAlignment = HorizontalAlignment.Right;
        button.Margin = new Thickness(0, 8, 0, 0);
        panel.Children.Add(button);
        return panel;
    }

    public StackPanel Buttons(params (string Text, Action Click)[] buttons)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 8, 0, 6),
        };
        for (int i = 0; i < buttons.Length; i++)
        {
            var (text, click) = buttons[i];
            var button = WinUi.Button(text, () => Apply(click), _ink);
            if (i > 0) button.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(button);
        }
        return row;
    }

    public TextBlock Note(string text)
    {
        var note = WinUi.Hint(text, _ink);
        note.Margin = new Thickness(0, 6, 0, 6);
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