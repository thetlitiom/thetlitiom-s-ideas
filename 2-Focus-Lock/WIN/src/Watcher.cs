using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace FocusLock
{
    internal sealed class Watcher : IDisposable
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder b, int n);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern uint SendInput(uint count, KeyInput[] inputs, int size);

        // x64 INPUT is 40 bytes, with the KEYBDINPUT union starting at byte 8.
        [StructLayout(LayoutKind.Explicit, Size=40)]
        private struct KeyInput
        {
            [FieldOffset(0)] public uint type;
            [FieldOffset(8)] public ushort key;
            [FieldOffset(12)] public uint flags;
            public KeyInput(ushort code, bool up) : this() { type=1; key=code; flags=up ? 2u : 0; }
        }

        private static bool Browser(IntPtr h)
        {
            if (h == IntPtr.Zero || IsIconic(h)) return false;
            var name = new StringBuilder(80);
            GetClassName(h, name, name.Capacity);
            string cls = name.ToString();
            if (cls != "Chrome_WidgetWin_1" && cls != "MozillaWindowClass") return false;
            int pid;
            if (GetWindowThreadProcessId(h, out pid) == 0) return false;
            using (var process = Process.GetProcessById(pid))
                return Rules.Supported(process.ProcessName, cls);
        }

        private static bool IdleInput()
        {
            // Never combine Ctrl+W with held Shift, Alt or another modifier.
            foreach (int key in new[] { 1, 2, 4, 16, 17, 18, 0x5B, 0x5C, 0x57 })
                if (GetAsyncKeyState(key) < 0) return false;
            return true;
        }

        private static bool CloseShortcut(IntPtr window)
        {
            var keys = new[] { new KeyInput(17,false), new KeyInput(87,false),
                new KeyInput(87,true), new KeyInput(17,true) };
            return IdleInput() && GetForegroundWindow() == window
                && SendInput(4, keys, Marshal.SizeOf(typeof(KeyInput))) == 4;
        }

        private readonly Action closed;
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private volatile bool active;
        private int version;
        internal Watcher(Action closed) { this.closed = closed; }
        internal void SetEnabled(bool enabled)
        {
            active = enabled;
            Interlocked.Increment(ref version);
        }

        internal void Start()
        {
            var thread = new Thread(Run) { IsBackground = true, Name = "FocusLock.UIA" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        private void Run()
        {
            var clock = Stopwatch.StartNew();
            var check = new Confirmation();
            BrowserBar bar = null;
            IntPtr window = IntPtr.Zero;
            long refresh = 0;
            int delay = 320;
            while (!stop.WaitOne(delay))
            {
                delay = 320;
                try
                {
                    IntPtr h = GetForegroundWindow();
                    int stamp = version;
                    if (!active || !Browser(h))
                    {
                        window=IntPtr.Zero; bar=null; check.Reset();
                        delay = active ? 500 : 900;
                        continue;
                    }
                    if (window != h || clock.ElapsedMilliseconds >= refresh || bar == null)
                    {
                        check.Reset();
                        window=h;
                        bar=BrowserBar.Find(h);
                        refresh=clock.ElapsedMilliseconds + 15000;
                    }
                    if (bar == null) { delay=1250; continue; }
                    if (!check.Observe(h, bar.Matches(), clock.ElapsedMilliseconds)) continue;
                    check.Reset();
                    Func<bool> current = () => active && stamp == version &&
                        GetForegroundWindow() == h && IdleInput();
                    if (current() && bar.Close(current, () => CloseShortcut(h)))
                    {
                        closed(); bar=null; delay=1100;
                    }
                }
                catch (Exception)
                {
                    // The window or UIA provider may disappear between calls. Fail open.
                    bar=null; check.Reset(); delay=900;
                }
            }
        }

        public void Dispose() { SetEnabled(false); stop.Set(); }
    }
}
