using System;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using H=HtmlAgilityPack;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

partial class Strip {
 static string LoadDocx(string path){
 try{
  using(var archive=ZipFile.OpenRead(path)){
   var entry=archive.GetEntry("word/document.xml");if(entry==null)throw new InvalidDataException("DOCX 中缺少 word/document.xml");
   if(entry.Length>64000000)throw new InvalidDataException("DOCX 正文超过 64 MB");
   using(var stream=entry.Open())using(var reader=System.Xml.XmlReader.Create(stream,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64000000})){
    var document=XDocument.Load(reader,LoadOptions.PreserveWhitespace);
    var body=document.Root.Elements().FirstOrDefault(e=>e.Name.LocalName=="body");
    if(body==null)throw new InvalidDataException("DOCX 正文结构无效");
    var result=new StringBuilder();
    foreach(var paragraph in body.Descendants().Where(e=>e.Name.LocalName=="p"&&!e.Ancestors().Any(a=>a.Name.LocalName=="p"))){
     var line=new StringBuilder();
     foreach(var node in paragraph.Descendants()){
      string name=node.Name.LocalName;
      if(name=="t")line.Append(node.Value);
      else if(name=="tab")line.Append('\t');
      else if(name=="br"||name=="cr")line.Append('\n');
     }
     string value=line.ToString().TrimEnd();
     if(value.Length>0)result.AppendLine(value);
    }
    if(result.Length==0)throw new InvalidDataException("DOCX 中没有可读文字");
    return result.ToString();
   }
  }
 }catch(Exception ex){throw new InvalidDataException("无法读取 DOCX："+ex.Message,ex);}
 }
 static void AppendPdfText(StringBuilder result,string text){
  string normalized=Regex.Replace((text??"").Replace("\r\n","\n").Replace('\r','\n').Replace('\u00A0',' '),@"(?<=[\u3400-\u9fff])[ \t]+(?=[\u3400-\u9fff])","");
  foreach(string raw in normalized.Split('\n')){
   string line=Regex.Replace(raw,@"[ \t]+"," ").Trim();
   if(line.Length>0)result.AppendLine(line);
  }
 }
 static string LoadPdf(string path){
  try{
   var options=new ParsingOptions{UseLenientParsing=true,SkipMissingFonts=true,UseActualText=true};
   var result=new StringBuilder();
   using(var document=PdfDocument.Open(path,options)){
    foreach(var page in document.GetPages()){
     string text=null;
     try{text=ContentOrderTextExtractor.GetText(page);}catch{text=page.Text;}
     AppendPdfText(result,text);
     if(result.Length>64000000)throw new InvalidDataException("PDF 可提取文字超过 64 MB");
    }
   }
   if(result.Length==0)throw new InvalidDataException("该 PDF 不含可提取文字，可能是扫描图片型 PDF；当前仅支持文字版 PDF");
   return result.ToString();
  }catch(Exception ex){
   if(ex.Message.StartsWith("该 PDF 不含可提取文字",StringComparison.Ordinal))throw;
   throw new InvalidDataException("无法读取文字版 PDF："+ex.Message,ex);
  }
 }
 static string LoadBook(string f){
 if(f.EndsWith(".docx",StringComparison.OrdinalIgnoreCase))return LoadDocx(f);
 if(f.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))return LoadPdf(f);
 if(!f.EndsWith(".epub",StringComparison.OrdinalIgnoreCase)){
 if(!Regex.IsMatch(f,@"\.(txt|log|md)$",RegexOptions.IgnoreCase))throw new Exception("请选择 TXT、MD、LOG、EPUB、DOCX、MOBI 或文字版 PDF。");
 try{return File.ReadAllText(f,new UTF8Encoding(false,true));}catch(DecoderFallbackException){return File.ReadAllText(f,Encoding.GetEncoding(54936));}
 }
 using(var zip=ZipFile.OpenRead(f)){
 long budget=64000000;
 var charged=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 Func<string,ZipArchiveEntry> entryFor=name=>{var entry=zip.GetEntry(name)??zip.GetEntry(name.Replace("/","\\"));if(entry==null)throw new Exception("EPUB 文件缺失或正文过大 "+name);if(charged.Add(entry.FullName)&&(budget-=entry.Length)<0)throw new Exception("EPUB 文件缺失或正文过大 "+name);return entry;};
 Func<string,XDocument> xml=name=>{var entry=entryFor(name);
 using(var stream=entry.Open())using(var r=System.Xml.XmlReader.Create(stream,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Ignore,XmlResolver=null,MaxCharactersInDocument=32000000}))return XDocument.Load(r);};
 string opf=(string)xml("META-INF/container.xml").Descendants().First(x=>x.Name.LocalName=="rootfile").Attribute("full-path");
 var doc=xml(opf);var map=doc.Descendants().Where(x=>x.Name.LocalName=="item").ToDictionary(x=>(string)x.Attribute("id"),x=>(string)x.Attribute("href"));
 var result=new StringBuilder();
 foreach(var item in doc.Descendants().Where(x=>x.Name.LocalName=="itemref")){
 string href=map[(string)item.Attribute("idref")];var path=new Uri(new Uri("https://book/"+opf),href);
 var entry=entryFor(Uri.UnescapeDataString(path.AbsolutePath.Substring(1)));
 using(var stream=entry.Open())using(var reader=new StreamReader(stream,Encoding.UTF8,true))AppendHtmlBook(reader.ReadToEnd(),result);
 }
 return result.ToString();
 }}
 static void AppendHtmlBook(string html,StringBuilder result){
 var doc=new H.HtmlDocument();doc.LoadHtml(html??"");
 var body=doc.DocumentNode.SelectSingleNode("//body")??doc.DocumentNode;
 var ignored=body.SelectNodes(".//script|.//style");if(ignored!=null)foreach(var node in ignored.ToList())node.Remove();
 var text=new StringBuilder();AppendHtmlText(body,text);
 foreach(string line in text.ToString().Replace("\r","").Split('\n')){
 string value=line.Trim();if(value.Length>0)result.AppendLine(value).AppendLine();
 }
 }
 static void AppendHtmlText(H.HtmlNode node,StringBuilder result){
 if(node==null)return;
 if(node.NodeType==H.HtmlNodeType.Text){result.Append(H.HtmlEntity.DeEntitize(node.InnerText));return;}
 if(node.NodeType!=H.HtmlNodeType.Document&&node.NodeType!=H.HtmlNodeType.Element)return;
 string name=(node.Name??"").ToLowerInvariant();if(name=="script"||name=="style")return;
 if(name=="br"){result.Append('\n');return;}
 foreach(var child in node.ChildNodes)AppendHtmlText(child,result);
 if(Regex.IsMatch(name,"^(p|div|li|h[1-6])$"))result.Append('\n');
 }
}
