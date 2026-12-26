using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System;
using System.Runtime.InteropServices;
namespace Lumina;
internal static class Theme
{
    public static Brush Bg=>Paint.Brush("#202020");
    public static Brush Panel=>Paint.Brush("#292929");
    public static Brush Text=>Paint.Brush("#F5F5F5");
    public static Brush Muted=>Paint.Brush("#B5B5B5");
    public static Brush Accent=>Paint.Brush("#85C8FF");
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int bytes);
    public static void ApplyWindow(IntPtr hwnd)
    {
        // Best effort: native dark title bar and rounded corners, supported on Windows 11.
        try{int dark=1,round=2;DwmSetWindowAttribute(hwnd,20,ref dark,4);DwmSetWindowAttribute(hwnd,33,ref round,4);}catch{}
    }
    public static ResourceDictionary Resources()
    {
        // Runtime XAML is a fixed, trusted application resource. No user markup is evaluated.
        const string xaml="""
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
 <Style TargetType="Button">
  <Setter Property="Foreground" Value="#F5F5F5"/><Setter Property="Background" Value="#383838"/><Setter Property="BorderBrush" Value="#484848"/><Setter Property="BorderThickness" Value="1"/><Setter Property="FontWeight" Value="SemiBold"/><Setter Property="Padding" Value="13,8"/><Setter Property="Cursor" Value="Hand"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
   <Border x:Name="B" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="6" Padding="{TemplateBinding Padding}">
    <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center" RecognizesAccessKey="True"/>
   </Border><ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="B" Property="BorderBrush" Value="#85C8FF"/></Trigger><Trigger Property="IsPressed" Value="True"><Setter TargetName="B" Property="Opacity" Value=".75"/></Trigger><Trigger Property="IsEnabled" Value="False"><Setter TargetName="B" Property="Opacity" Value=".38"/></Trigger><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="B" Property="BorderBrush" Value="#A4D9FF"/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType="CheckBox">
  <Setter Property="Foreground" Value="#F0F0F0"/><Setter Property="Cursor" Value="Hand"/><Setter Property="Padding" Value="0,4"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
   <Grid Margin="0,3"><Grid.ColumnDefinitions><ColumnDefinition Width="39"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
    <Border x:Name="Track" Width="34" Height="20" HorizontalAlignment="Left" VerticalAlignment="Center" CornerRadius="10" BorderBrush="#747474" BorderThickness="1" Background="#353535">
      <Ellipse x:Name="Knob" Width="12" Height="12" HorizontalAlignment="Left" Margin="3,0,3,0" Fill="#C7C7C7"/>
    </Border><ContentPresenter Grid.Column="1" VerticalAlignment="Center" RecognizesAccessKey="True"/>
   </Grid><ControlTemplate.Triggers><Trigger Property="IsChecked" Value="True"><Setter TargetName="Track" Property="Background" Value="#85C8FF"/><Setter TargetName="Track" Property="BorderBrush" Value="#A4D9FF"/><Setter TargetName="Knob" Property="HorizontalAlignment" Value="Right"/><Setter TargetName="Knob" Property="Fill" Value="#172430"/></Trigger><Trigger Property="IsEnabled" Value="False"><Setter TargetName="Track" Property="Opacity" Value=".4"/></Trigger><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Track" Property="BorderBrush" Value="#EAF7FF"/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType="ComboBoxItem"><Setter Property="Foreground" Value="#F5F5F5"/><Setter Property="Background" Value="#323232"/><Setter Property="Padding" Value="10,7"/>
 <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBoxItem"><Border x:Name="B" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}"><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property="IsHighlighted" Value="True"><Setter TargetName="B" Property="Background" Value="#404040"/></Trigger><Trigger Property="IsSelected" Value="True"><Setter TargetName="B" Property="Background" Value="#464B51"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType="ComboBox">
  <Setter Property="Foreground" Value="#F5F5F5"/><Setter Property="Background" Value="#323232"/><Setter Property="BorderBrush" Value="#505050"/><Setter Property="MinHeight" Value="36"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBox">
    <Grid><ToggleButton x:Name="Toggle" Focusable="False" ClickMode="Press" IsChecked="{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}">
      <ToggleButton.Template><ControlTemplate TargetType="ToggleButton"><Border Background="#323232" BorderBrush="#505050" BorderThickness="1" CornerRadius="8"><Grid><Path Width="9" Height="5" HorizontalAlignment="Right" Margin="0,0,12,0" Data="M 0,0 L 4.5,5 L 9,0" Stroke="#A4D9FF" StrokeThickness="1.3"/></Grid></Border></ControlTemplate></ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter IsHitTestVisible="False" Margin="10,7,30,7" VerticalAlignment="Center" Content="{TemplateBinding SelectionBoxItem}" ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}" ContentTemplateSelector="{TemplateBinding ItemTemplateSelector}"/>
    <Popup x:Name="PART_Popup" Placement="Bottom" AllowsTransparency="True" Focusable="False" IsOpen="{TemplateBinding IsDropDownOpen}" PopupAnimation="Fade">
      <Border Background="#323232" BorderBrush="#545454" BorderThickness="1" CornerRadius="8" MinWidth="{TemplateBinding ActualWidth}" MaxHeight="320"><ScrollViewer Margin="3" VerticalScrollBarVisibility="Auto" CanContentScroll="True"><ItemsPresenter/></ScrollViewer></Border>
    </Popup></Grid>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType="ListBoxItem">
  <Setter Property="Foreground" Value="#F5F5F5"/><Setter Property="Padding" Value="10"/><Setter Property="HorizontalContentAlignment" Value="Stretch"/><Setter Property="Margin" Value="2"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ListBoxItem"><Border x:Name="B" Background="Transparent" BorderBrush="Transparent" BorderThickness="1" CornerRadius="8" Padding="{TemplateBinding Padding}"><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="B" Property="Background" Value="#373737"/></Trigger><Trigger Property="IsSelected" Value="True"><Setter TargetName="B" Property="Background" Value="#40484E"/><Setter TargetName="B" Property="BorderBrush" Value="#6A97B6"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType="TextBox"><Setter Property="Foreground" Value="#F5F5F5"/><Setter Property="Background" Value="#303030"/><Setter Property="BorderBrush" Value="#555555"/><Setter Property="CaretBrush" Value="#F5F5F5"/><Setter Property="Padding" Value="10,7"/></Style>
 <Style TargetType="Slider">
  <Setter Property="Height" Value="26"/><Setter Property="Foreground" Value="#85C8FF"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Slider">
    <Grid Margin="3,0">
      <Border Height="4" CornerRadius="2" Background="#595959" VerticalAlignment="Center"/>
      <Track x:Name="PART_Track" Minimum="{TemplateBinding Minimum}" Maximum="{TemplateBinding Maximum}" Value="{Binding Value,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}" IsDirectionReversed="{TemplateBinding IsDirectionReversed}">
        <Track.DecreaseRepeatButton><RepeatButton Command="{x:Static Slider.DecreaseLarge}" Focusable="False"><RepeatButton.Template><ControlTemplate TargetType="RepeatButton"><Border Background="#85C8FF" Height="4" CornerRadius="2" VerticalAlignment="Center"/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
        <Track.IncreaseRepeatButton><RepeatButton Command="{x:Static Slider.IncreaseLarge}" Focusable="False"><RepeatButton.Template><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent" Height="26"/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
        <Track.Thumb><Thumb Width="20" Height="20"><Thumb.Template><ControlTemplate TargetType="Thumb"><Grid><Ellipse Fill="#353535" Stroke="#A8A8A8" StrokeThickness="1"/><Ellipse Width="11" Height="11" Fill="#85C8FF"/></Grid></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
      </Track>
    </Grid>
    <ControlTemplate.Triggers><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value=".45"/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType="ListBox"><Setter Property="Background" Value="#272727"/><Setter Property="BorderBrush" Value="#414141"/><Setter Property="Foreground" Value="#F5F5F5"/><Setter Property="BorderThickness" Value="1"/><Setter Property="Padding" Value="3"/><Setter Property="ScrollViewer.HorizontalScrollBarVisibility" Value="Disabled"/></Style>
</ResourceDictionary>
""";
        try{return (ResourceDictionary)XamlReader.Parse(xaml);}
        catch{return new ResourceDictionary();} // retain usable stock controls if custom theme cannot be loaded
    }
}
