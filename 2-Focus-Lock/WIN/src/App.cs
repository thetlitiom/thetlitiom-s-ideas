using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

#if !TESTS
[assembly: System.Reflection.AssemblyTitle("自律助手")]
#endif
namespace FocusLock
{
    internal sealed class Dashboard : Surface
    {
        private readonly ToggleRow block, startup;
        private readonly NotifyIcon tray;
        private readonly ToolStripMenuItem toggle;
        private readonly Watcher watcher;
        private bool updating, quitting;
        private int count;

        internal Dashboard() : base("自律助手",445)
        {
            block=Place(new ToggleRow("首页拦截","只关闭 B 站电脑端和移动端的首页标签",Options.Read(Options.Folder)),44,199,392,57);
            startup=Place(new ToggleRow("登录自启","登录 Windows 后自动在托盘运行",Options.Startup),44,278,392,57);
            Place(new ActionButton("退出程序",false,Quit),24,378,108,43);
            Place(new ActionButton("收起到托盘",true,delegate { Hide(); }),304,378,152,43);
            toggle=new ToolStripMenuItem();
            toggle.Click+=delegate { block.Checked=!block.Checked; };
            var menu=new ContextMenuStrip();
            menu.Items.Add("打开自律助手",null,delegate { Reveal(); });
            menu.Items.Add(toggle);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出程序",null,Quit);
            tray=new NotifyIcon { Icon=Icon, ContextMenuStrip=menu };
            tray.MouseClick+=delegate(object sender,MouseEventArgs e) { if(e.Button==MouseButtons.Left) Reveal(); };
            watcher=new Watcher(delegate {
                if (!IsDisposed && IsHandleCreated) BeginInvoke((Action)delegate { ++count; Invalidate(); });
            });
            block.CheckedChanged+=Changed;
            startup.CheckedChanged+=Changed;
            UpdateState();
        }

        internal void Run(bool background)
        {
            CreateHandleIfMissing();
            tray.Visible=true;
            watcher.Start();
            if(!background) Reveal();
        }

        private void CreateHandleIfMissing() { if(!IsHandleCreated) CreateHandle(); }

        internal void Reveal()
        {
            if(quitting) return;
            Show(); WindowState=FormWindowState.Normal; Activate();
        }

        private void UpdateState()
        {
            watcher.SetEnabled(block.Checked);
            toggle.Text=block.Checked ? "暂停拦截" : "恢复拦截";
            tray.Text=block.Checked ? "自律助手 · 首页拦截中" : "自律助手 · 已暂停";
            Invalidate();
        }

        private void Changed(object sender,EventArgs e)
        {
            if(updating) return;
            try
            {
                if(sender==block) Options.Save(Options.Folder,block.Checked);
                else Options.Startup=startup.Checked;
            }
            catch(Exception ex)
            {
                updating=true;
                var changed=(CheckBox)sender;
                changed.Checked=!changed.Checked;
                updating=false;
                MessageBox.Show(this,"无法保存该设置。\n"+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
            UpdateState();
        }

        protected override void Draw(Graphics g)
        {
            Theme.Hero(g,"自律助手   /   哔哩哔哩",block.Checked?"首页拦截中":"拦截已暂停",
                block.Checked ? "本次已拦截 "+count+" 次   ·   视频、搜索和动态放行" : "开启下方开关即可恢复拦截",block.Checked);
            Theme.Fill(g,Color.White,24,188,432,160,18);
            using(var line=new Pen(Color.FromArgb(232,239,237))) g.DrawLine(line,44,267,436,267);
        }

        private void Quit(object sender,EventArgs e) { quitting=true; Close(); }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if(!quitting && e.CloseReason==CloseReason.UserClosing)
            {
                e.Cancel=true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing)
            {
                quitting=true;
                if(watcher!=null) watcher.Dispose();
                if(tray!=null) { tray.Visible=false; tray.Dispose(); }
            }
            base.Dispose(disposing);
        }
    }

    internal static class App
    {
        [STAThread] static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool first;
            using(var mutex=new Mutex(true,Options.Instance,out first))
            using(var restore=new EventWaitHandle(false,EventResetMode.AutoReset,Options.Restore))
            {
                bool background=Array.IndexOf(args,"--tray")>=0;
                if(!first) { if(!background) restore.Set(); return; }
                using(var dashboard=new Dashboard())
                using(var timer=new System.Windows.Forms.Timer { Interval=350 })
                {
                    dashboard.Run(background);
                    timer.Tick+=delegate { if(restore.WaitOne(0)) dashboard.Reveal(); };
                    timer.Start();
                    dashboard.FormClosed+=delegate { Application.ExitThread(); };
                    Application.Run();
                }
            }
        }
    }
}
