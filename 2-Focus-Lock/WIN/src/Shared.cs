using System;
using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Win32;

[assembly: AssemblyCompany("Thetlitiom")]
[assembly: AssemblyProduct("自律助手 · Focus Lock")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace FocusLock
{
    internal static class Options
    {
        internal const string Folder = @"D:\自律助手";
        internal const string FileName = "自律助手.exe";
        internal const string SettingsName = "设置.ini";
        internal const string Instance = @"Local\Thetlitiom.FocusLock.Win.1";
        internal const string Restore = Instance + ".Show";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Entry = "Thetlitiom.FocusLock";
        internal static readonly string ProgramPath = Path.Combine(Folder, FileName);
        private static readonly string Command = "\"" + ProgramPath + "\" --tray";

        internal static bool Startup
        {
            get
            {
                using (var run = Registry.CurrentUser.OpenSubKey(RunKey))
                    return run != null && (run.GetValue(Entry) as string) == Command;
            }
            set
            {
                using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    object old = run.GetValue(Entry);
                    if (old != null && (old as string) != Command)
                        throw new IOException("同名启动项已被其他程序使用。");
                    if (value) run.SetValue(Entry, Command, RegistryValueKind.String);
                    else if (old != null) run.DeleteValue(Entry);
                }
            }
        }

        internal static bool Read(string folder)
        {
            string path = Path.Combine(folder, SettingsName);
            return !File.Exists(path) || File.ReadAllText(path).Trim() != "BlockHome=0";
        }

        internal static void Save(string folder, bool active)
        {
            string path = Path.Combine(folder, SettingsName);
            if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("设置文件不能是链接。");
            File.WriteAllText(path, active ? "BlockHome=1" : "BlockHome=0", Encoding.ASCII);
        }

        internal static bool Running()
        {
            System.Threading.Mutex mutex;
            if (!System.Threading.Mutex.TryOpenExisting(Instance, out mutex)) return false;
            mutex.Dispose();
            return true;
        }
    }
}
