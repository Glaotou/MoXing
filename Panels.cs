using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Navigation;
using System.Globalization;
using ReaderStyle;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

// Shared glass shell for settings and the menus that open a dialog.
sealed class ReaderPanel : Window, Forms.IWin32Window
{
    readonly StackPanel actions = new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Right };
    readonly DockPanel footer = new DockPanel { Margin=new Thickness(0,12,0,0), LastChildFill=false };
    public readonly DockPanel Body=new DockPanel();
    public readonly ScrollViewer Scroll=new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled, Focusable=false };
    public readonly DockPanel Header=new DockPanel();
    public Action Confirm;
    public IntPtr Handle { get { return new WindowInteropHelper(this).Handle; } }
    public ReaderPanel(Strip owner,string title,double width,bool shadow=false,bool bare=false)
    {
        Title=title;
        ShowInTaskbar=false;
        WindowStyle=WindowStyle.None;
        ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;
        Background=Brushes.Transparent;
        Topmost=owner.TopMost;
        SizeToContent=SizeToContent.WidthAndHeight;
        WindowStartupLocation=WindowStartupLocation.Manual;
        new WindowInteropHelper(this).Owner=owner.Handle;
        var area=Forms.Screen.FromControl(owner).WorkingArea;
        double scale;
        using(var g=owner.CreateGraphics())scale=g.DpiX/96.0;
        MaxHeight=area.Height/scale;
        MaxWidth=area.Width/scale;
        var shell=new DockPanel();
        shell.Width=Math.Min(width,MaxWidth-64);
        var head=Header; head.Margin=new Thickness(2,0,0,8);head.Background=Brushes.Transparent;
        var close=Ui.IconButton(Icons.Close,"关闭",delegate{Close();});
        DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
        var name=Ui.Label(title,Ui.Fg,14);
        name.FontWeight=FontWeights.SemiBold;
        name.Margin=new Thickness(2,0,0,0);
        head.Children.Add(name);
        head.Cursor=Cursors.SizeAll;
        head.MouseLeftButtonDown+=delegate{if(Mouse.LeftButton==MouseButtonState.Pressed)DragMove();};
        DockPanel.SetDock(head,Dock.Top);
        if(!bare)shell.Children.Add(head);
        DockPanel.SetDock(actions,Dock.Right);footer.Children.Add(actions);
        DockPanel.SetDock(footer,Dock.Bottom);
        if(!bare)shell.Children.Add(footer);
        shell.Children.Add(Body);
        Content=bare?(UIElement)shell:Ui.PopupShell(shell,new Thickness(12,9,12,12),shadow,false);
        Loaded+=delegate{Ui.UseSlimScrollBar(Scroll);};
        SourceInitialized+=delegate
        {
            var src=HwndSource.FromHwnd(Handle);
            if(src!=null)src.CompositionTarget.BackgroundColor=Colors.Transparent;
        };
        SizeChanged+=delegate
        {
            if(!IsLoaded)return;
            Left=Math.Max(area.Left/scale,Math.Min(Left,area.Right/scale-ActualWidth));
            Top=Math.Max(area.Top/scale,Math.Min(Top,area.Bottom/scale-ActualHeight));
        };
        Loaded+=delegate
        {
            double x=(area.Left+area.Width/2.0)/scale-ActualWidth/2;
            double y=(area.Top+area.Height/2.0)/scale-ActualHeight/2;
            if(owner.Visible)
            {
                if((area.Right-owner.Right)/scale>=ActualWidth)x=owner.Right/scale;
                else if((owner.Left-area.Left)/scale>=ActualWidth)x=owner.Left/scale-ActualWidth;
                else if((area.Bottom-owner.Bottom)/scale>=ActualHeight)y=owner.Bottom/scale;
                else if((owner.Top-area.Top)/scale>=ActualHeight)y=owner.Top/scale-ActualHeight;
            }
            Left=Math.Max(area.Left/scale,Math.Min(x,area.Right/scale-ActualWidth));
            Top=Math.Max(area.Top/scale,Math.Min(y,area.Bottom/scale-ActualHeight));
        };
        KeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;Close();}
            else if(e.Key==Key.Enter && Confirm!=null){e.Handled=true;Confirm();}
        };
    }
    public Border ActionButton(string text,Action action,bool primary=false,bool left=false)
    {
        var button=Ui.Button(text,null,action);
        button.Padding=new Thickness(14,6,14,7);
        button.Margin=new Thickness(3,0,0,0);
        if(primary){Ui.SetOn(button,true);Confirm=action;}
        if(left){DockPanel.SetDock(button,Dock.Left);footer.Children.Add(button);}
        else actions.Children.Add(button);
        return button;
    }
    public void FooterContent(FrameworkElement content,bool left=false)
    {
        if(left){DockPanel.SetDock(content,Dock.Left);footer.Children.Add(content);}
        else actions.Children.Add(content);
    }
    public static TextBlock Caption(string label)
    {
        var t=Ui.Label(label,Ui.FgDim,11.5);t.Margin=new Thickness(4,11,4,6);return t;
    }
    public static TextBlock Note(string text)
    {
        var t=Ui.Label(text,Ui.FgDim,11.5); t.TextWrapping=TextWrapping.Wrap;
        t.LineHeight=18;t.Margin=new Thickness(4,8,4,2);return t;
    }
    public static Border Card(params UIElement[] items)
    {
        var list=new StackPanel();
        foreach(var child in items)list.Children.Add(child);
        return new Border{Background=Ui.CardBg,CornerRadius=new CornerRadius(10),Padding=new Thickness(12,5,12,5),Child=list};
    }
    public static Grid Row(string label, FrameworkElement content,double width=106)
    {
        var g=new Grid{MinHeight=35};
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(width)});
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.Children.Add(Ui.Label(label,Ui.FgDim,12.5));
        content.VerticalAlignment=VerticalAlignment.Center;
        Grid.SetColumn(content,1);g.Children.Add(content);
        return g;
    }
    public static TextBox Field(string value,bool chineseInput=true)
    {
        var t=new TextBox{Text=value??"",Foreground=Ui.Fg,Background=Brushes.Transparent,
            BorderThickness=new Thickness(0),CaretBrush=Ui.Fg,FontSize=12.5,FontFamily=Ui.UiFont,
            VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(6,3,6,4),MinHeight=26};
        InputMethod.SetIsInputMethodEnabled(t,true);InputMethod.SetIsInputMethodSuspended(t,false);
        InputMethod.SetPreferredImeState(t,chineseInput?InputMethodState.On:InputMethodState.Off);
        InputMethod.SetPreferredImeConversionMode(t,chineseInput?ImeConversionModeValues.Native:ImeConversionModeValues.Alphanumeric);
        t.GotKeyboardFocus+=delegate{
            t.SelectAll();
            t.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(delegate{
                if(!t.IsKeyboardFocused)return;
                try{
                    InputMethod.SetIsInputMethodEnabled(t,true);InputMethod.SetIsInputMethodSuspended(t,false);
                    InputMethod.Current.ImeState=chineseInput?InputMethodState.On:InputMethodState.Off;
                    InputMethod.Current.ImeConversionMode=chineseInput?ImeConversionModeValues.Native:ImeConversionModeValues.Alphanumeric;
                }catch{}
            }));
        };
        return t;
    }
    public static void FocusField(Window window,TextBox field)
    {
        if(window==null||field==null)return;
        window.Activate();field.Focus();Keyboard.Focus(field);
        field.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(delegate{
            if(!window.IsVisible)return;
            window.Activate();field.Focus();Keyboard.Focus(field);field.SelectAll();
        }));
    }
    public static Border Well(FrameworkElement content)
    {
        var b=new Border{Background=Ui.Input,BorderBrush=Ui.Line,BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(6),Child=content,VerticalAlignment=VerticalAlignment.Center};
        content.IsKeyboardFocusWithinChanged+=delegate{b.BorderBrush=content.IsKeyboardFocusWithin?Ui.Accent:Ui.Line;};
        return b;
    }
    public static ListBox List(bool showVerticalScroll=false)
    {
        var list=new ListBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),Height=315,FontFamily=Ui.UiFont,
            Foreground=Ui.Fg,FontSize=13,Padding=new Thickness(0,3,0,3)};
        ScrollViewer.SetVerticalScrollBarVisibility(list,showVerticalScroll?ScrollBarVisibility.Visible:ScrollBarVisibility.Hidden);
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        list.ItemContainerStyle=(Style)XamlReader.Parse(
            @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ListBoxItem'>
              <Setter Property='Template'><Setter.Value>
              <ControlTemplate TargetType='ListBoxItem'><Border Name='item' Padding='10,8' Margin='2,1' CornerRadius='6' Background='Transparent'>
              <ContentPresenter/></Border><ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='item' Property='Background' Value='#18FFFFFF'/></Trigger>
              <Trigger Property='IsSelected' Value='True'><Setter TargetName='item' Property='Background' Value='#3D5B9BFF'/></Trigger>
              </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>".Replace("#18FFFFFF",Ui.Hover.Color.ToString()).Replace("#3D5B9BFF",Ui.AccentSoft.Color.ToString()));
        if(showVerticalScroll)list.Loaded+=delegate{list.ApplyTemplate();Ui.UseSlimScrollBar(list);};
        return list;
    }
    public static void EnableLongPress(ListBox list,Action<int> onLongPress)
    {
        if(list==null||onLongPress==null)return;
        var hold=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};
        bool holding=false,longPressed=false;int pressed=-1;Point down=default(Point);
        hold.Tick+=delegate{
            hold.Stop();if(!holding||pressed<0)return;
            holding=false;longPressed=true;int index=pressed;onLongPress(index);
        };
        list.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            var container=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) as ListBoxItem;
            if(container==null)return;
            pressed=list.ItemContainerGenerator.IndexFromContainer(container);holding=pressed>=0;longPressed=false;down=e.GetPosition(list);
            hold.Stop();if(holding)hold.Start();
        };
        list.PreviewMouseMove+=delegate(object sender,MouseEventArgs e){
            if(!holding||e.LeftButton!=MouseButtonState.Pressed)return;
            Point at=e.GetPosition(list);
            if(Math.Abs(at.X-down.X)>8||Math.Abs(at.Y-down.Y)>8){holding=false;hold.Stop();}
        };
        list.PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
            holding=false;hold.Stop();
            if(longPressed){longPressed=false;pressed=-1;e.Handled=true;}
        };
        list.Unloaded+=delegate{holding=false;hold.Stop();};
    }
}

partial class Strip
{
    string PromptText(string message,string title,string initial=""){return PromptInput(message,title,initial,true,null);}
    string PromptInput(string message,string title,string initial,bool chineseInput,Func<string,string> validate,Window owner=null)
    {
        var d=new ReaderPanel(this,title,368);
        if(owner!=null)d.Owner=owner;
        var field=ReaderPanel.Field(initial,chineseInput);
        var error=Ui.Label("",Ui.Accent,11.5);error.MinHeight=17;error.Margin=new Thickness(7,4,4,0);error.Visibility=Visibility.Collapsed;
        d.Body.Children.Add(ReaderPanel.Card(ReaderPanel.Caption(message),ReaderPanel.Well(field),error,new Border{Height=5}));
        Action submit=null;
        submit=delegate{
            string problem=validate==null?null:validate(field.Text);
            if(!String.IsNullOrEmpty(problem)){error.Text=problem;error.Visibility=Visibility.Visible;ReaderPanel.FocusField(d,field);return;}
            d.DialogResult=true;
        };
        field.TextChanged+=delegate{error.Visibility=Visibility.Collapsed;};
        d.ActionButton("取消",d.Close);
        d.ActionButton("确定",submit,true);
        d.Loaded+=delegate{ReaderPanel.FocusField(d,field);};
        return d.ShowDialog()==true?field.Text:"";
    }
    Drawing.Color? PickCustomColor(Window owner,Drawing.Color initial)
    {
        var dialog=new ReaderPanel(this,"自定义颜色",390);
        if(owner!=null)dialog.Owner=owner;
        Color selected=Color.FromRgb(initial.R,initial.G,initial.B);
        double h,s,v;Ui.ToHsv(selected,out h,out s,out v);
        var plane=new ColorPlane{Margin=new Thickness(0,2,0,0)};plane.SetHsv(h,s,v);
        var hueBar=new HueBar{Hue=h,Margin=new Thickness(0,10,0,0)};
        var original=new Border{Height=42,CornerRadius=new CornerRadius(8),Background=Ui.Solid(selected),BorderBrush=Ui.Line,BorderThickness=new Thickness(1)};
        var preview=new Border{Height=42,CornerRadius=new CornerRadius(8),Background=Ui.Solid(selected),BorderBrush=Ui.Line,BorderThickness=new Thickness(1)};
        var compare=new UniformGrid{Columns=2};
        var originalPanel=new StackPanel{Margin=new Thickness(0,0,5,0)};originalPanel.Children.Add(ReaderPanel.Caption("原色"));originalPanel.Children.Add(original);compare.Children.Add(originalPanel);
        var previewPanel=new StackPanel{Margin=new Thickness(5,0,0,0)};previewPanel.Children.Add(ReaderPanel.Caption("新色"));previewPanel.Children.Add(preview);compare.Children.Add(previewPanel);
        var hex=ReaderPanel.Field("",false);hex.Width=112;hex.TextAlignment=TextAlignment.Center;
        var red=ReaderPanel.Field("",false);var green=ReaderPanel.Field("",false);var blue=ReaderPanel.Field("",false);
        red.TextAlignment=green.TextAlignment=blue.TextAlignment=TextAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetName(plane,"ColorPlane");
        System.Windows.Automation.AutomationProperties.SetName(hueBar,"HueBar");
        System.Windows.Automation.AutomationProperties.SetName(hex,"ColorHex");
        System.Windows.Automation.AutomationProperties.SetName(red,"ColorR");
        System.Windows.Automation.AutomationProperties.SetName(green,"ColorG");
        System.Windows.Automation.AutomationProperties.SetName(blue,"ColorB");
        bool updating=false;
        Action refresh=delegate{
            preview.Background=Ui.Solid(selected);
            updating=true;
            try{
                hex.Text="#"+selected.R.ToString("X2")+selected.G.ToString("X2")+selected.B.ToString("X2");
                red.Text=selected.R.ToString();green.Text=selected.G.ToString();blue.Text=selected.B.ToString();
            }finally{updating=false;}
        };
        Action<Color> setColor=delegate(Color color){
            selected=color;double nh,ns,nv;Ui.ToHsv(color,out nh,out ns,out nv);
            plane.SetHsv(nh,ns,nv);hueBar.Hue=nh;refresh();
        };
        plane.Changed+=delegate{plane.Hue=hueBar.Hue;selected=Ui.FromHsv(plane.Hue,plane.Saturation,plane.Value);refresh();};
        hueBar.Changed+=delegate{plane.Hue=hueBar.Hue;selected=Ui.FromHsv(hueBar.Hue,plane.Saturation,plane.Value);refresh();};
        hex.TextChanged+=delegate{
            if(updating)return;
            string text=(hex.Text??"").Trim().TrimStart('#');
            if(text.Length==3)text=new string(new[]{text[0],text[0],text[1],text[1],text[2],text[2]});
            uint value;
            if(text.Length!=6||!UInt32.TryParse(text,System.Globalization.NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value))return;
            setColor(Color.FromRgb((byte)(value>>16),(byte)(value>>8),(byte)value));
        };
        Action rgb=delegate{
            if(updating)return;byte rr,gg,bb;
            if(Byte.TryParse(red.Text,out rr)&&Byte.TryParse(green.Text,out gg)&&Byte.TryParse(blue.Text,out bb))setColor(Color.FromRgb(rr,gg,bb));
        };
        red.TextChanged+=delegate{rgb();};green.TextChanged+=delegate{rgb();};blue.TextChanged+=delegate{rgb();};
        var rgbGrid=new UniformGrid{Columns=3};
        foreach(var item in new[]{new KeyValuePair<string,TextBox>("R",red),new KeyValuePair<string,TextBox>("G",green),new KeyValuePair<string,TextBox>("B",blue)}){
            var column=new StackPanel{Margin=new Thickness(2,0,2,0)};
            var caption=Ui.Label(item.Key,Ui.FgDim,11.5);caption.HorizontalAlignment=HorizontalAlignment.Center;column.Children.Add(caption);column.Children.Add(ReaderPanel.Well(item.Value));rgbGrid.Children.Add(column);
        }
        var presets=new WrapPanel{Margin=new Thickness(0,6,0,0)};
        foreach(string value in new[]{"#000000","#FFFFFF","#17243A","#1D4ED8","#60A5FA","#10B981","#F59E0B","#EF4444","#EC4899","#8B5CF6","#64748B","#F4F8FD","#18243A","#111827"}){
            Color preset=(Color)ColorConverter.ConvertFromString(value);
            var swatch=new Swatch(preset,false,delegate(Swatch chosen){setColor(chosen.Color);});Ui.Tip(swatch,value);presets.Children.Add(swatch);
        }
        var controls=new StackPanel();
        controls.Children.Add(plane);controls.Children.Add(hueBar);
        var inputs=new StackPanel{Margin=new Thickness(0,10,0,0)};
        var copyButton=Ui.Button("复制","复制当前 HEX 颜色",delegate{try{Clipboard.SetText(hex.Text??"");}catch{}});
        var pasteButton=Ui.Button("粘贴","粘贴剪贴板中的 HEX 颜色",delegate{
            try{
                string text=(Clipboard.GetText()??"").Trim();
                string raw=text.TrimStart('#');
                uint value;
                if((raw.Length==3||raw.Length==6)&&UInt32.TryParse(raw,System.Globalization.NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value))hex.Text=text.StartsWith("#")?text:"#"+text;
            }catch{}
        });
        copyButton.Padding=pasteButton.Padding=new Thickness(9,4,9,5);
        copyButton.Margin=new Thickness(0,0,5,0);
        System.Windows.Automation.AutomationProperties.SetName(copyButton,"ColorCopy");
        System.Windows.Automation.AutomationProperties.SetName(pasteButton,"ColorPaste");
        var hexActions=new StackPanel{Orientation=Orientation.Horizontal};
        hexActions.Children.Add(copyButton);hexActions.Children.Add(pasteButton);
        var hexRow=new DockPanel{LastChildFill=true};
        DockPanel.SetDock(hexActions,System.Windows.Controls.Dock.Right);hexRow.Children.Add(hexActions);
        var hexWell=ReaderPanel.Well(hex);hexWell.Margin=new Thickness(0,0,7,0);hexRow.Children.Add(hexWell);
        inputs.Children.Add(ReaderPanel.Row("HEX",hexRow,58));
        inputs.Children.Add(rgbGrid);
        controls.Children.Add(inputs);
        controls.Children.Add(ReaderPanel.Caption("预设颜色"));controls.Children.Add(presets);
        dialog.Body.Children.Add(ReaderPanel.Card(compare,controls,new Border{Height=6}));
        refresh();
        var screenButton=dialog.ActionButton("屏幕取色",delegate{
            PickScreenColor(dialog,delegate(Drawing.Color picked){setColor(Color.FromRgb(picked.R,picked.G,picked.B));});
        });
        Ui.Tip(screenButton,"从屏幕任意位置拾取一个颜色");
        System.Windows.Automation.AutomationProperties.SetName(screenButton,"ColorScreenPick");
        dialog.ActionButton("取消",dialog.Close);
        dialog.ActionButton("确定",delegate{dialog.DialogResult=true;},true);
        return dialog.ShowDialog()==true?new Drawing.Color?(Drawing.Color.FromArgb(255,selected.R,selected.G,selected.B)):null;
    }
    void PickScreenColor(ReaderPanel dialog,Action<Drawing.Color> accept)
    {
        double previousOpacity=dialog.Opacity;
        dialog.Opacity=0;dialog.UpdateLayout();
        Drawing.Bitmap screenshot=null;
        ScreenColorPickerForm picker=null;
        try{
            Forms.Application.DoEvents();
            System.Threading.Thread.Sleep(70);
            Forms.Application.DoEvents();
            Drawing.Rectangle area=Forms.SystemInformation.VirtualScreen;
            if(area.Width<1||area.Height<1)throw new InvalidOperationException("没有可截取的屏幕区域。");
            screenshot=new Drawing.Bitmap(area.Width,area.Height,Drawing.Imaging.PixelFormat.Format32bppArgb);
            using(var graphics=Drawing.Graphics.FromImage(screenshot))
                graphics.CopyFromScreen(area.Left,area.Top,0,0,area.Size,Drawing.CopyPixelOperation.SourceCopy);
            picker=new ScreenColorPickerForm(screenshot);screenshot=null;
            picker.ShowDialog();
            if(picker.Picked.HasValue)accept(picker.Picked.Value);
        }catch(Exception ex){
            Forms.MessageBox.Show("屏幕取色失败："+ex.Message,"屏幕取色",Forms.MessageBoxButtons.OK,Forms.MessageBoxIcon.Warning);
        }finally{
            if(picker!=null)picker.Dispose();
            if(screenshot!=null)screenshot.Dispose();
            dialog.Opacity=previousOpacity;dialog.UpdateLayout();dialog.Activate();
        }
    }
    void About()
    {
        var d=new ReaderPanel(this,"墨行 · 本地阅读器  V1.0.2",345);
        var content=new StackPanel();
        System.Windows.Automation.AutomationProperties.SetName(content,"AboutContent");
        const string releasePage="https://github.com/Glaotou/MoXing";
        var note=ReaderPanel.Note("");
        note.Inlines.Clear();
        note.Inlines.Add(new Run("by: GongJunMing\n有问题请带上日志发送至1147768463@qq.com\n\n发布页："));
        var releaseLink=new Hyperlink(new Run(releasePage)){NavigateUri=new Uri(releasePage),Foreground=Ui.Accent,Cursor=Cursors.Hand};
        releaseLink.RequestNavigate+=delegate(object sender,RequestNavigateEventArgs e){
            try{System.Diagnostics.Process.Start(e.Uri.AbsoluteUri);}catch{}
        };
        note.Inlines.Add(releaseLink);
        note.Inlines.Add(new Run("\n\n开发这款软件的初心是市面上的软件都没有很细致的设置，如果你有想法，我来替你实现。\n生活已经很累了，希望大家可以偷点懒，毕竟摸鱼赚到的时间，才是真正属于自己的时间。\n最后祝大家摸鱼愉快！"));
        content.Children.Add(note);
        // 与正文 LineHeight 等高，形成紧邻鼓励语上方的一行留白。
        var blankLine=new Border{Height=18};
        System.Windows.Automation.AutomationProperties.SetName(blankLine,"AboutBlankLine");
        content.Children.Add(blankLine);
        var encouragement=Ui.Label("如果觉得好用，可以给作者一点鼓励",Ui.FgDim,11.5);
        encouragement.HorizontalAlignment=HorizontalAlignment.Center;
        encouragement.TextAlignment=TextAlignment.Center;
        encouragement.Margin=new Thickness(4,0,4,8);
        System.Windows.Automation.AutomationProperties.SetName(encouragement,"AboutEncouragement");
        content.Children.Add(encouragement);
        ImageSource donate=LoadDonateImage();
        if(donate!=null)
        {
            var code=new Image{
                Source=donate,Width=228,Height=342,Stretch=Stretch.Uniform,
                HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,5),
                SnapsToDevicePixels=true
            };
            System.Windows.Automation.AutomationProperties.SetName(code,"AuthorDonateCode");
            content.Children.Add(code);
        }
        d.Scroll.Content=ReaderPanel.Card(content);
        d.Scroll.MaxHeight=Math.Min(620,Math.Max(220,d.MaxHeight-135));
        d.Body.Children.Add(d.Scroll);
        d.ActionButton("确定",d.Close,true);d.ShowDialog();
    }
    static ImageSource LoadDonateImage()
    {
        try
        {
            using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("MoXing.Donate.png"))
            {
                if(stream==null)return null;
                var image=new System.Windows.Media.Imaging.BitmapImage();
                image.BeginInit();
                image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                image.StreamSource=stream;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }
        catch{return null;}
    }
}

sealed class ScreenColorPickerForm:Forms.Form
{
    readonly Drawing.Bitmap screenshot;
    readonly Forms.Panel magnifier;
    Drawing.Point samplePoint;
    public Drawing.Color? Picked{get;private set;}
    public ScreenColorPickerForm(Drawing.Bitmap screenshot)
    {
        this.screenshot=screenshot;
        Text="屏幕取色";FormBorderStyle=Forms.FormBorderStyle.None;StartPosition=Forms.FormStartPosition.Manual;
        Bounds=Forms.SystemInformation.VirtualScreen;TopMost=true;ShowInTaskbar=false;KeyPreview=true;
        AutoScaleMode=Forms.AutoScaleMode.None;DoubleBuffered=true;Cursor=Forms.Cursors.Cross;
        BackgroundImage=screenshot;BackgroundImageLayout=Forms.ImageLayout.None;BackColor=Drawing.Color.Black;
        magnifier=new Forms.Panel{Size=new Drawing.Size(124,148),Visible=false,Enabled=false,BackColor=Drawing.Color.FromArgb(30,30,30)};
        magnifier.Paint+=delegate(object sender,Forms.PaintEventArgs e){DrawMagnifier(e.Graphics);};
        Controls.Add(magnifier);
    }
    internal Drawing.Color SampleAt(int x,int y)
    {
        if(screenshot==null)throw new ObjectDisposedException("screenshot");
        x=Math.Max(0,Math.Min(screenshot.Width-1,x));y=Math.Max(0,Math.Min(screenshot.Height-1,y));
        return screenshot.GetPixel(x,y);
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);Activate();Focus();}
    protected override void OnMouseMove(Forms.MouseEventArgs e)
    {
        base.OnMouseMove(e);samplePoint=e.Location;
        int x=Math.Min(ClientSize.Width-magnifier.Width-4,e.X+18);
        int y=Math.Min(ClientSize.Height-magnifier.Height-4,e.Y+18);
        if(x<4)x=Math.Max(4,e.X-magnifier.Width-18);
        if(y<4)y=Math.Max(4,e.Y-magnifier.Height-18);
        magnifier.Location=new Drawing.Point(x,y);magnifier.Visible=true;magnifier.Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);magnifier.Visible=false;}
    protected override void OnMouseDown(Forms.MouseEventArgs e)
    {
        if(e.Button==Forms.MouseButtons.Left){Picked=SampleAt(e.X,e.Y);Close();return;}
        if(e.Button==Forms.MouseButtons.Right){Picked=null;Close();return;}
        base.OnMouseDown(e);
    }
    protected override void OnKeyDown(Forms.KeyEventArgs e)
    {
        if(e.KeyCode==Forms.Keys.Escape){Picked=null;Close();e.Handled=true;return;}
        base.OnKeyDown(e);
    }
    protected override void OnPaint(Forms.PaintEventArgs e)
    {
        base.OnPaint(e);
        string text="单击取色 · 右键或 Esc 取消";using(var font=new Drawing.Font("Microsoft YaHei UI",10, Drawing.FontStyle.Regular)){
            Drawing.Size size=Forms.TextRenderer.MeasureText(text,font);
            var box=new Drawing.Rectangle(Math.Max(12,(ClientSize.Width-size.Width)/2-12),18,size.Width+24,size.Height+14);
            using(var background=new Drawing.SolidBrush(Drawing.Color.FromArgb(210,24,28,36)))
                e.Graphics.FillRectangle(background,box);
            Forms.TextRenderer.DrawText(e.Graphics,text,font,new Drawing.Point(box.X+12,box.Y+7),Drawing.Color.White);
        }
    }
    void DrawMagnifier(Drawing.Graphics g)
    {
        const int radius=4,scale=12,grid=9,padding=8;
        g.Clear(Drawing.Color.FromArgb(30,30,30));
        for(int row=0;row<grid;row++)for(int column=0;column<grid;column++){
            Drawing.Color pixel=SampleAt(samplePoint.X+column-radius,samplePoint.Y+row-radius);
            using(var brush=new Drawing.SolidBrush(pixel))g.FillRectangle(brush,padding+column*scale,padding+row*scale,scale,scale);
        }
        using(var border=new Drawing.Pen(Drawing.Color.White,2))
            g.DrawRectangle(border,padding+radius*scale,padding+radius*scale,scale-1,scale-1);
        Drawing.Color sampled=SampleAt(samplePoint.X,samplePoint.Y);
        string hex="#"+sampled.R.ToString("X2")+sampled.G.ToString("X2")+sampled.B.ToString("X2");
        using(var font=new Drawing.Font("Consolas",9, Drawing.FontStyle.Bold))
            g.DrawString(hex,font,Drawing.Brushes.White,new Drawing.Point(22,padding+grid*scale+3));
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing&&screenshot!=null)screenshot.Dispose();
        base.Dispose(disposing);
    }
}
