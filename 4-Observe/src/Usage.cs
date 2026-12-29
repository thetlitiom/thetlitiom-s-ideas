using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Yeji {
    public sealed class UsageRow {
        public string Name {get;set;}
        public int Rank {get;set;}
        public long Seconds {get;set;}
        public long Total;
        public SortedDictionary<int,long> Hours=new SortedDictionary<int,long>();
        public Scale Scope;
        public readonly SortedDictionary<DateTime,long> Daily=new SortedDictionary<DateTime,long>();
        public readonly SortedSet<DateTime> ListedDays=new SortedSet<DateTime>();
        public readonly SortedSet<int> ListedMonths=new SortedSet<int>();
        public bool Main {get{
            return Scope==Scale.Day?UsageReport.DayQualified(Seconds):
                   Scope==Scale.Month?UsageReport.MonthQualified(ListedDays.Count):ListedMonths.Count>=3;
        }}
        public bool Top {get{return Rank<=3;}}
        public string Span {get{return Time.Duration(Seconds);}}
        public string Share {get{return UsageReport.Percent(Seconds,Total);}}
        public double BarWidth {get{return Math.Max(1,94.0*Seconds/Total);}}
        public string Tint {get{return Rank==1?"#058F80":Rank==2?"#527CE0":Rank==3?"#926AD0":"#7794AD";}}
        public string RankFill {get{return Top?Tint:"#F0F4F8";}}
        public string RankText {get{return Top?"White":"#536B82";}}
        public Visibility Badge {get{return Main?Visibility.Visible:Visibility.Collapsed;}}
        public Visibility NoHour {get{return Scope==Scale.Day && Hours.Count==0?Visibility.Visible:Visibility.Collapsed;}}
        public IEnumerable<string> Labels {
            get{
                if(Scope==Scale.Year)return new[]{"入选月报 "+ListedMonths.Count+" 个月","使用 "+Daily.Count+" 天"};
                if(Scope==Scale.Month)return new[]{"入选日报 "+ListedDays.Count+" 天","使用 "+Daily.Count+" 天"};
                return Hours.Select(h=>h.Key.ToString("00")+" 时   "+UsageReport.BriefTime(h.Value));
            }
        }
        public string Detail {get{
            if(Scope==Scale.Year)return ListedMonths.Count==0?"没有入选过月报":"入选月报的月份  "+string.Join("、",ListedMonths.Select(m=>m+" 月"));
            if(Scope==Scale.Month)return ListedDays.Count==0?"没有入选过日报":"入选日报的日期  "+string.Join("、",ListedDays.Select(d=>d.Day+" 日"));
            return string.Join("、",Hours.Select(h=>h.Key.ToString("00")+":00–"+(h.Key+1).ToString("00")+":00  "+Time.Duration(h.Value)));
        }}
    }
    public sealed class UsageReport {
        public long Active,TopSeconds;
        public int MajorCount;
        public List<UsageRow> Rows;
        public string Text;
        public DateTime Date;
        public Scale Scope;
        public int ActiveDays;
        public long[] Trend;
        public string Key {get{return Date.ToString(Scope==Scale.Year?"yyyy":Scope==Scale.Month?"yyyy-MM":"yyyy-MM-dd");}}
        internal static bool DayQualified(long seconds) {return seconds>2*3600;}
        internal static bool MonthQualified(int count) {return count>=20;}
        public static string Rule(Scale scope) {
            return scope==Scale.Day?"当天累计使用超过 2 小时":
                   scope==Scale.Month?"当月至少有 20 天入选日报":"当年至少有 3 个月入选月报";
        }
        // Rank every app before filtering. Each period contributes at most one appearance.
        static IEnumerable<UsageRow> Ranked(IEnumerable<UsageRow> apps,Func<UsageRow,long> total) {
            return apps.OrderByDescending(total).ThenBy(a=>a.Name,StringComparer.OrdinalIgnoreCase);
        }
        static void CountAppearances(IEnumerable<UsageRow> apps,Scale scope) {
            if(scope==Scale.Day)return;
            var daily=apps.SelectMany(a=>a.Daily.Keys.Select(date=>new {App=a,Date=date})).GroupBy(x=>x.Date);
            foreach(var day in daily) {
                int rank=0;
                foreach(var a in Ranked(day.Select(x=>x.App),r=>r.Daily[day.Key])) {
                    rank++;
                    if(rank<=3 || DayQualified(a.Daily[day.Key]))a.ListedDays.Add(day.Key);
                }
            }
            if(scope!=Scale.Year)return;
            var monthly=apps.SelectMany(a=>a.Daily.GroupBy(k=>k.Key.Month)
                .Select(g=>new {App=a,Month=g.Key,Seconds=g.Sum(k=>k.Value)})).GroupBy(x=>x.Month);
            foreach(var month in monthly) {
                var totals=month.ToDictionary(x=>x.App,x=>x.Seconds);
                int rank=0;
                foreach(var a in Ranked(totals.Keys,r=>totals[r])) {
                    rank++;
                    if(rank<=3 || MonthQualified(a.ListedDays.Count(d=>d.Month==month.Key)))
                        a.ListedMonths.Add(month.Key);
                }
            }
        }
        public static string BriefTime(long t) {
            if(t==0)return "0秒";
            return (t>=3600?t/3600+"小时":"")+(t/60%60>0?t/60%60+"分":"")+(t%60>0?t%60+"秒":"");
        }
        public static string Percent(long seconds,long total) {
            if(total==0)return "—";
            double pct=100.0*seconds/total;
            return pct<0.05 && seconds>0?"<0.1%":pct.ToString("0.#",CultureInfo.InvariantCulture)+"%";
        }
        // The caller clips each interval to the selected local date before bucketing.
        public static Dictionary<string,long>[] Split(IEnumerable<Period> data) {
            var hours=Enumerable.Range(0,24).Select(i=>new Dictionary<string,long>()).ToArray();
            foreach(var p in data) {
                long pos=p.Start;
                while(pos<p.End) {
                    var local=Time.Local(pos);
                    long next=Math.Min(p.End,pos+3600-local.Minute*60-local.Second);
                    var bucket=hours[local.Hour];
                    long before;bucket.TryGetValue(p.App,out before);
                    bucket[p.App]=before+next-pos;
                    pos=next;
                }
            }
            return hours;
        }
        public static UsageReport Build(DateTime date,IEnumerable<Period> records,Scale scope=Scale.Day) {
            var data=new UsageHours(date,scope);
            foreach(var p in records)data.Add(p);
            return Build(data,null);
        }
        public static UsageReport Build(UsageHours data,Period live) {
            var apps=new Dictionary<string,UsageRow>(StringComparer.OrdinalIgnoreCase);
            var date=data.Date;
            var scope=data.Scope;
            var trend=new long[scope==Scale.Day?24:scope==Scale.Year?12:DateTime.DaysInMonth(date.Year,date.Month)];
            var days=new HashSet<int>();
            foreach(var hour in data.WithActive(live)) {
                int d=hour.Key/24;
                var localDay=date.AddDays(d);
                int slot=scope==Scale.Day?hour.Key:scope==Scale.Month?d:localDay.Month-1;
                days.Add(d);
                foreach(var item in hour.Value) {
                    UsageRow row;
                    if(!apps.TryGetValue(item.Key,out row))apps[item.Key]=row=new UsageRow{Name=item.Key,Scope=scope};
                    row.Seconds+=item.Value;
                    long before;row.Daily.TryGetValue(localDay,out before);
                    row.Daily[localDay]=before+item.Value;
                    trend[slot]+=item.Value;
                    if(scope==Scale.Day && item.Value>600)row.Hours.Add(hour.Key,item.Value);
                }
            }
            var all=Ranked(apps.Values,a=>a.Seconds).ToList();
            CountAppearances(all,scope);
            var day=new UsageReport{Date=date,Scope=scope,Trend=trend,ActiveDays=days.Count,Active=all.Sum(a=>a.Seconds),TopSeconds=all.Take(3).Sum(a=>a.Seconds),MajorCount=all.Count(a=>a.Main)};
            for(int i=0;i<all.Count;i++){all[i].Rank=i+1;all[i].Total=day.Active;}
            day.Rows=all.Where(a=>a.Top || a.Main).ToList();
            var prefix=date.ToString(scope==Scale.Day?"yyyy年M月d日":scope==Scale.Month?"yyyy年M月":"yyyy年")+"，";
            if(scope!=Scale.Day && days.Count>0)prefix+="活跃 "+days.Count+" 天，活跃日均用时 "+BriefTime(day.Active/days.Count)+"，";
            if(day.Active==0)day.Text=prefix+"暂无活跃记录。";
            else {
                var top=day.Rows.Where(r=>r.Top).ToList();
                string list=string.Join("、",top.Select(r=>r.Name+" "+BriefTime(r.Seconds)));
                day.Text=prefix+"电脑活跃 "+BriefTime(day.Active)+"。"+(top.Count==3?"用时前三名依次为 ":"使用了 ")+list+"，共占活跃时长的 "+Percent(day.TopSeconds,day.Active)+"。";
                var others=day.Rows.Where(r=>!r.Top).ToList();
                if(others.Count>5)day.Text+="另有 "+others.Count+" 款主要软件。";
                else if(others.Count>0)day.Text+="此外，主要软件还包括 "+string.Join("、",others.Select(r=>r.Name+" "+BriefTime(r.Seconds)))+"。";
                if(day.MajorCount==0)day.Text+="本期没有软件符合“"+Rule(scope)+"”的条件。";
                else if(top.Any(r=>!r.Main))day.Text+="其中 "+string.Join("、",top.Where(r=>!r.Main).Select(r=>r.Name))+" 仅因排名入选。";
            }
            return day;
        }
        public void Write(string file) {
            using(var writer=new StreamWriter(file,false,new UTF8Encoding(true))) {
                if(Scope!=Scale.Day) {
                    bool annual=Scope==Scale.Year;
                    writer.WriteLine("统计周期,排名,软件,累计时长,秒数,活跃占比,主要软件,时长前三名,使用天数,入选日报天数,"+(annual?"入选月报月数,入选月报月份,":"入选日报日期,")+"周期活跃秒数,周期活跃天数,主要软件标准");
                    foreach(var r in Rows) {
                        var cells=new List<string>{Key,r.Rank.ToString(),Exporter.Cell(r.Name),r.Span,r.Seconds.ToString(),r.Share,r.Main?"是":"否",r.Top?"是":"否",r.Daily.Count.ToString(),r.ListedDays.Count.ToString()};
                        if(annual)cells.Add(r.ListedMonths.Count.ToString());
                        cells.Add(Exporter.Cell(annual?string.Join("、",r.ListedMonths.Select(m=>m+"月")):string.Join("、",r.ListedDays.Select(d=>d.Day+"日"))));
                        cells.Add(Active.ToString());cells.Add(ActiveDays.ToString());cells.Add(Rule(Scope));
                        writer.WriteLine(string.Join(",",cells));
                    }
                    return;
                }
                writer.WriteLine("日期,全天排名,软件,全天时长,秒数,活跃占比,主要软件,时长前三名,单小时超过10分钟的时段及用时,主要软件标准");
                foreach(var r in Rows) writer.WriteLine(string.Join(",",Date.ToString("yyyy-MM-dd"),r.Rank.ToString(),Exporter.Cell(r.Name),r.Span,r.Seconds.ToString(),r.Share,r.Main?"是":"否",r.Top?"是":"否",Exporter.Cell(r.Detail),Rule(Scope)));
            }
        }
    }
    public partial class Dashboard {
        UsageReport report;
        DispatcherTimer copied;
        bool ShowingUsage {get{return E<RadioButton>("UsageTab").IsChecked==true;}}
        void InstallUsage() {
            E<RadioButton>("UsageTab").Checked+=(s,e)=>SwitchView(true);
            E<RadioButton>("HistoryTab").Checked+=(s,e)=>SwitchView(false);
            InstallCalendarReport();
            copied=new DispatcherTimer {Interval=TimeSpan.FromSeconds(1.8)};
            copied.Tick+=(s,e)=>{copied.Stop();B("CopyBrief").Content="复制简报";};
            Win.Closed+=(s,e)=>copied.Stop();
            B("CopyBrief").Click+=(s,e)=>{
                if(report==null || report.Active==0)return;
                try{
                    Clipboard.SetDataObject(report.Text,true);
                    B("CopyBrief").Content="已复制";
                    copied.Stop();copied.Start();
                }catch(Exception ex){MessageBox.Show(Win,ex.Message,"无法复制简报");}
            };
        }
        void SwitchView(bool usage) {
            E<Border>("HistoryChart").Visibility=E<Border>("HistoryRows").Visibility=usage?Visibility.Collapsed:Visibility.Visible;
            E<StackPanel>("ScopeButtons").Visibility=usage?Visibility.Visible:Visibility.Collapsed;
            E<ScrollViewer>("UsagePage").Visibility=usage?Visibility.Visible:Visibility.Collapsed;
            B("Export").ToolTip=usage?"导出所选周期主要软件和时长前三名，不含窗口标题":"导出筛选后的逐段记录";
            Refresh(true);
        }
        void UpdateReport(List<Period> day,bool full) {
            DisplayReport(UsageReport.Build(date,day),full);
        }
        void DisplayReport(UsageReport next,bool full) {
            if(!full && report!=null && report.Date==next.Date && report.Scope==next.Scope && report.Active==next.Active && report.Text==next.Text)return;
            bool changed=report==null || report.Date!=next.Date || report.Scope!=next.Scope;
            report=next;
            L("DayInfo").Text="";
            DrawTrend(next);
            L("ReportTotal").Text=Time.Duration(report.Active);
            L("MajorCount").Text=report.MajorCount.ToString();
            L("TopTime").Text=Time.Duration(report.TopSeconds);
            L("TopPercent").Text=UsageReport.Percent(report.TopSeconds,report.Active);
            L("Brief").Text=report.Text;
            L("Footer").Text="按自然"+(Scope==Scale.Day?"日":Scope==Scale.Month?"月":"年")+"统计   ·   前三名入选也计入上一级   ·   同一周期只计一次";
            E<ItemsControl>("UsageItems").ItemsSource=report.Rows;
            E<TextBlock>("ReportEmpty").Visibility=report.Rows.Count==0?Visibility.Visible:Visibility.Collapsed;
            B("Export").IsEnabled=B("CopyBrief").IsEnabled=report.Active>0;
            if(changed){
                E<ScrollViewer>("UsagePage").ScrollToTop();E<ScrollViewer>("BriefScroll").ScrollToTop();
                copied.Stop();B("CopyBrief").Content="复制简报";
            }
        }
        void ExportReport() {
            var current=report;
            var dlg=new SaveFileDialog{Title="导出使用概览",Filter="CSV 表格|*.csv",FileName="页迹-使用概览-"+current.Key+".csv"};
            if(dlg.ShowDialog(Win)==true) {
                try{current.Write(dlg.FileName);}
                catch(Exception e){MessageBox.Show(Win,e.Message,"导出失败");}
            }
        }
    }
}
