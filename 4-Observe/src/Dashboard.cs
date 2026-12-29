using Calendar=System.Windows.Controls.Calendar;
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Globalization;
using System.Threading;
using System.Diagnostics;
using Microsoft.Win32;
using Forms=System.Windows.Forms;


namespace Yeji {
    public sealed class Row {
        public string When {get;set;}
        public string App {get;set;}
        public string Title {get;set;}
        public string Duration {get;set;}
        public Brush Color {get;set;}
        public string Tip {get{return App+"   ·   "+When+"   ·   "+Duration+"\n"+string.Join("\n",Enumerable.Range(0,(Title.Length+54)/55).Select(i=>Title.Substring(i*55,Math.Min(55,Title.Length-i*55))));}}
    }
    public static class Exporter {
        public static string Cell(string s) {
            string trimmed=s.TrimStart();
            if(trimmed.Length>0 && "=+-@＝＋－＠".Contains(trimmed[0])) s="'"+s;
            return "\""+s.Replace("\"","\"\"")+"\"";
        }
        public static void Write(string file,IEnumerable<Period> data) {
            using(var w=new StreamWriter(file,false,new UTF8Encoding(true))) {
                w.WriteLine("开始时间,结束时间,秒数,停留时长,应用,进程,窗口标题");
                foreach(var p in data.OrderBy(r=>r.Start))
                    w.WriteLine(string.Join(",",Time.Local(p.Start).ToString("yyyy-MM-dd HH:mm:ss"),Time.Local(p.End).ToString("yyyy-MM-dd HH:mm:ss"),p.Length.ToString(),Time.Duration(p.Length),Cell(Names.Show(p.App)),Cell(p.App),Cell(p.Title)));
            }
        }
    }
    public partial class Dashboard {
        public Window Win;
        readonly Store db;
        readonly Recorder rec;
        readonly string prefPath, autoRecordPath;
        bool autoRecord;
        readonly CultureInfo chinese=CultureInfo.GetCultureInfo("zh-CN");
        DateTime date=DateTime.Today;
        int from=0,to=1440,idle=5;
        bool running,started,locked,wasMinimized,inError;
        long tick=-1;
        List<Period> cache,filtered;
        readonly ObservableCollection<Row> items=new ObservableCollection<Row>();
        readonly Dictionary<string,Brush> colors=new Dictionary<string,Brush>();
        static Brush Paint(string value) {
            var b=(SolidColorBrush)new BrushConverter().ConvertFromString(value); b.Freeze(); return b;
        }
        readonly Brush[] palette=new[]{"#079889","#527CE0","#E4A348","#9370D5","#DA6C81","#328BB9"}.Select(Paint).ToArray();
        readonly Brush gray=Paint("#BAC6D2"),other=Paint("#7B91AB"),track=Paint("#F0F4F8"),teal=Paint("#007C72");
        readonly Grid[] bars=new Grid[24];
        readonly TextBlock[] labels=new TextBlock[24];
        readonly Border[] tracks=new Border[24];
        Forms.NotifyIcon tray;
        Forms.ToolStripMenuItem trayToggle;
        DispatcherTimer timer;
        T E<T>(string name) where T:class {return Win.FindName(name) as T;}
        TextBlock L(string name){return E<TextBlock>(name);}
        Button B(string name){return E<Button>(name);}
        TextBox Box(string name){return E<TextBox>(name);}
        readonly Func<int,Period> readForeground;
        public Dashboard(Store store,string folder,Func<int,Period> sample=null) {
            readForeground=sample??Foreground.Current;
            db=store;
            rec=new Recorder(db);
            prefPath=Path.Combine(folder,"idle.txt");
            autoRecordPath=Path.Combine(folder,"auto-record.txt");
            try { autoRecord=File.Exists(autoRecordPath) && File.ReadAllText(autoRecordPath).Trim()=="1"; }
            catch(IOException) { autoRecord=false; }
            catch(UnauthorizedAccessException) { autoRecord=false; }
            int pref;
            if(File.Exists(prefPath) && int.TryParse(File.ReadAllText(prefPath),out pref) && new[]{0,5,10,15,30}.Contains(pref)) idle=pref;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                Win=(Window)XamlReader.Load(stream);
            Win.Language=XmlLanguage.GetLanguage("zh-CN");
            if(Win.Height>SystemParameters.WorkArea.Height) {Win.MinHeight=Math.Min(530,SystemParameters.WorkArea.Height);Win.Height=SystemParameters.WorkArea.Height;}
            if(Win.Width>SystemParameters.WorkArea.Width) {Win.MinWidth=Math.Min(865,SystemParameters.WorkArea.Width);Win.Width=SystemParameters.WorkArea.Width;}
            BuildChart();
            InstallUsage();
            E<ListBox>("Rows").ItemsSource=items;
            rec.OnSaved=p=>{
                TrackSaved(p);
                if(p.End>Time.At(date) && p.Start<Time.At(date.AddDays(1))) cache.Add(p);
            };
            B("Toggle").Click+=(s,e)=>Toggle();
            B("Prev").Click+=(s,e)=>StepPeriod(-1);
            B("Next").Click+=(s,e)=>StepPeriod(1);
            B("Today").Click+=(s,e)=>SetDay(DateTime.Today);
            B("DateBtn").Click+=(s,e)=>{
                if(Scope!=Scale.Day){OpenPeriodPicker();return;}
                var picker=E<Calendar>("Picker");
                picker.DisplayDateEnd=DateTime.Today;picker.SelectedDate=date;picker.DisplayDate=date;
                E<Popup>("DatePopup").IsOpen=true;
            };
            E<Calendar>("Picker").SelectedDatesChanged+=(s,e)=>{
                if(!E<Popup>("DatePopup").IsOpen || !E<Calendar>("Picker").SelectedDate.HasValue)return;
                E<Popup>("DatePopup").IsOpen=false;
                Mouse.Capture(null);
                SetDay(E<Calendar>("Picker").SelectedDate.Value.Date);
            };
            B("Settings").Click+=(s,e)=>Settings();
            B("Export").Click+=(s,e)=>Export();
            B("Reset").Click+=(s,e)=>{Range(0,1440);Box("Search").Clear();};
            B("Apply").Click+=(s,e)=>Apply();
            B("ClearSearch").Click+=(s,e)=>Box("Search").Clear();
            foreach(var box in new[]{Box("FromBox"),Box("ToBox")}) box.KeyDown+=(s,e)=>{if(e.Key==Key.Enter) Apply();};
            Box("Search").TextChanged+=(s,e)=>{
                L("Hint").Visibility=Box("Search").Text==""?Visibility.Visible:Visibility.Collapsed;
                B("ClearSearch").Visibility=Box("Search").Text==""?Visibility.Collapsed:Visibility.Visible;
                Refresh(true);
            };
            E<RadioButton>("Timeline").Checked+=(s,e)=>Refresh(true);
            E<RadioButton>("Summary").Checked+=(s,e)=>Refresh(true);
            E<ListBox>("Rows").MouseDoubleClick+=(s,e)=>{
                Row row=E<ListBox>("Rows").SelectedItem as Row;
                if(row!=null) MessageBox.Show(Win,row.Tip,"记录详情",MessageBoxButton.OK,MessageBoxImage.Information);
            };
            SetDay(date);
        }
        public void Attach() {
            trayToggle=new Forms.ToolStripMenuItem("开始记录",null,(s,e)=>Toggle());
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("打开页迹",null,(s,e)=>Restore());menu.Items.Add(trayToggle);
            menu.Items.Add("退出",null,(s,e)=>Win.Close());
            tray=new Forms.NotifyIcon {Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),Text="页迹 · 未开始",ContextMenuStrip=menu,Visible=true};
            tray.DoubleClick+=(s,e)=>Restore();
            Win.StateChanged+=(s,e)=>{
                if(Win.WindowState!=WindowState.Minimized)return;
                Win.Hide();
                if(!wasMinimized) tray.ShowBalloonTip(2500,"页迹已最小化",running?"正在记录。双击托盘图标查看，右键可暂停或退出。":"双击托盘图标即可返回。",Forms.ToolTipIcon.Info);
                wasMinimized=true;
            };
            Win.IsVisibleChanged+=(s,e)=>{if(Win.IsVisible)Refresh(true);};
            Win.Closed+=(s,e)=>{
                timer.Stop(); SystemEvents.SessionSwitch-=SessionChanged;SystemEvents.PowerModeChanged-=PowerChanged;
                tray.Visible=false;tray.Dispose();menu.Dispose();
                if(running)rec.Finish(Time.Now);
            };
            SystemEvents.SessionSwitch+=SessionChanged; SystemEvents.PowerModeChanged+=PowerChanged;
            timer=new DispatcherTimer(DispatcherPriority.Background,Win.Dispatcher){ Interval=TimeSpan.FromMilliseconds(400)};
            timer.Tick+=(s,e)=>Pulse();
            timer.Start();
        }
        public void StartOnLaunch(bool login) {
            if(!started && (login || autoRecord))Toggle();
        }
        public void Restore() {Win.Show();if(Win.WindowState==WindowState.Minimized)Win.WindowState=WindowState.Normal;Win.Activate();}
        void SessionChanged(object sender,SessionSwitchEventArgs e) {
            Win.Dispatcher.BeginInvoke(new Action(()=>{
                switch(e.Reason) {
                    case SessionSwitchReason.SessionLock: case SessionSwitchReason.RemoteDisconnect: case SessionSwitchReason.ConsoleDisconnect:
                        locked=true;rec.Finish(Time.Now);break;
                    case SessionSwitchReason.SessionUnlock: case SessionSwitchReason.RemoteConnect: case SessionSwitchReason.ConsoleConnect:
                        locked=false;break;
                }
            }));
        }
        void PowerChanged(object sender,PowerModeChangedEventArgs e) {
            if(e.Mode==PowerModes.Suspend) Win.Dispatcher.BeginInvoke(new Action(()=>rec.Finish(Time.Now)));
        }
        void UpdateStatus() {
            L("State").Text=running?"记录中":started?"已暂停":"未开始";
            L("State").Foreground=running?teal:Paint("#65768B");
            E<System.Windows.Shapes.Ellipse>("Dot").Fill=running?teal:Paint("#8997A6");
            E<Border>("Pill").Background=running?Paint("#DFF5F0"):Paint("#F0F3F6");
            L("ToggleIcon").Text=running?"\uE769":"\uE768";
            L("ToggleText").Text=running?"暂停记录":started?"继续记录":"开始记录";
            if(tray!=null){tray.Text="页迹 · "+L("State").Text;trayToggle.Text=L("ToggleText").Text;}
        }
        public void Fail(Exception ex) {
            running=false; rec.Active=null;UpdateStatus();timer.Stop();
            if(inError)return;
            inError=true;
            MessageBox.Show("记录已停止。请检查本机数据目录和磁盘空间。\n"+ex.Message,"页迹",MessageBoxButton.OK,MessageBoxImage.Warning);
            inError=false;timer.Start();
        }
        void Toggle() {
            running=!running;started=true;UpdateStatus();
            if(!running)rec.Finish(Time.Now);
            else if(!locked) rec.Sample(Time.Now,readForeground(idle));
            if(Win.IsVisible)Refresh(true);
        }
        DateTime lastDay=DateTime.Today;
        void Pulse() {
            long now=Time.Now;if(tick==now)return;tick=now;
            if(running && !locked) rec.Sample(now,readForeground(idle));
            if(lastDay!=DateTime.Today) {
                var old=lastDay;lastDay=DateTime.Today;
                if(date==old)SetDay(lastDay);else Refresh(true);
            }
            if(Win.IsVisible && running && (UsageHours.Begin(date,Scope)==UsageHours.Begin(lastDay,Scope) || rec.Active==null))Refresh(false);
        }
        void SetDay(DateTime value) {
            if(value>DateTime.Today)return;
            var data=db.Read(Time.At(value),Time.At(value.AddDays(1)));
            if(rec.Active!=null)data.RemoveAll(p=>p.Id==rec.Active.Id);
            date=value;cache=data;
            Range(0,1440);
        }
        static string Clock(int min) {return string.Format("{0:00}:{1:00}",min/60,min%60);}
        static int ParseTime(string text) {
            if(text.Trim()=="24:00")return 1440;
            DateTime t;
            if(DateTime.TryParseExact(text.Trim(),new[]{"H:mm","HH:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out t))return t.Hour*60+t.Minute;
            return -1;
        }
        void Apply() {
            int a=ParseTime(Box("FromBox").Text),b=ParseTime(Box("ToBox").Text);
            if(a<0 || b<=a){MessageBox.Show(Win,"请填写从早到晚的时间范围，例如 09:30 至 12:00。当天结束可填 24:00。","检查时间范围");return;}
            Range(a,b);
        }
        void Range(int a,int b) {
            from=a;to=b;
            Box("FromBox").Text=Clock(a);Box("ToBox").Text=Clock(b);Refresh(true);
        }
        internal MenuItem CreateAutoRecordOption() {
            var option=new MenuItem {
                Header="启动后自动记录（手动打开）", IsCheckable=true, IsChecked=autoRecord,
                StaysOpenOnClick=true,
                ToolTip="下次手动启动页迹时自动开始记录。不会改变当前记录状态或开机自启动设置。"
            };
            option.Click+=(sender,args)=>{
                try {
                    File.WriteAllText(autoRecordPath,option.IsChecked?"1":"0");
                    autoRecord=option.IsChecked;
                } catch(Exception ex) {
                    option.IsChecked=autoRecord;
                    MessageBox.Show(Win,ex.Message,"无法保存启动后自动记录设置",MessageBoxButton.OK,MessageBoxImage.Warning);
                }
            };
            return option;
        }
        void Settings() {
            var menu=new ContextMenu{PlacementTarget=B("Settings"),Placement=PlacementMode.Bottom,FontFamily=Win.FontFamily,FontSize=14};
            var loginItem=new MenuItem{Header="开机自启动并自动记录",ToolTip="登录当前 Windows 账户时，自动在托盘记录前台窗口标题"};
            try {
                var shortcut=LoginShortcut.Current();
                bool enabled=shortcut.Enabled;
                loginItem.IsChecked=enabled;
                loginItem.Click+=(sender,args)=>{
                    try {
                        shortcut.Set(!enabled);
                        MessageBox.Show(Win,enabled?"已关闭自启动。本次记录状态不变。":"下次登录 Windows 时，页迹会在系统托盘自动记录前台窗口标题。可随时从托盘暂停或退出。","页迹");
                    } catch(Exception ex){ MessageBox.Show(Win,ex.Message,"无法更改自启动设置"); }
                };
            } catch(Exception ex) {
                loginItem.Header="开机自启动（检查失败）";
                string error=ex.Message;
                loginItem.Click+=(sender,args)=>MessageBox.Show(Win,error,"无法检查自启动设置");
            }
            menu.Items.Add(CreateAutoRecordOption());
            menu.Items.Add(loginItem);
            menu.Items.Add(new Separator());
            var idleMenu=new MenuItem {Header="无操作多久算空闲"};
            foreach(int minutes in new[]{5,10,15,30,0}) {
                int value=minutes;
                var opt=new MenuItem {Header=minutes==0?"不判断空闲":minutes+" 分钟",IsChecked=idle==minutes};
                opt.Click+=(s,e)=>{File.WriteAllText(prefPath,value.ToString());idle=value;Refresh(true);};
                idleMenu.Items.Add(opt);
            }
            menu.Items.Add(idleMenu);
            AddMenu(menu,"记录说明",(s,e)=>MessageBox.Show(Win,"开始后，每秒读取一次前台应用名和窗口标题。连续相同的应用与标题会合并。浏览器标签以窗口标题区分，不读取地址栏、按键内容或屏幕图像。\n\n空闲从无操作达到设定时长时算起。阅读或看视频时可以关闭空闲判断。暂停、锁屏和休眠期间不计时。\n\n记录可能包含私人信息。应用和标题使用当前 Windows 账户加密，数据保存在本机，直至手动删除。导出的 CSV 为明文。\n\n最小化后双击托盘图标可返回，右键可暂停或退出。关闭窗口即退出。手动启动和开机自启动可分别设置。启动设置只影响新启动的程序，重新打开托盘窗口会保留暂停状态。","关于页迹"));
            AddMenu(menu,"打开数据文件夹",(s,e)=>Process.Start("explorer.exe","\""+Path.GetDirectoryName(prefPath)+"\""));
            menu.Items.Add(new Separator());
            if(Scope==Scale.Day)AddMenu(menu,"删除所选日期的记录…",(s,e)=>Delete(false));
            AddMenu(menu,"清空全部记录…",(s,e)=>Delete(true));
            menu.Items.Add(new Separator());
            AddMenu(menu,"退出页迹",(s,e)=>Win.Close());
            menu.IsOpen=true;
        }
        void AddMenu(ContextMenu m,string text,RoutedEventHandler handler) {
            var item=new MenuItem {Header=text};item.Click+=handler;m.Items.Add(item);
        }
        void Delete(bool all) {
            string target=all?"全部日期":date.ToString("yyyy-MM-dd")+" 全天";
            if(MessageBox.Show(Win,"将永久删除"+target+"的记录，包括筛选范围外的内容，并暂停记录。确定删除吗？","删除本机记录",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            if(running)Toggle();
            ResetLongReport();
            if(all)db.Clear();else db.DeleteDay(Time.At(date),Time.At(date.AddDays(1)));
            SetDay(date);
        }
        void Export() {
            if(ShowingUsage){ExportReport();return;}
            var data=filtered.ToList();
            var dlg=new SaveFileDialog{Title="导出逐段记录（CSV 为明文，可能包含私人标题）",Filter="CSV 表格|*.csv",FileName="页迹-"+date.ToString("yyyy-MM-dd")+"-"+Clock(from).Replace(":","")+"-"+Clock(to).Replace(":","")+".csv"};
            if(dlg.ShowDialog(Win)==true) {
                try{Exporter.Write(dlg.FileName,data);}
                catch(Exception e){MessageBox.Show(Win,e.Message,"导出失败");}
            }
        }
        void BuildChart() {
            for(int i=0;i<24;i++) {
                int h=i;
                var root=new Grid{Background=Brushes.Transparent,Cursor=Cursors.Hand,Margin=new Thickness(2,0,2,0)};
                tracks[i]=new Border{Background=track,CornerRadius=new CornerRadius(4),Margin=new Thickness(0,2,0,20),Padding=new Thickness(0,1,0,0)};
                bars[i]=new Grid{VerticalAlignment=VerticalAlignment.Stretch};
                tracks[i].Child=bars[i];root.Children.Add(tracks[i]);
                labels[i]=new TextBlock{Text=i.ToString("00"),FontFamily=new FontFamily("Segoe UI"),FontSize=12,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom};
                root.Children.Add(labels[i]);
                root.MouseLeftButtonUp+=(s,e)=>{if(from==h*60 && to==h*60+60)Range(0,1440);else Range(h*60,h*60+60);};
                root.MouseEnter+=(s,e)=>{tracks[h].Opacity=.68;};
                root.MouseLeave+=(s,e)=>{tracks[h].Opacity=1;};
                ToolTipService.SetInitialShowDelay(root,180);
                E<UniformGrid>("Hours").Children.Add(root);
            }
        }
        Brush ColorOf(string app) {return app==""?gray:colors.ContainsKey(app)?colors[app]:other;}
        void LegendItem(string name,Brush fill) {
            var stack=E<StackPanel>("Legend");
            stack.Children.Add(new System.Windows.Shapes.Ellipse {Width=9,Height=9,Fill=fill,Margin=new Thickness(2,1,6,0)});
            stack.Children.Add(new TextBlock{Text=name,MaxWidth=78,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,FontSize=12,Foreground=Paint("#586B81"),Margin=new Thickness(0,0,14,0)});
        }
        void Chart(List<Period> data) {
            colors.Clear();
            var stack=E<StackPanel>("Legend");stack.Children.Clear();
            var rank=data.Where(p=>!p.Idle).GroupBy(p=>p.App).OrderByDescending(g=>g.Sum(p=>p.Length)).ToList();
            foreach(var g in rank.Take(5)){
                colors[g.Key]=palette[colors.Count];LegendItem(Names.Show(g.Key),colors[g.Key]);
            }
            if(rank.Count>5)LegendItem("其他",other);
            if(data.Any(p=>p.Idle))LegendItem("空闲",gray);
            if(data.Count==0) LegendItem("暂无记录",gray);
            var buckets=UsageReport.Split(data);
            for(int h=0;h<24;h++) {
                bool selected=(from!=0 || to!=1440) && h*60<to && (h+1)*60>from;
                tracks[h].Background=selected?Paint("#D5F0EB"):track;
                labels[h].Foreground=selected?teal:Paint("#6B7E92");
                labels[h].FontWeight=selected?FontWeights.Bold:FontWeights.Normal;
                var grid=bars[h];grid.Children.Clear();grid.RowDefinitions.Clear();
                var totals=buckets[h].OrderByDescending(k=>k.Value).ToList();
                long seconds=totals.Sum(k=>k.Value);
                var tip=Clock(60*h)+" – "+Clock(60*h+60)+"   "+(seconds==0?"暂无记录":Time.Duration(seconds));
                foreach(var k in totals.Take(8))tip+="\n"+Names.Show(k.Key)+"   "+Time.Duration(k.Value);
                ((Grid)tracks[h].Parent).ToolTip=tip;
                if(seconds==0)continue;
                grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(Math.Max(0,3600-seconds),GridUnitType.Star)});
                foreach(var g in totals.GroupBy(k=>ColorOf(k.Key)).Reverse()) {
                    grid.RowDefinitions.Add(new RowDefinition {Height=new GridLength(g.Sum(k=>k.Value),GridUnitType.Star),MinHeight=2});
                    var shape=new Border {Background=g.Key,CornerRadius=new CornerRadius(2)};
                    Grid.SetRow(shape,grid.RowDefinitions.Count-1); grid.Children.Add(shape);
                }
            }
        }
        string TimeLabel(Period p,long dayEnd) {
            string end=p.End==dayEnd?"24:00:00":Time.Local(p.End).ToString("HH:mm:ss");
            return Time.Local(p.Start).ToString("HH:mm:ss")+" – "+end;
        }
        void Refresh(bool full) {
            if(cache==null)return;
            if(full)SyncNavigation();
            if(Scope!=Scale.Day){ShowLongReport(full);return;}
            long dayEnd=Time.At(date.AddDays(1));
            long dayStart=Time.At(date);
            var day=cache.ConvertAll(p=>p.Clip(dayStart,dayEnd));
            day.RemoveAll(p=>p==null);
            if(rec.Active!=null){
                var p=rec.Active.Clip(Time.At(date),Time.At(date.AddDays(1)));if(p!=null)day.Insert(0,p);
            }
            if(ShowingUsage){UpdateReport(day,full);return;}
            if(full || tick%3==0 || day.Count!=lastCount)Chart(day);
            lastCount=day.Count;
            var word=Box("Search").Text.Trim();
            filtered=Period.Filter(day,Time.At(date.AddMinutes(from)),Time.At(date.AddMinutes(to)),word);
            long active=filtered.Where(p=>!p.Idle).Sum(p=>p.Length),rest=filtered.Where(p=>p.Idle).Sum(p=>p.Length);
            L("Total").Text=Time.Duration(active);
            L("Idle").Text=Time.Duration(rest);
            var groups=filtered.GroupBy(p=>new{p.App,p.Title}).OrderByDescending(g=>g.Sum(p=>p.Length)).ToList();
            L("Pages").Text=groups.Count(g=>g.Key.App!="").ToString();
            var top=filtered.Where(p=>!p.Idle).GroupBy(p=>p.App).OrderByDescending(g=>g.Sum(p=>p.Length)).FirstOrDefault();
            L("TopApp").Text=top==null?"—":Names.Show(top.Key);
            L("TopApp").ToolTip=top==null?null:Names.Show(top.Key)+"   "+Time.Duration(top.Sum(p=>p.Length));
            bool summary=E<RadioButton>("Summary").IsChecked==true;
            L("ColumnOne").Text=summary?"出现次数":"起止时间  ↓";
            L("ColumnLast").Text=summary?"累计时长  ↓":"停留时长";
            L("DayInfo").Text=(from==0 && to==1440?"全天":Clock(from)+" – "+Clock(to))+(word!=""?"  ·  已搜索":"");
            L("Count").Text=summary?groups.Count+" 项":filtered.Count+" 段";
            L("Footer").Text="每秒采样   ·   "+(idle>0?idle+" 分钟无操作后计为空闲":"不判断空闲")+"   ·   双击记录查看完整标题";
            B("Export").IsEnabled=filtered.Count>0;
            E<StackPanel>("Empty").Visibility=filtered.Count>0?Visibility.Collapsed:Visibility.Visible;
            if(filtered.Count==0) {
                bool blank=day.Count==0;
                L("EmptyTitle").Text=!blank?"没有匹配的记录":date!=DateTime.Today?"这一天没有记录":running?"正在记录前台窗口":started?"记录已暂停":"从第一个窗口开始";
                L("EmptyBody").Text=!blank?"重置筛选，查看当天的全部时段。":date!=DateTime.Today?"选择其他日期查看。":running?"切换应用或标签页后，记录会自动分段。":"点击右上角“"+L("ToggleText").Text+"”，然后照常使用电脑。";
            }
            int n=summary?groups.Count:filtered.Count;
            if(full || n!=items.Count)items.Clear();
            for(int i=0;i<n;i++){
                var p=summary?groups[i].First():filtered[i];
                long length=summary?groups[i].Sum(q=>q.Length):p.Length;
                string time=summary?groups[i].Count()+" 次":TimeLabel(p,dayEnd);
                var color=ColorOf(p.App);
                string duration=Time.Duration(length);
                if(i<items.Count && items[i].Duration==duration && items[i].When==time && items[i].Title==p.Title && items[i].Color==color && items[i].App==Names.Show(p.App))continue;
                var row=new Row {When=time,Color=color,App=Names.Show(p.App),Title=p.Title,Duration=duration};
                if(i>=items.Count)items.Add(row);else items[i]=row;
            }
        }
        int lastCount=-1;
    }
    public static class Program {
        [STAThread] public static void Main(string[] args) {
            bool login=LoginShortcut.IsLogin(args);
            const string openEvent=@"Local\Yeji_Show_27AC7D0E", loginEvent=@"Local\Yeji_Login_27AC7D0E";
            bool unique;
            using(var mutex=new Mutex(true,@"Local\Yeji_Title_Tracker_27AC7D0E",out unique)) {
                if(!unique) {
                    using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,login?loginEvent:openEvent))signal.Set();
                    return;
                }
                try {
                    var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Yeji");
                    Directory.CreateDirectory(folder);
                    using(var evt=new EventWaitHandle(false,EventResetMode.AutoReset,openEvent))
                    using(var onLogin=new EventWaitHandle(false,EventResetMode.AutoReset,loginEvent))
                    using(var store=new Store(Path.Combine(folder,"history.db"))) {
                        var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
                        var view=new Dashboard(store,folder);
                        view.Attach();
                        var handle=ThreadPool.RegisterWaitForSingleObject(evt,(a,b)=>view.Win.Dispatcher.BeginInvoke(new Action(view.Restore)),null,-1,false);
                        app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;view.Fail(e.Exception);};
                        var autoHandle=ThreadPool.RegisterWaitForSingleObject(onLogin,(a,b)=>view.Win.Dispatcher.BeginInvoke(new Action(()=>view.StartOnLaunch(true))),null,-1,false);
                        app.MainWindow=view.Win;
                        view.StartOnLaunch(login);
                        if(login) app.Run();
                        else app.Run(view.Win);
                        autoHandle.Unregister(null);
                        handle.Unregister(null);
                    }
                } catch(Exception e) { MessageBox.Show("无法完成操作。\n"+e.Message,"页迹",MessageBoxButton.OK,MessageBoxImage.Error); }
            }
        }
    }
}
