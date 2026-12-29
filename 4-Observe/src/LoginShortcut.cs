using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Yeji {
    // This link is the only application-managed login setting.
    public sealed class LoginShortcut {
        public const string Argument="--login";
        public const string Name="页迹.lnk";
        readonly string file,exe;
        public LoginShortcut(string folder,string executable) {
            if(string.IsNullOrWhiteSpace(folder)) throw new IOException("没有找到当前账户的启动文件夹。");
            file=Path.Combine(folder,Name);
            exe=Path.GetFullPath(executable);
        }
        public static LoginShortcut Current() {
            return new LoginShortcut(Environment.GetFolderPath(Environment.SpecialFolder.Startup),Assembly.GetExecutingAssembly().Location);
        }
        public static bool IsLogin(string[] args) { return args.Length==1 && args[0]==Argument; }
        public bool Enabled {
            get {
                if(!File.Exists(file))return false;
                WithLink(link=>{
                    if(!String.Equals((string)link.Arguments,Argument,StringComparison.Ordinal)
                         || !String.Equals((string)link.TargetPath,exe,StringComparison.OrdinalIgnoreCase))
                        throw new IOException("启动文件夹内已有其他同名快捷方式，未做更改。请先检查 shell:startup 中的“页迹”。");
                });
                return true;
            }
        }
        void WithLink(Action<dynamic> action) {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            try {
                dynamic shortcut=shell.CreateShortcut(file);
                try {action(shortcut);}
                finally {Marshal.FinalReleaseComObject(shortcut);}
            } finally {Marshal.FinalReleaseComObject(shell);}
        }
        public void Set(bool enable) {
            if(enable==Enabled)return;
            if(enable) {
                if(!File.Exists(exe))throw new FileNotFoundException("没有找到页迹程序。",exe);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                WithLink(link=>{
                    link.TargetPath=exe;
                    link.WorkingDirectory=Path.GetDirectoryName(exe);
                    link.Arguments=Argument;
                    link.Description="页迹 · 登录后在系统托盘自动记录前台窗口标题";
                    link.Save();
                });
            } else File.Delete(file);
            if(Enabled!=enable)throw new IOException("无法确认快捷方式状态，请检查启动文件夹权限。");
        }
    }
}
