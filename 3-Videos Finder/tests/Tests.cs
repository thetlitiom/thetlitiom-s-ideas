using System;
using System.Net;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
namespace Finder {
class Tests{
 static void Check(bool pass,string msg){if(!pass)throw new Exception(msg);Console.WriteLine("PASS " +msg);}
 static void Render(App app,string name){
  var win=app.W;
  var c=(FrameworkElement)win.Content;
  var size=new Size(1090,716);
  c.Measure(size);c.Arrange(new Rect(size));c.UpdateLayout();
  var b=new RenderTargetBitmap(1090,716,96,96,PixelFormats.Pbgra32);b.Render(c);
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(b));
  using(var f=File.Create(name+".png"))encoder.Save(f);
 }
 static void Click(App app,string n){app.C<Button>(n).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 static async Task WaitFor(Func<bool> test,string label){
  for(int i=0;i<300&&!test();i++)await Task.Delay(100);
  Check(test(),label);
 }
 static async Task PortalTest(App app,bool remember=false){
  var owner=app.W;owner.Opacity=0;owner.ShowActivated=false;owner.ShowInTaskbar=false;owner.Show();
  var p=new Portal(remember);
  app.C<CheckBox>("Remember").IsChecked=remember;
  var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
  var begin=owner.Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(async ()=>{
   try{
    p.login.Opacity=0;p.login.ShowInTaskbar=false;
    await WaitFor(()=>p.confirm.IsEnabled,"both views initialized");
    Check(p.web.CoreWebView2.Profile.IsInPrivateModeEnabled==!remember&&p.sign.CoreWebView2.Profile.IsInPrivateModeEnabled==!remember,"expected browser privacy mode");
    await p.Check(true);
    Console.WriteLine(p.note.Text);
    Check(!p.Logged&&p.confirm.IsEnabled&&p.login.IsVisible&&p.note.Text.Contains("暂未"),"guest remains on login page");
    Check(p.sign.Source.Host!="www.bilibili.com"||p.sign.Source.AbsolutePath!="/robots.txt","no visible redirect");
    var shared=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    p.sign.CoreWebView2.NavigationCompleted+=(s,e)=>{if(p.sign.Source.AbsolutePath=="/robots.txt"&&e.IsSuccess)shared.TrySetResult(true);};
    p.sign.CoreWebView2.Navigate("https://www.bilibili.com/robots.txt");
    await Portal.Deadline(shared.Task,5000,System.Threading.CancellationToken.None);
    await p.sign.CoreWebView2.ExecuteScriptAsync("localStorage.setItem('finder_test_shared','fixture')");
    Check((await p.web.CoreWebView2.ExecuteScriptAsync("localStorage.getItem('finder_test_shared')"))=="\"fixture\"","browser storage shared between controls");
    var core=p.web.CoreWebView2;
    core.AddWebResourceRequestedFilter(Service.Base+"/x/web-interface/nav*",CoreWebView2WebResourceContext.All);
    bool allow=false;
    core.WebResourceRequested+=(s,e)=>{
     if(!e.Request.Uri.StartsWith(Service.Base+"/x/web-interface/nav"))return;
     var body=new MemoryStream(Encoding.UTF8.GetBytes("{\"code\":0,\"data\":{\"isLogin\":true,\"uname\":\"海盐汽水_42\"}}"));
     var response=core.Environment.CreateWebResourceResponse(body,200,"OK","Content-Type: application/json\r\nAccess-Control-Allow-Origin: https://www.bilibili.com\r\nAccess-Control-Allow-Credentials: true\r\nCache-Control: no-store");
     if(allow)e.Response=response;
     else {var defer=e.GetDeferral();Task.Delay(10000).ContinueWith(_=>owner.Dispatcher.BeginInvoke(new Action(()=>{try{defer.Complete();}catch{}})));}
    };
    var before=DateTime.UtcNow;
    await p.Check(true);
    Console.WriteLine(p.note.Text);
    Check(!p.Logged&&p.confirm.IsEnabled&&p.login.IsVisible&&(DateTime.UtcNow-before).TotalSeconds<9.5,"deadline and retry enabled");
    allow=true;
    await WaitFor(()=>p.Logged,"timer detects simulated sign-in automatically");
    Console.WriteLine(p.note.Text);
    Check(p.Logged&&!p.login.IsVisible,"simulated status closes modal");
    done.TrySetResult(true);
   }catch(Exception e){done.TrySetException(e);if(p.login.IsVisible)p.login.Close();}
  }));
  try{
   await app.LoginWith(p);
   await begin.Task;
   await done.Task;
   Check(p.Logged,"returned from ShowDialog");
   Check(App.HasSavedLogin==remember,"remember setting only with opt-in");
   Check(app.C<TextBlock>("Identity").Text=="已登录  ·  海盐汽水_42","WebView2 nickname in main window");
   var info=await Task.Run(()=>p.Api("/x/web-interface/view?bvid=BV1yYWfeZE1x"));
   Check(info.Str("bvid")=="BV1yYWfeZE1x","browser requests after modal hidden");
   if(remember){
    Check(File.ReadAllText(App.Preference)=="enabled","preference carries no account details");
    Check(app.C<Button>("Login").Content.ToString()=="退出并忘记","forget action visible");
    Render(app,"remembered");
    return;
   }
   Click(app,"Login");
   Check(app.C<TextBlock>("Identity").Text=="游客模式"&&p.Nickname==null,"disconnect clears display name");
  }finally{p.Close();}
 }
 static async Task RestartTest(App app){
  Check(App.HasSavedLogin&&app.C<CheckBox>("Remember").IsChecked==true,"setting restored after process exit");
  var host=new Grid();
  var owner=new Window{Opacity=0,ShowActivated=false,ShowInTaskbar=false,Content=host,Width=80,Height=80};owner.Show();
  var portal=new Portal(true);
  await portal.Attach(host);
  var core=portal.web.CoreWebView2;
  Check(!core.Profile.IsInPrivateModeEnabled,"saved profile reopened");
  core.AddWebResourceRequestedFilter(Service.Base+"/x/web-interface/nav*",CoreWebView2WebResourceContext.All);
  core.WebResourceRequested+=(s,e)=>{
   if(!e.Request.Uri.StartsWith(Service.Base+"/x/web-interface/nav"))return;
   var body=new MemoryStream(Encoding.UTF8.GetBytes("{\"code\":0,\"data\":{\"isLogin\":true,\"uname\":\"重新验证的昵称\"}}"));
   e.Response=core.Environment.CreateWebResourceResponse(body,200,"OK","Content-Type: application/json\r\nAccess-Control-Allow-Origin: https://www.bilibili.com\r\nAccess-Control-Allow-Credentials: true\r\nCache-Control: no-store");
  };
  await app.RestoreSaved(portal);
  Check(portal.Logged&&app.C<TextBlock>("Identity").Text.Contains("重新验证的昵称"),"restored only after simulated validation");
  Check((await core.ExecuteScriptAsync("localStorage.getItem('finder_test_shared')"))=="\"fixture\"","profile data persisted across processes");
  Click(app,"Login");
  await WaitFor(()=>app.C<Button>("Login").IsEnabled&&!App.HasSavedLogin,"forget finishes");
  Check(app.C<CheckBox>("Remember").IsChecked==false&&app.C<TextBlock>("Identity").Text=="游客模式","forgotten in UI");
  var blank=new Portal(true);
  await blank.Attach(host);
  Check(!await blank.Restore(host),"real guest after clearing");
  Check((await blank.web.CoreWebView2.ExecuteScriptAsync("localStorage.getItem('finder_test_shared')"))=="null","forgotten browser data");
  blank.Close();
  File.WriteAllText(App.Preference,"enabled");
  var expired=new App();expired.Init();expired.W.Opacity=0;expired.W.ShowActivated=false;expired.W.ShowInTaskbar=false;expired.W.Show();
  await WaitFor(()=>expired.C<TextBlock>("Identity").Text.Contains("过期"),"automatic startup detects expired session");
  Check(!App.HasSavedLogin&&expired.C<Button>("Go").IsEnabled,"expired session allows guest search");
  expired.W.Close();
 }
 [STAThread] public static int Main(string[] args){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var application=new Application();
  App.Root=Path.Combine(Environment.CurrentDirectory,"test-"+Guid.NewGuid().ToString("N"));
  if(args.Length==2&&(args[0]=="save"||args[0]=="restore"))App.Root=Path.Combine(Environment.CurrentDirectory,"remember-test-"+Guid.Parse(args[1]).ToString("N"));
  var rc=0;
  application.Startup+=async (sender,e)=>{
   try{
    var app=new App();app.Init();
    Render(app,"empty");
    if(args.Contains("save")){await PortalTest(app,true);return;}
    if(args.Contains("restore")){await RestartTest(app);return;}
    Check(app.C<CheckBox>("Remember").IsChecked==false&&!App.HasSavedLogin,"default is temporary login");
    if(args.Contains("login")){await PortalTest(app);return;}
    if(args.Contains("portal")){
     var view=new Microsoft.Web.WebView2.Wpf.WebView2{
      CreationProperties=new Microsoft.Web.WebView2.Wpf.CoreWebView2CreationProperties{
       UserDataFolder=Path.Combine(App.Root,"WebView"),IsInPrivateModeEnabled=true}};
     var w=new Window{Opacity=0,ShowActivated=false,ShowInTaskbar=false,Content=view,Width=360,Height=280};
     w.Show();
     try{
      await view.EnsureCoreWebView2Async();
      Check(view.CoreWebView2.Profile.IsInPrivateModeEnabled,"private mode");
      var message=new TaskCompletionSource<string>();
      view.CoreWebView2.WebMessageReceived+=(x,y)=>message.TrySetResult(y.TryGetWebMessageAsString());
      var loaded=new TaskCompletionSource<bool>();
      view.CoreWebView2.NavigationCompleted+=(x,y)=>loaded.TrySetResult(y.IsSuccess);
      view.CoreWebView2.Navigate("https://www.bilibili.com/robots.txt");
      await Task.WhenAny(loaded.Task,Task.Delay(16000));
      Check(loaded.Task.IsCompleted&&loaded.Task.Result,"browser page "+view.Source.Host);
      await view.CoreWebView2.ExecuteScriptAsync("Promise.all(['/x/web-interface/nav','/x/web-interface/search/type?keyword=sky&search_type=video','/x/v2/reply?type=1&oid=170001&pn=1'].map(async path=>{try{let r=await fetch('https://api.bilibili.com'+path,{credentials:'include'});return (await r.json()).code}catch(e){return 'error'}})).then(codes=>window.chrome.webview.postMessage(codes.join(',')))");
      await Task.WhenAny(message.Task,Task.Delay(16000));
      Check(message.Task.IsCompleted,"browser to Bilibili");
      Console.WriteLine("Guest response codes "+message.Task.Result);
     }finally{view.Dispose();w.Close();}
     return;
    }
    Check(App.Load("Detail").FindName("Hits")!=null,"detail");
    var o=new Options{Query="木星,木星，地球",Dan="星球，Earth",Limit=20,Pages=1,Parts=1,UseComment=true,UseDan=true,Order="totalrank"};
    o.Validate();Check(o.Queries.Length==2&&o.Match("EARTH",o.DM)=="Earth","OR");
    o.All=true;Check(o.Match("EARTH",o.Replies)==""&&o.Match("EARTH星球",o.DM)!="","AND and inherited keywords");
    var svc=new Service();var scan=new Scan{V=new Video{Id="BV1yYWfeZE1x",Title="=1+1"}};
    svc.ParseDan(Encoding.UTF8.GetBytes("<i><d p='65.4,a'>earth星球</d><d p='5,a'>earth</d></i>"),scan,o,2);
    Check(scan.Dan==2&&scan.Hits.Count==1&&scan.Hits[0].Link.EndsWith("?p=2&t=65"),"time link");
    var c=Helpers.Json().Deserialize<Dictionary<string,object>>("{\"rpid\":23,\"content\":{\"message\":\"星球Earth\"},\"replies\":[{\"rpid\":24,\"content\":{\"message\":\"Earth 星球\"}}]}");
    var seen=new HashSet<string>();svc.AddComment(scan,o,c,seen,false);svc.AddComment(scan,o,c,seen,false);
    Check(scan.Comments==2&&scan.Hits.Count==3&&scan.Hits[2].Kind=="楼中楼","comments and nested previews");
    Check(scan.DanHits==1&&scan.CommentHits==2&&scan.Total==3,"separate counts include nested replies once");
    Helpers.Export("demo.csv",new[]{scan},false);
    Check(File.ReadAllText("demo.csv").Contains("'=1+1"),"CSV");
    var j=new Job{Opt=o};o.Query="BV1yYWfeZE1x,https://www.bilibili.com/video/BV1yYWfeZE1x/";
    svc.More(j);svc.More(j);Check(j.Queue.Count==1,"BV dedup");
    Check(app.W.FindName("Sample")==null,"no sample button");
    var portal=new Portal();
    Check(!portal.AcceptLogin("{\"code\":-101}")&&!portal.AcceptLogin("{\"code\":0,\"data\":{\"isLogin\":false,\"uname\":\"其他用户\"}}")&&portal.Nickname==null,"ignore nickname when logged out");
    Check(portal.AcceptLogin("{\"code\":0,\"data\":{\"isLogin\":true}}"),"login with missing name");
    app.SetSession(portal);
    var label=app.C<TextBlock>("Identity");
    Check(label.Text=="已登录（未获取到昵称）","missing nickname fallback");
    Click(app,"Login");
    var account=new Portal();
    account.AcceptLogin("{\"code\":0,\"data\":{\"isLogin\":true,\"uname\":\"  海盐汽水_42  \"}}");
    app.SetSession(account);
    Check(label.Text=="已登录  ·  海盐汽水_42"&&label.ToolTip.ToString()==label.Text,"nickname and tooltip");
    Render(app,"nickname");
    var other=new Portal();
    var longName=new string('星',65);
    other.AcceptLogin("{\"code\":0,\"data\":{\"isLogin\":true,\"uname\":\""+longName+"\"}}");
    app.SetSession(other);
    Render(app,"nickname-long");
    Check(label.ToolTip.ToString().EndsWith(longName)&&label.ActualWidth<=320&&!label.Text.Contains("海盐")&&account.Nickname==null,"long nickname and account change");
    Click(app,"Login");
    Check(label.Text=="游客模式"&&label.ToolTip==null&&!other.Logged&&other.Nickname==null,"logout resets old name");
    try{await Portal.Deadline(new TaskCompletionSource<bool>().Task,100,System.Threading.CancellationToken.None);throw new Exception("no timeout");}catch(TimeoutException){Check(true,"unresponsive browser deadline");}
    Check(Helpers.Json().Deserialize<Options>("{}").Minimum==1,"old task default");
    o.Minimum=0;try{o.Validate();throw new InvalidOperationException();}catch(Exception ex){Check(ex.Message.Contains("最小匹配数"),"invalid minimum");}
    o.Minimum=3;
    var trial=new App();trial.Init();trial.job=new Job{Opt=o};
    trial.Add(scan);
    trial.Add(new Scan{V=new Video{Id="BV1ez4y1N7MU"},Dan=20,Comments=10,Hits=scan.Hits.Take(2).ToList()});
    Check(trial.matches.Count==1&&trial.matches[0].Total==3&&!trial.results[1].Qualified,"per-video inclusive minimum");
    Helpers.Export("filtered.csv",trial.results,false);
    Check(File.ReadAllLines("filtered.csv").Length==4,"CSV excludes under-threshold videos");
    trial.C<TextBox>("Minimum").Text="4";Check(trial.matches.Count==0,"raise filter");
    trial.C<TextBox>("Minimum").Text="2";Check(trial.matches.Count==2,"lower filter");
    var list=trial.C<ListBox>("Rows");
    var order=trial.C<ComboBox>("ResultOrder");
    var high=new Scan{V=new Video{Id="BV1234567890",Title="测试视频甲"},Dan=38,Comments=2,Hits=Enumerable.Repeat(scan.Hits[0],12).ToList()};
    var tied=new Scan{V=new Video{Id="BV1234567891",Title="测试视频乙"},Dan=18,Comments=32,Hits=scan.Hits.ToList()};
    var low=new Scan{V=new Video{Id="BV1234567892",Title="测试视频丙"},Dan=10,Comments=2,Hits=scan.Hits.Take(1).ToList()};
    trial.Add(high);trial.Add(tied);trial.Add(low);trial.Update();
    Check(list.Items.Cast<Scan>().SequenceEqual(trial.matches),"default scan order");
    order.SelectedIndex=1;
    Check(list.Items.Cast<Scan>().Select(x=>x.Total).SequenceEqual(new[]{12,3,3,2})&&list.Items[1]==scan&&list.Items[2]==tied,"numeric descending with stable ties");
    Check(trial.results[0]==scan&&trial.results[2]==high,"preserves checkpoint order");
    var next=new Scan{V=new Video{Id="BV1234567893",Title="测试视频丁"},Dan=350,Comments=46,Hits=Enumerable.Repeat(scan.Hits[1],21).ToList()};
    trial.Add(next);trial.Update();
    Check(list.Items[0]==next,"newly scanned videos automatically ranked");
    Check(trial.C<TextBlock>("DanHits").Text=="16"&&trial.C<TextBlock>("CommentHits").Text=="26","summary includes all scans separately");
    trial.ExportCurrent("ranked.csv");
    Check(File.ReadAllLines("ranked.csv")[1].Contains(next.V.Id)&&File.ReadAllLines("ranked.csv")[22].Contains(high.V.Id),"hit CSV follows displayed order");
    Click(trial,"Log");
    Check(list.Items.Cast<Scan>().Select(x=>x.Total).SequenceEqual(new[]{21,12,3,3,2,1}),"scan log includes below-threshold entries");
    trial.ExportCurrent("ranked-log.csv");
    Check(File.ReadAllLines("ranked-log.csv").Last().Contains(low.V.Id),"scan CSV follows displayed order");
    trial.C<TextBox>("Minimum").Text="3";Click(trial,"Matches");
    Check(list.Items.Cast<Scan>().Select(x=>x.Total).SequenceEqual(new[]{21,12,3,3}),"order after threshold and tab changes");
    Render(trial,"ranked");
    trial.C<TextBox>("Minimum").Text="2";
    Check(list.Items.Cast<Scan>().Select(x=>x.Total).SequenceEqual(new[]{21,12,3,3,2}),"filter rebuild maintains ranking");
    order.SelectedIndex=2;
    Check(list.Items.Cast<Scan>().Select(x=>x.DanHits).SequenceEqual(new[]{12,1,1,1,0})&&list.Items[0]==high&&list.Items[1]==scan,"rank by danmaku with stable ties");
    trial.ExportCurrent("dan.csv");
    Check(File.ReadAllLines("dan.csv")[1].EndsWith("\"12\",\"0\""),"danmaku ranking exported");
    order.SelectedIndex=3;
    Check(list.Items.Cast<Scan>().Select(x=>x.CommentHits).SequenceEqual(new[]{21,2,2,1,0})&&list.Items[1]==scan&&list.Items[2]==tied,"switch directly to comments with nested replies");
    Click(trial,"Log");
    Check(list.Items.Cast<Scan>().Select(x=>x.CommentHits).SequenceEqual(new[]{21,2,2,1,0,0}),"comment order in log");
    trial.ExportCurrent("comments.csv");
    Check(File.ReadAllLines("comments.csv")[1].EndsWith("\"0\",\"21\""),"comment order and split totals in CSV");
    Click(trial,"Matches");Render(trial,"comments-ranked");
    order.SelectedIndex=0;
    Check(list.Items.Cast<Scan>().SequenceEqual(trial.matches),"switch back to scan order");
    order.SelectedIndex=1;
    Check(!app.C<Button>("ClearHistory").IsEnabled,"empty history button disabled");
    var folder=Path.Combine(App.Root,"LastSearch");
    string state=Path.Combine(folder,"task.json"),record=Path.Combine(folder,"video-000000.json");
    trial.job.Queue.Add(scan.V);trial.job.Queue.Add(new Video{Id="BV1ez4y1N7MU"});
    scan.RunId=trial.job.RunId;
    Helpers.Save(state,trial.job);Helpers.Save(record,scan);
    File.WriteAllText(state+".new","test");File.WriteAllText(record+".new","test");
    File.WriteAllText(Path.Combine(folder,"video-000010.json"),"orphan");
    File.WriteAllText(Path.Combine(folder,"video-mine.json"),"unrelated");
    File.WriteAllText(Path.Combine(folder,"export.csv"),"saved");
    Directory.CreateDirectory(Path.Combine(folder,"sub"));
    var saved=new App();saved.Init();Click(saved,"Log");
    Check(saved.results[0].Hits==null&&saved.results[0].DanHits==1&&saved.results[0].CommentHits==2,"prior checkpoint split before releasing details");
    Check(saved.C<ComboBox>("ResultOrder").SelectedIndex==1,"remember sort preference");
    Check(saved.C<Button>("ClearHistory").IsEnabled&&saved.results.Count==1&&saved.C<Button>("Resume").Visibility==Visibility.Visible,"paused history available");
    await saved.ClearHistory(()=>false);
    Check(saved.results.Count==1&&File.Exists(state)&&File.Exists(record),"cancel keeps all history");
    using(var locked=new FileStream(state,FileMode.Open,FileAccess.Read,FileShare.None)){
     await saved.ClearHistory(()=>true);
     Check(saved.job!=null&&File.Exists(record)&&saved.C<Button>("ClearHistory").IsEnabled,"locked checkpoint preserves data");
    }
    using(var locked=new FileStream(record,FileMode.Open,FileAccess.Read,FileShare.None)){
     await saved.ClearHistory(()=>true);
     Check(saved.job==null&&File.Exists(record)&&saved.C<Button>("ClearHistory").IsEnabled,"locked record can be retried");
    }
    await saved.ClearHistory(()=>true);
    Check(saved.job==null&&saved.results.Count==0&&saved.matches.Count==0&&saved.C<TextBlock>("Scanned").Text=="0"&&saved.C<TextBlock>("Found").Text=="0","reset lists and counters");
    Check(saved.C<TextBlock>("DanHits").Text=="0"&&saved.C<TextBlock>("CommentHits").Text=="0","reset both match counters");
    Check(saved.C<TextBox>("Minimum").Text=="2"&&saved.C<TextBox>("Query").Text==o.Query,"preserve current form");
    Check(!saved.C<Button>("Export").IsEnabled&&!saved.C<Button>("ClearHistory").IsEnabled&&saved.C<Button>("Resume").Visibility==Visibility.Collapsed,"reset controls");
    Check(Directory.GetFiles(folder).Length==2&&File.Exists(Path.Combine(folder,"video-mine.json"))&&File.ReadAllText(Path.Combine(folder,"export.csv"))=="saved"&&Directory.Exists(Path.Combine(folder,"sub")),"only app history removed");
    var clean=new App();clean.Init();
    Check(clean.job==null&&!clean.C<Button>("ClearHistory").IsEnabled,"empty after restart");
    if(args.Contains("offline"))return;
    App.Root=Path.Combine(Environment.CurrentDirectory,"live-"+Guid.NewGuid().ToString("N"));
    app=new App();app.Init();
    app.C<TextBox>("Minimum").Text="2";app.C<TextBox>("Query").Text="木星";app.C<TextBox>("Limit").Text="2";app.C<TextBox>("Dan").Text="木星，地球，的，了";
    Click(app,"Go");
    app.C<ComboBox>("ResultOrder").SelectedIndex=2;
    bool asked=false;await app.ClearHistory(()=>{asked=true;return true;});
    Check(!asked&&!app.C<Button>("ClearHistory").IsEnabled&&app.job!=null,"cannot clear during active search");
    for(int i=0;i<600;i++){
     await Task.Delay(100);
     if(app.results.Count==1 && app.C<Button>("Go").Content.ToString()=="暂停检索"){Click(app,"Go");break;}
     if(app.C<Button>("Go").Content.ToString()=="开始检索")break;
    }
    await Task.Delay(500);
    Console.WriteLine(app.C<TextBlock>("Status").Text);
    Check(app.results.Count==1,"live first result and pause");
    var reload=new App();reload.Init();
    Check(reload.results.Count==1&&reload.C<Button>("Resume").Visibility==Visibility.Visible,"restart checkpoint");
    Check(reload.job.Opt.Minimum==2&&reload.C<TextBox>("Minimum").Text=="2","persisted threshold");
    Check(reload.C<ComboBox>("ResultOrder").SelectedIndex==2,"danmaku sort retained across pause and restart");
    Click(reload,"Resume");
    for(int i=0;i<600 && reload.C<Button>("Go").Content.ToString()=="暂停检索";i++)await Task.Delay(100);
    Console.WriteLine(reload.C<TextBlock>("Status").Text);
    foreach(var s in reload.results) Console.WriteLine(s.V.Id+" Dan="+s.Dan+" comments="+s.Comments+" hits="+s.Details().Count+" "+s.Trouble);
    Render(reload,"results");
    Check(reload.results.Count==2&&reload.results.Sum(s=>s.Comments)>0&&reload.results.Sum(s=>s.Dan)>0&&reload.matches.Count>0,"live end-to-end");
    Check(reload.C<ListBox>("Rows").Items.Cast<Scan>().SequenceEqual(reload.matches.OrderByDescending(x=>x.DanHits)),"live danmaku ranking after resume");
    Check(reload.results.All(x=>x.DanHits+x.CommentHits==x.Total&&x.CommentHits==x.Details().Count(h=>h.Kind=="评论"||h.Kind=="楼中楼")),"live counts agree with details");
    reload.C<ComboBox>("ResultOrder").SelectedIndex=3;
    Check(reload.C<ListBox>("Rows").Items.Cast<Scan>().SequenceEqual(reload.matches.OrderByDescending(x=>x.CommentHits)),"live comment ranking");
    reload.ExportCurrent("live.csv");
    reload.C<TextBox>("Minimum").Text=(reload.results.Max(s=>s.Total)+1).ToString();
    var filtered=new App();filtered.Init();
    Check(filtered.C<ComboBox>("ResultOrder").SelectedIndex==3,"comment sort retained across restart");
    Check(filtered.matches.Count==0&&filtered.results.Count==2&&filtered.C<TextBlock>("Found").Text=="0","threshold survives reload and retained scans");
    await filtered.ClearHistory(()=>true);
    Check(filtered.job==null&&filtered.results.Count==0&&!filtered.C<Button>("ClearHistory").IsEnabled,"clear completed search with no qualifying videos");
   }catch(Exception err){Console.WriteLine(err.ToString());rc=1;}
   finally{application.Shutdown(rc);}
  };
  return application.Run();
 }
}
}
