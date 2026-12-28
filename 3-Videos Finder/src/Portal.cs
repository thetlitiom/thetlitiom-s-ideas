using System;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Text;
using System.IO;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Finder {
// Both controls use the same app-owned WebView2 profile. Remembered logins
// use a separate folder from temporary private sessions.
class Portal:Service {
 const string Home="https://www.bilibili.com/robots.txt";
 const string Passport="https://passport.bilibili.com/login";
 const string Nav=Base+"/x/web-interface/nav";
 internal WebView2 web,sign;
 internal Window login;
 internal Button confirm;
 internal TextBlock note;
 Button refresh;
 DispatcherTimer timer;
 bool busy,closed,ready,started;
 TaskCompletionSource<string> pending;
 string requestId;
 readonly CancellationTokenSource lifetime=new CancellationTokenSource();
 readonly bool remember;
 Grid host;
 internal Portal(bool rememberLogin=false){remember=rememberLogin;}
 internal bool Persistent {get{return remember;}}
 internal WebView2 NewView(){
  return new WebView2{CreationProperties=new CoreWebView2CreationProperties{UserDataFolder=Path.Combine(App.Root,remember?"SavedWebView":"WebView"),IsInPrivateModeEnabled=!remember}};
 }
 static void Configure(WebView2 view){
  var core=view.CoreWebView2;
  core.Settings.IsPasswordAutosaveEnabled=false;
  core.Settings.IsGeneralAutofillEnabled=false;
  core.NewWindowRequested+=(x,y)=>y.Handled=true;
 }
 void ConfigureReader(){
  Configure(web);
  web.CoreWebView2.NavigationStarting+=(s,e)=>{if(e.Uri!=Home)e.Cancel=true;};
  web.CoreWebView2.WebMessageReceived+=(s,e)=>{
   var reply=pending;
   if(reply==null||e.Source!=Home)return;
   string text;try{text=e.TryGetWebMessageAsString();}catch{return;}
   if(text!=null&&text.StartsWith(requestId,StringComparison.Ordinal))reply.TrySetResult(text.Substring(requestId.Length));
  };
 }
 internal async Task Attach(Grid panel){
  if(!remember||closed)throw new InvalidOperationException();
  if(web!=null&&web.CoreWebView2!=null)return;
  host=panel;
  if(web==null){
   web=NewView();web.Focusable=false;web.IsHitTestVisible=false;
   host.Children.Add(web);
  }
  await Deadline(web.EnsureCoreWebView2Async(),10000,lifetime.Token);
  lifetime.Token.ThrowIfCancellationRequested();
  ConfigureReader();
 }
 internal async Task<bool> Restore(Grid panel){
  using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
   timeout.CancelAfter(15000);
   await Attach(panel);
   await Prepare(timeout.Token);
   var raw=await ReadPage(Nav,timeout.Token);
   timeout.Token.ThrowIfCancellationRequested();
   return AcceptLogin(raw);
  }
 }
 internal async Task Forget(Grid panel){
  await Attach(panel);
  await Deadline(web.CoreWebView2.Profile.ClearBrowsingDataAsync(),12000,lifetime.Token);
  Logged=false;Nickname=null;
 }
 internal string Nickname {get;private set;}
 internal bool AcceptLogin(string text){
  Nickname=null;
  Logged=false;
  Map nav;
  try{nav=Helpers.Json().Deserialize<Map>(text);}catch{throw new Halt("登录状态返回异常，请重试。");}
  if(nav.Str("code")=="-101")return false;
  if(nav.Str("code")!="0")throw new Halt("B 站未能确认登录（"+nav.Str("code")+"），请稍后重试。");
  var flag=nav.Sub("data").Str("isLogin");
  if(flag.Equals("true",StringComparison.OrdinalIgnoreCase)||flag=="1"){
   object name;
   if(nav.Sub("data").TryGetValue("uname",out name)&&name is string)
    Nickname=System.Text.RegularExpressions.Regex.Replace((string)name,@"[\p{Cc}\p{Zl}\p{Zp}]+"," ").Trim();
   Logged=true;
   return true;
  }
  if(flag.Equals("false",StringComparison.OrdinalIgnoreCase)||flag=="0")return false;
  throw new Halt("登录状态尚未返回，请重试。");
 }
 internal static async Task Deadline(Task task,int ms,CancellationToken token){
  using(var cancel=CancellationTokenSource.CreateLinkedTokenSource(token)){
   var timeout=Task.Delay(ms,cancel.Token);
   if(await Task.WhenAny(task,timeout)!=task){
    token.ThrowIfCancellationRequested();
    throw new TimeoutException();
   }
   cancel.Cancel();
   await task;
  }
 }
 public bool Login(Window w) {
  login=new Window{Title="登录哔哩哔哩 · 视频寻找酱",Width=Math.Min(990,w.Width),Height=Math.Min(720,w.Height),Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Icon=w.Icon,FontFamily=w.FontFamily,FontSize=14};
  var pane=new DockPanel();login.Content=pane;
  var top=new DockPanel{Margin=new Thickness(14)};
  confirm=new Button{Content="检查登录状态",Padding=new Thickness(14,8,14,8),IsEnabled=false};
  refresh=new Button{Content="刷新登录页",Padding=new Thickness(12,8,12,8),Margin=new Thickness(8,0,8,0)};
  DockPanel.SetDock(confirm,Dock.Right);top.Children.Add(confirm);
  DockPanel.SetDock(refresh,Dock.Right);top.Children.Add(refresh);
  note=new TextBlock{Text="正在打开 B 站登录页…",VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
  top.Children.Add(note);DockPanel.SetDock(top,Dock.Top);pane.Children.Add(top);
  var grid=new Grid();pane.Children.Add(grid);
  web=NewView();web.Width=1;web.Height=1;web.IsHitTestVisible=false;web.Focusable=false;
  sign=NewView();grid.Children.Add(web);grid.Children.Add(sign);
  timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
  timer.Tick+=async (s,e)=>await Check(false);
  login.Loaded+=async (s,e)=>await Begin();
  login.Closed+=(s,e)=>{timer.Stop();lifetime.Cancel();};
  confirm.Click+=async (s,e)=>await Check(true);
  refresh.Click+=async (s,e)=>{
   if(!started){await Begin();return;}
   if(busy)return;
   try{sign.CoreWebView2.Navigate(Passport);note.Text="请在下方完成登录，成功后将自动返回。";timer.Start();}
   catch{note.Text="无法打开登录页，请关闭窗口后重试。";}
  };
  login.ShowDialog();
  return Logged;
 }
 async Task Begin(){
  if(busy||closed)return;
  busy=true;refresh.IsEnabled=false;
  try{
   await Deadline(Task.WhenAll(sign.EnsureCoreWebView2Async(),web.EnsureCoreWebView2Async()),12000,lifetime.Token);
   if(closed||!login.IsVisible)return;
   Configure(sign);
   ConfigureReader();
   if(remember&&!App.HasSavedLogin)
    await Deadline(web.CoreWebView2.Profile.ClearBrowsingDataAsync(),12000,lifetime.Token);
   if(closed||!login.IsVisible)return;
   sign.CoreWebView2.NavigationStarting+=(x,y)=>{
    Uri u;
    if(!Uri.TryCreate(y.Uri,UriKind.Absolute,out u)||u.Scheme!="https"||
       !(u.Host.EndsWith(".bilibili.com",StringComparison.OrdinalIgnoreCase)||u.Host=="bilibili.com"||
         (u.Host=="passport.biligame.com"&&u.AbsolutePath.StartsWith("/x/passport-login/web/crossDomain",StringComparison.Ordinal))))y.Cancel=true;
   };
   sign.CoreWebView2.NavigationCompleted+=(s,e)=>{
    if(!closed&&!Logged&&login.IsVisible&&!e.IsSuccess&&e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled)
     note.Text="登录页加载失败，可点「刷新登录页」重试。";
   };
   started=true;
   sign.CoreWebView2.Navigate(Passport);
   note.Text="请在下方完成登录，成功后将自动返回。";
   timer.Start();
  }catch(TimeoutException){note.Text="浏览器启动超时，请刷新登录页重试。";}
  catch{note.Text="浏览器启动失败，请检查 Microsoft Edge WebView2 运行时。";}
  finally{busy=false;confirm.IsEnabled=started;refresh.IsEnabled=true;}
 }
 async Task Prepare(CancellationToken ct){
  if(ready)return;
  var loaded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  var core=web.CoreWebView2;
  ulong id=0;
  EventHandler<CoreWebView2NavigationStartingEventArgs> start=(s,e)=>{if(e.Uri==Home)id=e.NavigationId;};
  EventHandler<CoreWebView2NavigationCompletedEventArgs> finish=(s,e)=>{if(id!=0&&e.NavigationId==id)loaded.TrySetResult(e.IsSuccess);};
  core.NavigationStarting+=start;
  core.NavigationCompleted+=finish;
  try{
   core.Navigate(Home);
   await Deadline(loaded.Task,6500,ct);
   if(!loaded.Task.Result)throw new Halt("无法连接 B 站，请重试。");
   ready=true;
  }finally{core.NavigationStarting-=start;core.NavigationCompleted-=finish;}
 }
 internal async Task Check(bool manual){
  if(closed||busy||Logged||!started||!login.IsVisible)return;
  busy=true;timer.Stop();confirm.IsEnabled=refresh.IsEnabled=false;
  if(manual)note.Text="正在确认登录状态，最多等待 8 秒…";
  int retrySeconds=0;
  using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
   timeout.CancelAfter(8000);
   try{
    await Prepare(timeout.Token);
    var raw=await ReadPage(Nav,timeout.Token);
    if(closed||!login.IsVisible)return;
    if(AcceptLogin(raw)){
     note.Text="已登录，正在返回检索窗口。";
     login.Hide();
     sign.Dispose();sign=null;
     return;
    }
    if(manual)note.Text="B 站暂未确认登录。请在页面完成验证，程序会自动再次检查。";
    retrySeconds=4;
   }catch(Exception ex){
    if(!closed&&login.IsVisible){
     ready=false;
     if(ex is TimeoutException||ex is OperationCanceledException||ex.Message.Contains("NETWORK")){
      retrySeconds=8;
      note.Text="登录检查超时或网络中断。页面已保留，将自动重试，也可手动检查。";
     }else note.Text=ex is Halt?ex.Message:"登录检查失败，请点「检查登录状态」重试。";
    }
   }finally{
    busy=false;
    if(!closed&&!Logged&&login.IsVisible){
     confirm.IsEnabled=refresh.IsEnabled=true;
     if(retrySeconds!=0){timer.Interval=TimeSpan.FromSeconds(retrySeconds);timer.Start();}
    }
   }
  }
 }
 async Task<string> ReadPage(string url,CancellationToken ct){
  if(!url.StartsWith(Base+"/x/",StringComparison.Ordinal)||pending!=null)throw new InvalidOperationException();
  ct.ThrowIfCancellationRequested();
  requestId=Guid.NewGuid().ToString("N");
  var reply=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
  pending=reply;
  try{
   string body=url==Nav?"let v=await res.json(),d=v.data||{};send(JSON.stringify({code:v.code,data:{isLogin:d.isLogin,uname:d.isLogin&&typeof d.uname==='string'?d.uname:''}}))":"send(await res.text())";
   var js="(async()=>{let send=s=>window.chrome.webview.postMessage('"+requestId+"'+s);try{let res=await fetch("+Helpers.Json().Serialize(url)+",{credentials:'include',cache:'no-store',redirect:'error',signal:AbortSignal.timeout("+(url==Nav?7000:16000)+")});if(!res.ok){send('HTTP '+res.status);return;}"+body+"}catch(e){send('NETWORK')}})();";
   var script=web.CoreWebView2.ExecuteScriptAsync(js);
   await Deadline(Task.WhenAny(script,reply.Task),7000,ct);
   if(script.IsFaulted)await script;
   await Deadline(reply.Task,18000,ct);
   string text=await reply.Task;
   if(text=="NETWORK"||text.StartsWith("HTTP "))throw new Halt("B 站连接失败（"+text+"），请稍后重试。");
   return text;
  }finally{pending=null;}
 }
 public override void Start(){}
 DateTime next;
 public override byte[] Fetch(string url){
  if(url.StartsWith(Base+"/x/v1/dm/"))return base.Fetch(url);
  int wait=(int)Math.Max(0,(next-DateTime.UtcNow).TotalMilliseconds);
  if(wait>0)Token.WaitHandle.WaitOne(wait);
  Token.ThrowIfCancellationRequested();next=DateTime.UtcNow.AddMilliseconds(1500);
  var task=web.Dispatcher.Invoke<Task<string>>(()=>ReadPage(url,Token));
  try{return Encoding.UTF8.GetBytes(task.GetAwaiter().GetResult());}
  catch(TimeoutException){throw new Halt("登录页面请求超时，请稍后继续。");}
 }
 public override void Close(){
  if(closed)return;
  closed=true;Logged=false;Nickname=null;if(timer!=null)timer.Stop();lifetime.Cancel();
  if(host!=null&&web!=null)host.Children.Remove(web);
  if(web!=null)web.Dispose();if(sign!=null)sign.Dispose();
  if(login!=null&&login.IsLoaded)login.Close();
 }
}
}
