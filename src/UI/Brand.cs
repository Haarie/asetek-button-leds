using System;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace AsetekButtonLeds.UI
{
    /// <summary>
    /// Sim-Spares look: carbon, green #A6FF4D, orange #FF7A29, off-white #F3F5F1; Rajdhani for headings and buttons,
    /// JetBrains Mono for values. Both fonts are built into the DLL (SIL Open Font License, see Fonts\).
    /// When a font can't be loaded, WPF falls back to the next font in the list.
    /// </summary>
    public static class Brand
    {
        public static readonly Color GreenColor = (Color)ColorConverter.ConvertFromString("#A6FF4D");
        public static readonly Color OrangeColor = (Color)ColorConverter.ConvertFromString("#FF7A29");

        public static readonly SolidColorBrush Green = Freeze("#A6FF4D");
        public static readonly SolidColorBrush Orange = Freeze("#FF7A29");
        public static readonly SolidColorBrush Red = Freeze("#FF5A4D");
        public static readonly SolidColorBrush Text = Freeze("#F3F5F1");
        public static readonly SolidColorBrush TextDim = Freeze("#8F978C");
        public static readonly SolidColorBrush Card = Freeze("#E0161916");      // slightly see-through over the carbon
        public static readonly SolidColorBrush CardBorder = Freeze("#2C332C");
        public static readonly SolidColorBrush Divider = Freeze("#2A302A");
        public static readonly SolidColorBrush Field = Freeze("#101310");
        public static readonly SolidColorBrush FieldBorder = Freeze("#3A433A");

        static readonly Uri FontBase = new Uri("pack://application:,,,/AsetekButtonLeds;component/");
        public static readonly FontFamily Heading = new FontFamily(FontBase, "./UI/Fonts/#Rajdhani, Bahnschrift SemiCondensed, Bahnschrift, Segoe UI");
        public static readonly FontFamily Mono = new FontFamily(FontBase, "./UI/Fonts/#JetBrains Mono, Cascadia Mono, Consolas");
        public static readonly FontFamily Body = new FontFamily("Segoe UI Variable Text, Segoe UI");

        static SolidColorBrush Freeze(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        /// <summary>Page background: near-black with a fine carbon weave.</summary>
        public static Brush CarbonBackground()
        {
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Freeze("#0F110F"), null, new RectangleGeometry(new Rect(0, 0, 8, 8))));
            group.Children.Add(new GeometryDrawing(Freeze("#151815"), null, new RectangleGeometry(new Rect(0, 0, 4, 4))));
            group.Children.Add(new GeometryDrawing(Freeze("#151815"), null, new RectangleGeometry(new Rect(4, 4, 4, 4))));
            group.Children.Add(new GeometryDrawing(Freeze("#121412"), null, new RectangleGeometry(new Rect(0, 2, 4, 1))));
            group.Children.Add(new GeometryDrawing(Freeze("#121412"), null, new RectangleGeometry(new Rect(6, 4, 1, 4))));
            return new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 8, 8),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, 8, 8),
                ViewboxUnits = BrushMappingMode.Absolute,
                Transform = new RotateTransform(45),
            };
        }

        /// <summary>Implicit styles for buttons, tabs, check boxes, radio buttons and text boxes inside the page.</summary>
        public static ResourceDictionary Styles()
        {
            var dict = (ResourceDictionary)XamlReader.Parse(Xaml);
            dict["BrandHeading"] = Heading;
            dict["BrandMono"] = Mono;
            return dict;
        }

        const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

  <Style TargetType='Button'>
    <Setter Property='Foreground' Value='#F3F5F1'/>
    <Setter Property='Background' Value='#1C201C'/>
    <Setter Property='BorderBrush' Value='#3A433A'/>
    <Setter Property='FontFamily' Value='{DynamicResource BrandHeading}'/>
    <Setter Property='FontWeight' Value='Bold'/>
    <Setter Property='FontSize' Value='13.5'/>
    <Setter Property='Padding' Value='12,4,12,4'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                  BorderThickness='1' CornerRadius='4' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='Bd' Property='BorderBrush' Value='#A6FF4D'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='Bd' Property='Opacity' Value='0.8'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.35'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='PrimaryButton' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
    <Setter Property='Background' Value='#A6FF4D'/>
    <Setter Property='BorderBrush' Value='#A6FF4D'/>
    <Setter Property='Foreground' Value='#0E110E'/>
  </Style>

  <Style TargetType='TabControl'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TabControl'>
          <DockPanel>
            <Border DockPanel.Dock='Top' BorderThickness='0,0,0,1' BorderBrush='#2C332C'>
              <TabPanel IsItemsHost='True'/>
            </Border>
            <ContentPresenter ContentSource='SelectedContent'/>
          </DockPanel>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='TabItem'>
    <Setter Property='Foreground' Value='#8F978C'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TabItem'>
          <Border x:Name='Bd' Padding='12,4,12,5' Margin='0,0,2,-1' Background='Transparent' BorderThickness='0,0,0,2' BorderBrush='Transparent'>
            <ContentPresenter ContentSource='Header' TextElement.FontFamily='{DynamicResource BrandHeading}'
                              TextElement.FontSize='17' TextElement.FontWeight='Bold'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter Property='Foreground' Value='#F3F5F1'/>
            </Trigger>
            <Trigger Property='IsSelected' Value='True'>
              <Setter TargetName='Bd' Property='BorderBrush' Value='#A6FF4D'/>
              <Setter Property='Foreground' Value='#A6FF4D'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='#F3F5F1'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Grid Background='Transparent'>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width='Auto'/>
              <ColumnDefinition Width='*'/>
            </Grid.ColumnDefinitions>
            <Border x:Name='Box' Width='16' Height='16' CornerRadius='3' BorderThickness='1' BorderBrush='#4A554A' Background='#101310' VerticalAlignment='Top' Margin='0,1,0,0'>
              <Path x:Name='Tick' Data='M3.5,8 L6.5,11 L12.5,4.5' Stroke='#0E110E' StrokeThickness='2.2' Visibility='Collapsed'/>
            </Border>
            <ContentPresenter Grid.Column='1' Margin='8,0,0,0' VerticalAlignment='Center'>
              <ContentPresenter.Resources>
                <Style TargetType='TextBlock'><Setter Property='TextWrapping' Value='Wrap'/></Style>
              </ContentPresenter.Resources>
            </ContentPresenter>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='Box' Property='BorderBrush' Value='#A6FF4D'/>
            </Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='Box' Property='Background' Value='#A6FF4D'/>
              <Setter TargetName='Box' Property='BorderBrush' Value='#A6FF4D'/>
              <Setter TargetName='Tick' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.4'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='RadioButton'>
    <Setter Property='Foreground' Value='#F3F5F1'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='RadioButton'>
          <Grid Background='Transparent'>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width='Auto'/>
              <ColumnDefinition Width='*'/>
            </Grid.ColumnDefinitions>
            <Grid Width='16' Height='16' VerticalAlignment='Top' Margin='0,1,0,0'>
              <Ellipse x:Name='Ring' Stroke='#4A554A' StrokeThickness='1.2' Fill='#101310'/>
              <Ellipse x:Name='Dot' Width='8' Height='8' Fill='#A6FF4D' Visibility='Collapsed'/>
            </Grid>
            <ContentPresenter Grid.Column='1' Margin='8,0,0,0' VerticalAlignment='Center'>
              <ContentPresenter.Resources>
                <Style TargetType='TextBlock'><Setter Property='TextWrapping' Value='Wrap'/></Style>
              </ContentPresenter.Resources>
            </ContentPresenter>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='Ring' Property='Stroke' Value='#A6FF4D'/>
            </Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='Ring' Property='Stroke' Value='#A6FF4D'/>
              <Setter TargetName='Dot' Property='Visibility' Value='Visible'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ListBoxItem'>
    <Setter Property='Foreground' Value='#F3F5F1'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ListBoxItem'>
          <Border x:Name='Bd' Background='Transparent' BorderThickness='3,0,0,0' BorderBrush='Transparent' Padding='6,3,6,3'>
            <ContentPresenter/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='Bd' Property='Background' Value='#1C221C'/>
            </Trigger>
            <Trigger Property='IsSelected' Value='True'>
              <Setter TargetName='Bd' Property='Background' Value='#22301A'/>
              <Setter TargetName='Bd' Property='BorderBrush' Value='#A6FF4D'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='TextBox'>
    <Setter Property='Background' Value='#101310'/>
    <Setter Property='Foreground' Value='#F3F5F1'/>
    <Setter Property='BorderBrush' Value='#3A433A'/>
    <Setter Property='CaretBrush' Value='#A6FF4D'/>
    <Setter Property='SelectionBrush' Value='#A6FF4D'/>
    <Setter Property='FontFamily' Value='{DynamicResource BrandMono}'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Padding' Value='4,3,4,3'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='3'>
            <ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='Bd' Property='BorderBrush' Value='#A6FF4D'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.45'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";
    }
}
