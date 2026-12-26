using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using Forms = System.Windows.Forms;

namespace JustFps
{
    /// <summary>Dark and light look for the settings window and the tray menu.</summary>
    public static class Theme
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        /// <summary>Styles the window. Can be called again to switch theme while it is open.</summary>
        public static void Apply(Window w, bool light)
        {
            w.Resources = (ResourceDictionary)XamlReader.Parse(Styles.Replace("<!--colors-->", light ? LightColors : DarkColors));
            w.SetResourceReference(Window.BackgroundProperty, "Back");
            w.SetResourceReference(Window.ForegroundProperty, "Fore");
            IntPtr handle = new WindowInteropHelper(w).Handle;
            if (handle != IntPtr.Zero) TitleBar(handle, light);
        }

        public static void TitleBar(IntPtr handle, bool light)
        {
            int dark = light ? 0 : 1;
            DwmSetWindowAttribute(handle, 20, ref dark, 4);
        }

        public static void Apply(Forms.ContextMenuStrip menu, bool light)
        {
            menu.Renderer = new Forms.ToolStripProfessionalRenderer(light
                ? new MenuColors(Color.FromArgb(250, 250, 252), Color.FromArgb(222, 226, 234))
                : new MenuColors(Color.FromArgb(30, 30, 34), Color.FromArgb(58, 58, 66))) { RoundedEdges = false };
            menu.ShowImageMargin = false;
            menu.ForeColor = light ? Color.FromArgb(28, 28, 32) : Color.FromArgb(236, 236, 240);
            foreach (Forms.ToolStripItem item in menu.Items) item.ForeColor = menu.ForeColor;
        }

        class MenuColors : Forms.ProfessionalColorTable
        {
            readonly Color back, hover;
            public MenuColors(Color back, Color hover) { this.back = back; this.hover = hover; }
            public override Color ToolStripDropDownBackground { get { return back; } }
            public override Color MenuBorder { get { return hover; } }
            public override Color MenuItemBorder { get { return hover; } }
            public override Color MenuItemSelected { get { return hover; } }
            public override Color MenuItemSelectedGradientBegin { get { return hover; } }
            public override Color MenuItemSelectedGradientEnd { get { return hover; } }
        }

        const string DarkColors = @"
  <SolidColorBrush x:Key='Back' Color='#1E1E22'/>
  <SolidColorBrush x:Key='Fore' Color='#ECECF0'/>
  <SolidColorBrush x:Key='Muted' Color='#A2A2AC'/>
  <SolidColorBrush x:Key='Field' Color='#2A2A30'/>
  <SolidColorBrush x:Key='Hover' Color='#3A3A42'/>
  <SolidColorBrush x:Key='Line' Color='#6A6A76'/>
  <SolidColorBrush x:Key='Accent' Color='#6EA8FF'/>";

        const string LightColors = @"
  <SolidColorBrush x:Key='Back' Color='#FAFAFC'/>
  <SolidColorBrush x:Key='Fore' Color='#1C1C20'/>
  <SolidColorBrush x:Key='Muted' Color='#63636E'/>
  <SolidColorBrush x:Key='Field' Color='#FFFFFF'/>
  <SolidColorBrush x:Key='Hover' Color='#DEE2EA'/>
  <SolidColorBrush x:Key='Line' Color='#8E8E9A'/>
  <SolidColorBrush x:Key='Accent' Color='#1F63D6'/>";

        const string Styles = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <!--colors-->

  <Style TargetType='Button'>
    <Setter Property='Background' Value='{StaticResource Field}'/>
    <Setter Property='Foreground' Value='{StaticResource Fore}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{StaticResource Line}' BorderThickness='1' CornerRadius='4' Padding='{TemplateBinding Padding}'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='{StaticResource Fore}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <StackPanel Orientation='Horizontal' Background='Transparent'>
          <Border x:Name='b' Width='16' Height='16' CornerRadius='3' Background='{StaticResource Field}' BorderBrush='{StaticResource Line}' BorderThickness='1' VerticalAlignment='Center'>
            <Path x:Name='c' Data='M3,7 L6,10 L11,4' Stroke='{StaticResource Back}' StrokeThickness='2' Visibility='Hidden'/>
          </Border>
          <ContentPresenter Margin='7,0,0,0' VerticalAlignment='Center'/>
        </StackPanel>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/></Trigger>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='b' Property='Background' Value='{StaticResource Accent}'/>
            <Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/>
            <Setter TargetName='c' Property='Visibility' Value='Visible'/>
          </Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Fore}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style x:Key='Screen' TargetType='ContentControl'>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ContentControl'>
        <StackPanel>
          <Border Width='232' Height='134' CornerRadius='8' Background='{StaticResource Field}' BorderBrush='{StaticResource Line}' BorderThickness='4' Padding='3'>
            <ContentPresenter/>
          </Border>
          <Rectangle Width='34' Height='9' Fill='{StaticResource Line}'/>
          <Border Width='96' Height='5' CornerRadius='2.5' Background='{StaticResource Line}'/>
        </StackPanel>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Spot' TargetType='RadioButton'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='RadioButton'>
        <Border Background='Transparent' Padding='4'>
          <Border x:Name='b' Width='40' Height='24' CornerRadius='4' Background='{StaticResource Hover}' BorderBrush='{StaticResource Hover}' BorderThickness='1.5'
                  HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'>
            <TextBlock x:Name='t' Text='60' FontWeight='Bold' Foreground='{StaticResource Back}' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Hidden'/>
          </Border>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/></Trigger>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='b' Property='Background' Value='{StaticResource Accent}'/>
            <Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/>
            <Setter TargetName='t' Property='Visibility' Value='Visible'/>
          </Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Fore}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style x:Key='Track' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='RepeatButton'>
        <Border Background='Transparent'><Border Height='4' CornerRadius='2' Background='{TemplateBinding Background}'/></Border>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style TargetType='Slider'>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Slider'>
        <Track x:Name='PART_Track' Height='20'>
          <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource Track}' Background='{StaticResource Accent}' Command='Slider.DecreaseLarge'/></Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource Track}' Background='{StaticResource Hover}' Command='Slider.IncreaseLarge'/></Track.IncreaseRepeatButton>
          <Track.Thumb>
            <Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Width='16' Height='16' Fill='{StaticResource Fore}'/></ControlTemplate></Thumb.Template></Thumb>
          </Track.Thumb>
        </Track>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='10'/>
    <Setter Property='MinWidth' Value='10'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Track x:Name='PART_Track' IsDirectionReversed='True'>
          <Track.DecreaseRepeatButton><RepeatButton Opacity='0' Focusable='False' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton><RepeatButton Opacity='0' Focusable='False' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
          <Track.Thumb>
            <Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Margin='2' CornerRadius='3' Background='{StaticResource Line}'/></ControlTemplate></Thumb.Template></Thumb>
          </Track.Thumb>
        </Track>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='{StaticResource Fore}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='b' Padding='8,5' Background='Transparent'><ContentPresenter/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsSelected' Value='True'><Setter Property='Foreground' Value='{StaticResource Accent}'/></Trigger>
          <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{StaticResource Hover}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style TargetType='ComboBox'>
    <Setter Property='Foreground' Value='{StaticResource Fore}'/>
    <Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Disabled'/>
    <Setter Property='ItemsPanel'><Setter.Value><ItemsPanelTemplate><VirtualizingStackPanel/></ItemsPanelTemplate></Setter.Value></Setter>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ComboBox'>
        <Grid>
          <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
            <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='Transparent'/></ControlTemplate></ToggleButton.Template>
          </ToggleButton>
          <Border x:Name='b' IsHitTestVisible='False' Background='{StaticResource Field}' BorderBrush='{StaticResource Line}' BorderThickness='1' CornerRadius='4'>
            <DockPanel>
              <Path DockPanel.Dock='Right' Margin='8,0,10,0' VerticalAlignment='Center' Data='M0,0 L4,4 L8,0' Stroke='{StaticResource Muted}' StrokeThickness='1.5'/>
              <ContentPresenter Margin='8,5,0,5' VerticalAlignment='Center' Content='{TemplateBinding SelectionBoxItem}'/>
            </DockPanel>
          </Border>
          <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' Placement='Bottom'>
            <Border Width='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='{TemplateBinding MaxDropDownHeight}' Background='{StaticResource Field}' BorderBrush='{StaticResource Line}' BorderThickness='1' CornerRadius='4' Padding='0,3'>
              <ScrollViewer CanContentScroll='True'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer>
            </Border>
          </Popup>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/></Trigger>
          <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>

  <Style x:Key='ThemeSwitch' TargetType='CheckBox'>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <Border x:Name='b' Width='52' Height='26' CornerRadius='13' Background='{StaticResource Field}' BorderBrush='{StaticResource Line}' BorderThickness='1'>
          <Grid>
            <Ellipse x:Name='k' Width='20' Height='20' Margin='2,0' HorizontalAlignment='Left' Fill='{StaticResource Hover}'/>
            <Path Width='12' Height='12' Margin='6,0' HorizontalAlignment='Left' Stretch='Uniform' Fill='{StaticResource Fore}' Data='M8,0 A7,7 0 1 0 14,9 A6,6 0 0 1 8,0 Z'/>
            <Path Width='14' Height='14' Margin='5,0' HorizontalAlignment='Right' Stretch='Uniform' Fill='{StaticResource Fore}' Stroke='{StaticResource Fore}' StrokeThickness='1.3'
                  Data='M10,7 A3,3 0 1 1 4,7 A3,3 0 1 1 10,7 Z M7,0 L7,2 M7,12 L7,14 M0,7 L2,7 M12,7 L14,7 M2,2 L3.4,3.4 M10.6,10.6 L12,12 M2,12 L3.4,10.6 M10.6,3.4 L12,2'/>
          </Grid>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsChecked' Value='True'><Setter TargetName='k' Property='HorizontalAlignment' Value='Right'/></Trigger>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Accent}'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
</ResourceDictionary>";
    }
}
