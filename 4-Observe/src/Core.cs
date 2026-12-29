using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Yeji {
    public class Period {
        public long Id, Start, End;
        public string App, Title;
        public bool Idle { get { return App == ""; } }
        public long Length { get { return End - Start; } }
        public Period Clip(long begin, long end) {
            if (Start >= end || End <= begin) return null;
            var p=(Period)MemberwiseClone();
            p.Start=Math.Max(Start,begin);
            p.End=Math.Min(End,end);
            return p.End>p.Start?p:null;
        }
        public static List<Period> Filter(IEnumerable<Period> data,long from,long until,string word) {
            return data.Where(p=>word.Length==0 || p.Title.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0 ||
                Names.Show(p.App).IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0 ||
                p.App.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0)
                .Select(p=>p.Clip(from,until)).Where(p=>p!=null).OrderByDescending(p=>p.Start).ToList();
        }
    }
    public static class Names {
        public static string Show(string app) {
            switch (app.ToLowerInvariant()) {
                case "chrome":return "Chrome";
                case "msedge":return "Edge";
                case "firefox":return "Firefox";
                case "explorer":return "资源管理器";
                case "winword":return "Word";
                case "powerpnt":return "PowerPoint";
                case "excel":return "Excel";
                case "code":return "VS Code";
                case "notepad":return "记事本";
                case "weixin":case "wechat":return "微信";
                case "":return "空闲";
                default:return app;
            }
        }
    }
    public static class Time {
        public static long Now {get{return DateTime.UtcNow.Ticks/TimeSpan.TicksPerSecond;}}
        public static long At(DateTime local) { return local.ToUniversalTime().Ticks/TimeSpan.TicksPerSecond; }
        public static DateTime Local(long utc) { return new DateTime(utc*TimeSpan.TicksPerSecond,DateTimeKind.Utc).ToLocalTime(); }
        public static string Duration(long duration) {
            return string.Format("{0:00}:{1:00}:{2:00}", duration/3600,duration/60%60,duration%60);
        }
    }
    public static class Foreground {
        [StructLayout(LayoutKind.Sequential)] struct Input { public uint Size, Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input info);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder buf,int size);
        [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint rights);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
        static readonly int ownId=Process.GetCurrentProcess().Id;
        static int lastPid;
        static string lastApp;
        static IntPtr lastHandle;
        static long lastLookup;
        public static Period ReadWindow(IntPtr handle) {
            int pid;
            if (handle==IntPtr.Zero || GetWindowThreadProcessId(handle,out pid)==0) return null;
            var text=new StringBuilder(4096);
            GetWindowText(handle,text,text.Capacity);
            string title=text.ToString().Replace('\n',' ').Replace('\r',' ').Trim();
            string app;
            if(pid==lastPid && handle==lastHandle && Time.Now-lastLookup<30) app=lastApp;
            else {
                try {
                    using(var process=Process.GetProcessById(pid)) app=pid==ownId?"页迹":process.ProcessName;
                    lastPid=pid;lastApp=app;lastHandle=handle;lastLookup=Time.Now;
                } catch {app="未知应用";}
            }
            if (string.Equals(app,"LockApp",StringComparison.OrdinalIgnoreCase) ||
                string.Equals(app,"LogonUI",StringComparison.OrdinalIgnoreCase)) return null;
            if(title.Length==0) title=app.Equals("explorer",StringComparison.OrdinalIgnoreCase)?"桌面或任务栏":"（无窗口标题）";
            return new Period { App=app, Title=title };
        }
        public static Period Current(int idleMinutes) {
            IntPtr desk=OpenInputDesktop(0,false,1);
            if(desk==IntPtr.Zero) return null;
            CloseDesktop(desk);
            var last=new Input {Size=8};
            if (idleMinutes>0 && GetLastInputInfo(ref last) && unchecked((uint)Environment.TickCount-last.Tick)>=idleMinutes*60000u)
                return new Period {App="", Title="未操作电脑"};
            var handle=GetForegroundWindow();
            var p=ReadWindow(handle);
            return handle==GetForegroundWindow()? p:null;
        }
    }

    // The Windows SQLite library ships with Windows 10/11. All times are UTC seconds.
    public sealed class Store:IDisposable {
        const string Lib="winsqlite3.dll";
        const CallingConvention C=CallingConvention.Cdecl;
        [DllImport(Lib,CallingConvention=C,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_open16(string path,out IntPtr db);
        [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_close(IntPtr db);
        [DllImport(Lib,CallingConvention=C)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
        [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
        [DllImport(Lib,CallingConvention=C,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int n,out IntPtr statement,IntPtr tail);
        [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_bind_int64(IntPtr st,int pos,long value);
        [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_bind_blob(IntPtr st,int pos,byte[] value,int n,IntPtr free);
        [DllImport(Lib,CallingConvention=C)] static extern long sqlite3_column_int64(IntPtr st,int pos);
        [DllImport(Lib,CallingConvention=C)] static extern IntPtr sqlite3_column_blob(IntPtr st,int pos);
        [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_column_bytes(IntPtr st,int pos);
        [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_step(IntPtr st);
        [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_finalize(IntPtr st);
        [DllImport(Lib,CallingConvention=C)] static extern long sqlite3_last_insert_rowid(IntPtr db);
        IntPtr db;
        public readonly string FileName;
        public Store(string path,bool reading=false) {
            FileName=path;
            Check(sqlite3_open16(path,out db)); Check(sqlite3_busy_timeout(db,1500));
            if(reading){Run("PRAGMA query_only=ON"); return;}
            Run("PRAGMA secure_delete=ON");
            Run("CREATE TABLE IF NOT EXISTS visits(id INTEGER PRIMARY KEY, first INTEGER, last INTEGER, info BLOB)");
            Run("CREATE INDEX IF NOT EXISTS ending ON visits(last)");
        }
        void Check(int rc) {
            if(rc!=0) throw new IOException(db==IntPtr.Zero?"无法打开本机数据库。":Marshal.PtrToStringUni(sqlite3_errmsg16(db)));
        }
        void Query(string sql, Action<IntPtr> row, params object[] args) {
            IntPtr stmt;
            Check(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero));
            try {
                for(int i=0;i<args.Length;i++) {
                    var data=args[i] as byte[];
                    if(data!=null) Check(sqlite3_bind_blob(stmt,i+1,data,data.Length,new IntPtr(-1)));
                    else Check(sqlite3_bind_int64(stmt,i+1,Convert.ToInt64(args[i])));
                }
                int rc;
                while((rc=sqlite3_step(stmt))==100) if(row!=null) row(stmt);
                if(rc!=101) Check(rc);
            } finally {sqlite3_finalize(stmt);}
        }
        void Run(string sql,params object[] args) {Query(sql,null,args);}
        public void Insert(Period p) {
            var data=ProtectedData.Protect(Encoding.UTF8.GetBytes(p.App+"\0"+p.Title),null,DataProtectionScope.CurrentUser);
            Run("INSERT INTO visits(first,last,info) VALUES(?,?,?)",p.Start,p.End,data);
            p.Id=sqlite3_last_insert_rowid(db);
        }
        public void Update(Period p) { Run("UPDATE visits SET last=? WHERE id=?",p.End,p.Id); }
        public List<Period> Read(long start,long end) {
            var data=new List<Period>();
            Query("SELECT id,first,last,info FROM visits WHERE last>? AND first<? AND last>first",s=>{
                var bytes=new byte[sqlite3_column_bytes(s,3)];
                Marshal.Copy(sqlite3_column_blob(s,3),bytes,0,bytes.Length);
                string[] pair=Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes,null,DataProtectionScope.CurrentUser)).Split('\0');
                data.Add(new Period{Id=sqlite3_column_int64(s,0),Start=sqlite3_column_int64(s,1),End=sqlite3_column_int64(s,2),App=pair[0],Title=pair[1]});
            },start,end);
            return data;
        }
        public long LastId() {
            long id=0; Query("SELECT IFNULL(MAX(id),0) FROM visits",s=>id=sqlite3_column_int64(s,0));return id;
        }
        // Release the SQLite read lock before decrypting each batch.
        public void Accumulate(UsageHours result,long lastId,System.Threading.CancellationToken cancel) {
            long cursor=0;
            while(cursor<lastId) {
                cancel.ThrowIfCancellationRequested();
                var batch=new List<Tuple<long,long,byte[]>>();
                Query("SELECT id,first,last,info FROM visits WHERE id>? AND id<=? AND last>? AND first<? AND last>first ORDER BY id LIMIT 256",s=>{
                    cursor=sqlite3_column_int64(s,0);
                    var bytes=new byte[sqlite3_column_bytes(s,3)];
                    Marshal.Copy(sqlite3_column_blob(s,3),bytes,0,bytes.Length);
                    batch.Add(Tuple.Create(sqlite3_column_int64(s,1),sqlite3_column_int64(s,2),bytes));
                },cursor,lastId,result.Start,result.End);
                foreach(var item in batch) {
                    cancel.ThrowIfCancellationRequested();
                    var raw=ProtectedData.Unprotect(item.Item3,null,DataProtectionScope.CurrentUser);
                    try {
                        string app=Encoding.UTF8.GetString(raw,0,Array.IndexOf(raw,(byte)0));
                        result.Add(new Period{App=app,Start=item.Item1,End=item.Item2});
                    } finally {Array.Clear(raw,0,raw.Length);}
                }
                if(batch.Count<256)break;
            }
        }
        public void Clear() {Run("DELETE FROM visits");}
        public void DeleteDay(long a,long b) {
            Run("BEGIN IMMEDIATE");
            try {
                Run("INSERT INTO visits(first,last,info) SELECT ?,last,info FROM visits WHERE first<? AND last>?",b,a,b);
                Run("DELETE FROM visits WHERE first>=? AND last<=?",a,b);
                Run("UPDATE visits SET last=? WHERE first<? AND last>?",a,a,a);
                Run("UPDATE visits SET first=? WHERE first>=? AND first<? AND last>?",b,a,b,b);
                Run("COMMIT");
            } catch { Run("ROLLBACK"); throw; }
        }
        public void Dispose() { if(db!=IntPtr.Zero) {sqlite3_close(db);db=IntPtr.Zero;} }
    }

    public class Recorder {
        readonly Store db;
        long last, saved;
        public Period Active;
        public Action<Period> OnSaved;
        public Recorder(Store storage) {db=storage;}
        public void Sample(long at,Period next) {
            if(Active!=null && (at<last || at-last>5 || next==null || next.App!=Active.App || next.Title!=Active.Title))
                Finish(at);
            if(next==null) return;
            if(Active==null) {
                Active=new Period {Start=at,End=at,App=next.App,Title=next.Title};
                saved=at;
            }
            Active.End=last=at;
            if(at-saved>=5) Save();
        }
        void Save() {
            if(Active.Id==0) db.Insert(Active); else db.Update(Active);
            saved=Active.End;
        }
        public void Finish(long at) {
            if(Active==null) return;
            Active.End=at<last || at-last>5 ? last+1 : at;
            if(Active.Length>0) {
                Save();
                if(OnSaved!=null) OnSaved(Active);
            }
            Active=null;
        }
    }
}
