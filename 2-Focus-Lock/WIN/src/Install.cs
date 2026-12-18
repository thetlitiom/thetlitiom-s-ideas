using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace FocusLock
{
    internal static class Install
    {
        private static byte[] Payload()
        {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("FocusLock.exe"))
            using(var memory=new MemoryStream())
            {
                stream.CopyTo(memory);
                return memory.ToArray();
            }
        }

        private static string Hash(byte[] bytes)
        {
            using(var provider=SHA256.Create()) return BitConverter.ToString(provider.ComputeHash(bytes));
        }

        private static void CheckFolder(string folder)
        {
            if(Directory.Exists(folder) && (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("安装目录不能是链接。");
        }

        internal static void InstallFiles(string folder)
        {
            CheckFolder(folder);
            if(Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length!=0)
                throw new IOException("目录中已有文件。请先确认该目录为空，避免覆盖其他文件。");
            byte[] payload=Payload();
            Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,Options.FileName);
            bool created=false, configured=false;
            try
            {
                using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    created=true;
                    stream.Write(payload,0,payload.Length);
                }
                if(Hash(File.ReadAllBytes(path))!=Hash(payload)) throw new IOException("安装文件校验失败。");
                using(var file=new FileStream(Path.Combine(folder,Options.SettingsName),FileMode.CreateNew))
                {
                    configured=true;
                    byte[] data=System.Text.Encoding.ASCII.GetBytes("BlockHome=1");
                    file.Write(data,0,data.Length);
                }
            }
            catch
            {
                if(configured) File.Delete(Path.Combine(folder,Options.SettingsName));
                if(created) File.Delete(path);
                throw;
            }
        }

        internal static void Verify(string folder)
        {
            CheckFolder(folder);
            string path=Path.Combine(folder,Options.FileName);
            if(!File.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 ||
               Hash(File.ReadAllBytes(path))!=Hash(Payload()))
                throw new IOException("目录中不是此版本的自律助手。请使用安装时的同一份向导。");
        }

        internal static void RemoveFiles(string folder)
        {
            Verify(folder);
            File.Delete(Path.Combine(folder,Options.FileName));
            string settings=Path.Combine(folder,Options.SettingsName);
            if(File.Exists(settings) && (File.GetAttributes(settings)&FileAttributes.ReparsePoint)==0)
            {
                string value=File.ReadAllText(settings);
                if(value=="BlockHome=0" || value=="BlockHome=1") File.Delete(settings);
            }
            if(Directory.GetFileSystemEntries(folder).Length==0) Directory.Delete(folder,false);
        }

        internal static void Apply(bool remove,bool startup)
        {
            if(!Directory.Exists(@"D:\")) throw new IOException("没有找到 D 盘。请连接可用的 D 盘后重试。");
            if(Options.Running()) throw new IOException("请右键单击托盘中的自律助手，选择“退出程序”后重试。");
            if(remove)
            {
                Verify(Options.Folder);
                if(Options.Startup) Options.Startup=false;
                RemoveFiles(Options.Folder);
            }
            else
            {
                InstallFiles(Options.Folder);
                try { Options.Startup=startup; }
                catch { RemoveFiles(Options.Folder); throw; }
            }
        }
    }
}
