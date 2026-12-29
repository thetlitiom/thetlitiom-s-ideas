using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;

namespace Yeji {
    public enum Scale { Day, Month, Year }

    // One bucket per local calendar date and hour. Only names and seconds are retained.
    public sealed class UsageHours {
        public readonly Scale Scope;
        public readonly DateTime Date;
        public readonly long Start,End;
        readonly Dictionary<int,Dictionary<string,long>> buckets=new Dictionary<int,Dictionary<string,long>>();
        public static DateTime Begin(DateTime d,Scale s) {
            return s==Scale.Day?d.Date:new DateTime(d.Year,s==Scale.Year?1:d.Month,1);
        }
        public static DateTime Step(DateTime d,Scale s,int delta) {
            return s==Scale.Day?d.AddDays(delta):s==Scale.Month?d.AddMonths(delta):d.AddYears(delta);
        }
        public UsageHours(DateTime date,Scale scale) {
            Scope=scale;Date=Begin(date,scale);
            Start=Time.At(Date);End=Time.At(Step(Date,scale,1));
        }
        public void Add(Period p) {
            if(p==null || p.Idle || p.End<=Start || p.Start>=End)return;
            long pos=Math.Max(p.Start,Start),until=Math.Min(p.End,End);
            var app=Names.Show(p.App);
            while(pos<until) {
                var here=Time.Local(pos);
                int key=(here.Date-Date).Days*24+here.Hour;
                long next=Math.Min(until,pos+3600-here.Minute*60-here.Second);
                Dictionary<string,long> slot;
                if(!buckets.TryGetValue(key,out slot))buckets[key]=slot=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
                long sec;slot.TryGetValue(app,out sec);slot[app]=sec+(next-pos);
                pos=next;
            }
        }
        public IEnumerable<KeyValuePair<int,Dictionary<string,long>>> WithActive(Period live) {
            if(live==null || live.Idle)return buckets;
            var additions=new UsageHours(Date,Scope);
            additions.Add(live);
            foreach(var entry in additions.buckets) {
                Dictionary<string,long> old;
                if(buckets.TryGetValue(entry.Key,out old))foreach(var app in old) {
                    long sec;entry.Value.TryGetValue(app.Key,out sec);entry.Value[app.Key]=app.Value+sec;
                }
            }
            return buckets.Where(k=>!additions.buckets.ContainsKey(k.Key)).Concat(additions.buckets);
        }
    }

    public partial class Dashboard {
        Scale Scope {get{return !ShowingUsage?Scale.Day:E<RadioButton>("ByYear").IsChecked==true?Scale.Year:E<RadioButton>("ByMonth").IsChecked==true?Scale.Month:Scale.Day;}}
        UsageHours longData;
        CancellationTokenSource loading;
        DateTime loadingDate;
        Scale loadingScale;
        readonly List<Period> pending=new List<Period>();
        void InstallCalendarReport() {
            foreach(string key in new[]{"ByDay","ByMonth","ByYear"})
                E<RadioButton>(key).Checked+=(s,e)=>Refresh(true);
            Win.Closed+=(s,e)=>ResetLongReport();
        }
        void SyncNavigation() {
            var s=Scope;
            var start=UsageHours.Begin(date,s);
            var now=UsageHours.Begin(DateTime.Today,s);
            string label=s==Scale.Day?"全天":s==Scale.Month?"全月":"全年";
            L("DateLabel").Text=date.ToString(s==Scale.Day?"yyyy 年 M 月 d 日   ddd":s==Scale.Month?"yyyy 年 M 月":"yyyy 年",chinese);
            B("Next").IsEnabled=start<now;
            B("Prev").IsEnabled=start>DateTime.MinValue;
            B("Today").IsEnabled=start!=now;
            B("Today").Content=s==Scale.Day?"今天":s==Scale.Month?"本月":"今年";
            B("Prev").ToolTip=s==Scale.Day?"前一天":s==Scale.Month?"上个月":"上一年";
            B("Next").ToolTip=s==Scale.Day?"后一天":s==Scale.Month?"下个月":"下一年";
            if(!ShowingUsage)return;
            L("TotalLabel").Text=label+"活跃时长";
            L("RankLabel").Text=label+"排名与软件";
            L("DurationLabel").Text=label+"时长  ↓";
            L("MajorRule").Text="主要软件标准 · "+UsageReport.Rule(s);
            L("MajorRule").ToolTip="时长前三名始终显示。因排名入选的日报和月报也计入上一级，同一周期只算一次。";
            L("HourLabel").Text=s==Scale.Day?"单小时超过 10 分钟的时段及用时":s==Scale.Month?"入选日报天数与使用天数":"入选月报月数与使用天数";
            L("ReportEmpty").Text="所选周期暂无活跃记录";
        }
        void StepPeriod(int delta) {
            var d=UsageHours.Step(date,Scope,delta);
            if(d>DateTime.Today)d=DateTime.Today;
            SetDay(d);
        }
        void OpenPeriodPicker() {
            var s=Scope;
            var popup=new Popup{PlacementTarget=B("DateBtn"),Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true};
            var panel=new StackPanel{Width=292};
            popup.Child=new Border{Child=panel,Background=Brushes.White,CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),BorderBrush=Paint("#DCE4EA"),Padding=new Thickness(10)};
            int year=s==Scale.Month?date.Year:Math.Max(1,date.Year-date.Year%12);
            int jump=s==Scale.Month?1:12;
            Action draw=null;
            draw=()=>{
                panel.Children.Clear();
                var header=new DockPanel{Margin=new Thickness(3,0,3,7)};
                var left=new Button{Content="‹",FontSize=19,Width=36,Padding=new Thickness(0),IsEnabled=year>1};
                var right=new Button{Content="›",FontSize=19,Width=36,Padding=new Thickness(0),IsEnabled=year+jump<=DateTime.Today.Year};
                left.Click+=(x,y)=>{year=Math.Max(1,year-jump);draw();};
                right.Click+=(x,y)=>{year+=jump;draw();};
                DockPanel.SetDock(right,Dock.Right);header.Children.Add(left);header.Children.Add(right);
                header.Children.Add(new TextBlock{Text=s==Scale.Month?year+" 年":year+" – "+(year+11),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
                panel.Children.Add(header);
                var grid=new UniformGrid{Columns=4};panel.Children.Add(grid);
                for(int i=0;i<12;i++) {
                    var choice=s==Scale.Month?new DateTime(year,i+1,1):new DateTime(year+i,1,1);
                    var btn=new Button{Margin=new Thickness(3),Padding=new Thickness(0),Content=s==Scale.Month?choice.Month+" 月":choice.Year.ToString(),IsEnabled=choice<=DateTime.Today};
                    if(choice==UsageHours.Begin(date,s)){btn.Background=teal;btn.Foreground=Brushes.White;}
                    btn.Click+=(x,y)=>{
                        popup.IsOpen=false;
                        SetDay(choice==UsageHours.Begin(DateTime.Today,s)?DateTime.Today:choice);
                    };
                    grid.Children.Add(btn);
                }
            };
            draw();popup.IsOpen=true;
        }
        void ResetLongReport() {
            if(loading!=null){loading.Cancel();loading=null;}
            pending.Clear();longData=null;
        }
        void TrackSaved(Period p) {
            if(longData!=null)longData.Add(p);
            if(loading!=null && !p.Idle)pending.Add(new Period{Start=p.Start,End=p.End,App=p.App});
        }
        void ShowLongReport(bool full) {
            var s=Scope;
            var start=UsageHours.Begin(date,s);
            if(longData!=null && longData.Date==start && longData.Scope==s) {
                if(full || tick%3==0)DisplayReport(UsageReport.Build(longData,rec.Active),full);
                return;
            }
            if(loading!=null && loadingDate==start && loadingScale==s) {
                if(full)LoadingReport("正在汇总使用记录…");
                return;
            }
            ResetLongReport();
            LoadingReport("正在汇总使用记录…");
            loadingDate=start;loadingScale=s;
            var request=loading=new CancellationTokenSource();
            var token=request.Token;
            var file=db.FileName;
            // The current segment is displayed live. It enters the cache only when closed.
            long limit=rec.Active!=null && rec.Active.Id>0 ? rec.Active.Id-1 : db.LastId();
            Task.Run(()=>{
                token.ThrowIfCancellationRequested();
                var data=new UsageHours(start,s);
                using(var reader=new Store(file,true))reader.Accumulate(data,limit,token);
                return data;
            },token).ContinueWith(task=>{
                var error=task.Exception;
                Win.Dispatcher.BeginInvoke(new Action(()=>{
                    request.Dispose();
                    if(loading!=request)return;
                    loading=null;
                    if(error!=null || task.IsCanceled) {
                        pending.Clear();
                        if(Scope==s && UsageHours.Begin(date,s)==start) {
                            LoadingReport("无法读取记录，请重新选择统计周期");
                            L("ReportEmpty").ToolTip=error==null?"":error.GetBaseException().Message;
                        }
                        return;
                    }
                    longData=task.Result;
                    foreach(var p in pending)longData.Add(p);
                    pending.Clear();
                    if(Scope==s && UsageHours.Begin(date,s)==start)Refresh(true);
                }));
            });
        }
        void LoadingReport(string message) {
            report=null;B("CopyBrief").IsEnabled=B("Export").IsEnabled=false;
            foreach(string id in new[]{"ReportTotal","MajorCount","TopTime","TopPercent"})L(id).Text="—";
            L("DayInfo").Text=L("TrendHint").Text=L("TrendLabel").Text=L("Footer").Text="";
            L("Brief").Text=L("ReportEmpty").Text=message;
            L("ReportEmpty").Visibility=Visibility.Visible;
            E<UniformGrid>("Trend").Children.Clear();
            E<ItemsControl>("UsageItems").ItemsSource=null;
        }
        void Drill(UsageReport r,int slot) {
            if(r.Scope==Scale.Day) {
                E<RadioButton>("HistoryTab").IsChecked=true;Box("Search").Clear();
                E<RadioButton>("Timeline").IsChecked=true;Range(slot*60,(slot+1)*60);
            } else {
                var target=r.Scope==Scale.Year?r.Date.AddMonths(slot):r.Date.AddDays(slot);
                if(target>DateTime.Today)return;
                SetDay(target);
                E<RadioButton>(r.Scope==Scale.Year?"ByMonth":"ByDay").IsChecked=true;
            }
        }
        void DrawTrend(UsageReport r) {
            var s=r.Scope;var values=r.Trend;
            var max=values.Max();int peak=Array.IndexOf(values,max);
            Func<int,string> slot=i=>s==Scale.Day?i.ToString("00")+" 时":(i+1)+(s==Scale.Month?" 日":" 月");
            L("TrendLabel").Text=(s==Scale.Day?"每小时用时":s==Scale.Month?"每日用时":"每月用时")+
                (max==0?"":"     ·     "+(values.Count(v=>v==max)>1?values.Count(v=>v==max)+" 个时段并列最高":slot(peak)+" 最多")+"，"+UsageReport.BriefTime(max));
            L("TrendHint").Text=(s==Scale.Day?"点击柱形查看小时明细":"活跃 "+r.ActiveDays+" 天   ·   活跃日均 "+Time.Duration(r.ActiveDays==0?0:r.Active/r.ActiveDays)+"   ·   点击查看"+(s==Scale.Month?"当天":"当月"));
            L("TrendHint").ToolTip=s==Scale.Day?null:"日均仅按有活跃记录的日期计算";
            var chart=E<UniformGrid>("Trend");
            chart.Columns=values.Length;
            if(chart.Children.Count!=values.Length)chart.Children.Clear();
            for(int i=0;i<values.Length;i++) {
                int index=i;
                if(chart.Children.Count<=i) {
                    var tile=new Grid {Margin=new Thickness(2,0,2,0),Background=Brushes.Transparent};
                    tile.Children.Add(new Border{Height=44,VerticalAlignment=VerticalAlignment.Top,Background=track,CornerRadius=new CornerRadius(3)});
                    tile.Children.Add(new Border{VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,20),CornerRadius=new CornerRadius(3)});
                    tile.Children.Add(new TextBlock{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,FontSize=12,Foreground=gray});
                    tile.MouseLeftButtonUp+=(x,y)=>{if(report!=null && report.Trend.Length>index && report.Trend[index]>0)Drill(report,index);};
                    tile.MouseEnter+=(x,y)=>tile.Opacity=.72;tile.MouseLeave+=(x,y)=>tile.Opacity=1;
                    ToolTipService.SetInitialShowDelay(tile,130);
                    chart.Children.Add(tile);
                }
                var root=(Grid)chart.Children[i];var bar=(Border)root.Children[1];var label=(TextBlock)root.Children[2];
                bool used=values[i]>0;
                label.Text=s==Scale.Day?i.ToString("00"):s==Scale.Month?(i+1).ToString("00"):(i+1)+"月";
                label.Foreground=used?teal:Paint("#74869B");
                root.ToolTip=slot(i)+"   "+(used?Time.Duration(values[i]):"暂无活跃记录");
                root.Cursor=used?Cursors.Hand:Cursors.Arrow;
                bar.Height=used?Math.Max(2,44.0*values[i]/max):0;
                bar.Background=values[i]==max?teal:Paint("#54BCAC");
            }
        }
    }
}
