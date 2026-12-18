using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("自律助手安装向导")]
namespace FocusLock
{
    internal sealed class Wizard : Surface
    {
        private readonly ToggleRow startup;
        private readonly ActionButton action, cancel;
        private readonly bool remove;
        private bool done;

        internal Wizard(bool installed) : base("自律助手  ·  安装向导",443)
        {
            remove=installed;
            startup=Place(new ToggleRow("登录自启","登录 Windows 后自动在托盘运行",true),44,277,392,57);
            startup.Visible=!remove;
            cancel=Place(new ActionButton("取消",false,delegate { Close(); }),24,376,110,43);
            action=Place(new ActionButton(remove?"确认卸载":"开始安装",true,Next),304,376,152,43);
            AcceptButton=action; CancelButton=cancel;
        }

        protected override void Draw(Graphics g)
        {
            Theme.Hero(g,"FOCUS LOCK     /     WINDOWS   1.0",
                done?(remove?"已卸载":"安装完成"):(remove?"卸载自律助手":"安装自律助手"),
                remove?"只移除本程序、设置和登录启动项":"关闭 B 站首页标签，保留视频、搜索和动态",true);
            Theme.Fill(g,Color.White,24,188,432,160,18);
            Theme.Text(g,done && remove?"已从以下目录移除":"安装位置",44,206,13,Theme.Gray);
            Theme.Text(g,Options.Folder,44,230,18,Theme.Ink,true);
            using(var line=new Pen(Color.FromArgb(232,239,237))) g.DrawLine(line,44,267,436,267);
            if(remove || done)
            {
                string message=done?(remove?"卸载完成，可关闭向导。":"点击下方按钮启动，右键托盘图标可暂停。"):
                    "请先退出托盘中的自律助手，再确认卸载。";
                Theme.Text(g,message,44,295,14,Theme.Gray);
            }
        }

        private void Next(object sender,EventArgs e)
        {
            try
            {
                if(done)
                {
                    if(!remove) Process.Start(Options.ProgramPath);
                    Close();
                    return;
                }
                Install.Apply(remove,startup.Checked);
                done=true; startup.Hide(); cancel.Visible=!remove;
                cancel.Text="关闭"; action.Text=remove?"完成":"启动自律助手";
                Invalidate();
            }
            catch(Exception ex) { MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        }

        [STAThread] static int Main(string[] args)
        {
            if(args.Length==1 && args[0]=="--install")
            {
                try { Install.Apply(false,true); return 0; }
                catch(Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Wizard(File.Exists(Options.ProgramPath)));
            return 0;
        }
    }
}
