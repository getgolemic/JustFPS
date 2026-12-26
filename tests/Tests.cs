using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace JustFps
{
    /// <summary>The live part runs three small off-screen windows for a few seconds. Optional argument: folder for preview images.</summary>
    static class Tests
    {
        static int failed;

        static void Check(string name, bool ok)
        {
            Console.WriteLine((ok ? "ok    " : "FAIL  ") + name);
            if (!ok) failed++;
        }

        static AppSample S(int pid, string exe, double fps, long stamp)
        {
            return new AppSample { Pid = pid, Exe = exe, Fps = fps, InstantFps = fps, Stamp = stamp };
        }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 4 && args[0] == "target")
                return Target.Run(args[1], double.Parse(args[2]), double.Parse(args[3]));

            var c = new FrameCounter(1000); // 1000 ticks per second
            Func<int, string> exe = delegate(int pid) { return pid == 9 ? "" : "p" + pid + ".exe"; };
            for (int t = 0; t <= 2000; t += 10) { c.Add(1, 0xA, t); c.Add(1, 0, t + 1); }   // DirectX, seen twice
            for (int t = 0; t <= 2000; t += 20) c.Add(2, 0, t);                             // Vulkan, kernel only
            for (int t = 0; t <= 2000; t += 100) c.Add(1, 0xB, t);                          // small second surface
            for (int t = 0; t <= 2000; t += 10) c.Add(9, 0, t);                             // already closed
            var got = c.Read(2000, exe);
            got.Sort(delegate(AppSample x, AppSample y) { return x.Pid - y.Pid; });
            Check("counts each frame once, busiest surface wins", got.Count == 2 && Math.Abs(got[0].Fps - 100) < 0.01 && got[0].Exe == "p1.exe");
            Check("kernel-only app is measured", Math.Abs(got[1].Fps - 50) < 0.01);
            long stamp = got[0].Stamp;
            for (int t = 2010; t <= 2200; t += 40) c.Add(1, 0xA, t);
            got = c.Read(2200, exe);
            var one = got.Find(delegate(AppSample x) { return x.Pid == 1; });
            Check("number holds for half a second, graph moves", one.Stamp == stamp && Math.Abs(one.Fps - 100) < 0.01 && Math.Abs(one.InstantFps - 25) < 0.01);
            Check("apps that stop drawing disappear", c.Read(5000, exe).Count == 0);
            c.Add(3, 0, 6000);
            Check("a single frame is not a frame rate", c.Read(6000, exe).Count == 0);

            for (int t = 0; t <= 1000; t += 10) c.Add(4, 0, t + 10000);
            for (int t = 1200; t <= 2100; t += 10) c.Add(4, 0, t + 10000); // 0.2 s stutter at the edge of the second
            Check("a stutter does not read too high", Math.Abs(c.Read(12100, exe)[0].Fps - 90.5) < 0.6);

            var flood = new FrameCounter(1000000);
            for (int i = 0; i < 200000; i++) flood.Add(1, (ulong)(i % 5000 + 1), i);
            for (int i = 0; i < 200000; i++) flood.Add(2, 0, i);
            var flooded = flood.Read(200000, exe);
            Check("a flood of fake frames is capped", flooded.Count == 2 && flooded.TrueForAll(delegate(AppSample x) { return x.Frames.Length <= 20000; }));
            Check("process names", Native.ExeName(Process.GetCurrentProcess().Id) == "Tests.exe" && Native.ExeName(-5) == "");

            Live();

            var m = new Monitor(1000);
            var two = new List<AppSample> { S(1, "a.exe", 100, 1), S(2, "b.exe", 50, 1) };
            m.Update(two, "", 2, "b.exe", 99); Check("automatic follows focus", m.Current.Pid == 2);
            m.Update(two, "", 77, "idle.exe", 99); Check("automatic keeps the game after alt-tab", m.Current.Pid == 2);
            m.Update(two, "A.EXE", 2, "b.exe", 99); Check("picked app wins over focus", m.Current.Pid == 1);
            m.Update(two, "c.exe", 1, "a.exe", 99); Check("picked app not running shows nothing", m.Current == null);
            m.Update(new List<AppSample> { S(99, "self.exe", 10, 1) }, "", 99, "self.exe", 99); Check("never monitors itself", m.Current == null);
            var twins = new List<AppSample> { S(5, "a.exe", 30, 1), S(6, "a.exe", 90, 1) };
            m.PreferredPid = 6;
            m.Update(twins, "a.exe", 0, "", 99); Check("picks the chosen copy of the same exe", m.Current.Pid == 6);
            m.Update(null, "a.exe", 0, "", 99); Check("measuring stopped", m.Current == null);
            m.PreferredPid = 0;
            m.Update(twins, "", 4, "a.exe", 99); Check("finds the drawing process of a browser", m.Current.Pid == 6);

            var windows = new List<OpenWindow> {
                new OpenWindow { Pid = 1, Exe = "a.exe", Title = "Game A" }, new OpenWindow { Pid = 1, Exe = "a.exe", Title = "Second" } };
            var choices = AppChoice.Build(windows, two, "gone.exe");
            Check("picker keeps the last used app when closed", choices.Count == 3 && choices[1].Label == "[gone.exe]: last used, not open"
                && choices[2].Label == "[a.exe]: Game A  (100 FPS)");
            windows.Add(new OpenWindow { Pid = 7, Exe = "z.exe", Title = "Z" });
            choices = AppChoice.Build(windows, two, "Z.exe");
            Check("last used app comes first when open, listed once", choices.Count == 3 && choices[1].Label == "[z.exe]: Z" && choices[2].Exe == "a.exe");
            Check("no last used app, only open ones", AppChoice.Build(windows, two, "").Count == 3);

            string file = Path.GetTempFileName();
            new Settings { ShowAverage = true, App = "x.exe", Size = 120.5, Color = "#00FF88", ShowHigh = true, Hotkey = "Ctrl+Shift+F10", Position = "MiddleRight", Light = true, Font = "Impact", OwnColor = true }.Save(file);
            var s = Settings.Load(file);
            Check("settings round trip", s.App == "x.exe" && s.Size == 120.5 && s.Color == "#00FF88" && s.ShowAverage && s.ShowHigh && !s.ShowLow && s.Hotkey == "Ctrl+Shift+F10" && s.Position == "MiddleRight" && s.OnRight && s.Light && s.Font == "Impact" && s.OwnColor);
            File.WriteAllText(file, "App=old.exe\nMin=1\nHotkey=A\nSize=abc\nFont=Papyrus\nColor=red\nPosition=Centre\njunk");
            s = Settings.Load(file);
            Check("damaged settings fall back", s.Size == 96 && s.Color == "#FFFFFF" && s.Position == "TopLeft" && !s.Light && s.Font == "Segoe UI" && !s.OwnColor && s.Hotkey == "" && s.LastApp == "old.exe")
                ; Check("old min setting becomes 1% low", s.ShowLow && !s.ShowHigh);
            File.Delete(file);

            var b = new System.Drawing.Rectangle(-1920, 0, 1920, 1080); // a second monitor on the left
            string spots = "";
            foreach (var name in Settings.Positions) { var p = Native.Spot(b, 200, 100, name); spots += p.X + "," + p.Y + " "; }
            Check("six positions", spots == "-1908,12 -212,12 -1908,490 -212,490 -1908,968 -212,968 ");

            string big = Path.GetTempFileName();
            File.WriteAllText(big, "Size=200\n" + new string('x', 100000));
            Check("an oversized settings file is ignored", Settings.Load(big).Size == 96);
            using (File.Open(big, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Check("a locked settings file does not crash the app", Settings.Load(big).Size == 96);
            File.Delete(big);

            string colors = "";
            foreach (var f in new double[] { 5, 30, 42, 54, 240 }) colors += string.Join(",", Settings.AutoColor(f, 60)) + " ";
            Check("red, orange, green by FPS", colors == "255,70,70 255,70,70 255,160,40 70,225,110 70,225,110 ");
            var between = Settings.AutoColor(48, 60);
            Check("colors blend in between", between[0] < 255 && between[0] > 70 && between[1] > 160 && between[1] < 225);

            int orange, green;
            Settings.Limits(144, out orange, out green);
            Check("144 Hz screen: orange 80, green 130", orange == 80 && green == 130);
            Settings.Limits(300, out orange, out green);
            Check("300 Hz screen: green from 144, not 270", orange == 87 && green == 144);
            foreach (var screen in System.Windows.Forms.Screen.AllScreens)
            {
                int hz = Native.RefreshRate(screen);
                Settings.Limits(hz, out orange, out green);
                Check("refresh rate of " + screen.DeviceName + ": " + hz + " Hz, orange " + orange + ", green " + green, hz >= 24 && hz <= 1000);
            }

            // 1% low and high: 100 FPS with 3% of the frames twice as slow and 3% twice as fast
            var history = new List<long>();
            long at = 5000;
            for (int i = 0; i < 8000; i++) history.Add(at += i % 100 < 3 ? 20 : i % 100 < 6 ? 5 : 10);
            var pm = new Monitor(1000);
            for (int i = 0; i + 100 <= history.Count; i += 50) // overlapping reads, as in the app
                pm.Update(new List<AppSample> { new AppSample { Pid = 1, Exe = "a.exe", Fps = 100, Stamp = i, Frames = history.GetRange(i, 100).ToArray() } }, "", 1, "a.exe", 99);
            Check("1% low and high", pm.Low == 50 && pm.High == 200);
            // 94 frames of 10 ms, 3 of 20 and 3 of 5 make 100 frames in 1015 ms
            Check("average", Math.Abs(pm.Average - 100000.0 / 1015) < 0.2);
            var pause = new long[150];
            for (int i = 0; i < 150; i++) pause[i] = at + 600000 + i * 10; // ten minutes alt-tabbed out
            pm.Update(new List<AppSample> { new AppSample { Pid = 1, Exe = "a.exe", Fps = 100, Stamp = -1, Frames = pause } }, "", 1, "a.exe", 99);
            Check("a pause is not a slow frame", pm.Low == 50);
            at += 600000 + 1490;
            for (int n = 0; n < 65; n++)
            {
                var steady = new long[101];
                for (int i = 0; i <= 100; i++) steady[i] = at + i * 10;
                at += 1000;
                pm.Update(new List<AppSample> { new AppSample { Pid = 1, Exe = "a.exe", Fps = 100, Stamp = -2 - n, Frames = steady } }, "", 1, "a.exe", 99);
            }
            Check("bad moments fade after a minute", pm.Low == 100 && pm.High == 100 && Math.Abs(pm.Average - 100) < 0.01);

            Check("shortcut rules", !Hotkey.IsAllowed(Key.W, ModifierKeys.None) && !Hotkey.IsAllowed(Key.W, ModifierKeys.Shift)
                && Hotkey.IsAllowed(Key.W, ModifierKeys.Control) && Hotkey.IsAllowed(Key.F10, ModifierKeys.None) && !Hotkey.IsAllowed(Key.LeftCtrl, ModifierKeys.Control));
            Check("shortcut names", Hotkey.Write(Key.D1, ModifierKeys.Control | ModifierKeys.Shift) == "Ctrl+Shift+D1"
                && Hotkey.Display("Ctrl+Shift+D1") == "Ctrl + Shift + 1" && Hotkey.Display("F10") == "F10" && Hotkey.Display("") == "Not set");
            Shortcut();

            if (args.Length > 0) Previews(args[0]);
            Console.WriteLine(failed == 0 ? "All passed" : failed + " failed");
            return failed;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);

        /// <summary>Uses a combination no keyboard has, and delivers it by message so no real keys are pressed.</summary>
        static void Shortcut()
        {
            const string rare = "Ctrl+Alt+Shift+F23";
            var overlay = new OverlayWindow(new Settings { Hotkey = rare }, new Monitor(1000)) { Preview = true, Opacity = 0 };
            overlay.Show();
            var handle = new System.Windows.Interop.WindowInteropHelper(overlay).Handle;
            using (var other = new System.Windows.Forms.Form())
            {
                Check("saved shortcut is active, and a taken one is noticed", !Hotkey.Register(other.Handle, rare));
                SendMessage(handle, Hotkey.Message, (IntPtr)1, IntPtr.Zero);
                bool hidden = overlay.View.Visibility == Visibility.Hidden;
                SendMessage(handle, Hotkey.Message, (IntPtr)1, IntPtr.Zero);
                Check("shortcut hides, then shows", hidden && overlay.View.Visibility == Visibility.Visible);
                SendMessage(handle, Hotkey.Message, (IntPtr)1, IntPtr.Zero);
                Check("clearing the shortcut shows it again and frees the keys", overlay.Bind("") && overlay.Shown && Hotkey.Register(other.Handle, rare));
            }
            overlay.Close();
        }

        class Still : IFpsSource
        {
            public List<AppSample> Read() { return new List<AppSample>(); }
            public string Problem { get { return null; } }
            public bool NeedsAdmin { get { return false; } }
        }

        /// <summary>Measures real windows that count their own frames, all at the same time.</summary>
        static void Live()
        {
            using (var source = new WindowsSource("JustFPS test"))
            {
                Check("measuring starts" + (source.Problem == null ? "" : ": " + source.Problem), source.Problem == null);
                if (source.Problem != null) return;
                var runs = new[] { "dx11 60", "dx11 237", "opengl 144" };
                var targets = new List<Process>();
                foreach (var run in runs)
                    targets.Add(Process.Start(new ProcessStartInfo(typeof(Tests).Assembly.Location, "target " + run + " 6")
                        { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true }));
                // Read all the output right away, or a full pipe would stall the windows.
                var output = targets.ConvertAll(delegate(Process p) { return p.StandardOutput.ReadToEndAsync(); });
                var seen = new List<AppSample>[runs.Length];
                for (int i = 0; i < runs.Length; i++) seen[i] = new List<AppSample>();
                var clock = Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < 5)
                {
                    System.Threading.Thread.Sleep(100);
                    foreach (var s in source.Read())
                        for (int i = 0; i < runs.Length; i++) if (s.Pid == targets[i].Id && !seen[i].Contains(s)) seen[i].Add(s);
                }
                for (int i = 0; i < runs.Length; i++)
                {
                    var frames = Array.ConvertAll(output[i].Result.Split(' '), long.Parse);
                    targets[i].WaitForExit();
                    // Compare each reading with the frames shown in that same second. The load on the PC may
                    // make the window miss its target rate, which must not matter.
                    int good = 0, all = 0;
                    double worst = 0, measured = 0, real = 0;
                    foreach (var s in seen[i])
                    {
                        if (s.Stamp - frames[0] < Stopwatch.Frequency) continue; // not a full second yet
                        var shown = Array.FindAll(frames, delegate(long t) { return t <= s.Stamp && t > s.Stamp - Stopwatch.Frequency; });
                        all++;
                        double off = Math.Abs(s.Fps - shown.Length);
                        if (off <= Math.Max(1.5, shown.Length * 0.02)) good++;
                        if (off >= worst) { worst = off; measured = s.Fps; real = shown.Length; }
                    }
                    Check(string.Format("{0}: {1} of {2} readings right, worst: measured {3:0.0}, really {4}", runs[i], good, all, measured, real), all >= 5 && good == all);
                }
            }
        }

        static void Previews(string folder)
        {
            var m = new Monitor(1000);
            m.Hz = 144;
            var rnd = new Random(4);
            for (uint i = 1; i <= 120; i++)
                m.Update(new List<AppSample> { S(1, "game.exe", 144 + 10 * Math.Sin(i / 9.0) + rnd.Next(-5, 5) - (i == 80 ? 60 : 0), i) }, "", 1, "game.exe", 99);

            foreach (int f in new[] { 25, 45, 90 })
            {
                var one = new Monitor(1000);
                one.Update(new List<AppSample> { S(1, "game.exe", f, 1) }, "", 1, "game.exe", 99);
                Save(new OverlayView(new Settings { Position = "TopRight" }, one), Path.Combine(folder, "auto" + f + ".png"));
            }
            m.Average = 143;
            m.Low = 91;
            m.High = 157;
            Save(new OverlayView(new Settings(), m), Path.Combine(folder, "number.png"));
            Save(new OverlayView(new Settings { ShowAverage = true, ShowLow = true, ShowHigh = true, ShowGraph = true, Color = "#5CFF9D", Position = "TopRight" }, m), Path.Combine(folder, "all.png"));

            var chosen = new Settings { ShowLow = true };
            var w = new SettingsWindow(chosen, m, new Still(), delegate { }, delegate { return true; });
            w.ShowActivated = false;
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = -20000;
            w.Show();
            w.UpdateLayout();
            Write((FrameworkElement)w.Content, Path.Combine(folder, "settings.png"), w.Background);

            // Hit-test the middle of each sixth of the drawn screen, the way a mouse click lands.
            System.Windows.Controls.ContentControl screen = null;
            foreach (var child in ((System.Windows.Controls.Panel)w.Content).Children)
                if (child.GetType() == typeof(System.Windows.Controls.ContentControl)) screen = (System.Windows.Controls.ContentControl)child;
            var grid = (FrameworkElement)screen.Content;
            string picked = "";
            for (int i = 0; i < 6; i++)
            {
                var hit = grid.InputHitTest(new Point(grid.ActualWidth * (i % 2 * 2 + 1) / 4, grid.ActualHeight * (i / 2 * 2 + 1) / 6)) as DependencyObject;
                while (hit != null && !(hit is System.Windows.Controls.RadioButton)) hit = VisualTreeHelper.GetParent(hit);
                if (hit != null) ((System.Windows.Controls.RadioButton)hit).IsChecked = true;
                picked += chosen.Position + " ";
            }
            Check("clicking the drawn monitor sets each position", picked == string.Join(" ", Settings.Positions) + " ");
            int installed = 0;
            foreach (var f in Fonts.SystemFontFamilies) if (Array.IndexOf(Settings.Fonts, f.Source) >= 0) installed++;
            Check("every offered font is installed", installed == Settings.Fonts.Length);

            // The list follows along when an app opens or closes.
            var list = (System.Windows.Controls.ComboBox)((System.Windows.Controls.Panel)w.Content).Children[1];
            Func<int, bool> has = delegate(int pid)
            {
                for (int i = 0; i < 10; i++) w.UpdateStatus();
                foreach (AppChoice c in list.Items) if (c.Pid == pid) return true;
                return false;
            };
            var opened = Process.Start(new ProcessStartInfo(typeof(Tests).Assembly.Location, "target opengl 30 2") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true });
            System.Threading.Thread.Sleep(1000);
            bool appeared = has(opened.Id);
            opened.StandardOutput.ReadToEnd();
            opened.WaitForExit();
            Check("app list follows opened and closed apps", appeared && !has(opened.Id));

            // Record a shortcut the way a user does: click, a letter alone (refused), then a function key.
            var active = "";
            var keys = new Settings { Hotkey = "Ctrl+Alt+K" };
            var rec = new SettingsWindow(keys, m, new Still(), delegate { }, delegate(string k) { active = k; return k != "F8"; })
                { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000 };
            rec.Show();
            System.Windows.Controls.Button record = null;
            Action<DependencyObject> find = null;
            find = delegate(DependencyObject o)
            {
                var button = o as System.Windows.Controls.Button;
                if (button != null && (button.Content as string) == "Ctrl + Alt + K") record = button;
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) find(VisualTreeHelper.GetChild(o, i));
            };
            rec.UpdateLayout();
            find(rec);
            Action click = delegate { record.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); };
            Action<Key> press = delegate(Key k)
            {
                record.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(rec), 0, k) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            };
            click();
            Check("old shortcut is off while recording", active == "");
            press(Key.W);
            press(Key.F8);
            Check("typing keys and taken shortcuts are refused", keys.Hotkey == "Ctrl+Alt+K");
            press(Key.Escape);
            Check("Esc keeps the old shortcut", keys.Hotkey == "Ctrl+Alt+K" && active == "Ctrl+Alt+K");
            click();
            press(Key.F9);
            Check("a new shortcut is saved and active", keys.Hotkey == "F9" && active == "F9" && (string)record.Content == "F9");
            rec.Close();

            // The open list is a separate popup, so it is captured on its own.
            var combo = (System.Windows.Controls.ComboBox)((System.Windows.Controls.Panel)w.Content).Children[1];
            combo.ItemsSource = AppChoice.Build(new List<OpenWindow> {
                new OpenWindow { Pid = 1, Exe = "game.exe", Title = "My Game" }, new OpenWindow { Pid = 2, Exe = "notepad.exe", Title = "Notes" } },
                new List<AppSample> { S(1, "game.exe", 144, 1) }, "");
            combo.IsDropDownOpen = true;
            w.Dispatcher.Invoke(new Action(delegate { }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            var popup = (System.Windows.Controls.Primitives.Popup)combo.Template.FindName("PART_Popup", combo);
            Check("picker list opens", popup.IsOpen && combo.Items.Count >= 1);
            Write((FrameworkElement)popup.Child, Path.Combine(folder, "picker.png"), w.Background);
            combo.IsDropDownOpen = false;
            var before = w.Background.ToString();
            var row = (System.Windows.Controls.Panel)((System.Windows.Controls.Panel)w.Content).Children[0];
            var toggle = new System.Windows.Automation.Peers.CheckBoxAutomationPeer((System.Windows.Controls.CheckBox)row.Children[0]);
            ((System.Windows.Automation.Provider.IToggleProvider)toggle).Toggle();
            Check("sun switch turns the window light", before == "#FF1E1E22" && w.Background.ToString() == "#FFFAFAFC");
            w.UpdateLayout();
            w.Dispatcher.Invoke(new Action(delegate { }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Write((FrameworkElement)w.Content, Path.Combine(folder, "settings-light.png"), w.Background);
            w.Close();
            var own = new SettingsWindow(new Settings { OwnColor = true, Color = "#6EA8FF", Hotkey = "Ctrl+Shift+F10", ShowAverage = true, ShowLow = true, ShowHigh = true, ShowGraph = true }, m, new Still(), delegate { }, delegate { return true; })
                { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000 };
            own.Show();
            own.UpdateLayout();
            Write((FrameworkElement)own.Content, Path.Combine(folder, "settings-own.png"), own.Background);
            own.Close();
            // For the GitHub page: same options as all.png
            var page = new SettingsWindow(new Settings { Hotkey = "Ctrl+Shift+F10", Position = "TopRight", ShowAverage = true, ShowLow = true, ShowHigh = true, ShowGraph = true }, m, new Still(), delegate { }, delegate { return true; })
                { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000 };
            page.Show();
            page.UpdateLayout();
            Write((FrameworkElement)page.Content, Path.Combine(folder, "page.png"), page.Background);
            page.Close();
        }

        static void Save(FrameworkElement e, string path)
        {
            e.Measure(new Size(9999, 9999));
            e.Arrange(new Rect(e.DesiredSize));
            Write(e, path, new LinearGradientBrush(Color.FromRgb(70, 90, 120), Color.FromRgb(200, 170, 120), 0));
        }

        static void Write(FrameworkElement e, string path, Brush back)
        {
            var size = new Size(e.ActualWidth, e.ActualHeight);
            var bmp = new RenderTargetBitmap((int)size.Width * 2, (int)size.Height * 2, 192, 192, PixelFormats.Pbgra32);
            var bg = new DrawingVisual();
            using (var dc = bg.RenderOpen())
            {
                dc.DrawRectangle(back, null, new Rect(size));
                dc.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None }, null, new Rect(size));
            }
            bmp.Render(bg);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using (var f = File.Create(path)) png.Save(f);
        }
    }
}
