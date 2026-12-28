using System;
using System.Windows.Forms;
using System.Drawing;
using Drawing = System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Xml.Linq;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
static class AppLog
{
 static readonly object gate=new object();
 static string Folder{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MoXing","logs");}}
 static string ErrorFile{get{return Path.Combine(Folder,"墨行错误.log");}}
 public static void Write(string source,Exception error)
 {
  try{
   Directory.CreateDirectory(Folder);
   lock(gate)File.AppendAllText(ErrorFile,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" ["+source+"] "+error+"\r\n\r\n",System.Text.Encoding.UTF8);
  }catch{}
 }
 public static string Export(string target)
 {
  if(String.IsNullOrWhiteSpace(target))throw new ArgumentException("请选择日志保存位置。","target");
  string full=Path.GetFullPath(target);
  string parent=Path.GetDirectoryName(full);
  if(String.IsNullOrEmpty(parent))throw new ArgumentException("日志保存位置无效。","target");
  lock(gate){
   Directory.CreateDirectory(parent);
   if(String.Equals(full,ErrorFile,StringComparison.OrdinalIgnoreCase))return full;
   string existing=File.Exists(ErrorFile)?File.ReadAllText(ErrorFile,System.Text.Encoding.UTF8):"尚未记录错误日志。\r\n";
   string header="墨行日志\r\n导出时间："+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+
    "\r\n程序版本："+Application.ProductVersion+"\r\n操作系统："+Environment.OSVersion+
    "\r\n运行环境：.NET "+Environment.Version+"\r\n\r\n";
   File.WriteAllText(full,header+existing,new System.Text.UTF8Encoding(false));
  }
  return full;
 }
}
partial class Strip:Form{
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint m,uint k);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int i);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int i,int v);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint RegisterWindowMessage(string name);
 [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr window,uint message,IntPtr wParam,IntPtr lParam,uint flags,uint timeout,out IntPtr result);
 static readonly uint ReplaceInstanceMessage=RegisterWindowMessage("MoXing.ReplacePreviousInstance.41B366ED");
 string data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MoXing","state.xml");
 XElement db=new XElement("state"),book;
 string body="欢迎使用墨行 · 右键打开菜单，打开书籍开始阅读",line;
 int pos,end,pageEnd;
 Stack<int> history=new Stack<int>();

 Timer timer=new Timer{Interval=3000};
 bool pass;
 // Legacy state migration guard: web-book records from removed online features are excluded from local shelves.
 static bool IsWeb(string url){Uri u;return Uri.TryCreate(url,UriKind.Absolute,out u)&&(u.Scheme=="http"||u.Scheme=="https");}


 const TextFormatFlags flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
 int N(string k,int d){return (int?)db.Attribute(k)??d;}
 public Strip():this(null){}
 public Strip(string stateFile){
 if(stateFile!=null)data=stateFile;
 try{db=XElement.Load(data);}catch{}
 Text="墨行单行阅读器";FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;
 AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;TopMost=N("top",1)==1;BackColor=Color.FromArgb(N("bg",opt.背景色.ToArgb()));ForeColor=Color.FromArgb(N("fg",opt.文字色.ToArgb()));
Width=(int)(N("logicalWidth",525)*1.2);Font=new Font("微软雅黑",N("logicalFont",18)*1.2f,GraphicsUnit.Pixel);Height=Math.Max(40,Font.Height+5);
 var pt=new Point(N("x",-9999),N("y",-9999));if(Screen.AllScreens.Any(s=>s.WorkingArea.Contains(pt))){StartPosition=FormStartPosition.Manual;Location=pt;}

 timer.Tick+=delegate{AutoTurn(1);};
 InitPointer();
 MouseDoubleClick+=(s,e)=>{if(pickingHiddenPixels||selectingHiddenImageArea)return;if(e.Button==MouseButtons.Left&&ResizeEdges(e.Location)==Edges.None){if(opt.双击隐藏窗口)Toggle();else Play();}};
 AllowDrop=true;DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
 DragDrop+=(s,e)=>Open(((string[])e.Data.GetData(DataFormats.FileDrop))[0]);
 InitFeatures();
 InitAttach();
 Shown+=delegate{hideKey=RegisterHotKey(Handle,1,0x4003,81);
 var f=(stateFile==null?Environment.GetCommandLineArgs().Skip(1).FirstOrDefault():null)??(string)db.Elements("book").Select(x=>x.Attribute("file")).FirstOrDefault();if(File.Exists(f))Open(f);else Render(); Bind();StartCue();StartIdle();};
 FormClosing+=delegate{try{Shutdown();}catch(Exception ex){AppLog.Write("关闭清理",ex);}try{Save();}catch(Exception ex){AppLog.Write("关闭保存",ex);}};
 var save=new Timer{Interval=10000};save.Tick+=delegate{if(!editing)Save();};save.Start();Disposed+=delegate{save.Dispose();};
 }
 bool hideKey;
 void Pass(){pass=!pass;SyncPointer();Repaint();}
 // 阅读窗口完全由 UpdateLayeredWindow 提交整帧，WinForms 不能再擦除或重画背景；
 // 否则调整字矩、段矩时原生重绘会夹在两次分层更新之间，空白区域会瞬间露出黑色底面。
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnHandleCreated(EventArgs e){captureRequested=false;base.OnHandleCreated(e);if(opt!=null)ApplyCaptureProtection();}
 protected override void WndProc(ref Message m){
 if(m.Msg==0x0014){m.Result=new IntPtr(1);return;}
 if(m.Msg==0x007B){ // WM_CONTEXTMENU, including Shift+F10
 if(pickingHiddenPixels||selectingHiddenImageArea){FinishHiddenPixelPicking();return;}
 if(!pass&&!ContentHidden&&!dragging&&Visible)ShowMainMenu();
 return;
 }
 if(m.Msg==0x20A&&RouteWheel(ref m))return;
 if(m.Msg==0x001A||m.Msg==0x0320){SyncSystemTheme();}
 if(ReplaceInstanceMessage!=0&&(uint)m.Msg==ReplaceInstanceMessage){
 try{BeginInvoke(new Action(delegate{foreach(Form open in Application.OpenForms.Cast<Form>().Where(x=>x!=this).ToArray())try{open.Close();}catch{}try{if(!IsDisposed)Close();}catch{}}));}catch{}
 return;
 }
 if(m.Msg==0x312){int id=m.WParam.ToInt32();if(id==1)Toggle();else{string command;if(hotkeyCommands.TryGetValue(id,out command))PerformCommand(command);}return;}
 base.WndProc(ref m);}
 void Save(){
 if(book!=null){book.SetAttributeValue("p",pos);book.SetAttributeValue("pixel",Math.Round(pixelOffset,3).ToString(System.Globalization.CultureInfo.InvariantCulture));}
 db.SetAttributeValue("logicalWidth",(int)Math.Round(ContentWidth/1.2));db.SetAttributeValue("x",Left+marginLeft+padLeft);db.SetAttributeValue("y",Top+marginTop+padTop);db.SetAttributeValue("logicalFont",(int)Math.Round(Font.Size/1.2));
 db.SetAttributeValue("bg",BackColor.ToArgb());db.SetAttributeValue("fg",ForeColor.ToArgb());db.SetAttributeValue("top",TopMost?1:0);
 try{Directory.CreateDirectory(Path.GetDirectoryName(data));string tmp=data+".tmp";db.Save(tmp);
 try{if(File.Exists(data))File.Replace(tmp,data,null);else File.Move(tmp,data);}
 catch(IOException){File.Copy(tmp,data,true);File.Delete(tmp);}
 catch(UnauthorizedAccessException){File.Copy(tmp,data,true);File.Delete(tmp);}
 }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void Choose(){using(var d=new OpenFileDialog{Filter="书籍与文档|*.txt;*.epub;*.docx;*.pdf;*.md;*.log;*.mobi"})if(d.ShowDialog(this)==DialogResult.OK)Open(d.FileName);}
 void ExportLog(IWin32Window owner=null)
 {
  IWin32Window target=owner??this;
  using(var d=new SaveFileDialog{Title="导出日志",Filter="日志文件 (*.log)|*.log|文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",FileName="墨行日志-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".log",DefaultExt="log",AddExtension=true,OverwritePrompt=true})
  {
   if(d.ShowDialog(target)!=DialogResult.OK)return;
   try{string path=AppLog.Export(d.FileName);MessageBox.Show(target,"日志已导出到：\n"+path,"导出日志",MessageBoxButtons.OK,MessageBoxIcon.Information);}
   catch(Exception ex){AppLog.Write("导出日志",ex);MessageBox.Show(target,"日志导出失败：\n"+ex.Message,"导出日志",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  }
 }
 void Open(string f){try{
 string b=Regex.Replace(f.EndsWith(".mobi",StringComparison.OrdinalIgnoreCase)?Mobi(f):LoadBook(f),"[\\r\\n]+","\n").Replace("\t","  ").Trim();if(b.Length==0)throw new Exception("没有可读正文");
 SetBook(f,b);
 }catch(Exception ex){MessageBox.Show(this,ex.Message);}}
 void SetBook(string f,string b){
  Save();Stop();highlight="";body=b;bodyVersion++;starts=new List<int>{0};for(int j=0;j<body.Length;j++)if(body[j]=='\n')starts.Add(j+1);book=db.Elements("book").FirstOrDefault(x=>(string)x.Attribute("file")==f)??new XElement("book",new XAttribute("file",f));
  book.SetAttributeValue("recentHidden",null);if(book.Parent!=null)book.Remove();db.AddFirst(book);double savedPixel;double.TryParse((string)book.Attribute("pixel"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out savedPixel);SetPosition((int?)book.Attribute("p")??0,savedPixel);
 }
 void Find(){Find(false);}
 void Find(bool backward){
  string q=PromptInput("输入正文关键词（回车查找，Esc 取消）","查找",highlight,true,delegate(string text){return String.IsNullOrWhiteSpace(text)?"请输入要查找的关键词。":null;});
  if(String.IsNullOrWhiteSpace(q))return;
  int i=-1;
  if(backward){if(pos>0)i=body.LastIndexOf(q,pos-1,StringComparison.OrdinalIgnoreCase);if(i<0)i=body.LastIndexOf(q,StringComparison.OrdinalIgnoreCase);}
  else{if(pos+1<body.Length)i=body.IndexOf(q,pos+1,StringComparison.OrdinalIgnoreCase);if(i<0)i=body.IndexOf(q,StringComparison.OrdinalIgnoreCase);}
  if(i>=0){highlight=q;Jump(i);}else MessageBox.Show(this,"未找到“"+q+"”。","查找",MessageBoxButtons.OK,MessageBoxIcon.Information);
 }
 void Chapters(){
 var chapters=ChapterMatches();
 var d=new ReaderPanel(this,"章节目录",380);
 var l=ReaderPanel.List(true);
 System.Windows.Automation.AutomationProperties.SetName(l,"ChapterList");
 var visible=new List<KeyValuePair<int,string>>();
 Action go=delegate{if(l.SelectedIndex<0||l.SelectedIndex>=visible.Count)return;Jump(visible[l.SelectedIndex].Key);d.Close();};
 var filterBox=ReaderPanel.Field("",true);
 System.Windows.Automation.AutomationProperties.SetName(filterBox,"ChapterFilter");
 ReaderStyle.Ui.Tip(filterBox,"输入关键词筛选章节；回车或双击列表跳转");
 Action rebuild=delegate{
  string query=(filterBox.Text??"").Trim();
  string normalizedQuery=NormalizeChapterFilter(query);
  int selectedKey=l.SelectedIndex>=0&&l.SelectedIndex<visible.Count?visible[l.SelectedIndex].Key:-1;
  l.Items.Clear();visible.Clear();
  if(query.Length==0){visible.Add(new KeyValuePair<int,string>(0,"开头"));l.Items.Add("开头");}
  foreach(var chapter in chapters)if(query.Length==0||chapter.Value.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0||NormalizeChapterFilter(chapter.Value).IndexOf(normalizedQuery,StringComparison.OrdinalIgnoreCase)>=0){visible.Add(new KeyValuePair<int,string>(chapter.Index,chapter.Value));l.Items.Add(chapter.Value);}
  int selected=-1;for(int i=0;i<visible.Count;i++)if(visible[i].Key==selectedKey){selected=i;break;}
  if(visible.Count>0)l.SelectedIndex=selected>=0?selected:0;
 };
 filterBox.TextChanged+=delegate{rebuild();};
 filterBox.KeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;go();}};
 var filter=ReaderPanel.Well(filterBox);filter.Width=250;filter.Margin=new System.Windows.Thickness(0,0,8,0);filter.VerticalAlignment=System.Windows.VerticalAlignment.Center;
 d.Body.Children.Add(l);d.FooterContent(filter,true);
 l.MouseDoubleClick+=delegate{go();};
 rebuild();
 d.ActionButton("跳转",go,true);
 d.Loaded+=delegate{ReaderPanel.FocusField(d,filterBox);};
 d.ShowDialog();
 }
 void ColorPick(bool fg){Drawing.Color? picked=PickCustomColor(null,Drawing.Color.FromArgb(fg?ForeColor.R:BackColor.R,fg?ForeColor.G:BackColor.G,fg?ForeColor.B:BackColor.B));if(picked.HasValue){if(fg)ForeColor=Drawing.Color.FromArgb(picked.Value.R,picked.Value.G,picked.Value.B);else BackColor=Drawing.Color.FromArgb(picked.Value.R,picked.Value.G,picked.Value.B);}}
 static bool HasNewerInstance(){
 Process self=Process.GetCurrentProcess();DateTime started=self.StartTime;
 try{
 foreach(string name in new[]{"墨行",self.ProcessName}.Distinct(StringComparer.OrdinalIgnoreCase))
 foreach(Process p in Process.GetProcessesByName(name))try{
 if(p.Id==self.Id)continue;DateTime other=p.StartTime;
 if(other>started||(other==started&&p.Id>self.Id))return true;
 }catch{}finally{p.Dispose();}
 return false;
 }finally{self.Dispose();}
 }
 static void ClosePreviousInstances(){
 int self=Process.GetCurrentProcess().Id;List<Process> old=new List<Process>();
 foreach(string name in new[]{"墨行",Process.GetCurrentProcess().ProcessName}.Distinct(StringComparer.OrdinalIgnoreCase))
 foreach(Process p in Process.GetProcessesByName(name)){if(p.Id==self||old.Any(x=>x.Id==p.Id))p.Dispose();else old.Add(p);}
 if(old.Count==0)return;
 IntPtr result;SendMessageTimeout(new IntPtr(0xffff),ReplaceInstanceMessage,IntPtr.Zero,IntPtr.Zero,2,2000,out result);
 DateTime deadline=DateTime.UtcNow.AddMilliseconds(2500);
 while(DateTime.UtcNow<deadline&&old.Any(x=>{try{return !x.HasExited;}catch{return false;}}))System.Threading.Thread.Sleep(40);
 foreach(Process p in old)try{if(!p.HasExited){p.Kill();p.WaitForExit(1200);}}catch{}finally{p.Dispose();}
 }
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [STAThread]static void Main(){
 Application.ThreadException+=delegate(object sender,System.Threading.ThreadExceptionEventArgs e){AppLog.Write("WinForms线程异常",e.Exception);};
 AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e){AppLog.Write("未处理异常",e.ExceptionObject as Exception??new Exception(Convert.ToString(e.ExceptionObject)));};
 System.Windows.Threading.Dispatcher.CurrentDispatcher.UnhandledException+=delegate(object sender,System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e){AppLog.Write("WPF界面异常",e.Exception);e.Handled=true;};
 SetProcessDPIAware();Application.EnableVisualStyles();
 using(System.Threading.Mutex gate=new System.Threading.Mutex(false,"Local\\MoXing.LastInstanceGate")){
 bool held=false;
 try{
 try{held=gate.WaitOne(15000);}catch(System.Threading.AbandonedMutexException){held=true;}
 if(!held)return;
 if(HasNewerInstance())return;
 ClosePreviousInstances();Strip form=new Strip();IntPtr ready=form.Handle;
 gate.ReleaseMutex();held=false;Application.Run(form);
 }finally{if(held)gate.ReleaseMutex();}
 }
 }
}





