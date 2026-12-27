using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Net;
using System.IO;
using System.Windows.Forms;
using System.Xml.Linq;
using Microsoft.VisualBasic;
partial class Strip{
 static bool IsWeb(string url){Uri u;return Uri.TryCreate(url,UriKind.Absolute,out u)&&(u.Scheme=="http"||u.Scheme=="https");}
 string NextUrl{get{return book==null?null:(string)book.Attribute("next");}}
 void NextWeb(){if(NextUrl!=null)Web(NextUrl,false,false);else MessageBox.Show(this,"没有找到下一页链接");}
 void OpenWebAddress(){var u=PromptText("输入公开网页地址","网页阅读","https://");if(u!="")Web(u,false,false);}
 void OpenDynamicPage(){Browser(book!=null&&IsWeb((string)book.Attribute("file"))?(string)book.Attribute("file"):"https://");}
 void ToggleFavorite(){book.SetAttributeValue("fav",book.Attribute("fav")==null?"1":null);Save();}
 void SearchNovel(){string q=PromptText("输入书名或作者","小说搜索");if(q.Trim()!="")System.Diagnostics.Process.Start("https://www.bing.com/search?q="+Uri.EscapeDataString(q+" 小说"));}
 static string Plain(string html){
 var flags=RegexOptions.IgnoreCase|RegexOptions.Singleline;
 html=Regex.Replace(html,@"<(script|style|nav|footer|head|noscript)\b[^>]*>.*?</\1\s*>","",flags,TimeSpan.FromSeconds(2));
 html=Regex.Replace(html,@"<\s*(br|/p|/div|/li|/h[1-6])\b[^>]*>","\n",flags);
 return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html,@"<[^>]{1,4000}>","")).Replace("\0",""),@"[ \t\r]*\n\s*","\n").Trim();}
 static string NextLink(string html,Uri u){
 foreach(Match m in Regex.Matches(html,@"<a\b[^>]*?href\s*=\s*['""]([^'""]+)['""][^>]*>(.*?)</a>",RegexOptions.IgnoreCase|RegexOptions.Singleline,TimeSpan.FromSeconds(2))){
 Uri n;if(Regex.IsMatch(Plain(m.Groups[2].Value),@"下一[页章節节]|^next\b",RegexOptions.IgnoreCase)&&Uri.TryCreate(u,WebUtility.HtmlDecode(m.Groups[1].Value),out n)&&n.Authority==u.Authority&&n.Scheme==u.Scheme&&n.GetLeftPart(UriPartial.Query)!=u.GetLeftPart(UriPartial.Query))return n.AbsoluteUri;}return null;}
 bool loading;
 async void Web(string url,bool play,bool speak){
 if(loading)return;if(!IsWeb(url)){MessageBox.Show(this,"请输入 http 或 https 网址");return;}
 loading=true;Stop();var old=book;
 try{
 var req=(HttpWebRequest)WebRequest.Create(url);req.UserAgent="MoXing/2.0";req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
 if(!String.IsNullOrWhiteSpace(opt.网页代理))req.Proxy=new WebProxy(opt.网页代理);
 using(var timeout=new System.Threading.CancellationTokenSource(20000))
 using(timeout.Token.Register(req.Abort))
 using(var resp=await req.GetResponseAsync())
 using(var stream=resp.GetResponseStream())
 using(var buf=new MemoryStream()){
 var bytes=new byte[16384];int n;while((n=await stream.ReadAsync(bytes,0,bytes.Length))>0){buf.Write(bytes,0,n);if(buf.Length>5000000)throw new Exception("网页超过 5 MB");}
 if(IsDisposed||old!=book)return;
 var raw=buf.ToArray();string header=resp.ContentType+Encoding.ASCII.GetString(raw,0,Math.Min(raw.Length,4096));
 string html=(Regex.IsMatch(header,@"charset\s*=\s*['""]?gb",RegexOptions.IgnoreCase)?Encoding.GetEncoding(54936):Encoding.UTF8).GetString(raw);
 ReadHtml(html,resp.ResponseUri,play,speak);
 }}catch(Exception e){if(!IsDisposed)MessageBox.Show(this,"网页读取失败\n"+e.Message);}finally{loading=false;}}
 static int U(byte[] b,int p){return b[p]*256+b[p+1];}
 static int L(byte[] b,int p){return checked(U(b,p)*65536+U(b,p+2));}
 static string Mobi(string file){
 byte[] b=File.ReadAllBytes(file);int h=L(b,78),kind=U(b,h),count=U(b,h+8);
 if(Encoding.ASCII.GetString(b,h+16,4)!="MOBI"||U(b,h+12)!=0||kind!=1&&kind!=2||count>=U(b,76))throw new Exception("仅支持未加密的普通 MOBI 和 PalmDOC 压缩正文");
 int length=L(b,h+4);if(length>64000000)throw new Exception("正文过大");byte[] output=new byte[length];int k=0;
 for(int r=1;r<=count&&k<length;r++){
 int i=L(b,78+r*8),end=r+1<U(b,76)?L(b,86+r*8):b.Length;int begin=k;
 while(i<end&&k<length&&k-begin<4096){
 int a=b[i++];if(kind==1||a==0||a>=9&&a<128)output[k++]=(byte)a;
 else if(a<9){while(a-->0&&k<length)output[k++]=b[i++];}
 else if(a>=192){output[k++]=32;if(k<length)output[k++]=(byte)(a^128);}
 else{int code=(a&63)*256+b[i++],off=code>>3;if(off==0||off>k-begin)throw new Exception("MOBI 压缩记录异常");for(int j=0;j<(code&7)+3&&k<length;j++){output[k]=output[k-off];k++;}}
 }}
 return Plain(Encoding.GetEncoding(L(b,h+28)==65001?65001:1252).GetString(output,0,k));}
}
