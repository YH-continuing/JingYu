using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;

partial class Focus
{
    // The menu and calendar live in separate native popups. Copy the active theme brushes
    // into each host so that the popup never falls back to system white.
    ResourceDictionary fieldResources;
    ResourceDictionary FieldResources
    {
        get {
            if (fieldResources == null)
                fieldResources = (ResourceDictionary)XamlReader.Parse(FieldMarkup);
            return fieldResources;
        }
    }
    void FieldBrushes(FrameworkElement host)
    {
        foreach (var k in keys)
            host.Resources[k] = PaintOf(k);
    }
    void PickValue(FrameworkElement anchor, IEnumerable<string> options, string value, Action<string> change)
    {
        var menu = new ContextMenu { Placement = PlacementMode.Bottom,
                                     PlacementTarget = anchor,
                                     MinWidth = Math.Max(145, anchor.ActualWidth),
                                     MaxHeight = 282,
                                     VerticalOffset = 3,
                                     FontFamily = w.FontFamily,
                                     FontSize = 14,
                                     Template = (ControlTemplate)FieldResources["MenuBox"] };
        FieldBrushes(menu);
        foreach (var option in options)
        {
            var item = new MenuItem { Header = option, IsChecked = value == option, Foreground = PaintOf("Ink"),
                                      Template = (ControlTemplate)FieldResources["Option"] };
            item.Click += delegate
            {
                change(option);
            };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
    Button SelectValue(string value, IEnumerable<string> options)
    {
        var b = Make(value, delegate {});
        b.Tag = value;
        b.ToolTip = value;
        b.FontSize = 14;
        b.Height = 40;
        b.Template = (ControlTemplate)FieldResources["SelectButton"];
        b.Click += delegate
        {
            PickValue(b, options, (string)b.Tag, delegate(string choice) {
                b.Content = choice;
                b.ToolTip = choice;
                b.Tag = choice;
            });
        };
        return b;
    }
    Border CategoryBox(TextBox input)
    {
        var grid = new Grid();
        input.Margin = new Thickness(0, 0, 36, 0);
        grid.Children.Add(input);
        var arrow = Make("", delegate {
            PickValue(grid, Categories(), input.Text, delegate(string choice) {
                input.Text = choice;
                input.CaretIndex = input.Text.Length;
            });
        });
        arrow.ToolTip = "选择科目";
        arrow.Width = 35;
        arrow.Padding = new Thickness(0);
        arrow.HorizontalAlignment = HorizontalAlignment.Right;
        arrow.Background = Brushes.Transparent;
        arrow.Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M1,1 L6,6 11,1"),
                                                         Stroke = PaintOf("Muted"),
                                                         StrokeThickness = 1.6,
                                                         StrokeLineJoin = PenLineJoin.Round,
                                                         StrokeStartLineCap = PenLineCap.Round,
                                                         StrokeEndLineCap = PenLineCap.Round };
        grid.Children.Add(arrow);
        return FieldBox(grid);
    }
    DatePicker DateField(DateTime d)
    {
        var control = new DatePicker { SelectedDate = d,
                                       VerticalContentAlignment = VerticalAlignment.Center,
                                       FontSize = 15,
                                       Foreground = PaintOf("Ink"),
                                       Background = PaintOf("Control"),
                                       Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN"),
                                       Height = 40,
                                       FirstDayOfWeek = DayOfWeek.Monday,
                                       SelectedDateFormat = DatePickerFormat.Short,
                                       CalendarStyle = (Style)FieldResources["CalendarStyle"],
                                       Template = (ControlTemplate)FieldResources["DateBox"] };
        FieldBrushes(control);
        control.DateValidationError += delegate(object sender, DatePickerDateValidationErrorEventArgs e)
        {
            e.ThrowException = false;
        };
        return control;
    }
    const string FieldMarkup = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <ControlTemplate x:Key='SelectButton' TargetType='Button'>
  <Border x:Name='face' CornerRadius='9' Background='{DynamicResource Control}' Padding='10,0,12,0'>
   <DockPanel>
    <Path DockPanel.Dock='Right' VerticalAlignment='Center' Margin='6,0,0,0' Data='M1,1 L6,6 11,1' Stroke='{DynamicResource Muted}' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'/>
    <TextBlock VerticalAlignment='Center' Text='{TemplateBinding Content}' TextTrimming='CharacterEllipsis' Foreground='{DynamicResource Ink}'/>
   </DockPanel>
  </Border>
  <ControlTemplate.Triggers>
   <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='face' Property='Background' Value='{DynamicResource Tint}'/></Trigger>
   <Trigger Property='IsEnabled' Value='False'><Setter TargetName='face' Property='Opacity' Value='.5'/></Trigger>
  </ControlTemplate.Triggers>
 </ControlTemplate>
 <ControlTemplate x:Key='MenuBox' TargetType='ContextMenu'>
  <Border CornerRadius='11' Background='{DynamicResource Card}' BorderBrush='{DynamicResource Line}' BorderThickness='1' Padding='5'>
   <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False'>
    <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle'/>
   </ScrollViewer>
  </Border>
 </ControlTemplate>
 <ControlTemplate x:Key='Option' TargetType='MenuItem'>
  <Border x:Name='face' CornerRadius='7' Background='Transparent' Padding='11,8'>
   <DockPanel>
    <Path x:Name='tick' DockPanel.Dock='Right' VerticalAlignment='Center' Visibility='Hidden' Margin='14,0,1,0' Stroke='{DynamicResource Accent}' StrokeThickness='1.8' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Data='M1,5 L5,9 13,1'/>
    <TextBlock x:Name='item' Foreground='{DynamicResource Ink}' VerticalAlignment='Center' Text='{TemplateBinding Header}'/>
   </DockPanel>
  </Border>
  <ControlTemplate.Triggers>
   <Trigger Property='IsChecked' Value='True'>
    <Setter TargetName='tick' Property='Visibility' Value='Visible'/>
    <Setter TargetName='item' Property='Foreground' Value='{DynamicResource Accent}'/>
   </Trigger>
   <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='face' Property='Background' Value='{DynamicResource Tint}'/></Trigger>
  </ControlTemplate.Triggers>
 </ControlTemplate>
 <ControlTemplate x:Key='DateBox' TargetType='DatePicker'>
  <Border x:Name='PART_Root' CornerRadius='9' Background='{TemplateBinding Background}'>
   <DockPanel>
    <Button x:Name='PART_Button' DockPanel.Dock='Right' Width='36' Background='Transparent' Padding='0' Focusable='False' ToolTip='选择日期'>
     <Button.Template><ControlTemplate TargetType='Button'><Border Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate></Button.Template>
     <Path Data='M4,4 H16 Q18,4 18,6 V17 Q18,19 16,19 H4 Q2,19 2,17 V6 Q2,4 4,4 Z M2,9 H18 M6,2 V6 M14,2 V6 M6,13 H9' StrokeThickness='1.5' Stroke='{DynamicResource Muted}' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round'/>
    </Button>
    <Popup x:Name='PART_Popup' AllowsTransparency='True' Placement='Bottom' StaysOpen='False' VerticalOffset='3'/>
    <DatePickerTextBox x:Name='PART_TextBox' Margin='10,0,0,0' BorderThickness='0' Foreground='{TemplateBinding Foreground}' CaretBrush='{TemplateBinding Foreground}' Background='Transparent' VerticalContentAlignment='Center'>
     <DatePickerTextBox.Template>
      <ControlTemplate TargetType='DatePickerTextBox'>
       <Grid Background='Transparent'><ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center'/><ContentControl x:Name='PART_Watermark' Visibility='Collapsed'/></Grid>
      </ControlTemplate>
     </DatePickerTextBox.Template>
    </DatePickerTextBox>
   </DockPanel>
  </Border>
 </ControlTemplate>
 <Style x:Key='CalendarStyle' TargetType='Calendar'>
  <Setter Property='FontSize' Value='14'/>
  <Setter Property='Foreground' Value='{DynamicResource Ink}'/>
  <Setter Property='Background' Value='{DynamicResource Card}'/>
  <Setter Property='BorderThickness' Value='0'/>
  <Setter Property='CalendarDayButtonStyle'>
   <Setter.Value>
    <Style TargetType='CalendarDayButton'>
     <Setter Property='Template'>
      <Setter.Value>
       <ControlTemplate TargetType='CalendarDayButton'>
        <Border x:Name='surface' CornerRadius='9' Margin='1' Background='Transparent' BorderBrush='Transparent' BorderThickness='1'>
         <TextBlock x:Name='number' Text='{TemplateBinding Content}' VerticalAlignment='Center' HorizontalAlignment='Center' Foreground='{DynamicResource Ink}'/>
        </Border>
        <ControlTemplate.Triggers>
         <Trigger Property='IsToday' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
         <Trigger Property='IsInactive' Value='True'><Setter TargetName='number' Property='Foreground' Value='{DynamicResource Muted}'/></Trigger>
         <Trigger Property='IsBlackedOut' Value='True'><Setter TargetName='number' Property='Opacity' Value='.3'/></Trigger>
         <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='Background' Value='{DynamicResource Tint}'/></Trigger>
         <Trigger Property='IsSelected' Value='True'><Setter TargetName='surface' Property='Background' Value='{DynamicResource Accent}'/><Setter TargetName='number' Property='Foreground' Value='{DynamicResource OnAccent}'/></Trigger>
        </ControlTemplate.Triggers>
       </ControlTemplate>
      </Setter.Value>
     </Setter>
    </Style>
   </Setter.Value>
  </Setter>
  <Setter Property='CalendarButtonStyle'>
   <Setter.Value>
    <Style TargetType='CalendarButton'>
     <Setter Property='Template'>
      <Setter.Value>
       <ControlTemplate TargetType='CalendarButton'>
        <Border x:Name='surface' CornerRadius='9' Margin='2' Background='Transparent'>
         <TextBlock x:Name='caption' Text='{TemplateBinding Content}' VerticalAlignment='Center' HorizontalAlignment='Center' Foreground='{DynamicResource Ink}'/>
        </Border>
        <ControlTemplate.Triggers>
         <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='Background' Value='{DynamicResource Tint}'/></Trigger>
         <Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='.4'/></Trigger>
        </ControlTemplate.Triggers>
       </ControlTemplate>
      </Setter.Value>
     </Setter>
    </Style>
   </Setter.Value>
  </Setter>
  <Setter Property='CalendarItemStyle'>
   <Setter.Value>
    <Style TargetType='CalendarItem'>
     <Setter Property='Template'>
      <Setter.Value>
       <ControlTemplate TargetType='CalendarItem'>
        <ControlTemplate.Resources>
         <DataTemplate x:Key='{x:Static CalendarItem.DayTitleTemplateResourceKey}'>
          <TextBlock Text='{Binding}' FontSize='12' VerticalAlignment='Center' HorizontalAlignment='Center' Foreground='{DynamicResource Muted}'/>
         </DataTemplate>
        </ControlTemplate.Resources>
        <Border x:Name='PART_Root' CornerRadius='12' Background='{DynamicResource Card}' BorderBrush='{DynamicResource Line}' BorderThickness='1' Padding='10'>
         <DockPanel Width='266'>
          <DockPanel DockPanel.Dock='Top' Height='34'>
           <DockPanel.Resources>
            <Style TargetType='Button'>
             <Setter Property='Foreground' Value='{DynamicResource Ink}'/>
             <Setter Property='Template'>
              <Setter.Value><ControlTemplate TargetType='Button'>
               <Border x:Name='face' CornerRadius='9' Background='Transparent'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/></Border>
               <ControlTemplate.Triggers>
                <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='face' Property='Background' Value='{DynamicResource Tint}'/></Trigger>
                <Trigger Property='IsEnabled' Value='False'><Setter TargetName='face' Property='Opacity' Value='.4'/></Trigger>
               </ControlTemplate.Triggers>
              </ControlTemplate></Setter.Value>
             </Setter>
            </Style>
           </DockPanel.Resources>
           <Button x:Name='PART_PreviousButton' DockPanel.Dock='Left' Width='35' Content='‹' FontSize='20'/>
           <Button x:Name='PART_NextButton' DockPanel.Dock='Right' Width='35' Content='›' FontSize='20'/>
           <Button x:Name='PART_HeaderButton' FontSize='15'/>
          </DockPanel>
          <Grid Height='231'>
           <Grid x:Name='PART_MonthView'>
            <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition/><ColumnDefinition/><ColumnDefinition/><ColumnDefinition/><ColumnDefinition/><ColumnDefinition/></Grid.ColumnDefinitions>
            <Grid.RowDefinitions><RowDefinition/><RowDefinition/><RowDefinition/><RowDefinition/><RowDefinition/><RowDefinition/><RowDefinition/></Grid.RowDefinitions>
           </Grid>
           <Grid x:Name='PART_YearView' Visibility='Hidden'>
            <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition/><ColumnDefinition/><ColumnDefinition/></Grid.ColumnDefinitions>
            <Grid.RowDefinitions><RowDefinition/><RowDefinition/><RowDefinition/></Grid.RowDefinitions>
           </Grid>
          </Grid>
         </DockPanel>
        </Border>
       </ControlTemplate>
      </Setter.Value>
     </Setter>
    </Style>
   </Setter.Value>
  </Setter>
 </Style>
</ResourceDictionary>";
}
