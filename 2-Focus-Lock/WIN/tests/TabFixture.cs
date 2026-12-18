using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Interop;

namespace FocusLock
{
    // This fixture exposes actual UIA Selection and Invoke providers without using a real profile.
    internal static class TabFixture
    {
        internal static void Run(Action<bool,string> check)
        {
            var panel=new StackPanel();
            var edit=new TextBox { Text="https://www.bilibili.com/" };
            AutomationProperties.SetName(edit,"Address and search bar");
            panel.Children.Add(edit);
            var tabs=new TabControl();
            panel.Children.Add(tabs);
            var close=new Button { Content="关闭标签页" };
            var home=new TabItem { Header="Home",Content=close };
            var video=new TabItem { Header="Video" };
            tabs.Items.Add(home);
            tabs.Items.Add(video);
            tabs.SelectedIndex=0;
            var window=new Window { Content=panel,Width=320,Height=150,ShowInTaskbar=false,
                ShowActivated=false,WindowStartupLocation=WindowStartupLocation.CenterScreen,Title="FocusLock tab test" };
            Exception failure=null;
            bool fallback=false;
            using(var clicked=new ManualResetEvent(false))
            {
                close.Click+=delegate {
                    tabs.Items.Remove(home);
                    edit.Text="https://www.bilibili.com/video/BVtest";
                    clicked.Set();
                };
                window.ContentRendered+=delegate {
                    var handle=new WindowInteropHelper(window).Handle;
                    var worker=new Thread((ThreadStart)delegate {
                        try
                        {
                            var bar=BrowserBar.Find(handle);
                            check(bar!=null && bar.Matches(),"address in tab window");
                            bool requested=bar.Close(()=>true,delegate { fallback=true;return false; });
                            check(requested && !fallback,"direct tab button selected");
                            check(clicked.WaitOne(3000),"invoked close button");
                            check(!bar.Matches(),"video remains after closing homepage");
                        }
                        catch(Exception ex) { failure=ex; }
                        finally { window.Dispatcher.BeginInvoke((Action)window.Close); }
                    });
                    worker.SetApartmentState(ApartmentState.MTA);
                    worker.IsBackground=true;
                    worker.Start();
                };
                window.ShowDialog();
                if(failure!=null) throw failure;
                check(tabs.Items.Count==1 && tabs.Items[0]==video,"other tab was not closed");
            }
        }
    }
}
