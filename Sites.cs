using System;
using System.Text;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Net;
using System.Windows.Forms;
using System.Xml.Linq;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using H=HtmlAgilityPack;
using UI=System.Windows.Controls;
using ReaderStyle;
partial class Strip{
 static string Extract(string html,Uri address,XElement rule,out string title,out string next){
 var doc=new H.HtmlDocument();doc.LoadHtml(html);var root=doc.DocumentNode;
 var t=root.SelectSingleNode("//title")??root.SelectSingleNode("//h1");title=t==null?address.Host:WebUtility.HtmlDecode(t.InnerText).Trim();
 string xp=(string)rule.Attribute("next");var a=root.SelectSingleNode(String.IsNullOrWhiteSpace(xp)?"//a[@rel='next']":xp);
 Uri n;next=a!=null&&Uri.TryCreate(address,WebUtility.HtmlDecode(a.GetAttributeValue("href","")),out n)&&n.Authority==address.Authority&&n.Scheme==address.Scheme&&n.GetLeftPart(UriPartial.Query)!=address.GetLeftPart(UriPartial.Query)?n.AbsoluteUri:NextLink(html,address);
 string remove=(string)rule.Attribute("remove");
 var ignored=root.SelectNodes("//script|//style|//noscript|//nav|//footer|//header|//aside|//iframe|//form"+(String.IsNullOrWhiteSpace(remove)?"":"|"+remove));
 if(ignored!=null)foreach(var item in ignored.ToList())item.Remove();
 string select=(string)rule.Attribute("body");var node=String.IsNullOrWhiteSpace(select)?
 root.SelectSingleNode("//article")??root.SelectSingleNode("//*[@id='content' or @id='chaptercontent' or @id='chapterContent']")??root.SelectSingleNode("//main")??root.SelectSingleNode("//body")??root:root.SelectSingleNode(select);
 if(node==null)throw new Exception("正文规则没有匹配内容，请检查网站规则。");
 var result=Plain(node.InnerHtml);
 if(String.IsNullOrWhiteSpace(result))throw new Exception("没有可阅读的正文，请尝试动态网页。");return result;}
 XElement RuleFor(Uri uri){return db.Elements("site").FirstOrDefault(x=>String.Equals((string)x.Attribute("host"),uri.Host,StringComparison.OrdinalIgnoreCase))??new XElement("site");}
 void ReadHtml(string html,Uri uri,bool play,bool speak){
 string title,next;string b=Extract(html,uri,RuleFor(uri),out title,out next);
 bool turned=NextUrl==uri.AbsoluteUri;SetBook(uri.AbsoluteUri,b);if(turned)PageTurned();book.SetAttributeValue("title",title);book.SetAttributeValue("next",next);Save();if(play)Play();if(speak)Talk();}
 void Rules(){
 var d=new ReaderPanel(this,"网页插件管理",520);
 var host=ReaderPanel.Field("");
 var domainPicker=new UI.DockPanel();
 var sites=ReaderPanel.List();
 sites.Height=128; sites.Visibility=System.Windows.Visibility.Collapsed;
 foreach(var x in db.Elements("site"))sites.Items.Add((string)x.Attribute("host"));
 var pick=Ui.IconButton(Icons.Down,"已保存的网站",delegate{
    sites.Visibility=sites.IsVisible?System.Windows.Visibility.Collapsed:System.Windows.Visibility.Visible;
 });
 pick.IsEnabled=sites.Items.Count>0;if(!pick.IsEnabled)pick.Opacity=0.4;
 UI.DockPanel.SetDock(pick,System.Windows.Controls.Dock.Right);
 domainPicker.Children.Add(pick);domainPicker.Children.Add(ReaderPanel.Well(host));
 sites.SelectionChanged+=delegate{if(sites.SelectedIndex<0)return;host.Text=(string)sites.SelectedItem;sites.Visibility=System.Windows.Visibility.Collapsed;sites.SelectedIndex=-1;};
 var fields=new UI.TextBox[3];var names=new[]{"body","next","remove"};
 var labels=new[]{"正文 XPath","下一页链接 XPath","过滤 XPath"};
 var list=new UI.StackPanel();
 list.Children.Add(ReaderPanel.Row("网站域名",domainPicker,130));list.Children.Add(sites);
 for(int i=0;i<3;i++){fields[i]=ReaderPanel.Field("");list.Children.Add(ReaderPanel.Row(labels[i],ReaderPanel.Well(fields[i]),130));}
 host.TextChanged+=delegate{var r=db.Elements("site").FirstOrDefault(x=>(string)x.Attribute("host")==host.Text);for(int i=0;i<3;i++)fields[i].Text=r==null?"":(string)r.Attribute(names[i])??"";};
 if(book!=null&&IsWeb((string)book.Attribute("file")))host.Text=new Uri((string)book.Attribute("file")).Host;
 var panel=new UI.StackPanel();
 panel.Children.Add(ReaderPanel.Caption("按域名提取正文"));
 panel.Children.Add(ReaderPanel.Card(list));
 panel.Children.Add(ReaderPanel.Note("只填域名，如 example.org。留空的规则使用自动识别。\n正文示例  //*[@id='content']      下一页示例  //a[@rel='next']\n过滤示例  //div[@class='ad']    保存后重新打开网页生效。"));
 d.Scroll.Content=panel;d.Body.Children.Add(d.Scroll);
 Action<bool> commit=remove=>{try{var domain=host.Text.Trim().ToLowerInvariant();if(Uri.CheckHostName(domain)==UriHostNameType.Unknown)throw new Exception("请填写域名，不含协议和路径。");
 var x=new XElement("site",new XAttribute("host",domain));for(int i=0;i<3&&!remove;i++){string q=fields[i].Text.Trim();if(q=="")continue;System.Xml.XPath.XPathExpression.Compile(q);x.SetAttributeValue(names[i],q);}
 db.Elements("site").Where(z=>(string)z.Attribute("host")==domain).Remove();if(!remove)db.Add(x);Save();d.Close();}catch(Exception ex){MessageBox.Show(d,ex.Message);}};
 d.ActionButton("删除规则",delegate{commit(true);},false,true);
 d.ActionButton("取消",d.Close);
 d.ActionButton("保存",delegate{commit(false);},true);d.ShowDialog();}
 void Browser(string initial){
 Stop();var d=new Form{Text="墨行 · 动态网页",Width=980,Height=710,StartPosition=FormStartPosition.CenterScreen};
 var view=new WebView2{Dock=DockStyle.Fill};var bar=new Panel{Dock=DockStyle.Top,Height=42,Padding=new Padding(6)};
 var url=new TextBox{Dock=DockStyle.Fill,Text=initial};var go=new Button{Text="前往",Dock=DockStyle.Right};var read=new Button{Text="提取正文",Dock=DockStyle.Right,Width=110,Enabled=false};
 bar.BackColor=Ui.Day?Color.FromArgb(241,244,249):Color.FromArgb(29,30,34);bar.Font=new Font("Microsoft YaHei UI",10);
 url.BackColor=Ui.Day?Color.White:Color.FromArgb(51,52,56);url.ForeColor=Ui.Day?Color.FromArgb(24,35,56):Color.WhiteSmoke;url.BorderStyle=BorderStyle.FixedSingle;
 foreach(var button in new[]{go,read}){
    button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=0;
    button.BackColor=button==read?(Ui.Day?Color.FromArgb(214,231,254):Color.FromArgb(44,60,88)):bar.BackColor;
    button.ForeColor=url.ForeColor;button.FlatAppearance.MouseOverBackColor=Ui.Day?Color.FromArgb(204,217,242):Color.FromArgb(57,65,82);
 }
 bar.Controls.AddRange(new Control[]{url,go,read});d.Controls.Add(view);d.Controls.Add(bar);d.AcceptButton=go;
 go.Click+=delegate{if(IsWeb(url.Text))view.Source=new Uri(url.Text);else MessageBox.Show(d,"请输入 http 或 https 地址。");};
 d.Shown+=async delegate{try{
 var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Path.GetDirectoryName(data),"Browser"));if(d.IsDisposed)return;
 await view.EnsureCoreWebView2Async(env);if(d.IsDisposed)return;
 view.CoreWebView2.NewWindowRequested+=(s,e)=>{e.Handled=true;if(IsWeb(e.Uri))view.Source=new Uri(e.Uri);};
 view.CoreWebView2.NavigationStarting+=(s,e)=>{if(!IsWeb(e.Uri)){e.Cancel=true;return;}read.Enabled=false;};
 view.NavigationCompleted+=(s,e)=>{url.Text=view.Source.AbsoluteUri;read.Enabled=e.IsSuccess;};
 if(IsWeb(initial))go.PerformClick();
 }catch(Exception ex){if(!d.IsDisposed)MessageBox.Show(d,ex.Message);}};
 read.Click+=async delegate{try{Uri u=view.Source;string json=await view.ExecuteScriptAsync("document.documentElement.outerHTML");if(d.IsDisposed||view.Source!=u)return;
 var html=new JavaScriptSerializer{MaxJsonLength=12000000}.Deserialize<string>(json);ReadHtml(html,u,false,false);d.Close();
 }catch(Exception ex){if(!d.IsDisposed)MessageBox.Show(d,ex.Message);}};
 using(d)d.ShowDialog(this);}
}

