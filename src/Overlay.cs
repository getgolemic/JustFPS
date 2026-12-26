using System;
using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace JustFps
{
    /// <summary>Draws the number, average, 1% low and high, and graph.</summary>
    public class OverlayView : FrameworkElement
    {
        readonly Settings settings;
        readonly Monitor monitor;

        public OverlayView(Settings settings, Monitor monitor)
        {
            this.settings = settings;
            this.monitor = monitor;
        }

        public void Refresh() { InvalidateMeasure(); InvalidateVisual(); }

        static string Show(double fps) { return Math.Round(fps).ToString(CultureInfo.InvariantCulture); }

        string Number { get { return monitor.Current == null ? "--" : Show(monitor.Current.Fps); } }

        string Extras
        {
            get
            {
                var lines = new System.Collections.Generic.List<string>();
                bool any = monitor.Current != null && monitor.Average > 0;
                if (settings.ShowAverage) lines.Add("average " + (any ? Show(monitor.Average) : "--"));
                if (settings.ShowLow) lines.Add("1% low " + (any ? Show(monitor.Low) : "--"));
                if (settings.ShowHigh) lines.Add("1% high " + (any ? Show(monitor.High) : "--"));
                return string.Join("\n", lines);
            }
        }

        FormattedText Text(string s, double size, FontWeight weight)
        {
            var face = new Typeface(new FontFamily(settings.Font), FontStyles.Normal, weight, FontStretches.Normal);
            return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Brushes.White,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }

        double Pad { get { return Math.Max(4, settings.Size * 0.06); } }
        double SmallSize { get { return Math.Max(12, settings.Size * 0.2); } }
        double GraphHeight { get { return settings.Size * 0.45; } }

        protected override Size MeasureOverride(Size available)
        {
            // Room for three digits is always kept so the overlay does not jump around.
            double w = Math.Max(Text("000", settings.Size, FontWeights.Bold).Width, Text(Number, settings.Size, FontWeights.Bold).Width);
            double h = Text("0", settings.Size, FontWeights.Bold).Height;
            if (Extras != "")
            {
                var t = Text(Extras, SmallSize, FontWeights.SemiBold);
                w = Math.Max(w, t.Width);
                h += t.Height;
            }
            if (settings.ShowGraph) h += GraphHeight + Pad;
            return new Size(Math.Ceiling(w + 2 * Pad), Math.Ceiling(h + 2 * Pad));
        }

        Color NumberColor()
        {
            if (settings.OwnColor) return (Color)ColorConverter.ConvertFromString(settings.Color);
            if (monitor.Current == null) return Colors.White;
            var c = Settings.AutoColor(monitor.Current.Fps, monitor.Hz);
            return Color.FromRgb(c[0], c[1], c[2]);
        }

        protected override void OnRender(DrawingContext dc)
        {
            var color = NumberColor();
            var brush = new SolidColorBrush(color);
            // Outline contrasts with the chosen colour so the text reads on any game.
            bool dark = color.R * 0.299 + color.G * 0.587 + color.B * 0.114 < 90;
            var outline = new SolidColorBrush(dark ? Color.FromArgb(200, 255, 255, 255) : Color.FromArgb(200, 0, 0, 0));

            double y = Pad;
            y += DrawText(dc, Text(Number, settings.Size, FontWeights.Bold), y, settings.Size * 0.05, brush, outline);
            if (Extras != "")
                y += DrawText(dc, Text(Extras, SmallSize, FontWeights.SemiBold), y, 2.5, brush, outline);
            if (settings.ShowGraph)
                DrawGraph(dc, new Rect(Pad, y + Pad, Math.Max(1, ActualWidth - 2 * Pad), GraphHeight), color, brush, outline);
        }

        double DrawText(DrawingContext dc, FormattedText text, double y, double stroke, Brush fill, Brush outline)
        {
            if (settings.OnRight) text.TextAlignment = TextAlignment.Right; // x is then the right edge
            double x = settings.OnRight ? ActualWidth - Pad : Pad;
            var shape = text.BuildGeometry(new Point(x, y));
            dc.DrawGeometry(null, new Pen(outline, stroke) { LineJoin = PenLineJoin.Round }, shape);
            dc.DrawGeometry(fill, null, shape);
            return text.Height;
        }

        void DrawGraph(DrawingContext dc, Rect r, Color color, Brush brush, Brush outline)
        {
            var points = monitor.Graph;
            if (monitor.Current == null || points.Count < 2) return;
            double top = 1;
            foreach (double v in points) top = Math.Max(top, v * 1.1);

            var line = new StreamGeometry();
            var area = new StreamGeometry();
            using (var lc = line.Open())
            using (var ac = area.Open())
            {
                double step = r.Width / (Monitor.GraphPoints - 1);
                double x0 = r.Right - step * (points.Count - 1);
                ac.BeginFigure(new Point(x0, r.Bottom), true, true);
                for (int i = 0; i < points.Count; i++)
                {
                    var p = new Point(x0 + step * i, r.Bottom - r.Height * points[i] / top);
                    if (i == 0) lc.BeginFigure(p, false, false); else lc.LineTo(p, true, true);
                    ac.LineTo(p, false, false);
                }
                ac.LineTo(r.BottomRight, false, false);
            }
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(50, color.R, color.G, color.B)), null, area);
            dc.DrawGeometry(null, new Pen(outline, 4) { LineJoin = PenLineJoin.Round }, line);
            dc.DrawGeometry(null, new Pen(brush, 2) { LineJoin = PenLineJoin.Round }, line);
        }
    }

    public class OverlayWindow : Window
    {
        readonly Settings settings;
        readonly Monitor monitor;
        public readonly OverlayView View;
        /// <summary>Shows the overlay even without FPS, so changes are visible while the settings are open.</summary>
        public bool Preview;
        System.Windows.Forms.Screen screen = System.Windows.Forms.Screen.PrimaryScreen;
        IntPtr handle;
        int ticks;
        /// <summary>Turned off and on by the user's shortcut.</summary>
        public bool Shown = true;

        public OverlayWindow(Settings settings, Monitor monitor)
        {
            this.settings = settings;
            this.monitor = monitor;
            Title = "JustFPS overlay";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            Content = View = new OverlayView(settings, monitor);
            SizeChanged += delegate { Place(); };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            handle = new WindowInteropHelper(this).Handle;
            Native.StyleOverlay(handle);
            Hotkey.Register(handle, settings.Hotkey);
            HwndSource.FromHwnd(handle).AddHook(delegate(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled)
            {
                if (message == Hotkey.Message) { Shown = !Shown; UpdateVisibility(); }
                return IntPtr.Zero;
            });
        }

        /// <summary>Switches to another shortcut. False when it is already taken.</summary>
        public bool Bind(string shortcut)
        {
            if (shortcut == "") Shown = true; // never leave it hidden with no way to bring it back
            return Hotkey.Register(handle, shortcut);
        }

        /// <summary>Redraws, and follows the monitored app to the screen it is on.</summary>
        public void Tick(string foregroundExe, System.Windows.Forms.Screen foregroundScreen)
        {
            if (monitor.Current != null && AppChoice.Same(monitor.Current.Exe, foregroundExe)) screen = foregroundScreen;
            if (ticks++ % 20 == 0) monitor.Hz = Native.RefreshRate(screen);
            UpdateVisibility();
            View.Refresh();
            Place();
        }

        void UpdateVisibility()
        {
            View.Visibility = Shown && (Preview || monitor.Current != null) ? Visibility.Visible : Visibility.Hidden;
        }

        void Place() { if (handle != IntPtr.Zero) Native.Place(handle, screen, settings.Position); }
    }
}
