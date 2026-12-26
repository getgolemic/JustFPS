using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace JustFps
{
    public class Settings
    {
        public string App = "";          // exe to monitor; empty = whichever app is in focus
        public string LastApp = "";      // last app picked by name; stays in the list when closed
        public double Size = 96;
        public bool OwnColor = false;    // false = red to green by FPS
        public string Color = "#FFFFFF"; // used when OwnColor is on
        public string Font = "Segoe UI";
        public bool ShowGraph = false;
        public bool ShowAverage = false;
        public bool ShowLow = false;
        public bool ShowHigh = false;
        public string Hotkey = "";       // shows or hides the overlay; empty = none
        public bool Light = false;       // theme of the settings window
        public string Position = "TopLeft";

        /// <summary>The best-known fonts that come with Windows.</summary>
        public static readonly string[] Fonts = { "Arial", "Calibri", "Comic Sans MS", "Consolas", "Impact", "Segoe UI", "Times New Roman", "Verdana" };

        public static readonly string[] Positions = { "TopLeft", "TopRight", "MiddleLeft", "MiddleRight", "BottomLeft", "BottomRight" };

        public bool OnRight { get { return Position.EndsWith("Right"); } }

        public static Settings Load(string path)
        {
            var s = new Settings();
            string[] lines;
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length > 64 * 1024) return s; // ours is under 1 KB
                lines = File.ReadAllLines(path);
            }
            catch (IOException) { return s; }
            catch (UnauthorizedAccessException) { return s; }
            foreach (var line in lines)
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string v = line.Substring(eq + 1).Trim();
                switch (line.Substring(0, eq).Trim())
                {
                    case "App": s.App = v; if (s.LastApp == "") s.LastApp = v; break;
                    case "LastApp": if (v != "") s.LastApp = v; break;
                    case "Size": s.Size = Math.Max(24, Math.Min(300, Number(v, s.Size))); break;
                    case "OwnColor": s.OwnColor = v == "1"; break;
                    case "Color": if (IsColor(v)) s.Color = v; break;
                    case "Font": if (Array.IndexOf(Fonts, v) >= 0) s.Font = v; break;
                    case "Graph": s.ShowGraph = v == "1"; break;
                    case "Average": s.ShowAverage = v == "1"; break;
                    case "Min": // name before version 0.2
                    case "Low": s.ShowLow = v == "1"; break;
                    case "Max":
                    case "High": s.ShowHigh = v == "1"; break;
                    case "Hotkey":
                        System.Windows.Input.Key key;
                        System.Windows.Input.ModifierKeys mods;
                        if (JustFps.Hotkey.Parse(v, out key, out mods)) s.Hotkey = v;
                        break;
                    case "Theme": s.Light = v == "light"; break;
                    case "Position": if (Array.IndexOf(Positions, v) >= 0) s.Position = v; break;
                }
            }
            return s;
        }

        public void Save(string path)
        {
            File.WriteAllLines(path, new[]
            {
                "App=" + App, "LastApp=" + LastApp, "Size=" + Text(Size), "OwnColor=" + (OwnColor ? "1" : "0"), "Color=" + Color, "Font=" + Font,
                "Graph=" + (ShowGraph ? "1" : "0"), "Average=" + (ShowAverage ? "1" : "0"), "Low=" + (ShowLow ? "1" : "0"), "High=" + (ShowHigh ? "1" : "0"), "Hotkey=" + Hotkey,
                "Position=" + Position, "Theme=" + (Light ? "light" : "dark")
            });
        }

        /// <summary>
        /// FPS from which the number is fully green and fully orange on a screen with this refresh rate.
        /// Green starts a little below the maximum, because many games are capped just under it, and at
        /// 144 FPS at the latest: that is good on any screen, even a 300 Hz one.
        /// </summary>
        public static void Limits(int hz, out int orange, out int green)
        {
            green = Math.Min(144, Math.Max(45, (int)Math.Round(hz * 0.9)));
            orange = (30 + green) / 2;
        }

        /// <summary>Red up to 30 FPS, then blending through orange to green. Red, green, blue.</summary>
        public static byte[] AutoColor(double fps, int hz)
        {
            int middle, top;
            Limits(hz, out middle, out top);
            int[] red = { 255, 70, 70 }, orange = { 255, 160, 40 }, green = { 70, 225, 110 };
            bool low = fps < middle;
            double t = low ? (fps - 30) / (middle - 30) : (fps - middle) / (top - middle);
            t = Math.Max(0, Math.Min(1, t));
            int[] from = low ? red : orange, to = low ? orange : green;
            var c = new byte[3];
            for (int i = 0; i < 3; i++) c[i] = (byte)Math.Round(from[i] + (to[i] - from[i]) * t);
            return c;
        }

        static string Text(double d) { return d.ToString("0.##", CultureInfo.InvariantCulture); }

        static double Number(string v, double fallback)
        {
            double d;
            bool ok = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
            return ok && !double.IsNaN(d) && !double.IsInfinity(d) ? d : fallback;
        }

        static bool IsColor(string v)
        {
            int rgb;
            return v.Length == 7 && v[0] == '#'
                && int.TryParse(v.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb);
        }
    }

    /// <summary>Picks the app to show and keeps its graph, average, 1% low and 1% high.</summary>
    public class Monitor
    {
        public const int GraphPoints = 120;

        public AppSample Current;      // null when there is nothing to show
        /// <summary>
        /// Over the last minute: the average, and the rates that 1% of the frames were slower (Low) or faster (High) than.
        /// 0 = not enough frames yet.
        /// </summary>
        public double Average, Low, High;
        /// <summary>Refresh rate of the screen the monitored app is on.</summary>
        public int Hz = 60;
        public readonly List<double> Graph = new List<double>();

        /// <summary>Process chosen in the picker. Separates two copies of the same exe; not saved.</summary>
        public int PreferredPid;

        readonly long second;
        readonly Queue<long> gaps = new Queue<long>(); // time between frames, over the last minute
        long gapsTotal, lastFrame;
        int pid;
        long stamp;

        public Monitor(long ticksPerSecond) { second = ticksPerSecond; }

        public void Update(List<AppSample> samples, string app, int foregroundPid, string foregroundExe, int ownPid)
        {
            Current = samples == null ? null : Choose(samples, app, foregroundPid, foregroundExe, ownPid);
            if (Current == null) return;

            if (Current.Pid != pid) 
            {
                pid = Current.Pid;
                Graph.Clear();
                gaps.Clear();
                gapsTotal = lastFrame = 0;
                Average = Low = High = 0;
            }

            Graph.Add(Current.InstantFps);
            if (Graph.Count > GraphPoints) Graph.RemoveAt(0);

            AddFrames(Current.Frames);
            if (Current.Stamp != stamp)
            {
                stamp = Current.Stamp;
                Summarize();
            }
        }

        void AddFrames(long[] frames)
        {
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] <= lastFrame) continue;
                // The first frame after a pause has no frame before it, so the pause itself is not counted.
                if (i > 0) { long gap = frames[i] - frames[i - 1]; gaps.Enqueue(gap); gapsTotal += gap; }
                lastFrame = frames[i];
            }
            while (gapsTotal > 60 * second) gapsTotal -= gaps.Dequeue();
        }

        void Summarize()
        {
            if (gaps.Count < 100) { Average = Low = High = 0; return; }
            var sorted = gaps.ToArray();
            Array.Sort(sorted);
            int skip = sorted.Length / 100;
            Average = (double)second * gaps.Count / gapsTotal;
            High = (double)second / Math.Max(1, sorted[skip]);
            Low = (double)second / Math.Max(1, sorted[sorted.Length - 1 - skip]);
        }

        AppSample Choose(List<AppSample> samples, string app, int foregroundPid, string foregroundExe, int ownPid)
        {
            int wantedPid = app != "" ? PreferredPid : foregroundPid;
            string wantedExe = app != "" ? app : foregroundExe;
            AppSample best = null, last = null;
            foreach (var s in samples)
            {
                if (s.Pid == ownPid) continue;
                if (s.Pid == pid) last = s;
                bool sameExe = string.Equals(s.Exe, wantedExe, StringComparison.OrdinalIgnoreCase);
                if (s.Pid == wantedPid && (sameExe || app == "")) return s;
                // Browsers and some launchers draw from a second process with the same name.
                if (sameExe && (best == null || s.Fps > best.Fps)) best = s;
            }
            // Do not hop between two similar processes, which would restart everything measured so far.
            if (best != null && last != null && last.Exe == best.Exe && last.Fps * 2 >= best.Fps) return last;
            // When the app on top draws nothing, stay on the previous one.
            return best ?? (app == "" ? last : null);
        }
    }
}
