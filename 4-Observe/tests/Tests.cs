using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Collections.Generic;

namespace Yeji {
 public static class Tests {
    static void Check(bool ok,string name) {
        if(!ok)throw new Exception("FAILED "+name);
        Console.WriteLine("PASS "+name);
    }
    static void Snap(Window win,string file,int width,int height) {
        var panel=(FrameworkElement)win.Content;
        panel.Measure(new Size(width,height));panel.Arrange(new Rect(0,0,width,height));panel.UpdateLayout();
        win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
        var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bmp.Render(panel);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(file))png.Save(f);
    }
    static Period Fake(string app,string title) {return new Period{App=app,Title=title};}
    static void Add(Store s,long start,int length,string app,string title) {
        s.Insert(new Period{Start=start,End=start+length,App=app,Title=title});
    }
    static string WaitReport(Window w) {
        var until=DateTime.UtcNow.AddSeconds(15);
        var total=(TextBlock)w.FindName("ReportTotal");
        while(total.Text=="—" && DateTime.UtcNow<until) {
            w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            System.Threading.Thread.Sleep(10);
        }
        if(total.Text=="—")throw new Exception(((TextBlock)w.FindName("ReportEmpty")).Text+" "+((TextBlock)w.FindName("ReportEmpty")).ToolTip);
        return total.Text;
    }
    static void TestRollups(string folder) {
        var leap=new DateTime(2024,2,29);
        var jan=Time.At(new DateTime(2024,1,1));
        var feb=Time.At(new DateTime(2024,2,1));
        var mar=Time.At(new DateTime(2024,3,1));
        var end=Time.At(new DateTime(2025,1,1));
        var data=new[]{
            new Period{App="A",Start=jan-60,End=jan+120},
            new Period{App="B",Start=feb-100,End=feb+240},
            new Period{App="B",Start=Time.At(leap),End=Time.At(leap)+440},
            new Period{App="C",Start=mar-601,End=mar+450},
            new Period{App="",Start=mar+500,End=mar+2000},
            new Period{App="D",Start=end-1200,End=end+60}
        };
        var month=UsageReport.Build(leap,data,Scale.Month);
        var year=UsageReport.Build(leap,data,Scale.Year);
        Check(month.Key=="2024-02" && month.Active==1281 && month.ActiveDays==2 && month.Trend.Length==29 && month.Trend[28]==1041,"leap February, month edges and daily trend");
        Check(month.Rows[0].Name=="B" && !month.Rows[0].Main && month.MajorCount==0 && month.Rows[0].ListedDays.Count==2,"same app is counted once per calendar day");
        Check(year.Active==3151 && year.Trend.Sum()==3151 && year.Trend[0]==220 && year.Trend[1]==1281 && year.Trend[2]==450 && year.Trend[11]==1200 && year.Key=="2024","year clipping and sum of monthly bars");
        Check(year.Rows[0].Name=="D" && year.TopSeconds==3031 && year.MajorCount==0,"independent annual ranking including short visits");
        var cache=new UsageHours(leap,Scale.Month);cache.Add(data[1]);
        var ongoing=new Period{App="B",Start=feb+240,End=feb+602};
        Check(UsageReport.Build(cache,ongoing).MajorCount==0 && UsageReport.Build(cache,ongoing).Active==602 && UsageReport.Build(cache,null).Active==240,"live interval merged once and does not change closed data");
        var csv=Path.Combine(folder,"year.csv");year.Write(csv);
        Check(File.ReadAllLines(csv).Length==4 && File.ReadAllLines(csv)[1].StartsWith("2024,1,") && File.ReadAllText(csv).Contains("使用天数"),"annual export");
    }
    static void TestMajorRules(string folder) {
        var first=new DateTime(2024,1,1);
        var visits=new List<Period>();
        Action<DateTime,string,int,int> add=(date,app,offset,length)=>{
            var start=Time.At(date)+offset;
            visits.Add(new Period{App=app,Title="title"+offset,Start=start,End=start+length});
        };
        add(first,"A",0,3600);add(first,"a",4000,3600);
        var day=UsageReport.Build(first,visits);
        Check(day.Rows.Single().Seconds==7200 && !day.Rows.Single().Main,"exactly two hours is not a major day");
        add(first,"A",9000,1);
        Check(UsageReport.Build(first,visits).Rows.Single().Main,"two hours and one second over multiple windows");
        visits.Clear();
        foreach(int month in new[]{1,4,9}) {
            for(int i=1;i<=20;i++) {
                var d=new DateTime(2024,month,i);
                add(d,"A",0,11500);add(d,"B",12000,9000);add(d,"C",22000,8500);
                add(d,"D",32000,7201);add(d,"E",40000,7200);
            }
        }
        var m=UsageReport.Build(first,visits,Scale.Month);
        Check(m.Rows.Count==4 && m.Rows.Last().Name=="D" && m.Rows.Last().Main && m.Rows.Last().ListedDays.Count==20 && m.Rows[0].ListedDays.Count==20,"fourth place qualifies on 20 days, overlap counted once");
        var yearly=UsageReport.Build(first,visits,Scale.Year);
        Check(yearly.Rows.Count==4 && yearly.Rows.Last().ListedMonths.SetEquals(new[]{1,4,9}) && yearly.Rows.Last().Main,"three nonconsecutive months include a monthly major outside top 3");
        var almost=UsageReport.Build(first,visits.Where(p=>p.App!="D" || Time.Local(p.Start).Date!=new DateTime(2024,1,20)),Scale.Year);
        Check(almost.Rows.Count==3 && almost.MajorCount==3,"losing one day in a month excludes fourth place from year");
        visits.Clear();
        for(int i=0;i<19;i++)add(first.AddDays(i),"short",9000,60);
        m=UsageReport.Build(first,visits,Scale.Month);
        Check(m.Rows.Single().Top && !m.Rows.Single().Main && m.Rows.Single().ListedDays.Count==19,"19 top-only days not enough");
        add(first.AddDays(30),"short",9000,60);
        m=UsageReport.Build(first,visits,Scale.Month);
        Check(m.Rows.Single().Main && m.Rows.Single().ListedDays.Count==20,"20 nonconsecutive top-only daily entries qualify");
        add(first.AddMonths(1),"short",9000,30);
        yearly=UsageReport.Build(first,visits,Scale.Year);
        Check(!yearly.Rows.Single().Main && yearly.Rows.Single().ListedMonths.Count==2,"two months not enough");
        add(first.AddMonths(8),"short",9000,10);
        yearly=UsageReport.Build(first,visits,Scale.Year);
        Check(yearly.Rows.Single().Main && yearly.Rows.Single().ListedMonths.SetEquals(new[]{1,2,9}),"top-only months count as annual appearances");
        var path=Path.Combine(folder,"appearances.csv");yearly.Write(path);
        Check(File.ReadAllText(path).Contains("1月、2月、9月") && File.ReadAllText(path).Contains("入选月报月数"),"CSV contains exact qualifying months");
        visits.Clear();
        for(int i=0;i<20;i++) {
            var d=first.AddDays(i);
            add(d,"regular",0,600);
            for(int k=0;k<3;k++)add(d,"rival"+i+"-"+k,1000+1000*k,700);
        }
        var frequent=UsageReport.Build(first,visits,Scale.Month).Rows.First();
        Check(frequent.Name=="regular" && frequent.Daily.Count==20 && frequent.ListedDays.Count==0 && !frequent.Main,"usage days are not report appearances");
    }
    static void TestCalendarUI(Store s,string folder) {
        s.Clear();
        int year=DateTime.Today.Year-1;
        var rng=new Random(41);
        long annual=0,monthly=0;
        for(int mon=1;mon<=12;mon++) {
            for(int day=1;day<=DateTime.DaysInMonth(year,mon);day++) {
                if(rng.Next(10)<2)continue;
                long pos=Time.At(new DateTime(year,mon,day,8,0,0));
                foreach(var pair in new[]{Tuple.Create("chrome",140),Tuple.Create("Code",100),Tuple.Create("WINWORD",55),Tuple.Create("msedge",35),Tuple.Create("Weixin",23)}) {
                    int n=rng.Next(150,pair.Item2*60+mon*170);
                    Add(s,pos,n,pair.Item1,"mock private title");
                    annual+=n;if(mon==8)monthly+=n;pos+=n+400;
                }
            }
        }
        var d=new Dashboard(s,folder);var w=d.Win;
        Action<string> tab=name=>((RadioButton)w.FindName(name)).IsChecked=true;
        Action<string> click=name=>((Button)w.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        tab("UsageTab");tab("ByYear");click("Prev");
        Check(WaitReport(w)==Time.Duration(annual),"background year over multiple SQLite batches");
        Snap(w,Path.Combine(folder,"year.png"),1104,810);
        Snap(w,Path.Combine(folder,"year-small.png"),894,574);
        var trend=(System.Windows.Controls.Primitives.UniformGrid)w.FindName("Trend");
        Action<int> drill=i=>trend.Children[i].RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent});
        drill(7);
        Check(WaitReport(w)==Time.Duration(monthly) && ((RadioButton)w.FindName("ByMonth")).IsChecked==true,"year to month drilldown");
        Snap(w,Path.Combine(folder,"month.png"),1104,810);
        Snap(w,Path.Combine(folder,"month-small.png"),894,574);
        int used=Enumerable.Range(0,trend.Children.Count).First(i=>((Grid)trend.Children[i]).Cursor==System.Windows.Input.Cursors.Hand);
        drill(used);
        Check(((RadioButton)w.FindName("ByDay")).IsChecked==true && WaitReport(w)!="00:00:00","month to day drilldown");
        drill(8);
        Check(((RadioButton)w.FindName("HistoryTab")).IsChecked==true && ((TextBox)w.FindName("FromBox")).Text=="08:00","day to detailed hour");
        tab("UsageTab");tab("ByYear");tab("ByMonth");tab("ByYear");click("Today");
        Check(WaitReport(w)=="00:00:00" && !((Button)w.FindName("Next")).IsEnabled,"rapid switching ignores stale results, no future navigation");
        w.Close();s.Clear();
    }
    [STAThread] public static int Main() {
        try {
            var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            string folder=Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,"test-results")).FullName;
            string file=Path.Combine(folder,"test-"+Guid.NewGuid().ToString()+".db");
            var scratch=Path.Combine(folder,"启动 测试 "+Guid.NewGuid().ToString("N"));
            var link=new LoginShortcut(scratch,System.Reflection.Assembly.GetExecutingAssembly().Location);
            Check(!link.Enabled && LoginShortcut.IsLogin(new[]{"--login"}) && !LoginShortcut.IsLogin(new string[0]),"manual launch and login are separate");
            link.Set(true);link.Set(true);
            Check(link.Enabled,"shortcut round-trip and repeat enable in isolated directory");
            bool conflict=false;
            try{new LoginShortcut(scratch,Path.Combine(folder,"foreign.exe")).Set(false);}catch(IOException){conflict=true;}
            Check(conflict && link.Enabled,"do not remove foreign shortcut");
            link.Set(false);link.Set(false);
            Check(!link.Enabled,"turn off login launch");
            Directory.Delete(scratch);
            TestRollups(folder);
            TestMajorRules(folder);
            long t=Time.At(DateTime.Today);
            var cases=new List<Period>();
            Action<string,int,int> visit=(name,startSec,seconds)=>cases.Add(new Period{App=name,Title="private-title"+startSec,Start=t+startSec,End=t+startSec+seconds});
            visit("A",0,600);visit("A",3600,600);
            visit("B",7200,300);visit("b",7800,301);
            visit("C",10800-450,900);visit("D",14400,720);
            visit("E",18000,600);visit("F",21600,3);visit("",25200,3200);
            var res=UsageReport.Build(DateTime.Today,cases);
            Check(res.Active==4024 && res.MajorCount==0 && res.TopSeconds==2820,"exclude idle and count all active seconds");
            Check(res.Rows.Count==3 && res.Rows[0].Name=="A" && !res.Rows[0].Main && res.Rows[1].Name=="C" && !res.Rows[1].Main,"only top three are included for short visits");
            Check(res.Rows[2].Name=="D" && !res.Rows[2].Main && res.Rows[2].Hours[4]==720,"10-minute hour details do not confer major status");
            var csv=Path.Combine(folder,"overview.csv");
            res.Write(csv);
            Check(File.ReadAllLines(csv).Length==4 && !File.ReadAllText(csv).Contains("private-title") && !res.Text.Contains("private-title") && res.Text.Contains("2 小时"),"overview CSV and brief exclude titles");
            var single=UsageReport.Build(DateTime.Today,cases.Take(1));
            Check(single.Rows.Count==1 && single.MajorCount==0 && single.Active==600,"fewer than 3 apps");
            var emptyReport=UsageReport.Build(DateTime.Today,cases.Where(p=>p.Idle));
            Check(emptyReport.Rows.Count==0 && emptyReport.TopSeconds==0,"idle-only day");
            var tie=UsageReport.Build(DateTime.Today,new[]{"D","C","B","A"}.Select(n=>new Period{App=n,Start=t,End=t+50}));
            Check(tie.Rows.Count==3 && tie.Rows[2].Name=="C","consistent ranking on ties");
            using(var s=new Store(file)) {
                var r=new Recorder(s);
                var a=Fake("chrome","中文标签页 A — 窗口标题");
                var b=Fake("chrome","第二个标签页");
                for(int i=0;i<12;i++)r.Sample(t+i,a);
                r.Sample(t+12,b); r.Sample(t+16,b); r.Finish(t+20);
                r.Sample(t+35,a);r.Sample(t+36,a);r.Sample(t+50,a);r.Finish(t+52);
                var list=s.Read(t,t+3600);
                Check(list.Count==4 && list.Sum(p=>p.Length)==24,"tab switch, pause, suspend gap, checkpoint");
                Check(Period.Filter(list,t+10,t+17,"chrome").Sum(p=>p.Length)==7,"time clipping");
                Check(Period.Filter(list,t,t+3600,"中文").Count==3,"Unicode search");
                Check(Exporter.Cell("=1+1")=="\"'=1+1\"" && Exporter.Cell("a,\"b")=="\"a,\"\"b\"","CSV escaping");
                Exporter.Write(Path.Combine(folder,"test.csv"),list);
            }
            using(var s=new Store(file)) {
                Check(s.Read(t,t+3600).First().Title=="中文标签页 A — 窗口标题","encrypted record reopened");
                s.Clear();
                Add(s,t-20,86450,"app","a");
                Add(s,t-10,20,"app","b");
                Add(s,t+86390,20,"app","c");
                Add(s,t+15,10,"app","d");
                s.DeleteDay(t,t+86400);
                Check(s.Read(t,t+86400).Count==0 && s.Read(t-3600,t+90000).Sum(p=>p.Length)==70,"day deletion preserves other days");
                s.Clear();
                var empty=new Dashboard(s,folder);
                Snap(empty.Win,Path.Combine(folder,"empty.png"),1080,725);
                var handle=new WindowInteropHelper(empty.Win).EnsureHandle();
                Check(Foreground.ReadWindow(handle).Title==empty.Win.Title,"read real window title (our window only)");
                empty.Win.Close();
                long start=t+8*3600+15*60;
                string[] apps={"chrome","Code","WINWORD","msedge","Weixin",""};
                string[] titles={"交互设计规范 - Google Chrome","HomeView.tsx - workspace - Visual Studio Code","产品需求文档 · 第二版 - Word","项目进度表 - Microsoft Edge","微信","未操作电脑"};
                int[] seq={0,2,0,4,1,1,1,3,5,0,2,0,3,4,0,1,2,0,1,3,0,4,1,3,0,1,0};
                var rand=new Random(34);
                for(int i=0;i<seq.Length;i++){
                    int n=seq[i];
                    int seconds=rand.Next(1,27)*60+rand.Next(59);
                    Add(s,start,seconds,apps[n],n==0 && i%2!=0?"文档中心 - Google Chrome":n==1 && i%2==0?"main.ts - workspace - Visual Studio Code":titles[n]);start+=seconds;
                }
                var d=new Dashboard(s,folder);var w=d.Win;
                Snap(w,Path.Combine(folder,"preview.png"),1104,720);
                Check(((ListBox)w.FindName("Rows")).Items.Count==seq.Length,"timeline shows every segment");
                ((RadioButton)w.FindName("Summary")).IsChecked=true;
                Snap(w,Path.Combine(folder,"small.png"),894,574);
                Check(((ListBox)w.FindName("Rows")).Items.Count==8,"title grouping");
                ((TextBox)w.FindName("Search")).Text="Code";
                Check(((ListBox)w.FindName("Rows")).Items.Count==2,"interactive search");
                ((TextBox)w.FindName("Search")).Clear();
                ((TextBox)w.FindName("FromBox")).Text="08:15";
                ((TextBox)w.FindName("ToBox")).Text="08:16";
                ((Button)w.FindName("Apply")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(((TextBlock)w.FindName("Total")).Text=="00:01:00","statistics for selected minute");
                ((RadioButton)w.FindName("UsageTab")).IsChecked=true;
                Check(((TextBlock)w.FindName("ReportTotal")).Text=="05:49:54" && ((ItemsControl)w.FindName("UsageItems")).Items.Count==3,"usage tab ignores detailed time filter");
                Snap(w,Path.Combine(folder,"usage.png"),1104,850);
                Snap(w,Path.Combine(folder,"usage-small.png"),894,574);
                ((Button)w.FindName("Prev")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(((ItemsControl)w.FindName("UsageItems")).Items.Count==0 && !((Button)w.FindName("CopyBrief")).IsEnabled,"no-data date");
                ((Button)w.FindName("Today")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ((RadioButton)w.FindName("HistoryTab")).IsChecked=true;
                Check(((ListBox)w.FindName("Rows")).Items.Count==8,"switch back to history after changing dates");
                w.Close();
                s.Clear();
                TestCalendarUI(s,folder);
                string prefDir=Directory.CreateDirectory(Path.Combine(folder,"launch-"+Guid.NewGuid().ToString("N"))).FullName;
                int samples=0;
                Func<int,Period> fakeSample=minutes=>{samples++;return Fake("chrome","模拟手动启动");};
                var original=new Dashboard(s,prefDir,fakeSample);
                original.StartOnLaunch(false);
                var option=original.CreateAutoRecordOption();
                Check(option.IsCheckable && !option.IsChecked && samples==0,"default manual launch is inactive");
                option.IsChecked=true;option.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(original.CreateAutoRecordOption().IsChecked && samples==0,"setting only applies at next launch");
                original.Win.Close();
                var reopened=new Dashboard(s,prefDir,fakeSample);
                reopened.Attach();
                reopened.StartOnLaunch(false);
                var status=(TextBlock)reopened.Win.FindName("State");
                var disable=reopened.CreateAutoRecordOption();
                Check(disable.IsChecked && status.Text=="记录中" && samples==1,"manual startup preference is persisted and starts recording");
                disable.IsChecked=false;disable.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(!reopened.CreateAutoRecordOption().IsChecked && status.Text=="记录中","turning off preference does not interrupt recording");
                ((Button)reopened.Win.FindName("Toggle")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                disable.IsChecked=true;disable.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                reopened.StartOnLaunch(false);
                Check(status.Text=="已暂停" && samples==1,"manual launch with an existing pause does not resume");
                disable.IsChecked=false;disable.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                reopened.Win.Close();
                var off=new Dashboard(s,prefDir,fakeSample);
                off.StartOnLaunch(false);
                Check(!off.CreateAutoRecordOption().IsChecked && samples==1,"disabled setting survives restart");
                off.StartOnLaunch(true);
                Check(samples==2 && ((TextBlock)off.Win.FindName("State")).Text=="记录中","login auto-record stays independent");
                off.Win.Close();
                File.Delete(Path.Combine(prefDir,"auto-record.txt"));
                Directory.Delete(prefDir);
                s.Clear();
                var first=Fake("chrome","测试标签 A"); var second=Fake("chrome","测试标签 B");
                var sample=first;
                string liveDir=Directory.CreateDirectory(Path.Combine(folder,"live-"+Guid.NewGuid().ToString("N"))).FullName;
                File.WriteAllText(Path.Combine(liveDir,"auto-record.txt"),"1");
                var live=new Dashboard(s,liveDir,minutes=>sample);
                live.Attach();
                var window=live.Win;
                var toggle=(Button)window.FindName("Toggle");
                var frame=new DispatcherFrame();
                int stage=0;
                // Give each tab at least two whole sampling intervals before pausing.
                var clock=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(2500)};
                clock.Tick+=(o,e)=>{
                    if(stage==0) sample=second;
                    if(stage==1) toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(stage==2) {sample=first;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
                    if(stage==3) {clock.Stop();window.Close();frame.Continue=false;}
                    stage++;
                };
                live.StartOnLaunch(false);
                clock.Start();Dispatcher.PushFrame(frame);
                File.Delete(Path.Combine(liveDir,"auto-record.txt"));
                Directory.Delete(liveDir);
                var logged=s.Read(Time.Now-20,Time.Now+10).OrderBy(p=>p.Start).ToArray();
                Check(logged.Length==3 && logged[0].Title==first.Title && logged[1].Title==second.Title && logged[2].Title==first.Title && logged[1].End<logged[2].Start,"dispatcher start, tab change, pause, resume, exit flush");
                s.Clear();
                var auto=new Dashboard(s,folder,minutes=>Fake("chrome","模拟登录记录"));
                application.MainWindow=auto.Win;
                application.ShutdownMode=ShutdownMode.OnMainWindowClose;
                auto.Attach();
                auto.StartOnLaunch(true);auto.StartOnLaunch(true);
                var state=(TextBlock)auto.Win.FindName("State");
                Check(state.Text=="记录中" && !auto.Win.IsVisible,"automatic background recording without main window");
                var deadline=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
                bool hidden=false,paused=false;
                deadline.Tick+=(sender,args)=>{
                    deadline.Stop();
                    hidden=!auto.Win.IsVisible && state.Text=="记录中";
                    ((Button)auto.Win.FindName("Toggle")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    auto.StartOnLaunch(true);
                    paused=state.Text=="已暂停";
                    auto.Win.Close();
                };
                deadline.Start();
                application.Run();
                var result=s.Read(Time.Now-20,Time.Now+10);
                Check(hidden && paused && result.Count==1 && result[0].Title=="模拟登录记录" && result[0].Length>=1,"hidden dispatcher, pause stays paused, shutdown and storage");
            }
            File.Delete(file);Console.WriteLine("ALL PASS");return 0;
        } catch(Exception e){Console.WriteLine(e.ToString());return 1;}
    }
 }
}
