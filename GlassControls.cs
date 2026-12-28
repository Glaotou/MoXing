// Adapted from GlassReader by Luuuuuuuuu1 (MIT). See licenses/GlassReader-LICENSE.txt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ShapePath = System.Windows.Shapes.Path;

namespace ReaderStyle
{
    /// <summary>工具栏和面板里用到的线条图标（矢量，任何缩放比例下都清晰）。画在 16×16 的格子里。</summary>
    public static class Icons
    {
        public const string Open = "M2,4.6 A1.1,1.1 0 0 1 3.1,3.5 H6.1 L7.6,5 H12.9 A1.1,1.1 0 0 1 14,6.1 V11.4 A1.1,1.1 0 0 1 12.9,12.5 H3.1 A1.1,1.1 0 0 1 2,11.4 Z";
        public const string Clock = "M14,8 A6,6 0 1 1 2,8 A6,6 0 1 1 14,8 Z M8,4.6 V8 L10.3,9.4";
        public const string List = "M5.6,4 H13.5 M5.6,8 H13.5 M5.6,12 H13.5 M2.6,4 H2.7 M2.6,8 H2.7 M2.6,12 H2.7";
        public const string Sliders = "M2.5,5 H8.4 M11.6,5 H13.5 M11.6,5 A1.6,1.6 0 1 1 8.4,5 A1.6,1.6 0 1 1 11.6,5 Z M2.5,11 H4.4 M7.6,11 H13.5 M7.6,11 A1.6,1.6 0 1 1 4.4,11 A1.6,1.6 0 1 1 7.6,11 Z";
        public const string Minimize = "M4,8.5 H12";
        public const string Close = "M4.5,4.5 L11.5,11.5 M11.5,4.5 L4.5,11.5";
        public const string Left = "M9.5,4 L5.5,8 L9.5,12";
        public const string Right = "M6.5,4 L10.5,8 L6.5,12";
        public const string Down = "M4.5,6.5 L8,10 L11.5,6.5";
        public const string Plus = "M8,4 V12 M4,8 H12";
    }

    /// <summary>界面用到的颜色、字体和小部件。</summary>
    public static class Ui
    {
        public static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
        public static readonly Typeface UiFace = new Typeface(UiFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        // A single UI thread owns the settings panel and its child dialogs.
        // Mutable shared brushes update existing controls without losing drafts or focus.
        static readonly List<Action<bool>> palette = new List<Action<bool>>();
        public static bool Day { get; private set; }
        public static bool Custom { get; private set; }
        static Color customPanel=Color.FromRgb(15,23,42),customCard=Color.FromRgb(24,36,58),customControl=Color.FromRgb(38,54,80),customAccent=Color.FromRgb(96,165,250),customText=Color.FromRgb(241,245,249),customDim=Color.FromRgb(168,183,204),primaryButton=Color.FromRgb(37,99,235),customButton=Color.FromRgb(147,197,253),navBg=Color.FromRgb(23,35,56),navSelected=Color.FromRgb(43,65,98),navText=Color.FromRgb(241,245,249),customTipBg=Color.FromRgb(24,36,58),customTipFg=Color.FromRgb(241,245,249);
        static SolidColorBrush Theme(uint night, uint day)
        {
            var brush = new SolidColorBrush();
            Action<bool> apply = light => {
                uint code = light ? day : night;
                brush.Color = Color.FromArgb((byte)(code >> 24),(byte)(code >> 16),(byte)(code >> 8),(byte)code);
            };
            palette.Add(apply);
            apply(Day);
            return brush;
        }
        public static void SetDay(bool day)
        {
            if (Day != day)
            {
                Day = day;
                foreach (var update in palette) update(day);
            }
            ApplyCustom();
        }
        public static void SetTheme(bool day,bool custom,Color panel,Color card,Color control,Color accent,Color text,Color dimText,Color primary,Color button,Color navigation,Color selected,Color navigationText,Color tipBg,Color tipFg)
        {
            Custom=custom;customPanel=panel;customCard=card;customControl=control;customAccent=accent;customText=text;customDim=dimText;primaryButton=primary;customButton=button;navBg=navigation;navSelected=selected;navText=navigationText;customTipBg=tipBg;customTipFg=tipFg;
            if(Day!=day){Day=day;foreach(var update in palette)update(day);}
            ApplyCustom();
        }
        static void ApplyCustom()
        {
            if(!Custom)return;
            PanelBg.Color=customPanel;CardBg.Color=customCard;Input.Color=customControl;Well.Color=customControl;Track.Color=customControl;Off.Color=customControl;Accent.Color=customAccent;AccentSoft.Color=Color.FromArgb(0x38,customAccent.R,customAccent.G,customAccent.B);Fg.Color=customText;FgDim.Color=customDim;FgFaint.Color=customDim;PrimaryButton.Color=primaryButton;Hover.Color=Color.FromArgb(96,customButton.R,customButton.G,customButton.B);Pressed.Color=Color.FromArgb(0x80,customButton.R,customButton.G,customButton.B);TipBg.Color=customTipBg;TipFg.Color=customTipFg;TipBorder.Color=Color.FromArgb(0x66,customTipFg.R,customTipFg.G,customTipFg.B);NavBg.Color=navBg;NavSelected.Color=navSelected;NavText.Color=customText;
        }
        static Color ReadableOn(Color ink,params Color[] backgrounds)
        {
            Func<Color,double> luminance=delegate(Color color){
                Func<byte,double> channel=delegate(byte value){double x=value/255.0;return x<=0.04045?x/12.92:Math.Pow((x+0.055)/1.055,2.4);};
                return 0.2126*channel(color.R)+0.7152*channel(color.G)+0.0722*channel(color.B);
            };
            Func<double,double,double> contrast=delegate(double a,double b){return (Math.Max(a,b)+0.05)/(Math.Min(a,b)+0.05);};
            double inkL=luminance(ink),black=double.MaxValue,white=double.MaxValue;
            foreach(Color background in backgrounds){
                double bg=luminance(background);
                if(contrast(inkL,bg)<4.5){black=Math.Min(black,contrast(0,bg));white=Math.Min(white,contrast(1,bg));}
            }
            if(black==double.MaxValue)return ink;
            return black>=white?Colors.Black:Colors.White;
        }
        public static readonly SolidColorBrush Fg = Theme(0xFFF1F5F9,0xFF17243A);
        public static readonly SolidColorBrush FgDim = Theme(0xFFA8B7CC,0xFF52647C);
        public static readonly SolidColorBrush FgFaint = Theme(0xFF8291A8,0xFF6F8199);
        public static readonly SolidColorBrush Hover = Theme(0x2A93C5FD,0x3093C5FD);
        public static readonly SolidColorBrush Pressed = Theme(0x3893C5FD,0x443B82F6);
        public static readonly SolidColorBrush Accent = Theme(0xFF60A5FA,0xFF1D4ED8);
        public static readonly SolidColorBrush PrimaryButton = Theme(0xFF2563EB,0xFF1D4ED8);
        public static readonly SolidColorBrush AccentSoft = Theme(0x3860A5FA,0x281D4ED8);
        public static readonly SolidColorBrush PanelBg = Theme(0xFF0F172A,0xFFF4F8FD);
        public static readonly SolidColorBrush PanelBorder = Theme(0xFF263650,0xFFC9D8EC);
        public static readonly SolidColorBrush CardBg = Theme(0xFF18243A,0xFFFFFFFF);
        public static readonly SolidColorBrush Track = Theme(0xFF263650,0xFFD6E4F7);
        public static readonly SolidColorBrush Line = Theme(0xFF33425D,0xFFD5E1F1);
        public static readonly SolidColorBrush Well = Theme(0xFF263650,0xFFE6F0FC);
        public static readonly SolidColorBrush Pill = Theme(0xFF2B4162,0xFFFFFFFF);
        public static readonly SolidColorBrush NavBg = Theme(0xFF172338,0xFFE7F0FB);
        public static readonly SolidColorBrush NavSelected = Theme(0xFF2B4162,0xFFFFFFFF);
        public static readonly SolidColorBrush NavText = Theme(0xFFF1F5F9,0xFF17243A);
        public static readonly SolidColorBrush Input = Theme(0xFF263650,0xFFE6F0FC);
        public static readonly SolidColorBrush Off = Theme(0xFF52647C,0xFFB6C7DE);
        public static readonly SolidColorBrush Edge = Theme(0x6660A5FA,0x661D4ED8);
        public static readonly SolidColorBrush TipBg = Theme(0xFF18243A,0xFFFFFFFF);
        public static readonly SolidColorBrush TipFg = Theme(0xFFF1F5F9,0xFF17243A);
        public static readonly SolidColorBrush TipBorder = Theme(0xFF33425D,0xFFC9D8EC);

        public const double ShadowPad = 18;      // 弹出面板四周留给投影的透明边

        public static Brush B(byte r, byte g, byte b) { return BA(0xFF, r, g, b); }

        public static Brush BA(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        public static Brush Solid(Color c)
        {
            SolidColorBrush br = new SolidColorBrush(c);
            br.Freeze();
            return br;
        }

        public static TextBlock Label(string text, Brush fg, double size)
        {
            TextBlock t = new TextBlock();
            t.Text = text;
            t.Foreground = fg;
            t.FontSize = size;
            t.FontFamily = UiFont;
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }

        /// <summary>自绘控件里用的单行文字。</summary>
        public static FormattedText Text(string s, Typeface face, double size, Brush brush, double maxWidth)
        {
            // 用“显示”模式排字：小字号在 100% 缩放下更锐利，和面板里其它文字一致
#pragma warning disable 618
            FormattedText ft = new FormattedText(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush,
                                                 null, TextFormattingMode.Display);
#pragma warning restore 618
            ft.MaxLineCount = 1;
            ft.Trimming = TextTrimming.CharacterEllipsis;
            if (maxWidth > 0) ft.MaxTextWidth = Math.Max(8, maxWidth);
            return ft;
        }

        public static ShapePath Icon(string data, Brush stroke)
        {
            ShapePath p = new ShapePath();
            p.Data = Geometry.Parse(data);
            p.Stroke = stroke;
            p.StrokeThickness = 1.3;
            p.StrokeStartLineCap = PenLineCap.Round;
            p.StrokeEndLineCap = PenLineCap.Round;
            p.StrokeLineJoin = PenLineJoin.Round;
            p.Width = 16;
            p.Height = 16;
            p.HorizontalAlignment = HorizontalAlignment.Center;
            p.VerticalAlignment = VerticalAlignment.Center;
            p.IsHitTestVisible = false;
            return p;
        }

        // ---------- 按钮 ----------
        static readonly DependencyProperty ButtonBackgroundProperty=DependencyProperty.RegisterAttached("ButtonBackground",typeof(Brush),typeof(Ui),new PropertyMetadata(Brushes.Transparent));
        static Brush ButtonBackground(Border b){return IsOn(b)?AccentSoft:(Brush)b.GetValue(ButtonBackgroundProperty);}
        static Brush ButtonHoverBackground(Border b){
            SolidColorBrush under=ButtonBackground(b) as SolidColorBrush;
            if(under==null||under.Color.A==0)return Hover;
            Color over=Hover.Color,back=under.Color;
            double overAlpha=over.A/255.0,backAlpha=back.A/255.0*(1-overAlpha),alpha=overAlpha+backAlpha;
            if(alpha<=0)return Hover;
            // Replace the button background with an opaque composite rather than placing
            // the translucent hover brush directly on top of the card. This keeps the
            // saved palette colour visible both while hovered and after the pointer leaves.
            return Solid(Color.FromArgb(
                (byte)Math.Round(alpha*255),
                (byte)Math.Round((over.R*overAlpha+back.R*backAlpha)/alpha),
                (byte)Math.Round((over.G*overAlpha+back.G*backAlpha)/alpha),
                (byte)Math.Round((over.B*overAlpha+back.B*backAlpha)/alpha)));
        }
        public static void SetButtonBackground(Border b,Brush background){b.SetValue(ButtonBackgroundProperty,background);b.Background=b.IsMouseOver?ButtonHoverBackground(b):ButtonBackground(b);}

        public static Border ButtonShell(UIElement child, string tip, Action onClick, Action onLongPress=null)
        {
            Border b = new Border();
            b.Background = Brushes.Transparent;
            b.CornerRadius = new CornerRadius(6);
            b.Margin = new Thickness(1);
            b.Cursor = Cursors.Hand;
            b.Tag = false;
            b.Focusable = true;
            bool holding = false, longPressed = false;
            System.Windows.Threading.DispatcherTimer hold = null;
            if (onLongPress != null)
            {
                hold = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                hold.Tick += delegate
                {
                    hold.Stop();
                    if (!holding) return;
                    holding = false;
                    longPressed = true;
                    onLongPress();
                };
            }
            b.GotKeyboardFocus += delegate { b.Background = ButtonHoverBackground(b); };
            b.LostKeyboardFocus += delegate { b.Background = b.IsMouseOver ? ButtonHoverBackground(b) : ButtonBackground(b); };
            b.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key != Key.Space && e.Key != Key.Enter) return;
                e.Handled = true;
                if (onClick != null) onClick();
            };
            b.Child = child;
            if (!string.IsNullOrEmpty(tip)) Tip(b, tip);
            b.MouseEnter += delegate { b.Background = ButtonHoverBackground(b); };
            b.MouseLeave += delegate
            {
                if (holding && hold != null) { hold.Stop(); holding = false; longPressed = false; }
                b.Background = ButtonBackground(b);
            };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                b.Background = Pressed; e.Handled = true;
                if (hold != null) { holding = true; longPressed = false; hold.Stop(); hold.Start(); }
            };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (hold != null) { hold.Stop(); holding = false; }
                b.Background = b.IsMouseOver ? ButtonHoverBackground(b) : ButtonBackground(b);
                if (longPressed) { longPressed = false; return; }
                if (onClick != null) onClick();
            };
            return b;
        }

        /// <summary>文字按钮。</summary>
        public static Border Button(string text, string tip, Action onClick)
        {
            Border b = ButtonShell(Label(text, Fg, 12.5), tip, onClick);
            b.Padding = new Thickness(8, 4, 8, 5);
            return b;
        }

        /// <summary>图标按钮。</summary>
        public static Border IconButton(string icon, string tip, Action onClick)
        {
            Border b = ButtonShell(Icon(icon, Fg), tip, onClick);
            b.Width = 30;
            b.Height = 27;
            return b;
        }

        public static bool IsOn(Border b) { return b.Tag is bool && (bool)b.Tag; }

        /// <summary>把按钮标成“已打开”（对应的面板正开着）。</summary>
        public static void SetOn(Border b, bool on)
        {
            if (b == null) return;
            b.Tag = on;
            b.Background = b.IsMouseOver ? ButtonHoverBackground(b) : ButtonBackground(b);
        }

        public static Border Separator()
        {
            Border b = new Border();
            b.Width = 1;
            b.Height = 14;
            b.Margin = new Thickness(5, 0, 5, 0);
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Background = PanelBorder;
            return b;
        }

        /// <summary>给滚动区域使用跟随主题的细滚动条，避免深色面板出现亮色系统轨道。</summary>
        public static void UseSlimScrollBar(DependencyObject host)
        {
            if(host==null)return;
            ScrollViewer scroll=host as ScrollViewer;
            if(scroll==null){
                int count=VisualTreeHelper.GetChildrenCount(host);
                for(int i=0;i<count&&scroll==null;i++)scroll=FindScrollViewer(VisualTreeHelper.GetChild(host,i));
            }
            if(scroll==null)return;
            scroll.ApplyTemplate();
            ScrollBar bar=scroll.Template.FindName("PART_VerticalScrollBar",scroll) as ScrollBar;
            if(bar==null)return;
            bar.Width=10;bar.MinWidth=10;
            bar.Background=Brushes.Transparent;
            bar.Foreground=FgDim;
            bar.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" "+
                "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" TargetType=\"{x:Type ScrollBar}\">"+
                "<Grid Background=\"Transparent\">"+
                "<Track x:Name=\"PART_Track\" Orientation=\"Vertical\" IsDirectionReversed=\"True\"><Track.Thumb>"+
                "<Thumb MinHeight=\"24\" Foreground=\"{TemplateBinding Foreground}\">"+
                "<Thumb.Template><ControlTemplate TargetType=\"{x:Type Thumb}\">"+
                "<Border x:Name=\"ThumbVisual\" Background=\"{TemplateBinding Foreground}\" CornerRadius=\"3\" Margin=\"3,1,3,1\"/>"+
                "<ControlTemplate.Triggers><Trigger Property=\"IsMouseOver\" Value=\"True\">"+
                "<Setter TargetName=\"ThumbVisual\" Property=\"Opacity\" Value=\"0.72\"/></Trigger>"+
                "<Trigger Property=\"IsDragging\" Value=\"True\"><Setter TargetName=\"ThumbVisual\" Property=\"Opacity\" Value=\"0.55\"/></Trigger>"+
                "</ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb>"+
                "</Track.Thumb></Track></Grid></ControlTemplate>");
        }
        static ScrollViewer FindScrollViewer(DependencyObject root)
        {
            ScrollViewer direct=root as ScrollViewer;if(direct!=null)return direct;
            int count=VisualTreeHelper.GetChildrenCount(root);
            for(int i=0;i<count;i++){
                ScrollViewer found=FindScrollViewer(VisualTreeHelper.GetChild(root,i));if(found!=null)return found;
            }
            return null;
        }

        // ---------- 面板 ----------

        /// <summary>窗口内的悬浮条（顶部工具栏、底部进度条）。</summary>
        public static Border Panel(UIElement child, Thickness padding)
        {
            Border b = new Border();
            b.Background = PanelBg;
            b.BorderBrush = PanelBorder;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(10);
            b.Padding = padding;
            b.Child = child;
            b.SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(b, TextFormattingMode.Display);
            return b;
        }

        /// <summary>
        /// 弹出面板的外壳。最外层四周各留出 ShadowPad 的透明边给投影用，
        /// 里面那一层（Children[0]）是“投影 + 圆角深色面板”，开场动画加在它上面。
        /// 透明边算在最外层的尺寸里，所以摆放面板时要自己把它扣掉（见 MainWindow 的 Place… 几个方法）。
        /// </summary>
        public static Grid PopupShell(UIElement content, Thickness padding,bool shadow=false,bool bare=false)
        {
            Grid body = new Grid();
            body.Margin = shadow?new Thickness(ShadowPad):new Thickness(0);
            if(shadow)body.Children.Add(new SoftShadow());

            Border panel = new Border();
            panel.Background = bare ? Brushes.Transparent : PanelBg;
            // 右键快捷菜单保持无外层底板，但在窗口边缘绘制当前高亮色描边。
            panel.BorderBrush = bare ? Ui.Accent : PanelBorder;
            panel.BorderThickness = new Thickness(1);
            panel.CornerRadius = bare ? new CornerRadius(0) : new CornerRadius(12);
            panel.Padding = bare ? new Thickness(0) : padding;
            panel.Child = content;
            panel.SnapsToDevicePixels = true;
            body.Children.Add(panel);

            Grid outer = new Grid();
            outer.Children.Add(body);
            TextElement.SetFontFamily(outer, UiFont);
            TextOptions.SetTextFormattingMode(outer, TextFormattingMode.Display);
            return outer;
        }

        // ---------- 提示气泡 ----------

        static ControlTemplate tipTemplate;
        static bool tipTemplateTried;

        public static void Tip(FrameworkElement el, string text)
        {
            if (el == null || string.IsNullOrEmpty(text)) return;
            ToolTip t = new ToolTip();
            t.Content = text;
            t.Foreground = TipFg;
            t.Background = TipBg;
            t.BorderBrush = TipBorder;
            t.FontFamily = UiFont;
            t.FontSize = 12;
            t.HasDropShadow = false;
            // MousePoint is the cursor itself. Once the tip has been measured,
            // center it over the cursor with a 20 px gap above the pointer.
            t.Placement = PlacementMode.MousePoint;
            t.HorizontalOffset = 0;
            t.VerticalOffset = 0;
            Action place=delegate{
                if(t.ActualWidth<=0||t.ActualHeight<=0)return;
                t.HorizontalOffset=-Math.Round(t.ActualWidth/2);
                t.VerticalOffset=-Math.Round(t.ActualHeight)-20;
            };
            t.Opened+=delegate{
                place();
                t.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,place);
            };
            t.SizeChanged+=delegate{if(t.IsOpen)place();};
            if (!tipTemplateTried)
            {
                tipTemplateTried = true;
                try
                {
                    tipTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                        "<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"ToolTip\">" +
                        "<Border Background=\"{TemplateBinding Background}\" BorderBrush=\"{TemplateBinding BorderBrush}\" BorderThickness=\"1\" CornerRadius=\"6\" Padding=\"8,4,8,5\" SnapsToDevicePixels=\"True\">" +
                        "<ContentPresenter/></Border></ControlTemplate>");
                }
                catch { tipTemplate = null; }
            }
            if (tipTemplate != null) t.Template = tipTemplate;
            el.ToolTip = t;
            ToolTipService.SetShowOnDisabled(el,true);
            ToolTipService.SetInitialShowDelay(el, 500);
            ToolTipService.SetShowDuration(el, 8000);
        }

        // ---------- 颜色换算 ----------

        public static Color FromHsv(double h, double s, double v)
        {
            h = ((h % 360) + 360) % 360;
            s = Math.Max(0, Math.Min(1, s));
            v = Math.Max(0, Math.Min(1, v));
            double c = v * s;
            double x = c * (1 - Math.Abs((h / 60) % 2 - 1));
            double m = v - c;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }
            return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }

        public static void ToHsv(Color c, out double h, out double s, out double v)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            double d = max - min;
            v = max;
            s = max <= 0 ? 0 : d / max;
            if (d <= 0) h = 0;
            else if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }

        public static Color Mix(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (byte)Math.Round(a.A + (b.A - a.A) * t),
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        /// <summary>表示“透明”的小棋盘格。</summary>
        public static Brush Checker()
        {
            DrawingGroup dg = new DrawingGroup();
            dg.Children.Add(new GeometryDrawing(B(0x3C, 0x3E, 0x44), null, new RectangleGeometry(new Rect(0, 0, 10, 10))));
            GeometryGroup gg = new GeometryGroup();
            gg.Children.Add(new RectangleGeometry(new Rect(0, 0, 5, 5)));
            gg.Children.Add(new RectangleGeometry(new Rect(5, 5, 5, 5)));
            dg.Children.Add(new GeometryDrawing(B(0x2A, 0x2B, 0x30), null, gg));
            DrawingBrush br = new DrawingBrush(dg);
            br.TileMode = TileMode.Tile;
            br.Viewport = new Rect(0, 0, 10, 10);
            br.ViewportUnits = BrushMappingMode.Absolute;
            br.Freeze();
            return br;
        }
    }

    /// <summary>Pickr 风格的饱和度/明度选择区。</summary>
    public class ColorPlane : FrameworkElement
    {
        public double Hue { get; set; }
        public double Saturation { get; private set; }
        public double Value { get; private set; }
        public event Action Changed;

        public ColorPlane()
        {
            Height=180;Cursor=Cursors.Cross;Focusable=false;
        }

        public void SetHsv(double hue,double saturation,double value)
        {
            Hue=((hue%360)+360)%360;Saturation=Math.Max(0,Math.Min(1,saturation));Value=Math.Max(0,Math.Min(1,value));
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight;
            if(w<=0||h<=0)return;
            Color hue=Ui.FromHsv(Hue,1,1);
            var saturation=new LinearGradientBrush(Colors.White,hue,0){StartPoint=new Point(0,0.5),EndPoint=new Point(1,0.5)};
            dc.DrawRoundedRectangle(saturation,null,new Rect(0,0,w,h),7,7);
            var value=new LinearGradientBrush(Color.FromArgb(0,0,0,0),Colors.Black,90){StartPoint=new Point(0.5,0),EndPoint=new Point(0.5,1)};
            dc.DrawRoundedRectangle(value,null,new Rect(0,0,w,h),7,7);
            Point at=new Point(Saturation*w,(1-Value)*h);
            dc.DrawEllipse(null,new Pen(Brushes.Black,4),at,5.5,5.5);
            dc.DrawEllipse(null,new Pen(Brushes.White,2),at,5.5,5.5);
        }

        void Update(Point at)
        {
            if(ActualWidth<=0||ActualHeight<=0)return;
            Saturation=Math.Max(0,Math.Min(1,at.X/ActualWidth));
            Value=1-Math.Max(0,Math.Min(1,at.Y/ActualHeight));
            InvalidateVisual();
            Action changed=Changed;if(changed!=null)changed();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);CaptureMouse();Update(e.GetPosition(this));e.Handled=true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);if(IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed)Update(e.GetPosition(this));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);if(IsMouseCaptured){Update(e.GetPosition(this));ReleaseMouseCapture();}e.Handled=true;
        }
    }

    /// <summary>Pickr 风格的色相条。</summary>
    public class HueBar : FrameworkElement
    {
        double hue;
        public double Hue
        {
            get{return hue;}
            set{hue=((value%360)+360)%360;InvalidateVisual();}
        }
        public event Action Changed;

        public HueBar()
        {
            Height=22;Cursor=Cursors.Hand;Focusable=false;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight;if(w<=0||h<=0)return;
            var gradient=new LinearGradientBrush{StartPoint=new Point(0,0.5),EndPoint=new Point(1,0.5)};
            gradient.GradientStops.Add(new GradientStop(Ui.FromHsv(0,1,1),0));
            gradient.GradientStops.Add(new GradientStop(Ui.FromHsv(60,1,1),1.0/6));
            gradient.GradientStops.Add(new GradientStop(Ui.FromHsv(120,1,1),2.0/6));
            gradient.GradientStops.Add(new GradientStop(Ui.FromHsv(180,1,1),3.0/6));
            gradient.GradientStops.Add(new GradientStop(Ui.FromHsv(240,1,1),4.0/6));
            gradient.GradientStops.Add(new GradientStop(Ui.FromHsv(300,1,1),5.0/6));
            gradient.GradientStops.Add(new GradientStop(Ui.FromHsv(360,1,1),1));
            dc.DrawRoundedRectangle(gradient,null,new Rect(0,0,w,h),7,7);
            double x=Math.Max(7,Math.Min(w-7,hue/360.0*w));
            dc.DrawEllipse(null,new Pen(Brushes.Black,4),new Point(x,h/2),5.5,5.5);
            dc.DrawEllipse(null,new Pen(Brushes.White,2),new Point(x,h/2),5.5,5.5);
        }

        void Update(Point at)
        {
            if(ActualWidth<=0)return;
            Hue=Math.Max(0,Math.Min(359.999,at.X/ActualWidth*360));
            Action changed=Changed;if(changed!=null)changed();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);CaptureMouse();Update(e.GetPosition(this));e.Handled=true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);if(IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed)Update(e.GetPosition(this));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);if(IsMouseCaptured){Update(e.GetPosition(this));ReleaseMouseCapture();}e.Handled=true;
        }
    }

    /// <summary>面板四周的柔和投影。自己画一圈圈渐淡的圆角矩形，不用着色器特效，面板内容变化时不会重算。</summary>
    public class SoftShadow : FrameworkElement
    {
        public double Radius = 12;
        const int Layers = 14;
        static readonly Brush Layer = Ui.BA(0x0B, 0, 0, 0);

        public SoftShadow() { IsHitTestVisible = false; }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 1 || h < 1) return;
            for (int i = Layers; i >= 1; i--)
            {
                double y = 2 + i * 0.22;          // 越靠外越往下偏，像光从上方来
                dc.DrawRoundedRectangle(Layer, null, new Rect(-i, -i + y, w + i * 2, h + i * 2), Radius + i, Radius + i);
            }
        }
    }

    /// <summary>细条滑块（自绘）。</summary>
    public class MiniSlider : FrameworkElement
    {
        public double Minimum = 0, Maximum = 1;
        public double Step = 0;
        public double WheelStep = 1;
        double value = 0;
        public event EventHandler ValueChanged;      // 只在用户拖动时触发
        public event EventHandler DragCompleted;

        static readonly Brush ThumbBrush = Ui.B(0xFF, 0xFF, 0xFF);
        static readonly Pen ThumbPen = MakePen(Color.FromArgb(0x40, 0, 0, 0), 1);

        public MiniSlider()
        {
            Height = 24;
            MinWidth = 40;
            Cursor = Cursors.Hand;
            Focusable = false;
            MouseEnter += delegate { InvalidateVisual(); };
            MouseLeave += delegate { InvalidateVisual(); };
            MouseWheel += delegate(object sender,MouseWheelEventArgs e){
                double currentValue=double.IsNaN(value)||double.IsInfinity(value)?Minimum:value;
                double next=Math.Max(Minimum,Math.Min(Maximum,currentValue+Math.Sign(e.Delta)*WheelStep));
                if(next!=value){
                    value=next;InvalidateVisual();
                    EventHandler changed=ValueChanged;if(changed!=null)changed(this,EventArgs.Empty);
                }
                e.Handled=true;
            };
        }

        static Pen MakePen(Color c, double t) { Pen p = new Pen(new SolidColorBrush(c), t); p.Freeze(); return p; }

        public double Value
        {
            get { return value; }
            set
            {
                double v = Math.Max(Minimum, Math.Min(Maximum, value));
                if (double.IsNaN(v)) v = Minimum;
                if (v == this.value) return;
                this.value = v;
                InvalidateVisual();
            }
        }

        public bool IsDragging { get { return IsMouseCaptured; } }

        const double R = 6.5;

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            if (w < R * 2 + 2) return;
            double cy = Math.Round(h / 2);
            double span = w - R * 2;
            double t = Maximum > Minimum ? (value - Minimum) / (Maximum - Minimum) : 0;
            double x = R + span * t;
            dc.DrawRoundedRectangle(Ui.Track, null, new Rect(R - 2, cy - 2, span + 4, 4), 2, 2);
            if (x > R) dc.DrawRoundedRectangle(Ui.Accent, null, new Rect(R - 2, cy - 2, x - R + 2, 4), 2, 2);
            if (IsMouseOver || IsMouseCaptured) dc.DrawEllipse(Ui.AccentSoft, null, new Point(x, cy), R + 4, R + 4);
            dc.DrawEllipse(ThumbBrush, ThumbPen, new Point(x, cy), R, R);
        }

        void SetFromMouse(MouseEventArgs e)
        {
            double span = ActualWidth - R * 2;
            if (span <= 0) return;
            double t = (e.GetPosition(this).X - R) / span;
            t = Math.Max(0, Math.Min(1, t));
            double v = Minimum + (Maximum - Minimum) * t;
            if (Step > 0) v = Minimum + Math.Round((v - Minimum) / Step) * Step;
            if (v == value) return;
            value = v;
            InvalidateVisual();
            EventHandler h = ValueChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            CaptureMouse();
            SetFromMouse(e);
            InvalidateVisual();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (IsMouseCaptured) SetFromMouse(e);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (IsMouseCaptured)
            {
                ReleaseMouseCapture();
                InvalidateVisual();
                EventHandler h = DragCompleted;
                if (h != null) h(this, EventArgs.Empty);
            }
            e.Handled = true;
        }
    }

    /// <summary>开关（药丸形，带滑动动画）。</summary>
    public class ToggleSwitch : FrameworkElement
    {
        public static readonly DependencyProperty KnobProperty = DependencyProperty.Register(
            "Knob", typeof(double), typeof(ToggleSwitch),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        bool on;
        public event EventHandler Toggled;           // 只在用户点击时触发

        static readonly Brush KnobBrush = Ui.B(0xFF, 0xFF, 0xFF);

        public ToggleSwitch()
        {
            Width = 38;
            Height = 22;
            Cursor = Cursors.Hand;
            Focusable = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if(e.Key != Key.Space) return;
                e.Handled = true;
                IsOn = !IsOn;
                if(Toggled != null) Toggled(this, EventArgs.Empty);
            };
            VerticalAlignment = VerticalAlignment.Center;
        }

        public bool IsOn
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                if(IsLoaded)Slide();
                else{
                    BeginAnimation(KnobProperty,null);
                    SetValue(KnobProperty,on?1.0:0.0);
                }
            }
        }

        void Slide()
        {
            DoubleAnimation a = new DoubleAnimation(on ? 1.0 : 0.0, TimeSpan.FromMilliseconds(130));
            a.EasingFunction = new QuadraticEase();
            BeginAnimation(KnobProperty, a);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            double k = (double)GetValue(KnobProperty);
            double r = h / 2;
            dc.DrawRoundedRectangle(Ui.Off, null, new Rect(0, 0, w, h), r, r);
            dc.PushOpacity(k);
            dc.DrawRoundedRectangle(Ui.Accent, null, new Rect(0, 0, w, h), r, r);
            dc.Pop();
            double x = r + (w - h) * k;
            dc.DrawEllipse(KnobBrush, null, new Point(x, r), r - 3, r - 3);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            e.Handled = true;
            on = !on;
            Slide();
            EventHandler h = Toggled;
            if (h != null) h(this, EventArgs.Empty);
        }
    }

    /// <summary>分段选择（几选一）。</summary>
    public class Segmented : Border
    {
        readonly List<Border> items = new List<Border>();
        readonly UniformGrid grid;
        int selected = -1;
        public event Action<int> Changed;            // 只在用户点击时触发

        static readonly Brush Well = Ui.Well;
        static readonly Brush Pill = Ui.Pill;

        public Segmented(bool large, params string[] labels)
        {
            Focusable = true;
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if(e.Key != Key.Left && e.Key != Key.Right) return;
                e.Handled = true;
                Selected = (Selected + items.Count + (e.Key == Key.Left ? -1 : 1)) % items.Count;
                if(Changed != null) Changed(Selected);
            };
            Background = Ui.NavBg;
            CornerRadius = new CornerRadius(8);
            Padding = new Thickness(2);
            grid = new UniformGrid { Rows = 1 };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                Border b = new Border();
                b.CornerRadius = new CornerRadius(6);
                b.Background = Brushes.Transparent;
                b.Padding = large ? new Thickness(10, 5, 10, 6) : new Thickness(9, 3, 9, 4);
                b.Cursor = Cursors.Hand;
                TextBlock t = Ui.Label(labels[i], Ui.FgDim, large ? 13 : 12);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                b.Child = t;
                b.MouseEnter += delegate { if (index != selected) t.Foreground = UseNavigationText&&Ui.Custom ? Ui.NavText : Ui.Fg; };
                b.MouseLeave += delegate { if (index != selected) t.Foreground = UseNavigationText&&Ui.Custom ? Ui.NavText : Ui.FgDim; };
                b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
                b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    if (index == selected) return;
                    Selected = index;
                    Action<int> h = Changed;
                    if (h != null) h(index);
                };
                items.Add(b);
                grid.Children.Add(b);
            }
            Child = grid;
        }

        public bool UseNavigationText { get; set; }
        public void SetColumns(int columns)
        {
            if(columns<=0)return;
            grid.Columns=columns;
            grid.Rows=Math.Max(1,(items.Count+columns-1)/columns);
        }

        public int Selected
        {
            get { return selected; }
            set
            {
                selected = value;
                for (int i = 0; i < items.Count; i++)
                {
                    bool on = i == selected;
                    items[i].Background = on ? Ui.NavSelected : Brushes.Transparent;
                    TextBlock t = items[i].Child as TextBlock;
                    if (t != null)
                    {
                        t.Foreground = UseNavigationText&&Ui.Custom ? Ui.NavText : (on ? Ui.Fg : (items[i].IsMouseOver ? Ui.Fg : Ui.FgDim));
                        t.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
                    }
                }
            }
        }
    }

    /// <summary>主题一致的紧凑下拉选择框，选项在弹出层中纵向排列。</summary>
    public class Dropdown : Border
    {
        readonly string[] items;
        readonly TextBlock valueLabel;
        readonly Popup popup;
        readonly Border menu;
        readonly List<Border> rows=new List<Border>();
        readonly System.Windows.Threading.DispatcherTimer hold;
        int selected;
        bool holding,longPressed;

        public string[] Items { get { return (string[])items.Clone(); } }
        public int Selected
        {
            get { return selected; }
            set { selected=Math.Max(0,Math.Min(items.Length-1,value));Refresh(); }
        }
        public event Action<int> Changed;
        public Action LongPress;

        public Dropdown(string[] options,int index)
        {
            items=(string[])(options??new string[0]).Clone();
            Focusable=true;Height=29;CornerRadius=new CornerRadius(6);Cursor=Cursors.Hand;
            Background=Ui.Input;BorderBrush=Ui.Line;BorderThickness=new Thickness(1);
            var content=new DockPanel{Margin=new Thickness(10,0,7,0)};
            var arrow=Ui.Icon(Icons.Down,Ui.FgDim);
            DockPanel.SetDock(arrow,System.Windows.Controls.Dock.Right);
            content.Children.Add(arrow);
            valueLabel=Ui.Label("",Ui.Fg,12.5);
            valueLabel.TextTrimming=TextTrimming.CharacterEllipsis;
            content.Children.Add(valueLabel);
            Child=content;

            var list=new StackPanel();
            for(int i=0;i<items.Length;i++)
            {
                int itemIndex=i;
                var text=Ui.Label(items[i],Ui.Fg,12.5);
                var row=new Border{Child=text,CornerRadius=new CornerRadius(5),Padding=new Thickness(9,5,9,6),Cursor=Cursors.Hand,Background=Brushes.Transparent};
                row.MouseEnter+=delegate{if(itemIndex!=selected)row.Background=Ui.Hover;};
                row.MouseLeave+=delegate{row.Background=itemIndex==selected?Ui.AccentSoft:Brushes.Transparent;};
                row.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){e.Handled=true;};
                row.MouseLeftButtonUp+=delegate(object s,MouseButtonEventArgs e){e.Handled=true;Choose(itemIndex);};
                rows.Add(row);list.Children.Add(row);
            }
            menu=new Border{Background=Ui.PanelBg,BorderBrush=Ui.PanelBorder,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(4),Child=list};
            popup=new Popup{PlacementTarget=this,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,Child=menu};
            popup.Closed+=delegate{Background=Ui.Input;};
            MouseEnter+=delegate{Background=Ui.Hover;};
            MouseLeave+=delegate{holding=false;hold.Stop();Background=popup.IsOpen?Ui.AccentSoft:Ui.Input;};
            hold=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};
            hold.Tick+=delegate{
                hold.Stop();if(!holding||LongPress==null)return;
                holding=false;longPressed=true;popup.IsOpen=false;LongPress();
            };
            MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
                e.Handled=true;holding=true;longPressed=false;
                if(LongPress!=null){hold.Stop();hold.Start();}
            };
            MouseLeftButtonUp+=delegate(object s,MouseButtonEventArgs e){
                e.Handled=true;holding=false;hold.Stop();
                if(longPressed){longPressed=false;return;}
                Open();
            };
            KeyDown+=delegate(object s,KeyEventArgs e){
                if(e.Key==Key.Escape){popup.IsOpen=false;e.Handled=true;return;}
                if(e.Key==Key.Space||e.Key==Key.Enter||e.Key==Key.Down&&!popup.IsOpen){Open();e.Handled=true;}
            };
            Selected=index;
        }

        void Open()
        {
            if(items.Length==0)return;
            menu.Width=Math.Max(120,ActualWidth);
            popup.IsOpen=true;Background=Ui.AccentSoft;Focus();
        }

        void Choose(int index)
        {
            if(index<0||index>=items.Length)return;
            bool changed=index!=selected;Selected=index;popup.IsOpen=false;
            Action<int> handler=Changed;if(changed&&handler!=null)handler(index);
        }

        void Refresh()
        {
            if(items.Length==0){valueLabel.Text="";return;}
            valueLabel.Text=items[selected];
            for(int i=0;i<rows.Count;i++)rows[i].Background=i==selected?Ui.AccentSoft:Brushes.Transparent;
        }
    }

    /// <summary>圆角矩形色块。选中时外面多一圈同轮廓高亮。</summary>
    public class Swatch : Grid
    {
        readonly Border ring, dot;
        readonly ShapePath plus;
        bool selected;
        public Color Color;
        public string Hex = "";

        static readonly Brush RingHover = Ui.FgDim;
        static readonly Brush DotEdge = Ui.Edge;

        /// <param name="custom">true = “自定义颜色”色块：没选颜色时显示一个加号。</param>
        public Swatch(Color c, bool custom, Action<Swatch> onClick)
        {
            Focusable = custom;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if(e.Key != Key.Space && e.Key != Key.Enter) return;
                e.Handled = true;
                if(onClick != null) onClick(this);
            };
            Width = 28;
            Height = 22;
            Margin = new Thickness(1, 0, 1, 0);
            Cursor = Cursors.Hand;
            Background = Brushes.Transparent;

            ring = new Border();
            ring.CornerRadius = new CornerRadius(7);
            ring.BorderThickness = new Thickness(1.5);
            ring.BorderBrush = Brushes.Transparent;
            Children.Add(ring);

            dot = new Border();
            dot.Width = 22;
            dot.Height = 16;
            dot.CornerRadius = new CornerRadius(5);
            dot.BorderThickness = new Thickness(1);
            dot.BorderBrush = DotEdge;
            Children.Add(dot);

            if (custom)
            {
                plus = Ui.Icon(Icons.Plus, Ui.FgDim);
                Children.Add(plus);
                dot.Background = Brushes.Transparent;
            }
            else
            {
                SetColor(c);
            }

            MouseEnter += delegate { if (!selected) ring.BorderBrush = RingHover; };
            MouseLeave += delegate { if (!selected) ring.BorderBrush = Brushes.Transparent; };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (onClick != null) onClick(this);
            };
        }

        public void SetColor(Color c)
        {
            Color = c;
            Hex = c.ToString().Remove(1, 2);
            dot.Background = Ui.Solid(c);
            if (plus != null) plus.Visibility = Visibility.Collapsed;
        }

        /// <summary>“自定义”色块恢复成加号。</summary>
        public void ClearColor()
        {
            Hex = "";
            dot.Background = Brushes.Transparent;
            if (plus != null) plus.Visibility = Visibility.Visible;
        }

        public void SetSelected(bool on)
        {
            selected = on;
            ring.BorderBrush = on ? Ui.Accent : (IsMouseOver ? RingHover : Brushes.Transparent);
        }
    }

    public class KeyCap : Border
    {
        readonly TextBlock label;
        string text = "";
        bool capturing;

        static readonly Brush CapBg = Ui.Input;
        static readonly Brush CapBgHover = Ui.Hover;
        static readonly Brush CapEdge = Ui.Line;

        public KeyCap(Action onClick)
        {
            MinWidth = 46;
            Height = 25;
            CornerRadius = new CornerRadius(6);
            Background = CapBg;
            BorderBrush = CapEdge;
            BorderThickness = new Thickness(1, 1, 1, 2);
            Padding = new Thickness(8, 0, 8, 0);
            Cursor = Cursors.Hand;
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.Center;
            Ui.Tip(this, "点一下，再按想用的键（可带 Ctrl / Alt / Shift）。Backspace、Delete 清除，Esc 取消");

            label = Ui.Label("", Ui.Fg, 12);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            Child = label;

            MouseEnter += delegate { if (!capturing) Background = CapBgHover; };
            MouseLeave += delegate { if (!capturing) Background = CapBg; };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (onClick != null) onClick();
            };
        }

        public void SetText(string t)
        {
            text = t ?? "";
            if (!capturing) label.Text = text;
        }

        public void SetCapturing(bool on)
        {
            capturing = on;
            label.Text = on ? "请按键…" : text;
            label.Foreground = on ? Ui.Accent : Ui.Fg;
            BorderBrush = on ? Ui.Accent : CapEdge;
            Background = on ? Ui.AccentSoft : (IsMouseOver ? CapBgHover : CapBg);
        }
    }
}
