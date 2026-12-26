using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace LiquidWidget.Shell;

/// <summary>
/// WinIsland 设置窗口的表单控件：18px 圆角复选框、细轨道滑杆、圆角输入框、
/// 圆角按钮与下拉框，统一从 InkPalette 取色（随玻璃背后的明暗切换）。
/// </summary>
public static class WinUi
{
    private static ControlTemplate? _checkTemplate;
    private static ControlTemplate? _textTemplate;
    private static ControlTemplate? _buttonTemplate;
    private static ControlTemplate? _sliderTemplate;
    private static ControlTemplate? _comboTemplate;
    private static ControlTemplate? _comboItemTemplate;

    private const int Pad = 10;

    /// <summary>把 Win 控件的画刷键挂到窗口上；模板里用 DynamicResource 引用，墨色切换会自动跟随。</summary>
    public static void Install(FrameworkElement root, Core.InkPalette ink)
    {
        var current = new Dictionary<string, SolidColorBrush>();
        void Sync()
        {
            // 资源字典会把 Freezable 冻住，所以这里放独立的副本；墨色切换时整体换新副本，
            // InkPalette 自己那组画刷就能继续做颜色动画。
            void Put(string key, SolidColorBrush source)
            {
                if (current.TryGetValue(key, out var old) && old.Color == source.Color) return;
                var copy = new SolidColorBrush(source.Color);
                current[key] = copy;
                root.Resources[key] = copy;
            }
            Put("WText", ink.Primary);
            Put("WText2", ink.Secondary);
            Put("WAccent", ink.Accent);
            Put("WAccentSoft", ink.AccentSoft);
            Put("WField", ink.Field);
            Put("WBorder", ink.FieldBorder);
            Put("WHover", ink.Hover);
            Put("WCard", ink.Card);
            Put("WTrack", ink.Track);
            Put("WKnob", ink.Knob);
            Put("WOnAccent", ink.OnAccent);
        }
        Sync();
        ink.Changed += (_, _) => Sync();
    }

    private static ControlTemplate Template(ref ControlTemplate? cache, string xaml) =>
        cache ??= (ControlTemplate)XamlReader.Parse(xaml);

    private const string CheckXaml = """
<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="CheckBox">
  <StackPanel Orientation="Horizontal" Background="Transparent">
    <Border x:Name="Box" Width="18" Height="18" CornerRadius="6" BorderThickness="1.2"
            Background="{DynamicResource WField}" BorderBrush="{DynamicResource WBorder}" VerticalAlignment="Center">
      <TextBlock x:Name="Check" Text="&#xE73E;" FontFamily="Segoe MDL2 Assets" FontSize="10"
                 Foreground="{DynamicResource WOnAccent}" HorizontalAlignment="Center" VerticalAlignment="Center"
                 Visibility="Collapsed" Margin="0,-1,0,0"/>
    </Border>
    <ContentPresenter Margin="9,0,0,0" VerticalAlignment="Center" RecognizesAccessKey="True"
                      TextElement.Foreground="{TemplateBinding Foreground}"/>
  </StackPanel>
  <ControlTemplate.Triggers>
    <Trigger Property="IsChecked" Value="True">
      <Setter TargetName="Box" Property="Background" Value="{DynamicResource WAccent}"/>
      <Setter TargetName="Box" Property="BorderBrush" Value="{DynamicResource WAccent}"/>
      <Setter TargetName="Check" Property="Visibility" Value="Visible"/>
    </Trigger>
    <Trigger Property="IsMouseOver" Value="True">
      <Setter TargetName="Box" Property="BorderBrush" Value="{DynamicResource WAccent}"/>
    </Trigger>
    <Trigger Property="IsEnabled" Value="False">
      <Setter Property="Opacity" Value="0.4"/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>
""";

    private const string TextBoxXaml = """
<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="TextBox">
  <Border x:Name="Bd" CornerRadius="9" Background="{DynamicResource WField}"
          BorderBrush="{DynamicResource WBorder}" BorderThickness="1">
    <ScrollViewer x:Name="PART_ContentHost" Margin="{TemplateBinding Padding}"
                  Focusable="False" HorizontalScrollBarVisibility="Hidden" VerticalScrollBarVisibility="Hidden"/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property="IsKeyboardFocused" Value="True">
      <Setter TargetName="Bd" Property="BorderBrush" Value="{DynamicResource WAccent}"/>
    </Trigger>
    <Trigger Property="IsEnabled" Value="False">
      <Setter Property="Opacity" Value="0.5"/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>
""";

    private const string ButtonXaml = """
<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
  <Border x:Name="Bd" CornerRadius="10" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
          BorderThickness="1" Padding="{TemplateBinding Padding}">
    <ContentPresenter VerticalAlignment="Center" HorizontalAlignment="Center" TextElement.Foreground="{TemplateBinding Foreground}"/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property="IsMouseOver" Value="True">
      <Setter TargetName="Bd" Property="Opacity" Value="0.85"/>
    </Trigger>
    <Trigger Property="IsPressed" Value="True">
      <Setter TargetName="Bd" Property="Opacity" Value="0.65"/>
    </Trigger>
    <Trigger Property="IsEnabled" Value="False">
      <Setter Property="Opacity" Value="0.4"/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>
""";

    private const string SliderXaml = """
<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Slider">
  <Grid VerticalAlignment="Center" Height="20">
    <Border Height="4" CornerRadius="2" Background="{DynamicResource WTrack}" VerticalAlignment="Center"/>
    <Track x:Name="PART_Track">
      <Track.DecreaseRepeatButton>
        <RepeatButton Command="Slider.DecreaseLarge">
          <RepeatButton.Template>
            <ControlTemplate TargetType="RepeatButton">
              <Border Height="4" CornerRadius="2" Background="{DynamicResource WAccent}" VerticalAlignment="Center"/>
            </ControlTemplate>
          </RepeatButton.Template>
        </RepeatButton>
      </Track.DecreaseRepeatButton>
      <Track.IncreaseRepeatButton>
        <RepeatButton Command="Slider.IncreaseLarge">
          <RepeatButton.Template>
            <ControlTemplate TargetType="RepeatButton">
              <Border Height="4" CornerRadius="2" Background="Transparent" VerticalAlignment="Center"/>
            </ControlTemplate>
          </RepeatButton.Template>
        </RepeatButton>
      </Track.IncreaseRepeatButton>
      <Track.Thumb>
        <Thumb Width="14" Height="14">
          <Thumb.Template>
            <ControlTemplate TargetType="Thumb">
              <Ellipse Width="14" Height="14" Fill="{DynamicResource WKnob}" Stroke="{DynamicResource WBorder}" StrokeThickness="1"/>
            </ControlTemplate>
          </Thumb.Template>
        </Thumb>
      </Track.Thumb>
    </Track>
  </Grid>
</ControlTemplate>
""";

    private const string ComboXaml = """
<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ComboBox">
  <Grid>
    <ToggleButton Focusable="False" ClickMode="Press"
                  IsChecked="{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}">
      <ToggleButton.Template>
        <ControlTemplate TargetType="ToggleButton">
          <Border x:Name="Bd" CornerRadius="10" Background="{DynamicResource WField}"
                  BorderBrush="{DynamicResource WBorder}" BorderThickness="1">
            <Grid>
              <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*"/>
                <ColumnDefinition Width="Auto"/>
              </Grid.ColumnDefinitions>
              <ContentPresenter Grid.Column="0" Margin="11,0,0,0" VerticalAlignment="Center"
                                Content="{Binding SelectionBoxItem, RelativeSource={RelativeSource AncestorType=ComboBox}}"
                                ContentTemplate="{Binding SelectionBoxItemTemplate, RelativeSource={RelativeSource AncestorType=ComboBox}}"
                                ContentStringFormat="{Binding SelectionBoxItemStringFormat, RelativeSource={RelativeSource AncestorType=ComboBox}}"
                                TextElement.Foreground="{DynamicResource WText}"/>
              <TextBlock Grid.Column="1" Text="&#xE70D;" FontFamily="Segoe MDL2 Assets" FontSize="9"
                         Foreground="{DynamicResource WText2}" VerticalAlignment="Center" Margin="0,0,10,0"/>
            </Grid>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True">
              <Setter TargetName="Bd" Property="BorderBrush" Value="{DynamicResource WAccent}"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </ToggleButton.Template>
    </ToggleButton>
    <Popup x:Name="PART_Popup" Placement="Bottom" IsOpen="{TemplateBinding IsDropDownOpen}" AllowsTransparency="True" Focusable="False">
      <Border CornerRadius="9" Background="{DynamicResource WCard}" BorderBrush="{DynamicResource WBorder}" BorderThickness="1"
              Margin="0,4,0,0" Padding="3"
              MinWidth="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}"
              MaxHeight="{TemplateBinding MaxDropDownHeight}">
        <ScrollViewer VerticalScrollBarVisibility="Auto">
          <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/>
        </ScrollViewer>
      </Border>
    </Popup>
  </Grid>
</ControlTemplate>
""";

    private const string ComboItemXaml = """
<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ComboBoxItem">
  <Border x:Name="Bd" CornerRadius="7" Padding="10,6" Background="Transparent">
    <ContentPresenter TextElement.Foreground="{DynamicResource WText}"/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property="IsHighlighted" Value="True">
      <Setter TargetName="Bd" Property="Background" Value="{DynamicResource WHover}"/>
    </Trigger>
    <Trigger Property="IsSelected" Value="True">
      <Setter TargetName="Bd" Property="Background" Value="{DynamicResource WAccentSoft}"/>
    </Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>
""";

    public static CheckBox Check(string text, bool value, Action<bool> setter, Core.InkPalette ink)
    {
        var box = new CheckBox
        {
            Content = text,
            IsChecked = value,
            Foreground = ink.Primary,
            FontFamily = Core.Ui.TextFont,
            FontSize = 12.5,
            FontWeight = FontWeights.Medium,
            Cursor = Cursors.Hand,
            Template = Template(ref _checkTemplate, CheckXaml),
            VerticalContentAlignment = VerticalAlignment.Center,
            MinHeight = 22,
        };
        box.Checked += (_, _) => setter(true);
        box.Unchecked += (_, _) => setter(false);
        return box;
    }

    /// <summary>WinIsland 式复选行：复选框标题 + 缩进的小字说明。</summary>
    public static FrameworkElement ToggleRow(string title, string description, bool value, Action<bool> setter, Core.InkPalette ink)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 7, 0, 7) };
        panel.Children.Add(Check(title, value, setter, ink));
        if (!string.IsNullOrWhiteSpace(description))
        {
            panel.Children.Add(new TextBlock
            {
                Text = description,
                FontFamily = Core.Ui.TextFont,
                FontSize = 11,
                Foreground = ink.Tertiary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(27, 2, 0, 0),
            });
        }
        return panel;
    }

    public sealed class SliderRow
    {
        public required StackPanel Root { get; init; }
        public required Slider Slider { get; init; }
        public required TextBlock ValueText { get; init; }
        public required Func<double, string> Format { get; init; }
    }

    public static SliderRow Slider(string label, double min, double max, double value, Func<double, string> format, Action<double> setter, Core.InkPalette ink)
    {
        var root = new StackPanel { Margin = new Thickness(0, 8, 0, 8) };
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var name = new TextBlock { Text = label, FontFamily = Core.Ui.TextFont, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = ink.Secondary };
        var valueText = new TextBlock { Text = format(Math.Clamp(value, min, max)), FontFamily = Core.Ui.TextFont, FontSize = 11, Foreground = ink.Secondary, HorizontalAlignment = HorizontalAlignment.Right };
        head.Children.Add(name);
        head.Children.Add(valueText);
        root.Children.Add(head);

        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            Width = 300,
            HorizontalAlignment = HorizontalAlignment.Left,
            Height = 20,
            Margin = new Thickness(0, 5, 0, 0),
            IsMoveToPointEnabled = true,
            Template = Template(ref _sliderTemplate, SliderXaml),
            Cursor = Cursors.Hand,
        };
        slider.ValueChanged += (_, e) =>
        {
            valueText.Text = format(e.NewValue);
            setter(e.NewValue);
        };
        root.Children.Add(slider);
        return new SliderRow { Root = root, Slider = slider, ValueText = valueText, Format = format };
    }

    public static TextBox Box(string value, Core.InkPalette ink)
    {
        return new TextBox
        {
            Text = value,
            FontFamily = Core.Ui.TextFont,
            FontSize = 12.5,
            Foreground = ink.Primary,
            CaretBrush = ink.Primary,
            SelectionBrush = ink.Accent,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Padding = new Thickness(11, 6, 10, 6),
            MinHeight = 32,
            VerticalContentAlignment = VerticalAlignment.Center,
            Template = Template(ref _textTemplate, TextBoxXaml),
        };
    }

    public static Button Button(string text, Action click, Core.InkPalette ink, bool primary = false)
    {
        var button = new Button
        {
            Content = text,
            FontFamily = Core.Ui.TextFont,
            FontSize = 12.5,
            Foreground = primary ? ink.OnAccent : ink.Primary,
            Background = primary ? ink.Accent : ink.Field,
            BorderBrush = primary ? ink.Accent : ink.FieldBorder,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 7, 14, 7),
            MinHeight = 30,
            Cursor = Cursors.Hand,
            Template = Template(ref _buttonTemplate, ButtonXaml),
        };
        button.Click += (_, _) => click();
        return button;
    }

    public static ComboBox Combo(IReadOnlyList<string> items, int selectedIndex, Action<int> changed, Core.InkPalette ink, double width = 0)
    {
        var combo = new ComboBox
        {
            Template = Template(ref _comboTemplate, ComboXaml),
            FontFamily = Core.Ui.TextFont,
            FontSize = 12.5,
            Foreground = ink.Primary,
            Height = 32,
            MinWidth = width > 0 ? width : 150,
            HorizontalAlignment = HorizontalAlignment.Left,
            MaxDropDownHeight = 260,
            Cursor = Cursors.Hand,
        };
        foreach (var item in items)
        {
            combo.Items.Add(new ComboBoxItem
            {
                Content = item,
                Template = Template(ref _comboItemTemplate, ComboItemXaml),
                FontFamily = Core.Ui.TextFont,
                FontSize = 12.5,
                Foreground = ink.Primary,
            });
        }
        combo.SelectedIndex = items.Count == 0 ? -1 : Math.Clamp(selectedIndex, 0, items.Count - 1);
        combo.SelectionChanged += (_, _) => changed(combo.SelectedIndex);
        return combo;
    }

    public static TextBlock Label(string text, Core.InkPalette ink) => new()
    {
        Text = text,
        FontFamily = Core.Ui.TextFont,
        FontSize = 12,
        FontWeight = FontWeights.SemiBold,
        Foreground = ink.Secondary,
        Margin = new Thickness(0, 12, 0, 4),
        TextWrapping = TextWrapping.Wrap,
    };

    public static TextBlock Hint(string text, Core.InkPalette ink) => new()
    {
        Text = text,
        FontFamily = Core.Ui.TextFont,
        FontSize = 11,
        Foreground = ink.Tertiary,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, 6),
    };

    public static Border Separator(Core.InkPalette ink) => new()
    {
        Height = 1,
        Background = ink.FieldBorder,
        Opacity = 0.6,
        Margin = new Thickness(0, 10, 0, 10),
        IsHitTestVisible = false,
    };
}
