using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace JustFps
{
    public class OpenWindow
    {
        public int Pid;
        public string Exe;
        public string Title;
    }

    public static class Native
    {
        delegate bool EnumProc(IntPtr hwnd, IntPtr l);

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);

        const int ExStyle = -20;
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }

        const int Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, IntPtr settings);

        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        /// <summary>Lets another process take the focus that the user's click gave to this one.</summary>
        public static void AllowForeground()
        {
            string own = Process.GetCurrentProcess().ProcessName + ".exe";
            foreach (var p in ExeNames())
                if (string.Equals(p.Value, own, StringComparison.OrdinalIgnoreCase)) AllowSetForegroundWindow(p.Key);
        }

        [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint flags);

        public static void UseSystemLibrariesOnly() { SetDefaultDllDirectories(0x800); }

        public static void BringToFront(IntPtr h)
        {
            SetForegroundWindow(h);
            // Even if Windows refuses the focus, end up above the other windows: topmost, then normal again.
            const uint noMoveSizeActivate = 0x0001 | 0x0002 | 0x0010;
            SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, noMoveSizeActivate);
            SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, noMoveSizeActivate);
        }

        /// <summary>Current refresh rate of a screen, or 60 when Windows does not say.</summary>
        public static int RefreshRate(Screen screen)
        {
            // DEVMODEW: 220 bytes, its own size at 68, refresh rate at 184
            IntPtr p = Marshal.AllocHGlobal(220);
            try
            {
                Marshal.Copy(new byte[220], 0, p, 220);
                Marshal.WriteInt16(p, 68, 220);
                int hz = EnumDisplaySettings(screen.DeviceName, -1, p) ? Marshal.ReadInt32(p, 184) : 0;
                return hz > 1 ? hz : 60; // 0 and 1 mean "default"
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        /// <summary>Process behind a window. Store apps sit inside a frame that belongs to Windows, so look within.</summary>
        static int WindowPid(IntPtr h)
        {
            IntPtr inner = FindWindowEx(h, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
            int pid;
            GetWindowThreadProcessId(inner != IntPtr.Zero ? inner : h, out pid);
            return pid;
        }

        /// <summary>"game.exe", or an empty string when the process is gone.</summary>
        public static string ExeName(int pid)
        {
            string name;
            return ExeNames().TryGetValue(pid, out name) ? name : "";
        }

        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ProcessEntry
        {
            public int Size, Usage, Pid;
            public IntPtr Heap;
            public int Module, Threads, Parent, Priority, Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe;
        }

        /// <summary>
        /// Names of all running processes, from the list Windows keeps. No process is opened for this,
        /// so the app never holds any access to a game.
        /// </summary>
        static Dictionary<int, string> ExeNames()
        {
            var names = new Dictionary<int, string>();
            IntPtr snapshot = CreateToolhelp32Snapshot(2, 0);
            if (snapshot == new IntPtr(-1)) return names;
            var e = new ProcessEntry { Size = Marshal.SizeOf(typeof(ProcessEntry)) };
            for (bool more = Process32FirstW(snapshot, ref e); more; more = Process32NextW(snapshot, ref e)) names[e.Pid] = e.Exe;
            CloseHandle(snapshot);
            return names;
        }

        /// <summary>Process that owns the focused window, and the screen that window is on.</summary>
        public static int Foreground(out Screen screen)
        {
            IntPtr h = GetForegroundWindow();
            int pid = WindowPid(h);
            screen = Screen.FromHandle(h);
            return pid;
        }

        /// <summary>Keeps the overlay out of Alt+Tab and lets clicks fall through to the game.</summary>
        public static void StyleOverlay(IntPtr h)
        {
            SetWindowLong(h, ExStyle, GetWindowLong(h, ExStyle) | ToolWindow | NoActivate | Transparent);
        }

        /// <summary>Puts the overlay above everything else, at one of Settings.Positions on the screen.</summary>
        public static void Place(IntPtr h, Screen screen, string position)
        {
            Rect r;
            if (!GetWindowRect(h, out r)) return;
            var p = Spot(screen.Bounds, r.Right - r.Left, r.Bottom - r.Top, position);
            SetWindowPos(h, new IntPtr(-1), p.X, p.Y, 0, 0, 0x0001 | 0x0010); // no size, no activate
        }

        public static System.Drawing.Point Spot(System.Drawing.Rectangle b, int w, int h, string position)
        {
            const int margin = 12;
            int x = position.EndsWith("Right") ? b.Right - w - margin : b.Left + margin;
            int y = position.StartsWith("Top") ? b.Top + margin
                : position.StartsWith("Bottom") ? b.Bottom - h - margin
                : b.Top + (b.Height - h) / 2;
            return new System.Drawing.Point(x, y);
        }

        /// <summary>The windows a user would recognise, as in the Alt+Tab list.</summary>
        public static List<OpenWindow> OpenWindows(int ownPid)
        {
            var list = new List<OpenWindow>();
            var names = ExeNames();
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero) return true; // 4 = owner
                if ((GetWindowLong(h, ExStyle) & ToolWindow) != 0) return true;
                int cloaked;
                if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                var title = new StringBuilder(256);
                if (GetWindowText(h, title, title.Capacity) == 0) return true;
                int pid = WindowPid(h);
                if (pid == ownPid) return true;
                string exe;
                if (names.TryGetValue(pid, out exe)) list.Add(new OpenWindow { Pid = pid, Exe = exe, Title = title.ToString() });
                return true;
            }, IntPtr.Zero);
            list.Sort(delegate(OpenWindow a, OpenWindow b) { return string.Compare(a.Exe, b.Exe, StringComparison.OrdinalIgnoreCase); });
            return list;
        }
    }
}
