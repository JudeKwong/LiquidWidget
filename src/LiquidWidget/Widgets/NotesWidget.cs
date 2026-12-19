using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Core;

namespace LiquidWidget.Widgets;

/// <summary>便签卡片：可编辑文本自动保存到设置文件，带占位提示与保存状态。</summary>
public sealed class NotesWidget : WidgetWindow
{
    private readonly TextBox _editor;
    private readonly TextBlock _placeholder;
    private readonly TextBlock _status;
    private readonly TextBlock _count;
    private readonly DispatcherTimer _saveTimer;
    private bool _loaded;

    public NotesWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Notes, settings, store, 340, 256)
    {
        var title = Ui.Label("便签", 11.5, Palette.Secondary);

        _status = Ui.Label("", 10, Palette.Tertiary);
        _status.HorizontalAlignment = HorizontalAlignment.Right;

        var header = new Grid { Height = 18 };
        header.Children.Add(title);
        header.Children.Add(_status);

        _editor = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            FontFamily = Ui.TextFont,
            FontSize = 12.5,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            SelectionBrush = Palette.Accent,
            SelectionOpacity = 0.35,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            AcceptsTab = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(0, 6, 0, 0),
            Text = settings.Notes ?? "",
        };
        SpellCheck.SetIsEnabled(_editor, false);

        _placeholder = new TextBlock
        {
            Text = "记点什么…（自动保存）",
            FontSize = 12.5,
            Foreground = Palette.Tertiary,
            Margin = new Thickness(2, 9, 0, 0),
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Top,
        };

        _editor.TextChanged += OnTextChanged;
        _editor.GotKeyboardFocus += (_, _) => _placeholder.Visibility = Visibility.Collapsed;
        _editor.LostKeyboardFocus += (_, _) => UpdatePlaceholder();

        _count = Ui.Label("", 10, Palette.Tertiary);
        _count.HorizontalAlignment = HorizontalAlignment.Right;
        _count.Margin = new Thickness(0, 4, 0, 0);

        var editorLayer = new Grid();
        editorLayer.Children.Add(_placeholder);
        editorLayer.Children.Add(_editor);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(editorLayer, 1);
        Grid.SetRow(_count, 2);
        root.Children.Add(header);
        root.Children.Add(editorLayer);
        root.Children.Add(_count);

        SetContent(root);
        ApplyInk();
        UpdatePlaceholder();
        UpdateCount();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        _saveTimer.Tick += (_, _) => Commit();
        _loaded = true;
    }

    private void ApplyInk()
    {
        _editor.Foreground = Palette.Primary;
        _editor.CaretBrush = Palette.Accent;
        _editor.SelectionBrush = Palette.Accent;
        _placeholder.Foreground = Palette.Tertiary;
        _status.Foreground = Palette.Tertiary;
        _count.Foreground = Palette.Tertiary;
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_loaded) return;
        _status.Text = "编辑中…";
        UpdatePlaceholder();
        UpdateCount();
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void Commit()
    {
        _saveTimer.Stop();
        Settings.Notes = _editor.Text;
        Store.SaveSoon();
        _status.Text = "已保存 " + DateTime.Now.ToString("HH:mm");
    }

    private void UpdatePlaceholder()
    {
        bool empty = string.IsNullOrEmpty(_editor.Text);
        _placeholder.Visibility = empty && !_editor.IsKeyboardFocused ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateCount()
    {
        int count = _editor.Text?.Length ?? 0;
        _count.Text = count == 0 ? "" : $"{count} 字";
    }

    public override void Refresh()
    {
        if (_editor.Text != Settings.Notes)
        {
            _editor.Text = Settings.Notes;
            UpdatePlaceholder();
            UpdateCount();
        }
    }

    public override void Shutdown()
    {
        Commit();
        base.Shutdown();
    }

    protected override void OnSettingsApplied()
    {
        ApplyInk();
    }
}
