using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Collections.Generic;
using System.Xml.Linq;
using ReaderStyle;
using Forms = System.Windows.Forms;

partial class Strip
{
    void ShowTrayMenu()
    {
        var actions=new List<KeyValuePair<string,Action>>();
        Action<string,string,Action> add=delegate(string label,string key,Action action){
            if((bool)typeof(Preferences).GetProperty(key).GetValue(opt,null))actions.Add(new KeyValuePair<string,Action>(label,action));
        };
        add("打开文件","托盘菜单打开文件",Choose);
        add("我的书架","托盘菜单我的书架",delegate{Recent();});
        add("章节目录","托盘菜单章节目录",Chapters);
        if(book!=null)add("添加书签","托盘菜单添加书签",AddBookmark);
        add("书签管理","托盘菜单书签管理",Manage);
        add("跳转与查找","托盘菜单跳转查找",OpenJumpFind);
        add("翻到下一页","托盘菜单翻到下一页",MoveDown);
        add("自动翻页","托盘菜单自动翻页",delegate{if(timer.Enabled)Stop();else Play();});
        add("上一步","托盘菜单上一步",delegate{Turn(-1);});
        add("下一步","托盘菜单下一步",delegate{Turn(1);});
        add("上一章","托盘菜单上一章",PreviousChapter);
        add("下一章","托盘菜单下一章",NextChapter);
        add("显示窗口","托盘菜单显示窗口",RestoreReader);
        add("隐藏窗口","托盘菜单隐藏窗口",HideReader);
        add("隐藏/显示","托盘菜单隐藏显示",Toggle);
        add(TopMost?"取消置顶":"窗口置顶","托盘菜单窗口置顶",delegate{TopMost=!TopMost;Save();});
        add(pass?"关闭穿透":"窗口穿透","托盘菜单窗口穿透",Pass);
        add(attachTarget==null?"窗口依附":"取消依附","托盘菜单窗口依附",delegate{if(attachTarget==null)PickAttachment();else DetachAttach();});
        add(reading?"停止朗读":"有声朗读","托盘菜单有声朗读",delegate{if(reading)Stop();else Talk();});
        add("打开设置","托盘菜单打开设置",Settings);
        add("边线提示","托盘菜单边线提示",ShowBorderCue);
        add("退出","托盘菜单退出",Close);
        if(actions.Count==0)return;
        ShowReaderMenu(actions,true);
    }
    void ShowMainMenu()
    {
        var actions=new List<KeyValuePair<string,Action>>
        {
            new KeyValuePair<string,Action>("隐藏",HideReader),
            new KeyValuePair<string,Action>("设置",RequestSettings),
            new KeyValuePair<string,Action>("退出",Close)
        };
        ShowReaderMenu(actions,true);
    }
    void ShowReaderMenu(List<KeyValuePair<string,Action>> actions,bool bare=false)
    {
        double widest=0;
        foreach(var entry in actions)
        {
            var measure=Ui.Label(entry.Key,Ui.Fg,12.5);
            measure.Measure(new Size(1000,40));
            widest=Math.Max(widest,measure.DesiredSize.Width);
        }
        double scale;
        using(var g=CreateGraphics())scale=g.DpiX/96.0;
        var work=System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Control.MousePosition).WorkingArea;
        double panelWidth=Math.Min(widest+10,work.Width/scale-48);
        var panel=new ReaderPanel(this,"",panelWidth,false,bare);
        panel.Tag=String.Join(",",actions.Select(x=>x.Key));
        bool closing=false;
        Action closeMenu=delegate{
            if(closing)return;
            closing=true;Mouse.Capture(null);
            if(panel.IsVisible)panel.Close();
        };
        panel.Closing+=delegate{closing=true;Mouse.Capture(null);};
        var tiles=new UniformGrid{Columns=1};
        foreach(var entry in actions)
        {
            Action invoke=entry.Value;
            var label=Ui.Label(entry.Key,Ui.Fg,12.5);
            var button=Ui.ButtonShell(label,null,delegate{closeMenu();invoke();});
            label.HorizontalAlignment=HorizontalAlignment.Center;label.TextAlignment=TextAlignment.Center;
            button.Height=29;button.Margin=new Thickness(0);button.Padding=new Thickness(0);
            tiles.Children.Add(button);
        }
        panel.Header.Visibility=Visibility.Collapsed;
        var card=ReaderPanel.Card(tiles);
        card.Padding=new Thickness(0);card.Width=panelWidth;
        card.BorderBrush=Ui.Accent;card.BorderThickness=new Thickness(1);
        panel.Body.Children.Add(card);
        if(bare){
            panel.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e){
                Point at=e.GetPosition(panel);
                if(at.X>=0&&at.Y>=0&&at.X<panel.ActualWidth&&at.Y<panel.ActualHeight)return;
                e.Handled=true;closeMenu();
            };
            panel.Deactivated+=delegate{panel.Dispatcher.BeginInvoke(new Action(delegate{if(!closing)closeMenu();}));};
        }
        panel.Loaded+=delegate{
            if(bare)Mouse.Capture(panel,CaptureMode.SubTree);
            double popupScale;
            using(var g=CreateGraphics())popupScale=g.DpiX/96.0;
            var area=System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Control.MousePosition).WorkingArea;
            var mouse=System.Windows.Forms.Control.MousePosition;
            double x=mouse.X/popupScale-panel.ActualWidth/2;
            double y=mouse.Y/popupScale-panel.ActualHeight-6;
            if(y<area.Top/popupScale)y=mouse.Y/popupScale+6;
            panel.Left=Math.Max(area.Left/popupScale,Math.Min(x,area.Right/popupScale-panel.ActualWidth));
            panel.Top=Math.Max(area.Top/popupScale,Math.Min(y,area.Bottom/popupScale-panel.ActualHeight));
        };
        panel.ShowDialog();
    }

    // Commands are dispatched after the modal settings window releases its owner.
    // A picker is populated only when opened, even for very large reading histories.
    void PickItem(string title,string[] names,Action<int> choose,string empty,int selected=-1)
    {
        var dialog=new ReaderPanel(this,title,420);
        if(names.Length==0)
        {
            dialog.Body.Children.Add(ReaderPanel.Card(ReaderPanel.Note(empty),new Border{Height=8}));
            dialog.ActionButton("确定",dialog.Close,true);
        }
        else
        {
            var list=ReaderPanel.List();
            list.ItemsSource=names;
            list.SelectedIndex=selected;
            dialog.Body.Children.Add(list);
            Action ok=delegate{if(list.SelectedIndex>=0)dialog.DialogResult=true;};
            list.MouseDoubleClick+=delegate{ok();};
            dialog.ActionButton("取消",dialog.Close);
            dialog.ActionButton("选择",ok,true);
            dialog.Loaded+=delegate{list.Focus();if(selected>=0)list.ScrollIntoView(list.SelectedItem);};
            if(dialog.ShowDialog()==true)choose(list.SelectedIndex);
            return;
        }
        dialog.ShowDialog();
    }

    void Recent()
    {
        MyBookshelf();
    }

    void MyBookshelf()
    {
        var dialog=new ReaderPanel(this,"我的书架",440);
        var tabs=new Segmented(false,"书架","最近"){Selected=0,UseNavigationText=true,Margin=new Thickness(0,0,0,8)};
        System.Windows.Automation.AutomationProperties.SetName(tabs,"BookshelfTabs");
        var status=Ui.Label("",Ui.FgDim,11.5);
        status.Margin=new Thickness(4,1,4,5);status.TextTrimming=TextTrimming.CharacterEllipsis;
        var list=ReaderPanel.List(true);
        list.SelectionMode=SelectionMode.Extended;
        System.Windows.Automation.AutomationProperties.SetName(list,"BookshelfList");
        var entries=new List<XElement>();
        int openIndex=-1;
        Popup shelfMenu=null;
        Action refresh=null;
        Action deleteSelection=null;
        Action<int> openAt=delegate(int index){
            if(index<0||index>=entries.Count||index>=list.Items.Count)return;
            openIndex=index;dialog.DialogResult=true;
        };
        Action open=delegate{if(list.SelectedIndex>=0)openAt(list.SelectedIndex);};
        list.MouseDoubleClick+=delegate(object sender,MouseButtonEventArgs e){
            var container=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) as ListBoxItem;
            if(container!=null)openAt(list.ItemContainerGenerator.IndexFromContainer(container));
        };
        Action chooseFiles=delegate{
            using(var picker=new Forms.OpenFileDialog{
                Title="选择要加入书架的文件",
                Filter="支持的书籍与文档|*.txt;*.epub;*.docx;*.pdf;*.md;*.log;*.mobi",
                Multiselect=true
            })
            {
                if(picker.ShowDialog(dialog)!=Forms.DialogResult.OK)return;
                int changed=AddBookshelfFiles(picker.FileNames);
                refresh();
                if(changed==0)status.Text="所选文件均已在书架中。";
            }
        };
        var addButton=Ui.Button("选择文件添加","从电脑中选择一个或多个文件加入书架",chooseFiles);
        addButton.Padding=new Thickness(14,6,14,7);addButton.Margin=new Thickness(3,0,0,0);
        System.Windows.Automation.AutomationProperties.SetName(addButton,"BookshelfAddFiles");
        var deleteButton=Ui.Button("删除","删除当前列表中选中的书目",delegate{if(deleteSelection!=null)deleteSelection();});
        deleteButton.Padding=new Thickness(14,6,14,7);deleteButton.Margin=new Thickness(3,0,0,0);
        System.Windows.Automation.AutomationProperties.SetName(deleteButton,"BookshelfDelete");
        dialog.FooterContent(deleteButton,true);
        var hint=Ui.Label("Ctrl / Shift 多选，长按可重命名",Ui.FgDim,11.5);
        hint.VerticalAlignment=VerticalAlignment.Center;hint.Margin=new Thickness(10,0,8,0);
        System.Windows.Automation.AutomationProperties.SetName(hint,"BookshelfHint");
        dialog.FooterContent(hint,true);
        dialog.FooterContent(addButton);
        dialog.ActionButton("打开",open,true);
        refresh=delegate{
            if(shelfMenu!=null)shelfMenu.IsOpen=false;
            bool recent=tabs.Selected==1;
            entries.Clear();
            foreach(var entry in dialogEntriesForShelf(recent))entries.Add(entry);
            list.Items.Clear();
            foreach(var entry in entries)list.Items.Add(BookshelfDisplayName(entry));
            list.SelectedIndex=-1;
            addButton.Visibility=recent?Visibility.Collapsed:Visibility.Visible;
            status.Text=recent
                ?"最近打开 · 共 "+entries.Count+" 本 · 在书目上右键可加入书架"
                :"书架 · 共 "+entries.Count+" 本 · 点击“选择文件添加”或从最近中右键加入";
        };
        deleteSelection=delegate{
            var indexes=SelectedListIndexes(list);if(indexes.Count==0)return;
            bool recent=tabs.Selected==1;int removed=0;
            for(int n=indexes.Count-1;n>=0;n--){
                int index=indexes[n];if(index<0||index>=entries.Count)continue;
                if(recent)entries[index].SetAttributeValue("recentHidden","1");
                else entries[index].SetAttributeValue("shelf",null);
                removed++;
            }
            if(removed==0)return;
            Save();refresh();
            status.Text=recent?"已从最近移除 "+removed+" 本。":"已从书架移除 "+removed+" 本。";
        };
        ReaderPanel.EnableLongPress(list,delegate(int index){RenameBookshelfEntry(dialog,list,entries,index);});
        tabs.Changed+=delegate(int index){refresh();};
        list.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e){
            if(e.ChangedButton!=MouseButton.Right||tabs.Selected!=1)return;
            var container=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) as ListBoxItem;
            if(container==null)return;
            int index=list.ItemContainerGenerator.IndexFromContainer(container);
            if(index<0||index>=entries.Count)return;
            e.Handled=true;list.SelectedIndex=index;
            if(shelfMenu!=null)shelfMenu.IsOpen=false;
            XElement entry=entries[index];
            bool already=entry.Attribute("shelf")!=null;
            var menuButton=Ui.Button(already?"已在书架":"加入书架",already?null:"将这本书加入书架",delegate{
                if(shelfMenu!=null)shelfMenu.IsOpen=false;
                if(already)return;
                entry.SetAttributeValue("shelf","1");Save();
                status.Text="已加入书架："+Path.GetFileName((string)entry.Attribute("file")??"");
            });
            menuButton.Width=180;menuButton.Margin=new Thickness(0);
            System.Windows.Automation.AutomationProperties.SetName(menuButton,"BookshelfAddCommand");
            shelfMenu=new Popup{
                PlacementTarget=list,Placement=PlacementMode.MousePoint,
                StaysOpen=true,AllowsTransparency=true,
                Child=Ui.PopupShell(menuButton,new Thickness(4),false)
            };
            shelfMenu.IsOpen=true;
        };
        dialog.PreviewMouseDown+=delegate{if(shelfMenu!=null)shelfMenu.IsOpen=false;};
        dialog.Deactivated+=delegate{if(shelfMenu!=null)shelfMenu.IsOpen=false;};
        dialog.Closed+=delegate{if(shelfMenu!=null)shelfMenu.IsOpen=false;};
        DockPanel.SetDock(tabs,System.Windows.Controls.Dock.Top);
        DockPanel.SetDock(status,System.Windows.Controls.Dock.Top);
        dialog.Body.Children.Add(tabs);dialog.Body.Children.Add(status);dialog.Body.Children.Add(list);
        refresh();
        dialog.Loaded+=delegate{list.Focus();};
        if(dialog.ShowDialog()==true&&openIndex>=0&&openIndex<entries.Count)Open((string)entries[openIndex].Attribute("file"));
    }

    IEnumerable<XElement> dialogEntriesForShelf(bool recent)
    {
        return db.Elements("book").Where(entry=>{
            string file=(string)entry.Attribute("file")??"";
            return !IsWeb(file)&&(recent?entry.Attribute("recentHidden")==null:entry.Attribute("shelf")!=null);
        });
    }

    static string BookshelfDisplayName(XElement entry)
    {
        string title=(string)entry.Attribute("title");
        if(!String.IsNullOrWhiteSpace(title))return title;
        return Path.GetFileName((string)entry.Attribute("file")??"");
    }

    void RenameBookshelfEntry(ReaderPanel owner,ListBox list,List<XElement> entries,int index)
    {
        if(index<0||index>=entries.Count||index>=list.Items.Count)return;
        string old=BookshelfDisplayName(entries[index]);
        string name=PromptInput("输入书目显示名称","重命名文件",old,true,delegate(string text){
            string value=(text??"").Trim();
            if(value.Length==0)return "请输入书目名称。";
            if(value.Length>80)return "书目名称不能超过 80 个字符。";
            return null;
        },owner);
        name=(name??"").Trim();if(name.Length==0)return;
        entries[index].SetAttributeValue("title",name);list.Items[index]=name;Save();
    }

    int AddBookshelfFiles(IEnumerable<string> files)
    {
        if(files==null)return 0;
        int changed=0;bool dirty=false;
        foreach(string raw in files){
            if(String.IsNullOrWhiteSpace(raw))continue;
            string file;
            try{file=Path.GetFullPath(raw);}catch{continue;}
            XElement entry=db.Elements("book").FirstOrDefault(item=>String.Equals((string)item.Attribute("file"),file,StringComparison.OrdinalIgnoreCase));
            if(entry==null){entry=new XElement("book",new XAttribute("file",file),new XAttribute("recentHidden","1"));db.AddFirst(entry);dirty=true;}
            if(entry.Attribute("shelf")==null){entry.SetAttributeValue("shelf","1");changed++;dirty=true;}
        }
        if(dirty)Save();
        return changed;
    }

    void PickAttachment()
    {
        var windows=AttachWindows();
        var names=windows.Select(x=>x.ToString()).ToArray();
        int current=attachTarget==null?-1:windows.FindIndex(x=>x.Handle==attachTarget.Handle);
        PickItem("窗口依附",names,i=>ChooseAttachTarget(windows[i]),"未找到可依附的窗口。",current);
    }

    void OpenJumpFind()
    {
        var dialog=new ReaderPanel(this,"跳转与查找",330);
        var status=Ui.Label("",Ui.FgDim,12);status.Margin=new Thickness(2,2,2,8);
        Action refresh=delegate{string word=String.IsNullOrEmpty(highlight)?"无":highlight;status.Text="当前查找词："+word;};
        Action find=delegate{Find();refresh();};
        Action previous=delegate{RepeatFind(true);refresh();};
        Action next=delegate{RepeatFind(false);refresh();};
        Action clear=delegate{highlight="";Repaint();refresh();};
        var buttons=new StackPanel();
        var items=new[]{
            new KeyValuePair<string,Action>("查找关键词",find),
            new KeyValuePair<string,Action>("上一处",previous),
            new KeyValuePair<string,Action>("下一处",next),
            new KeyValuePair<string,Action>("清除高亮",clear)
        };
        foreach(var item in items)
        {
            var button=Ui.Button(item.Key,null,item.Value);
            button.Height=34;button.Padding=new Thickness(12,4,12,4);button.HorizontalAlignment=HorizontalAlignment.Stretch;
            buttons.Children.Add(new Border{Background=Ui.Input,CornerRadius=new CornerRadius(6),Margin=new Thickness(0,3,0,3),Child=button});
        }
        refresh();
        dialog.Body.Children.Add(ReaderPanel.Card(status,buttons,new Border{Height=4}));
        dialog.ActionButton("关闭",dialog.Close,true);
        ShowSettingsWindow(dialog);
    }

    sealed partial class SettingsView
    {
        public readonly Dictionary<string,Action> Actions=new Dictionary<string,Action>();

        static UniformGrid Tiles(int columns,params UIElement[] items)
        {
            var tiles=new UniformGrid{Columns=columns};
            foreach(var item in items)tiles.Children.Add(item);
            return tiles;
        }
        Border RunButton(string commandId,string name,Action command,string icon=null,bool enabled=true,bool keycapStyle=false,bool bindShortcut=true)
        {
            var content=new DockPanel();
            if(icon!=null&&!keycapStyle)
            {
                var image=Ui.Icon(icon,Ui.Accent);
                image.Margin=new Thickness(0,0,8,0);
                content.Children.Add(image);
            }
            TextBlock key=null;KeyCap keycap=null;
            if(bindShortcut&&keycapStyle)
            {
                keycap=new KeyCap(null){Focusable=false,IsHitTestVisible=false,Margin=new Thickness(0,0,10,0)};
                DockPanel.SetDock(keycap,System.Windows.Controls.Dock.Right);content.Children.Add(keycap);shortcutCaps[commandId]=keycap;
            }
            else if(bindShortcut)
            {
                key=Ui.Label("未设置",Ui.Fg,11.5);
                var keyBox=new Border{Background=Ui.Input,BorderBrush=Ui.Line,BorderThickness=new Thickness(1,1,1,2),CornerRadius=new CornerRadius(6),Padding=new Thickness(6,1,6,2),Child=key,VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(keyBox,System.Windows.Controls.Dock.Right);
                content.Children.Add(keyBox);
                shortcutHints[commandId]=key;
            }
            content.Children.Add(Ui.Label(name,keycapStyle?Ui.FgDim:Ui.Fg,12.5));
            Action run=delegate{
                if(!enabled||!Dialog.IsVisible)return;
                int page=Tabs.Selected;double offset=Dialog.Scroll.VerticalOffset;
                reader.opt=Draft;command();Draft=reader.opt;
                if(commandId=="talk-toggle"||commandId=="play-toggle")PlaybackChanged=true;
                if(!Dialog.IsVisible||reader.IsDisposed)return;
                Refresh();Build();SelectPage(page);Dialog.UpdateLayout();Dialog.Scroll.ScrollToVerticalOffset(offset);
            };
            Actions.Add(name,run);
            Border button=null;
            Action capture=null;
            if(bindShortcut)capture=delegate{BeginShortcutCapture(button,commandId,name,key,keycap);};
            button=Ui.ButtonShell(content,null,run,capture);
            button.Height=keycapStyle?35:33;
            button.Padding=keycapStyle?new Thickness(0):new Thickness(9,0,9,0);
            if(keycapStyle)button.Margin=new Thickness(0);
            button.IsEnabled=enabled;
            if(!enabled)button.Opacity=0.45;
            Ui.Tip(button,enabled?(bindShortcut?"点击执行；长按设置快捷键":"点击执行"):"当前不可用");
            System.Windows.Automation.AutomationProperties.SetName(button,name);
            return button;
        }
        void RefreshShortcutHints()
        {
            foreach(var item in shortcutHints)
            {
                string text=reader.ShortcutText(Draft,item.Key);
                TextBlock label=item.Value;
                label.Text=text.Length==0?"未设置":text;
                label.Foreground=Ui.Fg;
                FrameworkElement box=label.Parent as FrameworkElement;
                if(box!=null)box.Visibility=Visibility.Visible;
                if(box!=null&&box.Parent is FrameworkElement&&((FrameworkElement)box.Parent).Parent is Border)
                    Ui.Tip((Border)((FrameworkElement)box.Parent).Parent,text.Length==0?"点击执行；长按设置快捷键（当前未设置）":"点击执行；长按修改快捷键（当前 "+text+"）");
            }
            foreach(var item in shortcutCaps)
            {
                string text=reader.ShortcutText(Draft,item.Key);
                item.Value.SetText(text.Length==0?"未设置":text);item.Value.SetCapturing(false);
                if(item.Value.Parent is FrameworkElement&&((FrameworkElement)item.Value.Parent).Parent is Border)
                    Ui.Tip((Border)((FrameworkElement)item.Value.Parent).Parent,text.Length==0?"点击执行；长按设置快捷键（当前未设置）":"点击执行；长按修改快捷键（当前 "+text+"）");
            }
        }
        void BeginShortcutCapture(Border button,string commandId,string hintName,TextBlock hintLabel,KeyCap hintCap=null)
        {
            if(shortcutCaptureId!=null)EndShortcutCapture();
            shortcutCaptureId=commandId;shortcutCaptureHint=hintLabel;shortcutCaptureCap=hintCap;
            shortcutMouseMask=0;
            liveStatus.Text="请按新快捷键…（Esc 取消）";liveStatus.Foreground=Ui.Accent;
            if(hintCap!=null)hintCap.SetCapturing(true);
            else{
                hintLabel.Text="请按键…";hintLabel.Foreground=Ui.Accent;
                FrameworkElement captureBox=hintLabel.Parent as FrameworkElement;if(captureBox!=null)captureBox.Visibility=Visibility.Visible;
            }
            if(button!=null)button.Focus();
        }
        void EndShortcutCapture()
        {
            shortcutCaptureId=null;shortcutCaptureHint=null;shortcutCaptureCap=null;
            shortcutMouseMask=0;
            liveStatus.Text="实时生效 · 自动保存";liveStatus.Foreground=Ui.FgFaint;
            RefreshShortcutHints();
        }
        static bool IsShortcutModifier(Key key)
        {
            return key==Key.LeftCtrl||key==Key.RightCtrl||key==Key.LeftAlt||key==Key.RightAlt||
                key==Key.LeftShift||key==Key.RightShift||key==Key.LWin||key==Key.RWin||key==Key.System;
        }
        void ShortcutCaptureKey(object sender,KeyEventArgs e)
        {
            if(shortcutCaptureId==null)return;
            e.Handled=true;
            Key key=e.Key==Key.System?e.SystemKey:e.Key;
            if(IsShortcutModifier(key))return;
            if(key==Key.Escape){EndShortcutCapture();return;}
            string commandId=shortcutCaptureId;
            if(key==Key.Back||key==Key.Delete)
            {
                reader.SetCommandShortcut(Draft,commandId,Forms.Keys.None);
                Preview();EndShortcutCapture();return;
            }
            if(key==Key.Tab){liveStatus.Text="Tab 用于切换焦点，请重按其他键";return;}
            Forms.Keys data=(Forms.Keys)KeyInterop.VirtualKeyFromKey(key);
            System.Windows.Input.ModifierKeys modifiers=Keyboard.Modifiers;
            if((modifiers&System.Windows.Input.ModifierKeys.Control)!=0)data|=Forms.Keys.Control;
            if((modifiers&System.Windows.Input.ModifierKeys.Alt)!=0)data|=Forms.Keys.Alt;
            if((modifiers&System.Windows.Input.ModifierKeys.Shift)!=0)data|=Forms.Keys.Shift;
            if((data&Forms.Keys.KeyCode)==Forms.Keys.None)return;
            if(shortcutMouseMask!=0)data=MakeMouseShortcut(data,shortcutMouseMask);
            string conflict=reader.ShortcutConflict(Draft,commandId,data);
            if(conflict!=null){liveStatus.Text="该快捷键已被占用，请重新按下";liveStatus.Foreground=Ui.Accent;return;}
            reader.SetCommandShortcut(Draft,commandId,data);
            Preview();EndShortcutCapture();
        }
        static int ShortcutMouseBit(MouseButton button)
        {
            return button==MouseButton.Left?1:button==MouseButton.Right?2:button==MouseButton.Middle?4:button==MouseButton.XButton1?8:button==MouseButton.XButton2?16:0;
        }
        void ShortcutCaptureMouseDown(object sender,MouseButtonEventArgs e)
        {
            if(shortcutCaptureId==null)return;
            int bit=ShortcutMouseBit(e.ChangedButton);if(bit==0)return;
            shortcutMouseMask|=bit;e.Handled=true;
            liveStatus.Text="松开鼠标完成组合，也可再加键盘键或修饰键";liveStatus.Foreground=Ui.Accent;
        }
        void ShortcutCaptureMouseUp(object sender,MouseButtonEventArgs e)
        {
            if(shortcutCaptureId==null)return;
            int bit=ShortcutMouseBit(e.ChangedButton);if(bit==0)return;
            int completed=shortcutMouseMask;shortcutMouseMask&=~bit;
            if(completed==0)return;
            e.Handled=true;
            Forms.Keys modifiers=Forms.Keys.None;
            System.Windows.Input.ModifierKeys current=Keyboard.Modifiers;
            if((current&System.Windows.Input.ModifierKeys.Control)!=0)modifiers|=Forms.Keys.Control;
            if((current&System.Windows.Input.ModifierKeys.Alt)!=0)modifiers|=Forms.Keys.Alt;
            if((current&System.Windows.Input.ModifierKeys.Shift)!=0)modifiers|=Forms.Keys.Shift;
            Forms.Keys data=MakeMouseShortcut(modifiers,completed);
            if(IsUnsupportedStandaloneMouseShortcut(data)){liveStatus.Text="左键或右键不能单独作为快捷键，请组合其它键";liveStatus.Foreground=Ui.Accent;return;}
            string conflict=reader.ShortcutConflict(Draft,shortcutCaptureId,data);
            if(conflict!=null){liveStatus.Text="该快捷键已被占用，请重新按下";liveStatus.Foreground=Ui.Accent;return;}
            string commandId=shortcutCaptureId;reader.SetCommandShortcut(Draft,commandId,data);
            Preview();EndShortcutCapture();
        }
        void ReadPage(StackPanel page)
        {
            bool hasBook=reader.book!=null;
            string title=hasBook?(string)reader.book.Attribute("file"):"";
            if(hasBook)title=Path.GetFileName(title);
            var heading=ReaderPanel.Caption("阅读");
            var status=Ui.Label(hasBook?title+"   "+(100.0*reader.pos/Math.Max(1,reader.body.Length)).ToString("F1")+"%":"尚未打开书籍",Ui.FgDim,11.5);
            status.TextTrimming=TextTrimming.CharacterEllipsis;
            status.Margin=new Thickness(10,11,4,6);
            status.HorizontalAlignment=HorizontalAlignment.Right;
            var header=new DockPanel();header.Children.Add(heading);header.Children.Add(status);
            page.Children.Add(header);
            page.Children.Add(ReaderPanel.Card(Tiles(2,
                RunButton("file-open","打开文件",reader.Choose),
                RunButton("recent-local","我的书架",()=>reader.Recent())),
                new Border{Height=5},Tiles(2,
                RunButton("chapters","章节目录",reader.Chapters),
                RunButton("bookmark-add","添加书签",reader.AddBookmark,null,hasBook),
                RunButton("bookmark-manage","书签管理",reader.Manage),
                RunButton("jump-find-open","跳转与查找",reader.OpenJumpFind))));
        }
        List<UIElement> WindowActions()
        {
            var items=new List<UIElement>();
            Action<Border> addRow=delegate(Border button){button.Margin=new Thickness(0);items.Add(button);};
            addRow(RunButton("window-topmost",reader.TopMost?"取消置顶":"窗口置顶",delegate{reader.TopMost=!reader.TopMost;reader.Save();},null,true,true));
            addRow(RunButton("window-pass",reader.pass?"关闭穿透":"窗口穿透",reader.Pass,null,true,true));
            addRow(RunButton("window-attach","窗口依附",reader.PickAttachment,null,true,true));
            addRow(RunButton("talk-toggle",talkActive?"停止朗读":"有声朗读",delegate{if(talkActive){reader.Stop();talkActive=false;}else{reader.Talk();talkActive=reader.reading;}},null,true,true));
            addRow(RunButton("play-toggle",playActive?"暂停自动翻页":"自动翻页",delegate{if(playActive){reader.Stop();playActive=false;}else{reader.Play();playActive=reader.timer.Enabled;}},null,true,true));
            addRow(RunButton("settings-open","打开设置",reader.RequestSettings,null,true,true));
            addRow(RunButton("border-cue","边线提示",reader.ShowBorderCue,null,true,true));
            if(reader.attachTarget!=null)
            {
                Border detach=RunButton("window-detach","取消窗口依附",reader.DetachAttach,null,true,true);
                Ui.Tip(detach,(reader.attachAvailable?"已依附 · ":"等待窗口 · ")+reader.attachTarget.Title);
                addRow(detach);
            }
            return items;
        }
    }
}
