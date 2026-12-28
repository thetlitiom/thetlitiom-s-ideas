using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Microsoft.Win32;
using Path=System.IO.Path;
[assembly:AssemblyTitle("视频寻找酱")]
[assembly:AssemblyProduct("视频寻找酱")]
[assembly:AssemblyVersion("1.3.0.0")]
namespace Finder {
class App {
 public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VideoFinderChan");
 // The preference contains no login data. WebView2 owns the session itself.
 internal static string Preference {get{return Path.Combine(Root,"remember-login.txt");}}
 internal static bool HasSavedLogin {get{return File.Exists(Preference);}}
 bool accountBusy,windowClosed;
 Portal connecting;
 public Window W;
 public static Window Load(string name){
  using(var f=typeof(App).Assembly.GetManifestResourceStream(name))return (Window)XamlReader.Load(f);
 }
 public T C<T>(string name)where T:class{return W.FindName(name) as T;}
 TextBox T(string n){return C<TextBox>(n);}
 TextBlock L(string n){return C<TextBlock>(n);}
 Button B(string n){return C<Button>(n);}
 CheckBox K(string n){return C<CheckBox>(n);}
 public ObservableCollection<Scan> results=new ObservableCollection<Scan>(),matches=new ObservableCollection<Scan>();
 ListBox rows;
 public Job job;
 CancellationTokenSource stop;
 Service service=new Service();
 string folder, state;
 bool running,log,complete,clearing;
 long dans,comments,danHits,commentHits;
 int issues;
 string[] orders={"totalrank","pubdate","click","dm"};
 static readonly string[] resultKeys={"scan","matches","dan","comments"};
 static readonly string[] sortProperties={null,"Total","DanHits","CommentHits"};
 [STAThread] public static void Main(){
  bool first;
  using(var mutex=new Mutex(true,@"Local\VideoFinderChan2026",out first)){
   if(!first){MessageBox.Show("视频寻找酱已启动，请查看任务栏。","视频寻找酱");return;}
   try{
    ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
    var a=new Application();
    var app=new App();app.Init();a.Run(app.W);
   }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"视频寻找酱 · 启动失败");}
  }
 }
 public void Init(){
  W=Load("Main");
  W.Height=Math.Min(W.Height,SystemParameters.WorkArea.Height-12);
  W.Width=Math.Min(W.Width,SystemParameters.WorkArea.Width-12);
  W.MinHeight=Math.Min(W.MinHeight,W.Height);
  W.MinWidth=Math.Min(W.MinWidth,W.Width);
  using(var stream=typeof(App).Assembly.GetManifestResourceStream("Icon")){
   var icons=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
   C<Image>("Brand").Source=icons.Frames.OrderByDescending(x=>x.PixelWidth).First();
   W.Icon=icons.Frames.First(x=>x.PixelWidth==32);
  }
  rows=C<ListBox>("Rows");rows.ItemsSource=matches;
  B("Go").Click+=(s,e)=>{if(running)Cancel();else Start(false);};
  B("Resume").Click+=(s,e)=>Start(true);
  B("Matches").Click+=(s,e)=>Switch(false);
  B("Log").Click+=(s,e)=>Switch(true);
  B("Export").Click+=(s,e)=>Export();
  B("ClearHistory").Click+=async (s,e)=>await ClearHistory(()=>MessageBox.Show(W,
    "确定清空本地检索记录吗？\n\n将删除命中内容、扫描记录和续查进度，清空后无法恢复。\n当前输入、登录状态和已导出的 CSV 文件都会保留。",
    "清空记录",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes);
  B("Login").Click+=async (s,e)=>await Login();
  K("Remember").IsChecked=HasSavedLogin;
  K("Remember").Click+=async (s,e)=>{
   if(K("Remember").IsChecked==true||!HasSavedLogin)return;
   if(MessageBox.Show(W,"取消记住登录状态将退出本次登录，并清除本机为此程序保存的 B 站登录。继续吗？",
      "忘记登录",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)await ForgetLogin();
   else K("Remember").IsChecked=true;
  };
  if(HasSavedLogin)W.ContentRendered+=RestoreOnLaunch;
  T("Comment").TextChanged+=(s,e)=>L("Hint").Visibility=T("Comment").Text==""?Visibility.Visible:Visibility.Collapsed;
  K("UseComment").Unchecked+=(s,e)=>T("Comment").IsEnabled=T("Pages").IsEnabled=false;
  K("UseComment").Checked+=(s,e)=>T("Comment").IsEnabled=T("Pages").IsEnabled=true;
  K("UseDan").Unchecked+=(s,e)=>T("Parts").IsEnabled=false;
  K("UseDan").Checked+=(s,e)=>T("Parts").IsEnabled=true;
  rows.PreviewMouseLeftButtonUp+=(s,e)=>{
   var item=ItemsControl.ContainerFromElement(rows,e.OriginalSource as DependencyObject) as ListBoxItem;
   if(item!=null && item.DataContext is Scan)ShowDetail((Scan)item.DataContext);
  };
  rows.KeyDown+=(s,e)=>{if(e.Key==Key.Enter&&rows.SelectedItem!=null)ShowDetail((Scan)rows.SelectedItem);};
  W.Closing+=(s,e)=>{if(clearing){e.Cancel=true;return;}if(running){e.Cancel=true;Cancel();L("Status").Text="正在暂停，请稍后再关闭窗口。";}};
  W.Closed+=(s,e)=>{windowClosed=true;if(connecting!=null)connecting.Close();service.Close();};
  folder=Path.Combine(Root,"LastSearch");Directory.CreateDirectory(folder);
  state=Path.Combine(folder,"task.json");
  if(File.Exists(state)){
   try{
    job=Helpers.Read<Job>(state);job.Opt.Validate();Fill(job.Opt);
    if(!orders.Contains(job.Opt.Order)||job.Queue.Any(x=>!Helpers.BV(x.Id)))throw new Exception("进度内容不正确");
    while(results.Count<job.Queue.Count && File.Exists(Record(results.Count))){
     var entry=Helpers.Read<Scan>(Record(results.Count));
     if(entry.RunId!=job.RunId || entry.V.Id!=job.Queue[results.Count].Id)break;
     entry.Compact(Record(results.Count));Add(entry);
    }
    complete=job.Term>=job.Opt.Queries.Length&&results.Count==job.Queue.Count;
    L("Status").Text=complete?FinishText():"已恢复上次进度。继续上次将使用原检索条件。";
   }catch{job=null;Clear();L("Status").Text="上次进度读取失败，可以开始新任务。";}
  }
  var resultOrder=C<ComboBox>("ResultOrder");
  string orderPath=Path.Combine(Root,"result-order.txt");
  try{if(File.Exists(orderPath))resultOrder.SelectedIndex=Math.Max(0,Array.IndexOf(resultKeys,File.ReadAllText(orderPath).Trim()));}
  catch(IOException){}catch(UnauthorizedAccessException){}
  BindResults();
  resultOrder.SelectionChanged+=(s,e)=>{
   BindResults();
   if(rows.Items.Count>0)rows.ScrollIntoView(rows.Items[0]);
   try{File.WriteAllText(orderPath,resultKeys[Math.Max(0,resultOrder.SelectedIndex)]);}
   catch(Exception ex){L("Status").Text="排序已生效，但未能保存偏好。"+ex.Message;}
  };
  T("Minimum").TextChanged+=(s,e)=>Filter();
  T("Minimum").LostFocus+=(s,e)=>{
   if(Num("Minimum")<1)T("Minimum").Text=(job==null?1:job.Opt.Minimum).ToString();
  };
  Idle();Update();
 }
 void Filter(){
  int n=Num("Minimum");
  if(n<1){T("Minimum").BorderBrush=Brushes.IndianRed;B("Go").IsEnabled=false;B("Resume").IsEnabled=false;return;}
  T("Minimum").ClearValue(Control.BorderBrushProperty);
  B("Go").IsEnabled=B("Resume").IsEnabled=!accountBusy;
  if(job==null||running||n==job.Opt.Minimum)return;
  job.Opt.Minimum=n;
  foreach(var s in results)s.Minimum=n;
  matches=new ObservableCollection<Scan>(results.Where(s=>s.Qualified));
  if(log)rows.Items.Refresh();else BindResults();
  if(complete)L("Status").Text=FinishText();
  Update();
  try{Helpers.Save(state,job);}catch(Exception ex){L("Status").Text="筛选已生效，但未能保存条件。"+ex.Message;}
 }
 string Record(int i){return Path.Combine(folder,"video-"+i.ToString("D6")+".json");}
 void Fill(Options o){
  T("Query").Text=o.Query;T("Dan").Text=o.Dan;T("Comment").Text=o.Comment;
  K("All").IsChecked=o.All;K("UseDan").IsChecked=o.UseDan;K("UseComment").IsChecked=o.UseComment;
  T("Limit").Text=o.Limit.ToString();T("Parts").Text=o.Parts.ToString();T("Pages").Text=o.Pages.ToString();
  T("Minimum").Text=o.Minimum.ToString();
  C<ComboBox>("Order").SelectedIndex=Array.IndexOf(orders,o.Order);
 }
 int Num(string name){int n;return int.TryParse(T(name).Text,out n)?n:-1;}
 Options Read(){
  var o=new Options{Query=T("Query").Text,Dan=T("Dan").Text,Comment=T("Comment").Text,
   Minimum=Num("Minimum"),Limit=Num("Limit"),Parts=K("UseDan").IsChecked==true?Num("Parts"):1,Pages=K("UseComment").IsChecked==true?Num("Pages"):1,
   Order=orders[C<ComboBox>("Order").SelectedIndex],All=K("All").IsChecked==true,UseDan=K("UseDan").IsChecked==true,UseComment=K("UseComment").IsChecked==true};
  o.Validate();return o;
 }
 void BindResults(){
  // Only reorder the view. The scan queue and checkpoint indices stay in their original order.
  var view=CollectionViewSource.GetDefaultView(log?results:matches);
  string property=sortProperties[Math.Max(0,C<ComboBox>("ResultOrder").SelectedIndex)];
  string active=view.SortDescriptions.Count==0?null:view.SortDescriptions[0].PropertyName;
  if(property!=active){
   using(view.DeferRefresh()){
    view.SortDescriptions.Clear();
    if(property!=null){
     view.SortDescriptions.Add(new SortDescription(property,ListSortDirection.Descending));
     view.SortDescriptions.Add(new SortDescription("ScanIndex",ListSortDirection.Ascending));
    }
   }
  }
  rows.ItemsSource=view;
 }
 void Switch(bool showLog){
  log=showLog;BindResults();
  foreach(var name in new[]{"Log","Matches"}){
   var selected=log==(name=="Log");
   B(name).Background=selected?new SolidColorBrush(Color.FromRgb(238,239,253)):Brushes.White;
   B(name).Foreground=(Brush)W.FindResource(selected?"Accent":"Muted");
  }
  Update();
 }
 public void Add(Scan s){
  s.ScanIndex=results.Count;
  s.Minimum=job.Opt.Minimum;
  results.Add(s);if(s.Qualified)matches.Add(s);dans+=s.Dan;comments+=s.Comments;
  danHits+=s.DanHits;commentHits+=s.CommentHits;
  if(s.Trouble.Length>0)issues++;
 }
 void Clear(){results.Clear();matches.Clear();dans=comments=danHits=commentHits=0;issues=0;complete=false;}
 static readonly System.Text.RegularExpressions.Regex RecordName=new System.Text.RegularExpressions.Regex(
  @"\A(?:task|video-[0-9]{6})\.json(?:\.new)?\z",System.Text.RegularExpressions.RegexOptions.CultureInvariant);
 System.Collections.Generic.IEnumerable<string> HistoryFiles(){
  if(!Directory.Exists(folder))return Enumerable.Empty<string>();
  if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("记录目录是链接，未执行清空。");
  return Directory.EnumerateFiles(folder).Where(p=>RecordName.IsMatch(Path.GetFileName(p)));
 }
 bool HasHistory(){
  if(job!=null||results.Count>0)return true;
  try{return HistoryFiles().Any();}catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}
 }
 internal async Task ClearHistory(Func<bool> confirm){
  if(running||clearing||!HasHistory()||!confirm())return;
  clearing=true;
  var panel=(UIElement)W.Content;panel.IsEnabled=false;
  L("Status").Text="正在清空本地记录…";L("Status").ToolTip=null;
  try{
   int failed=await Task.Run(()=>{
    var files=HistoryFiles().ToArray();
    // Invalidate the resume point first. If it is locked, keep the whole task intact.
    if(files.Contains(state))File.Delete(state);
    int remaining=0;
    foreach(string file in files){
     if(file==state)continue;
     try{File.Delete(file);}catch(IOException){remaining++;}catch(UnauthorizedAccessException){remaining++;}
    }
    return remaining;
   });
   job=null;Clear();Switch(false);
   L("Prompt").Text="想找哪条弹幕或评论？";
   L("Tip").Text="先用视频词圈定范围，再用内容关键词筛选。";
   L("Status").Text=failed==0?"记录已清空，当前检索条件已保留。":"仍有 "+failed+" 个记录文件未能删除，请解除占用后再次清空。";
  }catch(Exception ex){
   L("Status").Text="清空失败，请检查文件权限或占用情况后重试。";L("Status").ToolTip=ex.Message;
  }finally{
   clearing=false;panel.IsEnabled=true;Idle();Update();
  }
 }
 public void Update(){
  L("Scanned").Text=results.Count.ToString("N0");
  L("DanCount").Text="已读 "+dans.ToString("N0")+" 条";L("CommentCount").Text="已读 "+comments.ToString("N0")+" 条";
  L("DanHits").Text=danHits.ToString("N0");L("CommentHits").Text=commentHits.ToString("N0");
  L("Found").Text=matches.Count.ToString("N0");
  var bar=C<ProgressBar>("Bar");
  bar.IsIndeterminate=running&&job!=null&&job.Term<job.Opt.Queries.Length;
  bar.Maximum=job==null?1:Math.Max(1,job.Queue.Count);bar.Value=complete?bar.Maximum:results.Count;
  bool empty=rows.Items.Count==0;
  C<StackPanel>("Empty").Visibility=empty?Visibility.Visible:Visibility.Collapsed;
  B("Export").IsEnabled=!empty;
  if(job!=null) {
   L("Prompt").Text=running?"正在检索，请稍候":(log?"暂无扫描记录":(complete?"本次没有命中":"检索已暂停"));
   L("Tip").Text=running?"每查完一个视频，结果会自动更新。":(complete?"每个视频至少匹配 "+job.Opt.Minimum+" 条。调低最小匹配数可重新筛选。":"点「继续上次」可从中断的视频重新开始。");
  }
  L("Foot").Text=(job==null?"弹幕和评论合计达到最小匹配数才命中。":"每视频至少匹配 "+job.Opt.Minimum+" 条，弹幕与评论合计。")+(service.Logged?"仅检索当前可见内容。":"游客模式可能只返回少量评论。");
 }
 void Idle(){
  running=false;C<StackPanel>("Form").IsEnabled=true;
  B("Login").IsEnabled=!accountBusy;
  RememberControl();
  B("ClearHistory").IsEnabled=!accountBusy&&HasHistory();
  B("ClearHistory").ToolTip="清除本地命中、扫描记录和续查进度，保留已导出的文件";
  B("Go").Content="开始检索";B("Go").IsEnabled=B("Resume").IsEnabled=!accountBusy&&Num("Minimum")>0;
  B("Resume").Visibility=job!=null&&!complete?Visibility.Visible:Visibility.Collapsed;
 }
 void Cancel(){
  B("Go").IsEnabled=false;L("Status").Text="正在暂停并保存进度…";stop.Cancel();
 }
 string FinishText(){
  if(results.Count==0)return "没有找到候选视频，请检查视频关键词。";
  return "检索完成  ·  已查 "+results.Count+" 个视频，达标视频共命中 "+matches.Sum(s=>(long)s.Total)+" 条内容"+(issues>0?"，"+issues+" 个视频读取异常（见扫描记录）":"")+(job.EmptyTerms>0?"，"+job.EmptyTerms+" 个检索词无结果":"");
 }
 async void Start(bool resume){
  if(accountBusy||clearing)return;
  try{
   if(!resume){
    var o=Read();
    if(job!=null && (results.Count>0 || !complete) && MessageBox.Show(W,"新检索会取代上次进度。需要保留结果时请先导出 CSV。继续吗？","开始新检索",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
    var fresh=new Job{Opt=o};
    Helpers.Save(state,fresh);
    for(int n=0;n<results.Count;n++){
     try{File.Delete(Record(n));}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    job=fresh;Clear();
   }else Fill(job.Opt);
   Switch(false);
  }catch(Exception e){MessageBox.Show(W,e.Message,"检索条件");return;}
  stop=new CancellationTokenSource();service.Token=stop.Token;
  running=true;C<StackPanel>("Form").IsEnabled=B("Login").IsEnabled=false;
  RememberControl();
  B("ClearHistory").IsEnabled=false;B("ClearHistory").ToolTip="请先暂停检索，再清空记录";
  B("Resume").Visibility=Visibility.Collapsed;B("Go").Content="暂停检索";
  L("Status").Text="正在连接 B 站…";L("Status").ToolTip=null;Update();
  int from=results.Count;bool expired=false;
  try{
   await Task.Run(()=>Run(from));
   complete=true;L("Status").Text=FinishText();
  }catch(LoginExpired ex){
   expired=true;
   L("Status").Text="已暂停  ·  "+ex.Message;
  }catch(Exception ex){
   L("Status").Text=stop.IsCancellationRequested?"已暂停，已完成的视频会保留。":"已暂停  ·  "+ex.GetBaseException().Message;
   L("Status").ToolTip=L("Status").Text;
  }finally{stop.Dispose();Idle();Update();}
  if(expired){if(HasSavedLogin)await ForgetLogin();else SetSession(null);}
 }
 public void Run(int index){
  service.Start();
  while(job.Term<job.Opt.Queries.Length) {
   stop.Token.ThrowIfCancellationRequested();
   W.Dispatcher.Invoke(()=>{L("Status").Text="搜索视频  ·  第 "+(job.Term+1)+" / "+job.Opt.Queries.Length+" 组，第 "+job.Page+" 页，已找到 "+job.Queue.Count+" 个视频";});
   service.More(job);Helpers.Save(state,job);
  }
  for(int i=index;i<job.Queue.Count;i++){
   stop.Token.ThrowIfCancellationRequested();
   var v=job.Queue[i];string prefix=(i+1)+" / "+job.Queue.Count+"   ·   ";
   service.Status=msg=>W.Dispatcher.Invoke(()=>{L("Status").Text=prefix+msg+"   ·   "+v.Title;Update();});
   var s=service.One(v,job.Opt);
   s.RunId=job.RunId;
   Helpers.Save(Record(i),s);
   s.Compact(Record(i));
   W.Dispatcher.Invoke(()=>{Add(s);Update();});
  }
 }
 void Export(){
  bool full=log;
  var dialog=new SaveFileDialog{Filter="CSV 文件|*.csv",FileName="视频寻找酱-"+(full?"扫描记录":"命中内容")+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv"};
  if(dialog.ShowDialog(W)==true){
   try{ExportCurrent(dialog.FileName);}
   catch(Exception ex){MessageBox.Show(W,ex.Message,"导出失败");}
  }
 }
 internal void ExportCurrent(string path){
  Helpers.Export(path,rows.Items.Cast<Scan>(),log);
 }
 static void Open(string url){
  if(!System.Text.RegularExpressions.Regex.IsMatch(url,@"^https://www\.bilibili\.com/video/BV[a-zA-Z0-9]{10}/(?:\?p=[0-9]+&t=[0-9]+|#reply[0-9]+)?$"))return;
  try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{MessageBox.Show("无法打开浏览器。");}
 }
 void ShowDetail(Scan s){
  var d=Load("Detail");d.Owner=W;d.Icon=W.Icon;
  ((TextBlock)d.FindName("Title")).Text=s.Title;
  ((TextBlock)d.FindName("Meta")).Text=s.Author+"   ·   "+s.Totals;
  ((TextBlock)d.FindName("Breakdown")).Text="弹幕匹配 "+s.DanHits.ToString("N0")+"   ·   评论匹配 "+s.CommentHits.ToString("N0")+"（含楼中楼）   ·   "+s.Count;
  ((TextBlock)d.FindName("Range")).Text=s.Info;
  var list=(ListBox)d.FindName("Hits");
  try{list.ItemsSource=s.Details();}catch(Exception ex){MessageBox.Show(W,ex.Message,"无法打开记录");return;}
  var jump=(Button)d.FindName("Jump");var copy=(Button)d.FindName("Copy");
  jump.IsEnabled=copy.IsEnabled=s.Total>0;if(s.Total>0)list.SelectedIndex=0;
  ((Button)d.FindName("Play")).Click+=(a,b)=>Open(s.V.Url);
  jump.Click+=(a,b)=>{if(list.SelectedItem!=null)Open(((Hit)list.SelectedItem).Link);};
  list.MouseDoubleClick+=(a,b)=>{if(list.SelectedItem!=null)Open(((Hit)list.SelectedItem).Link);};
  copy.Click+=(a,b)=>{try{Clipboard.SetText(((Hit)list.SelectedItem).Content);copy.Content="已复制";}catch{MessageBox.Show("复制失败，请重试。");}};
  list.SelectionChanged+=(a,b)=>copy.Content="复制选中内容";
  d.ShowDialog();
 }
 internal void SetSession(Portal portal){
  if(service!=portal)service.Close();
  service=(Service)portal??new Service();
  var label=L("Identity");
  var name=portal==null?null:portal.Nickname;
  label.Text=!service.Logged?"游客模式":String.IsNullOrWhiteSpace(name)?"已登录（未获取到昵称）":"已登录  ·  "+name;
  label.ToolTip=service.Logged?label.Text:null;
  label.Foreground=(Brush)W.FindResource(service.Logged?"Accent":"Muted");
  label.FontWeight=service.Logged?FontWeights.SemiBold:FontWeights.Normal;
  B("Login").Content=service.Logged?(portal.Persistent?"退出并忘记":"断开登录"):"登录 B 站";
  RememberControl();
  Update();
 }
 void RememberControl(){
  var box=K("Remember");
  bool temporary=service.Logged&&!(service is Portal&&((Portal)service).Persistent);
  box.IsEnabled=!accountBusy&&!running&&!temporary;
  box.ToolTip=temporary?"本次为临时登录。请先断开，勾选后重新登录一次。":
   (HasSavedLogin?"取消勾选可退出并清除本机保存的登录状态。":"登录前勾选，下次启动自动验证。请仅在个人电脑上使用。");
 }
 void AccountBusy(bool value,string status){
  accountBusy=value;
  if(windowClosed)return;
  if(!running)Idle();else RememberControl();
  if(status!=null){L("Identity").Text=status;L("Identity").ToolTip=status;}
 }
 async void RestoreOnLaunch(object sender,EventArgs e){
  W.ContentRendered-=RestoreOnLaunch;
  if(!HasSavedLogin||running||accountBusy||windowClosed||service.Logged)return;
  await RestoreSaved(new Portal(true));
 }
 internal async Task RestoreSaved(Portal portal){
  connecting=portal;
  AccountBusy(true,"正在验证登录…");
  string status=null;
  try{
   bool valid=await portal.Restore(C<Grid>("SessionHost"));
   if(windowClosed)return;
   if(valid)SetSession(portal);
   else{
    File.Delete(Preference);
    try{await portal.Forget(C<Grid>("SessionHost"));}catch{}
    status="登录已过期，请重新登录";
   }
  }catch{
   if(!windowClosed)status="暂时无法验证登录，可点登录重试";
  }finally{
   if(service!=portal)portal.Close();
   connecting=null;AccountBusy(false,status);
  }
 }
 internal async Task ForgetLogin(){
  if(accountBusy||windowClosed)return;
  var old=service as Portal;
  var portal=old!=null&&old.Persistent?old:new Portal(true);
  connecting=portal;
  AccountBusy(true,"正在清除登录…");
  try{
   File.Delete(Preference);
   await portal.Forget(C<Grid>("SessionHost"));
  }catch{
   if(!windowClosed)MessageBox.Show(W,HasSavedLogin?"无法移除保存设置，请检查文件权限后重试。":"自动登录已关闭，但浏览器数据清除失败。请关闭程序后清理程序数据目录中的 SavedWebView 文件夹。","清除登录状态");
  }finally{
   portal.Close();connecting=null;
   if(!windowClosed){
    K("Remember").IsChecked=HasSavedLogin;
    SetSession(null);
    AccountBusy(false,null);
   }
  }
 }
 async Task Login(){
  if(running||accountBusy||windowClosed)return;
  if(service.Logged){
   if(service is Portal&&((Portal)service).Persistent)await ForgetLogin();
   else SetSession(null);
   return;
  }
  bool remember=K("Remember").IsChecked==true;
  var portal=new Portal(remember);
  await LoginWith(portal);
 }
 internal async Task LoginWith(Portal portal){
  bool remember=portal.Persistent;
  try{
   if(portal.Login(W)){
    if(remember){
     try{File.WriteAllText(Preference,"enabled");}
     catch{
      MessageBox.Show(W,"已登录，但未能保存自动登录设置。请检查程序数据目录的写入权限。","记住登录状态");
     }
    }
    SetSession(portal);
   }
  }catch(Exception e){if(!windowClosed)MessageBox.Show(W,e.GetBaseException().Message,"登录窗口不可用");}
  if(service!=portal){
   portal.Close();
   if(remember&&!HasSavedLogin&&!windowClosed)await ForgetLogin();
  }
 }
}
}
