using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace JustFps
{
    public class AppChoice
    {
        public string Exe = "";
        public int Pid;
        public string Label;
        public override string ToString() { return Label; }

        /// <summary>Builds the picker list, OBS style: automatic, the last used app even when closed, then the other open apps.</summary>
        public static List<AppChoice> Build(List<OpenWindow> windows, List<AppSample> samples, string lastUsed)
        {
            var list = new List<AppChoice> { new AppChoice { Label = "Automatic (the app on top)" } };
            int recent = 0;
            var seen = new HashSet<int>();
            foreach (var w in windows)
            {
                // FPS is measured per app, so one entry per process is enough.
                if (!seen.Add(w.Pid)) continue;
                AppSample found = null;
                if (samples != null)
                    foreach (var s in samples)
                        if (s.Pid == w.Pid || (Same(s.Exe, w.Exe) && (found == null || (found.Pid != w.Pid && s.Fps > found.Fps)))) found = s;
                var choice = new AppChoice
                {
                    Exe = w.Exe,
                    Pid = w.Pid,
                    Label = "[" + w.Exe + "]: " + w.Title + (found != null ? "  (" + Math.Round(found.Fps) + " FPS)" : "")
                };
                if (lastUsed != "" && Same(w.Exe, lastUsed)) list.Insert(1 + recent++, choice); else list.Add(choice);
            }

            if (lastUsed != "" && recent == 0)
                list.Insert(1, new AppChoice { Exe = lastUsed, Label = "[" + lastUsed + "]: last used, not open" });
            return list;
        }

        public static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    }

    public class SettingsWindow : Window
    {
        readonly Settings settings;
        readonly Monitor monitor;
        readonly IFpsSource source;
        readonly Action changed;
        readonly ComboBox apps = new ComboBox();
        readonly TextBlock status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        readonly Button restart = new Button { Content = "Restart as administrator", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        readonly Func<string, bool> bind; // makes a shortcut active; false when it is taken
        readonly TextBlock colorNote = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
        bool filling;
        string listed = ""; // the open apps the list was built from
        int ticks;

        public SettingsWindow(Settings settings, Monitor monitor, IFpsSource source, Action changed, Func<string, bool> bind)
        {
            this.settings = settings;
            this.monitor = monitor;
            this.source = source;
            this.changed = changed;
            this.bind = bind;

            Theme.Apply(this, settings.Light);
            SourceInitialized += delegate { Theme.TitleBar(new WindowInteropHelper(this).Handle, settings.Light); };
            status.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            Title = "JustFPS";
            Width = 400;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 13;

            var root = new StackPanel { Margin = new Thickness(18) };
            Content = root;

            var top = new DockPanel();
            var theme = new CheckBox { IsChecked = settings.Light, ToolTip = "Dark or light theme", VerticalAlignment = VerticalAlignment.Top };
            System.Windows.Automation.AutomationProperties.SetName(theme, "Light theme");
            theme.SetResourceReference(StyleProperty, "ThemeSwitch");
            RoutedEventHandler switched = delegate
            {
                settings.Light = theme.IsChecked == true;
                Theme.Apply(this, settings.Light);
                changed();
            };
            theme.Checked += switched;
            theme.Unchecked += switched;
            DockPanel.SetDock(theme, Dock.Right);
            top.Children.Add(theme);
            top.Children.Add(Label("App to monitor"));
            root.Children.Add(top);
            root.Children.Add(apps);
            root.Children.Add(status);
            var tip = new TextBlock
            {
                Text = "Play in borderless. Fullscreen can hide the number.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            };
            tip.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            root.Children.Add(tip);
            root.Children.Add(restart);
            apps.DropDownOpened += delegate { FillApps(); };
            apps.SelectionChanged += delegate
            {
                var c = apps.SelectedItem as AppChoice;
                if (filling || c == null) return;
                settings.App = c.Exe;
                if (c.Exe != "") settings.LastApp = c.Exe;
                monitor.PreferredPid = c.Pid;
                changed();
            };
            restart.Click += delegate { RestartAsAdmin(); };

            root.Children.Add(Label("Number size"));
            var size = new Slider { Minimum = 24, Maximum = 300, Value = settings.Size, IsMoveToPointEnabled = true };
            size.ValueChanged += delegate { settings.Size = Math.Round(size.Value); changed(); };
            root.Children.Add(size);

            root.Children.Add(Label("Font"));
            var fonts = new ComboBox { ItemsSource = Settings.Fonts, SelectedItem = settings.Font };
            fonts.SelectionChanged += delegate { settings.Font = (string)fonts.SelectedItem; changed(); };
            root.Children.Add(fonts);

            root.Children.Add(Label("Color"));
            var row = new DockPanel { Height = 26 };
            var swatch = new Button { Width = 60, Background = Swatch(), ToolTip = "Choose a color" };
            System.Windows.Automation.AutomationProperties.SetName(swatch, "Choose a color");
            DockPanel.SetDock(swatch, Dock.Right);
            swatch.Click += delegate
            {
                using (var d = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.ColorTranslator.FromHtml(settings.Color) })
                {
                    if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                    settings.Color = string.Format("#{0:X2}{1:X2}{2:X2}", d.Color.R, d.Color.G, d.Color.B);
                    swatch.Background = Swatch();
                    changed();
                }
            };
            colorNote.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            Action showColor = delegate
            {
                swatch.Visibility = settings.OwnColor ? Visibility.Visible : Visibility.Hidden;
                UpdateColorNote();
            };
            row.Children.Add(swatch);
            row.Children.Add(Check("Use my own color", settings.OwnColor, delegate(bool on) { settings.OwnColor = on; showColor(); }));
            showColor();
            root.Children.Add(row);
            root.Children.Add(colorNote);

            root.Children.Add(Label("Also show"));
            var checks = new StackPanel { Orientation = Orientation.Horizontal };
            var average = Check("Average", settings.ShowAverage, delegate(bool on) { settings.ShowAverage = on; });
            average.ToolTip = "Over the last minute";
            checks.Children.Add(average);
            var low = Check("1% low", settings.ShowLow, delegate(bool on) { settings.ShowLow = on; });
            low.ToolTip = "Your slow moments: 99% of the frames in the last minute were faster than this";
            var high = Check("1% high", settings.ShowHigh, delegate(bool on) { settings.ShowHigh = on; });
            high.ToolTip = "Your best moments: only 1% of the frames in the last minute were faster than this";
            checks.Children.Add(low);
            checks.Children.Add(high);
            checks.Children.Add(Check("Graph", settings.ShowGraph, delegate(bool on) { settings.ShowGraph = on; }));
            root.Children.Add(checks);

            root.Children.Add(Label("Shortcut to show or hide"));
            root.Children.Add(ShortcutPicker());

            root.Children.Add(Label("Position on screen"));
            root.Children.Add(PositionPicker());

            var hint = new TextBlock
            {
                Text = "Closing this window keeps the overlay running. Click the tray icon to come back.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 18, 0, 0)
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            root.Children.Add(hint);

            FillApps();
            UpdateStatus();
        }

        static TextBlock Label(string text)
        {
            return new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 5) };
        }

        void UpdateColorNote()
        {
            int orange, green;
            Settings.Limits(monitor.Hz, out orange, out green);
            colorNote.Text = settings.OwnColor
                ? "Always your color. It no longer shows how good the FPS is."
                : string.Format("Automatic for your {0} Hz screen: red at 30 FPS or less, orange around {1}, green from {2}.", monitor.Hz, orange, green);
        }

        /// <summary>A button that records the next keys pressed.</summary>
        UIElement ShortcutPicker()
        {
            var box = new StackPanel();
            var line = new DockPanel { Height = 28 };
            var clear = new Button { Content = "Clear", Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(8, 0, 0, 0) };
            var record = new Button();
            var note = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
            note.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            bool recording = false;

            Action<string> show = delegate(string message)
            {
                record.Content = recording ? "Press the keys now (Esc to cancel)" : Hotkey.Display(settings.Hotkey);
                clear.Visibility = settings.Hotkey != "" && !recording ? Visibility.Visible : Visibility.Collapsed;
                note.Text = message;
                note.Visibility = message == "" ? Visibility.Collapsed : Visibility.Visible;
            };
            Action<string> stop = delegate(string message)
            {
                if (!recording) return;
                recording = false;
                if (!bind(settings.Hotkey)) message = "Another app is using this shortcut, so it will not work here.";
                show(message);
            };
            record.Click += delegate
            {
                if (recording) return;
                recording = true;
                bind(""); // so that pressing the old shortcut records it instead of using it
                show("");
                record.Focus();
            };
            record.LostKeyboardFocus += delegate { stop(""); };
            Closed += delegate { stop(""); };
            record.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (!recording) return;
                e.Handled = true;
                Key key = e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey
                    : e.Key == Key.DeadCharProcessed ? e.DeadCharProcessedKey : e.Key;
                if (Hotkey.IsModifier(key)) return; // wait for the rest of the combination
                var mods = Keyboard.Modifiers;
                if (key == Key.Escape && mods == ModifierKeys.None) { stop(""); return; }
                if (!Hotkey.IsAllowed(key, mods)) { show("That key is needed for typing or playing. Add Ctrl or Alt to it, or use a key like F10."); return; }
                string shortcut = Hotkey.Write(key, mods);
                if (!bind(shortcut)) { show(Hotkey.Display(shortcut) + " is already used by another app. Try something else."); return; }
                settings.Hotkey = shortcut;
                stop("");
                changed();
            };
            clear.Click += delegate { settings.Hotkey = ""; bind(""); show(""); changed(); };

            DockPanel.SetDock(clear, Dock.Right);
            line.Children.Add(clear);
            line.Children.Add(record);
            box.Children.Add(line);
            box.Children.Add(note);
            show("");
            return box;
        }

        /// <summary>A small drawing of a monitor. Clicking a part of the screen puts the number there.</summary>
        UIElement PositionPicker()
        {
            var spots = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 3 };
            foreach (var name in Settings.Positions)
            {
                string position = name;
                string text = position.Replace("Left", " left").Replace("Right", " right");
                var spot = new RadioButton
                {
                    IsChecked = settings.Position == position,
                    ToolTip = text,
                    HorizontalContentAlignment = position.EndsWith("Right") ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                    VerticalContentAlignment = position.StartsWith("Top") ? VerticalAlignment.Top
                        : position.StartsWith("Bottom") ? VerticalAlignment.Bottom : VerticalAlignment.Center
                };
                System.Windows.Automation.AutomationProperties.SetName(spot, text);
                spot.SetResourceReference(StyleProperty, "Spot");
                spot.Checked += delegate { settings.Position = position; changed(); };
                spots.Children.Add(spot);
            }
            var monitorShape = new ContentControl { Content = spots, Focusable = false, HorizontalAlignment = HorizontalAlignment.Center };
            monitorShape.SetResourceReference(StyleProperty, "Screen");
            return monitorShape;
        }

        CheckBox Check(string text, bool on, Action<bool> set)
        {
            var c = new CheckBox { Content = text, IsChecked = on, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
            RoutedEventHandler toggled = delegate { set(c.IsChecked == true); changed(); };
            c.Checked += toggled;
            c.Unchecked += toggled;
            return c;
        }

        Brush Swatch() { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(settings.Color)); }

        void FillApps()
        {
            int own = Process.GetCurrentProcess().Id;
            var windows = Native.OpenWindows(own);
            listed = Signature(windows);
            var list = AppChoice.Build(windows, source.Read(), settings.LastApp);
            filling = true;
            apps.ItemsSource = list;
            AppChoice pick = null;
            foreach (var c in list)
            {
                if (!AppChoice.Same(c.Exe, settings.App)) continue;
                if (pick == null || c.Pid == monitor.PreferredPid) pick = c;
            }
            apps.SelectedItem = pick;
            filling = false;
        }

        static string Signature(List<OpenWindow> windows)
        {
            var pids = new SortedSet<int>();
            foreach (var w in windows) pids.Add(w.Pid);
            return string.Join(" ", pids);
        }

        public void UpdateStatus()
        {
            // Look every second, but only rebuild the list when an app opened or closed,
            // so that it does not move under the mouse for nothing.
            if (++ticks % 10 == 0 && Signature(Native.OpenWindows(Process.GetCurrentProcess().Id)) != listed) FillApps();
            UpdateColorNote();
            restart.Visibility = source.NeedsAdmin ? Visibility.Visible : Visibility.Collapsed;
            if (source.Problem != null) status.Text = source.Problem;
            else if (monitor.Current != null) status.Text = "Reading " + monitor.Current.Exe + ".";
            else if (settings.App == "") status.Text = "Waiting for a game to be on top.";
            else status.Text = "No FPS from " + settings.App + ". It is closed or not drawing right now.";
        }

        static void RestartAsAdmin()
        {
            try
            {
                Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "restart") { Verb = "runas" });
                Application.Current.Shutdown();
            }
            catch (System.ComponentModel.Win32Exception) { } // the permission prompt was declined
        }
    }
}
