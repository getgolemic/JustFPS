using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("JustFPS")]
[assembly: AssemblyProduct("JustFPS")]
[assembly: AssemblyVersion("1.0.1.0")]
// Load Windows libraries from the Windows folder only, never a same-named file placed next to the app.
[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]

namespace JustFps
{
    public class App : Application
    {
        readonly string settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
        readonly Monitor monitor = new Monitor(Stopwatch.Frequency);
        WindowsSource source;
        readonly int ownPid = Process.GetCurrentProcess().Id;
        Settings settings;
        OverlayWindow overlay;
        SettingsWindow window;
        Forms.NotifyIcon tray;
        int foregroundPid;
        string foregroundExe = "";

        [STAThread]
        public static void Main(string[] args)
        {
            Native.UseSystemLibrariesOnly();
            const string name = "JustFps.ShowSettings";
            bool first;
            EventWaitHandle signal;
            try
            {
                // "restart": the copy that launched this one is still closing, so give it a moment.
                EventWaitHandle old;
                for (int i = 0; args.Length > 0 && args[0] == "restart" && i < 50 && EventWaitHandle.TryOpenExisting(name, out old); i++)
                {
                    old.Dispose();
                    Thread.Sleep(100);
                }
                signal = new EventWaitHandle(false, EventResetMode.AutoReset, name, out first);
            }
            catch (UnauthorizedAccessException)
            {
                // Windows does not let a normal copy talk to one that runs as administrator.
                MessageBox.Show("JustFPS is already running as administrator. Click its icon next to the clock.", "JustFPS");
                return;
            }
            using (var show = signal)
            {
                if (!first)
                {
                    // Already running: have that copy show its window, and let it come to the front.
                    Native.AllowForeground();
                    show.Set();
                    return;
                }
                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                ThreadPool.RegisterWaitForSingleObject(show, delegate
                {
                    app.Dispatcher.BeginInvoke(new Action(app.OpenSettings));
                }, null, -1, false);
                app.Run();
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            settings = Settings.Load(settingsPath);
            source = new WindowsSource("JustFPS");
            overlay = new OverlayWindow(settings, monitor);
            overlay.Show();

            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Settings", null, delegate { OpenSettings(); });
            menu.Items.Add("Exit", null, delegate { Shutdown(); });
            Theme.Apply(menu, settings.Light);
            tray = new Forms.NotifyIcon { Icon = LoadIcon(), Text = "JustFPS", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += delegate(object s, Forms.MouseEventArgs m) { if (m.Button == Forms.MouseButtons.Left) OpenSettings(); };

            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += delegate
            {
                Forms.Screen screen;
                int pid = Native.Foreground(out screen);
                if (pid != foregroundPid) { foregroundPid = pid; foregroundExe = Native.ExeName(pid); }
                monitor.Update(source.Read(), settings.App, pid, foregroundExe, ownPid);
                overlay.Tick(foregroundExe, screen);
                if (window != null) window.UpdateStatus();
            };
            timer.Start();

            OpenSettings(); // opening the app always shows its window
        }

        static Icon LoadIcon()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.ico"))
                return new Icon(s, Forms.SystemInformation.SmallIconSize);
        }

        void OpenSettings()
        {
            if (window == null)
            {
                window = new SettingsWindow(settings, monitor, source, delegate { overlay.View.Refresh(); Theme.Apply(tray.ContextMenuStrip, settings.Light); }, overlay.Bind);
                window.Closed += delegate { window = null; overlay.Preview = false; Save(); };
                overlay.Preview = true;
                window.Show();
            }
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
            Native.BringToFront(new System.Windows.Interop.WindowInteropHelper(window).Handle);
        }

        void Save()
        {
            try { settings.Save(settingsPath); }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                MessageBox.Show("The settings could not be saved next to the app:\n" + ex.Message, "JustFPS");
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (window != null) Save();
            if (tray != null) tray.Dispose();
            if (source != null) source.Dispose();
            base.OnExit(e);
        }
    }
}
