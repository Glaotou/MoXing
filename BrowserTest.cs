using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
class BrowserTest{
 [STAThread]static int Main(){
 int result=1;
 using(var form=new Form{Opacity=0,ShowInTaskbar=false})
 using(var view=new WebView2())
 using(var timer=new Timer{Interval=18000}){
 form.Controls.Add(view);timer.Tick+=delegate{form.Close();};timer.Start();
 form.Shown+=async delegate{
 try{
 var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Path.GetTempPath(),"MoXingTest-"+Guid.NewGuid()));
 await view.EnsureCoreWebView2Async(env);
 view.NavigationCompleted+=async(s,e)=>{try{
 var html=await view.ExecuteScriptAsync("document.documentElement.outerHTML");
 if(html.Contains("DynamicTextOK")){Console.WriteLine("PASS WebView2 dynamic DOM");result=0;}}
 catch(Exception err){Console.WriteLine(err.Message);}finally{form.Close();}};
 view.NavigateToString("<article></article><script>document.querySelector('article').textContent=['Dynamic','Text','OK'].join('')</script>");
 }catch(Exception ex){Console.WriteLine(ex.Message);form.Close();}};
 Application.Run(form);return result;}}
}
