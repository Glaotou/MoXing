using System;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Speech.Synthesis;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualBasic;
using Wpf=System.Windows;
using WpfControls=System.Windows.Controls;
using WpfInput=System.Windows.Input;
partial class Strip{
 List<int> starts=new List<int>{0};
 List<int> rowIds=new List<int>();
 List<string> rows=new List<string>();
 string highlight="";
  int bodyVersion;
  sealed class ChapterHeading{public readonly int Index;public readonly string Value;public ChapterHeading(int index,string value){Index=index;Value=value;}}
  ChapterHeading[] chapterCache;int chapterCacheVersion=-1;
  static readonly Regex ChapterPattern=new Regex(@"^[ 　]*(?:第[零〇一二三四五六七八九十百千万两\d]{1,10}[章卷回部篇集](?:[ 　:：、.\-][^\r\n。！？；，]{0,40}|[^\r\n。！？；，]{0,20})|(?:序章|尾声|楔子|引子)(?:[ 　:：][^\r\n。！？；，]{0,40})?|chapter[ 　]+\d+[^\r\n。！？；，]{0,40}|\d{1,5}[、.．][ 　]*[^\r\n。！？；，]{1,38}|★[ 　]*[^\r\n。！？；，]{1,40}|#{1,6}[ 　]+[^\r\n。！？；，]{1,40})[ 　]*$",RegexOptions.Compiled|RegexOptions.IgnoreCase);
  static readonly Regex ChapterNumberPattern=new Regex("[零〇○一二三四五六七八九十百千万亿两壹贰叁肆伍陆柒捌玖拾佰仟萬億]+",RegexOptions.Compiled);
  static bool CouldBeChapterStart(char c){return c=='第'||c=='序'||c=='尾'||c=='楔'||c=='引'||c=='★'||c=='#'||c=='c'||c=='C'||(c>='0'&&c<='9');}
  static int ChineseNumberDigit(char c){
   switch(c){
    case '零':case '〇':case '○':return 0;case '一':case '壹':return 1;
    case '二':case '贰':case '两':return 2;case '三':case '叁':return 3;
    case '四':case '肆':return 4;case '五':case '伍':return 5;
    case '六':case '陆':return 6;case '七':case '柒':return 7;
    case '八':case '捌':return 8;case '九':case '玖':return 9;default:return -1;
   }
  }
  static int ChineseNumberUnit(char c){
   switch(c){
    case '十':case '拾':return 10;case '百':case '佰':return 100;
    case '千':case '仟':return 1000;case '万':case '萬':return 10000;
    case '亿':case '億':return 100000000;default:return 0;
   }
  }
  static int ParseChineseNumber(string text){
   long total=0,section=0,number=0;
   foreach(char c in text){
    int digit=ChineseNumberDigit(c),unit=ChineseNumberUnit(c);
    if(digit>=0){number=number*10+digit;continue;}
    if(unit<=0)return -1;
    if(unit>=10000){section+=number;if(section==0)section=1;total=(total+section)*unit;section=0;number=0;}
    else{if(number==0)number=1;section+=number*unit;number=0;}
   }
   long value=total+section+number;return value>Int32.MaxValue?Int32.MaxValue:(int)value;
  }
  static string NormalizeChapterFilter(string text){
   if(String.IsNullOrEmpty(text))return "";
   var half=new StringBuilder();
   foreach(char c in text)half.Append(c>='０'&&c<='９'?(char)('0'+c-'０'):Char.ToLowerInvariant(c));
   return ChapterNumberPattern.Replace(half.ToString(),delegate(Match match){int value=ParseChineseNumber(match.Value);return value>=0?value.ToString():match.Value;});
  }
  ChapterHeading[] ChapterMatches(){
   if(chapterCacheVersion==bodyVersion&&chapterCache!=null)return chapterCache;
   if(body==null){chapterCache=new ChapterHeading[0];chapterCacheVersion=bodyVersion;return chapterCache;}
   var found=new List<ChapterHeading>();int start=0;
   while(start<body.Length){
    int end=body.IndexOf('\n',start);if(end<0)end=body.Length;
    int at=start;while(at<end&&(body[at]==' '||body[at]=='　'))at++;
    if(at<end&&CouldBeChapterStart(body[at])){string text=body.Substring(start,end-start).TrimEnd('\r');Match match=ChapterPattern.Match(text);if(match.Success)found.Add(new ChapterHeading(start+match.Index,match.Value.Trim()));}
    start=end+1;
   }
   chapterCache=found.ToArray();chapterCacheVersion=bodyVersion;return chapterCache;
  }
 void PreviousChapter()
 {
   ChapterHeading[] chapters=ChapterMatches();if(chapters.Length==0){Jump(0);return;}
  int current=-1;for(int i=0;i<chapters.Length;i++){if(chapters[i].Index<=pos)current=i;else break;}
  Jump(current>0?chapters[current-1].Index:0);
 }
 void NextChapter()
 {
   ChapterHeading[] chapters=ChapterMatches();if(chapters.Length==0)return;
  int current=-1;for(int i=0;i<chapters.Length;i++){if(chapters[i].Index<=pos)current=i;else break;}
  int next=current+1;if(next<chapters.Length)Jump(chapters[next].Index);
 }
 int Gutter{get{return 0;}}
 int RowNo(int p){int k=starts.BinarySearch(p);return k<0?~k-1:k;}
  int Step{get{double value=Math.Max(Font.Height+opt.行间距,opt.行高);return (int)Math.Min(Int32.MaxValue,Math.Max(1,Math.Round(value)));}}
  readonly List<PrivateFontCollection> fontCollections=new List<PrivateFontCollection>();
  bool ApplyFontFile(Preferences p,string file,out string error)
  {
   error=null;
   try
   {
    string full=Path.GetFullPath(file??"");
    if(!File.Exists(full))throw new FileNotFoundException("找不到字体文件",full);
    var collection=new PrivateFontCollection();collection.AddFontFile(full);
    if(collection.Families.Length==0)throw new InvalidOperationException("字体文件中没有可用字体");
    FontFamily family=collection.Families[0];
    FontStyle style=FontStyle.Regular;
    Font previous=p.字体??new Font("微软雅黑",16.2f);
    bool boldStyle=p.字重=="半粗"||p.字重=="粗体"||p.字重=="特粗";
    if(boldStyle&&previous.Italic)style=FontStyle.Bold|FontStyle.Italic;
    else if(boldStyle)style=FontStyle.Bold;
    else if(previous.Italic)style=FontStyle.Italic;
    foreach(FontStyle fallback in new[]{style,FontStyle.Regular,FontStyle.Bold,FontStyle.Italic,FontStyle.Bold|FontStyle.Italic})
     if(family.IsStyleAvailable(fallback)){style=fallback;break;}
    float points=p.字体点数>0?p.字体点数:previous.SizeInPoints;
    p.字体=new Font(family,Math.Max(1,Math.Min(500,points)),style,GraphicsUnit.Point);p.字体点数=p.字体.SizeInPoints;
    p.字体文件=full;fontCollections.Add(collection);return true;
   }
   catch(Exception ex){error=ex.Message;return false;}
  }
  void EnsureConfiguredFont(Preferences p)
  {
   if(String.IsNullOrWhiteSpace(p.字体文件))return;
   string error;if(!ApplyFontFile(p,p.字体文件,out error)){AppLog.Write("加载字体文件",new InvalidOperationException(error));p.字体文件="";p.字体=new Font("微软雅黑",Math.Max(1,Math.Min(500,p.字体点数>0?p.字体点数:16.2f)));}
  }
 SpeechSynthesizer voice;Prompt prompt;bool reading;string defaultSpeechVoice="";
 static string[] InstalledSpeechVoices(){
  try{
   using(var probe=new SpeechSynthesizer())return probe.GetInstalledVoices().Where(v=>v.Enabled).Select(v=>v.VoiceInfo.Name).Where(n=>!String.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n,StringComparer.CurrentCultureIgnoreCase).ToArray();
  }catch{return new string[0];}
 }
 void EnsureSpeechVoice(){
  if(voice!=null)return;
  voice=new SpeechSynthesizer();voice.SetOutputToDefaultAudioDevice();defaultSpeechVoice=voice.Voice.Name;
  voice.SpeakCompleted+=(s,e)=>{if(!reading||e.Prompt!=prompt||e.Cancelled||IsDisposed)return;
  if(e.Error!=null){Stop();MessageBox.Show(e.Error.Message);return;}Next();};
 }
 void ConfigureSpeechVoice(){
  EnsureSpeechVoice();
  string wanted=String.IsNullOrWhiteSpace(opt.朗读语音)?defaultSpeechVoice:opt.朗读语音;
  try{if(!String.Equals(voice.Voice.Name,wanted,StringComparison.OrdinalIgnoreCase))voice.SelectVoice(wanted);}
  catch{if(!String.IsNullOrWhiteSpace(defaultSpeechVoice)&&!String.Equals(voice.Voice.Name,defaultSpeechVoice,StringComparison.OrdinalIgnoreCase))try{voice.SelectVoice(defaultSpeechVoice);}catch{}}
  voice.Rate=Math.Max(-10,Math.Min(10,opt.朗读速度));
  voice.Volume=Math.Max(0,Math.Min(100,opt.朗读音量));
 }
 string BuildSpeechSsml(string text){
  string safe=Regex.Replace(text??" ","[\\x00-\\x08\\x0B\\x0C\\x0E-\\x1F]","");
  safe=System.Security.SecurityElement.Escape(String.IsNullOrWhiteSpace(safe)?" ":safe);
  int pitch=opt.朗读音调;
  string body=pitch==0?safe:"<prosody pitch=\""+(pitch>0?"+":"")+pitch.ToString(System.Globalization.CultureInfo.InvariantCulture)+"%\">"+safe+"</prosody>";
  int pause=Math.Max(0,opt.朗读停顿);
  if(pause>0)body+="<break time=\""+pause.ToString(System.Globalization.CultureInfo.InvariantCulture)+"ms\"/>";
  string language="zh-CN";
  try{if(voice!=null&&!String.IsNullOrWhiteSpace(voice.Voice.Culture.Name))language=voice.Voice.Culture.Name;}catch{}
  return "<speak version=\"1.0\" xmlns=\"http://www.w3.org/2001/10/synthesis\" xml:lang=\""+language+"\">"+body+"</speak>";
 }
 void Speak(){
 try{
 EnsureSpeechVoice();
 prompt=null;voice.SpeakAsyncCancelAll();ConfigureSpeechVoice();
 try{prompt=voice.SpeakSsmlAsync(BuildSpeechSsml(line));}
 catch{prompt=voice.SpeakAsync(String.IsNullOrWhiteSpace(line)?" ":line);}
 }catch(Exception ex){reading=false;MessageBox.Show(this,"系统语音不可用\n"+ex.Message);}}
  void Stop(){
   bool autoWasActive=timer.Enabled;timer.Stop();reading=false;prompt=null;if(voice!=null)voice.SpeakAsyncCancelAll();
   bool hadWipe=wipeOldPage!=null;if(hadWipe)CancelPageWipe();
   if((autoWasActive||hadWipe)&&Visible&&!IsDisposed)Render();
  }
 void Talk(){bool on=reading;Stop();if(!on){reading=true;Speak();}}
  void Play(){if(timer.Enabled){Stop();return;}Stop();timer.Start();AutoTurn(1);}
 void Finish(){Stop();}
  void GoLine(){
   string value=PromptInput("输入行号（1 至 "+starts.Count+"）","跳转行",(RowNo(pos)+1).ToString(),false,delegate(string text){
    int line;if(!int.TryParse(text.Trim(),out line))return "请输入有效的整数行号。";
    return line<1||line>starts.Count?"行号范围为 1 至 "+starts.Count+"。":null;
   });
   int n;if(int.TryParse(value.Trim(),out n))Jump(starts[Math.Max(0,Math.Min(n-1,starts.Count-1))]);
  }
  void Percent(){
   string initial=(100.0*pos/Math.Max(1,body.Length)).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture);
   string value=PromptInput("输入跳转进度（0 至 100，可带 %）","跳转进度",initial,false,delegate(string text){
    string clean=text.Trim().TrimEnd('%').Replace('，','.').Replace(',','.');
    double progress;if(!double.TryParse(clean,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out progress))return "请输入 0 至 100 的数字。";
    return progress<0||progress>100?"进度范围为 0% 至 100%。":null;
   });
   string parsed=value.Trim().TrimEnd('%').Replace('，','.').Replace(',','.');
   double p;if(double.TryParse(parsed,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out p))Jump((int)(body.Length*p/100));
  }
 void Manage(bool fav){
 var d=new ReaderPanel(this,fav?"收藏夹管理":"书签管理",420);
 var list=ReaderPanel.List();
 if(!fav)list.SelectionMode=WpfControls.SelectionMode.Extended;
 var items=(fav?db.Elements("book").Where(b=>b.Attribute("fav")!=null):book==null?Enumerable.Empty<XElement>():book.Elements("mark")).ToList();
 foreach(var b in items)list.Items.Add(fav?((string)b.Attribute("title")??(string)b.Attribute("file")):b.Value);
 d.ActionButton(fav?"取消收藏":"删除书签",delegate{DeleteManagedSelection(fav,list,items);},false,true);
 int openIndex=-1;
 Action<int> openAt=delegate(int index){if(index<0||index>=items.Count||index>=list.Items.Count)return;openIndex=index;d.DialogResult=true;};
 Action open=delegate{
  var selected=list.SelectedItems.Cast<object>().ToList();if(selected.Count!=1)return;
  openAt(IndexOfListItem(list.Items,selected[0]));
 };
 list.MouseDoubleClick+=delegate(object sender,WpfInput.MouseButtonEventArgs e){
  var container=WpfControls.ItemsControl.ContainerFromElement(list,e.OriginalSource as Wpf.DependencyObject) as WpfControls.ListBoxItem;
  if(container!=null)openAt(list.ItemContainerGenerator.IndexFromContainer(container));
 };
 d.Body.Children.Add(list);d.ActionButton("打开",open,true);
 if(!fav){
  var hint=ReaderStyle.Ui.Label("左键长按书签可重命名。",ReaderStyle.Ui.FgDim,11.5);
  hint.VerticalAlignment=Wpf.VerticalAlignment.Center;hint.Margin=new Wpf.Thickness(10,0,8,0);
  d.FooterContent(hint,true);
  ReaderStyle.Ui.Tip(list,"按住 Ctrl 或 Shift 可多选书签；左键长按可重命名。");
  ReaderPanel.EnableLongPress(list,delegate(int index){RenameBookmark(d,list,items,index);});
 }
 if(d.ShowDialog()==true&&openIndex>=0&&openIndex<items.Count){var b=items[openIndex];if(fav)Web((string)b.Attribute("file"),false,false);else Jump((int)b.Attribute("p"));}}
 static int IndexOfListItem(WpfControls.ItemCollection items,object selected){
  if(items==null||selected==null)return -1;
  for(int i=0;i<items.Count;i++)if(Object.ReferenceEquals(items[i],selected))return i;
  return items.IndexOf(selected);
 }
 static List<int> SelectedListIndexes(WpfControls.ListBox list){
  var selected=list.SelectedItems.Cast<object>().ToList();var indexes=new List<int>();
  foreach(object item in selected){int index=IndexOfListItem(list.Items,item);if(index>=0&&!indexes.Contains(index))indexes.Add(index);}
  indexes.Sort();return indexes;
 }
 void DeleteManagedSelection(bool fav,WpfControls.ListBox list,List<XElement> items){
  var indexes=SelectedListIndexes(list);if(indexes.Count==0)return;
  for(int n=indexes.Count-1;n>=0;n--){
   int i=indexes[n];if(i<0||i>=items.Count||i>=list.Items.Count)continue;
   if(fav)items[i].SetAttributeValue("fav",null);else items[i].Remove();
   items.RemoveAt(i);list.Items.RemoveAt(i);
  }
  Save();
 }
 void RenameBookmark(ReaderPanel owner,System.Windows.Controls.ListBox list,List<XElement> items,int index){
  if(index<0||index>=items.Count||index>=list.Items.Count)return;
  string old=items[index].Value;
  string name=PromptInput("输入书签名称","重命名书签",old,true,delegate(string text){
   string value=(text??"").Trim();if(value.Length==0)return "请输入书签名称。";if(value.Length>80)return "书签名称不能超过 80 个字符。";return null;
  },owner);
  name=(name??"").Trim();if(name.Length==0)return;
  items[index].Value=name;list.Items[index]=name;Save();
 }
 void AddBookmark(){
 if(book==null)return;
 book.Add(new XElement("mark",new XAttribute("p",pos),line));Save();
 }
  void ToggleLines(){opt.多行模式=!opt.多行模式;opt.末行可见像素=0;opt.阅读高度=0;Apply();}
}
