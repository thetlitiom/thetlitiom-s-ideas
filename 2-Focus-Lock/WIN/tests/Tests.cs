using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace FocusLock
{
    internal static class Tests
    {
        private static int passed;
        private static void Check(bool ok,string title)
        {
            if(!ok) throw new Exception("FAILED: "+title);
            ++passed;
        }

        private static void TestRules()
        {
            foreach(string url in new[] { "bilibili.com", "www.bilibili.com/", "m.bilibili.com",
                "https://www.bilibili.com/", "http://bilibili.com/", "https://m.bilibili.com/?from=home",
                "WWW.BILIBILI.COM?test=1#top", "https://bilibili.com:443/", "http://m.bilibili.com:80",
                "bilibili.com/#top", "bilibili.com./", "bilibili.com/?next=https://example.org/path" })
                Check(Rules.IsHomepage(url),url);
            foreach(string url in new[] { null,"", " ", "bilibili","https://www.bilibili.com/video/BV12345/",
                "m.bilibili.com/video/BV123", "https://search.bilibili.com/all?keyword=music",
                "t.bilibili.com/", "https://space.bilibili.com/42", "live.bilibili.com", "b23.tv/",
                "www.bilibili.com/opus/123", "www.bilibili.com/bangumi/play/1", "bilibili.com/read/cv42",
                "https://example.com/?next=https://bilibili.com/", "bilibili.com.example.org", "bilibili.com@evil.com",
                "notbilibili.com","bilibili.com:8080","ftp://bilibili.com", "file:///bilibili.com",
                "bilibili.com/#/video/BV1", "https://m.bilibili.com/search", "bilibili.com/%2Fvideo",
                "How to open bilibili.com", "www.bilibili.com/video?next=www.bilibili.com", "bilibili.com video" })
                Check(!Rules.IsHomepage(url),"allow "+url);
            Check(Rules.Supported("chrome","Chrome_WidgetWin_1"),"Chrome");
            Check(Rules.Supported("msedge","Chrome_WidgetWin_1"),"Edge");
            Check(Rules.Supported("firefox","MozillaWindowClass"),"Firefox");
            Check(!Rules.Supported("Code","Chrome_WidgetWin_1"),"Electron excluded");
            Check(!Rules.Supported("chrome","Notepad"),"window class");
            IntPtr a=(IntPtr)1,b=(IntPtr)2;
            var confirm=new Confirmation();
            Check(!confirm.Observe(a,true,0),"first frame");
            Check(!confirm.Observe(a,true,100),"too soon");
            Check(!confirm.Observe(b,true,400),"window changed");
            Check(!confirm.Observe(b,false,800),"no match");
            Check(!confirm.Observe(b,true,1200),"after mismatch");
            Check(confirm.Observe(b,true,1550),"stable");
            Check(!confirm.Observe(b,true,5000),"timeout");
            confirm.Reset();
            Check(!confirm.Observe(b,true,5500),"reset");
        }

        private static void TestInstall()
        {
            string folder=Path.Combine(Path.GetTempPath(),"InstallTest-"+Guid.NewGuid().ToString("N"));
            Install.InstallFiles(folder);
            Install.Verify(folder);
            Check(Directory.GetFiles(folder).Length==2,"exactly two files");
            Check(Options.Read(folder),"default on");
            Options.Save(folder,false);
            Check(!Options.Read(folder),"pause retained");
            Options.Save(folder,true);
            Check(Options.Read(folder),"resume retained");
            bool refused=false;
            try { Install.InstallFiles(folder); } catch(IOException) { refused=true; }
            Check(refused,"non-empty directory protected");
            string other=Path.Combine(folder,"unrelated.txt");
            File.WriteAllText(other,"preserve");
            Install.RemoveFiles(folder);
            Check(Directory.GetFiles(folder).Length==1 && File.ReadAllText(other)=="preserve","preserve other files");
            File.Delete(other);
            Install.InstallFiles(folder);
            Install.RemoveFiles(folder);
            Check(!Directory.Exists(folder),"uninstall empty folder");
        }

        // A native stand-in exercises Windows UI Automation without sending keys to any real app.
        private sealed class Fixture : Form
        {
            internal readonly TextBox Address=new TextBox { AccessibleName="地址和搜索栏", Width=360 };
            internal readonly Button Other=new Button { Text="Content",Top=40 };
            protected override bool ShowWithoutActivation { get { return true; } }
            internal Fixture()
            {
                Text="FocusLock integration test"; ClientSize=new Size(380,90);
                Controls.Add(Other); Controls.Add(Address);
                ShowInTaskbar=false;
                Address.Text="https://m.bilibili.com/";
            }
        }

        private static void TestAutomation()
        {
            using(var window=new Fixture())
            {
                Exception failure=null;
                window.Shown+=delegate {
                    IntPtr handle=window.Handle;
                    var client=new Thread((ThreadStart)delegate {
                        try
                        {
                            BrowserBar bar=BrowserBar.Find(handle);
                            Check(bar!=null,"find native address field");
                            Check(bar.Matches(),"mobile via UIA");
                            int actions=0;
                            Func<bool> close=delegate { ++actions; return true; };
                            Check(!bar.Close(()=>false,close) && actions==0,"inactive window");
                            int calls=0;
                            Check(!bar.Close(()=>++calls==1,close) && actions==0,"focus changed just before action");
                            Check(bar.Close(()=>true,close) && actions==1,"one close request");
                            window.Invoke((Action)delegate { window.Address.Text="https://www.bilibili.com/video/BVxx"; });
                            Check(!bar.Matches() && !bar.Close(()=>true,close) && actions==1,"video stays");
                            window.Invoke((Action)delegate { window.Address.Text="www.bilibili.com/?source=test"; });
                            Check(bar.Matches(),"desktop via UIA");
                            window.Invoke((Action)delegate { window.Address.Enabled=false; });
                            Check(!bar.Matches(),"disabled field");
                        }
                        catch(Exception ex) { failure=ex; }
                        finally { window.BeginInvoke((Action)window.Close); }
                    });
                    client.SetApartmentState(ApartmentState.MTA);
                    client.IsBackground=true;
                    client.Start();
                };
                Application.Run(window);
                if(failure!=null) throw failure;
            }
        }

        private static void Preview(Form form,string file)
        {
            form.Opacity=0;
            form.ShowInTaskbar=false;
            form.Show();
            form.Refresh();
            Application.DoEvents();
            using(var bitmap=new Bitmap(form.Width,form.Height))
            {
                form.DrawToBitmap(bitmap,new Rectangle(0,0,form.Width,form.Height));
                var rect=new Rectangle((bitmap.Width-form.ClientSize.Width)/2,
                    bitmap.Height-form.ClientSize.Height-(bitmap.Width-form.ClientSize.Width)/2,
                    form.ClientSize.Width,form.ClientSize.Height);
                using(var client=bitmap.Clone(rect,PixelFormat.Format32bppArgb))
                    client.Save(Path.Combine("build","temp",file+".png"),ImageFormat.Png);
            }
        }

        [STAThread] public static int Main()
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                TestRules(); TestInstall();
                using(var wizard=new Wizard(false)) Preview(wizard,"setup");
                using(var dashboard=new Dashboard()) Preview(dashboard,"dashboard");
                TestAutomation();
                TabFixture.Run(Check);
                Console.WriteLine(passed+" tests passed.");
                return 0;
            }
            catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
