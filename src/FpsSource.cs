using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace JustFps
{
    /// <summary>One running app and its current frame rate.</summary>
    public class AppSample
    {
        public int Pid;
        public string Exe;          // "game.exe"
        public double Fps;          // averaged over the last second
        public double InstantFps;   // averaged over the last tenth of a second
        public long Stamp;          // time of the newest frame in this reading
        public long[] Frames = new long[0]; // when each frame of the last second was shown, in clock ticks
    }

    public interface IFpsSource
    {
        /// <summary>Returns the apps currently rendering, or null when measuring is not possible.</summary>
        List<AppSample> Read();
        /// <summary>Why measuring is not possible, in words for the user. Null when all is well.</summary>
        string Problem { get; }
        bool NeedsAdmin { get; }
    }

    /// <summary>Turns "this app showed a frame at this time" into frame rates.</summary>
    public class FrameCounter
    {
        class Surface { 
            public readonly List<long> Times = new List<long>(); // the last second, plus the frame before it
            public long Last;
        }
        class Process
        {
            public readonly Dictionary<ulong, Surface> Runtime = new Dictionary<ulong, Surface>();
            public readonly Surface Kernel = new Surface();
            public AppSample Reading;
            public long ReadAt;
        }

        readonly Dictionary<int, Process> processes = new Dictionary<int, Process>();
        readonly long second;
        // Any program can send made-up frame events in its own name. Keep one from using up the memory.
        const int MaxSurfaces = 64, MaxFramesPerSecond = 20000;

        public FrameCounter(long ticksPerSecond) { second = ticksPerSecond; }

        /// <summary>
        /// DirectX reports a frame twice: once itself (surface = its swap chain) and once through the
        /// Windows graphics kernel (surface = 0). Vulkan and OpenGL may only show up in the kernel.
        /// </summary>
        public void Add(int pid, ulong surface, long time)
        {
            Process p;
            if (!processes.TryGetValue(pid, out p)) processes[pid] = p = new Process();
            Surface s = p.Kernel;
            if (surface != 0 && !p.Runtime.TryGetValue(surface, out s))
            {
                if (p.Runtime.Count >= MaxSurfaces) return;
                p.Runtime[surface] = s = new Surface();
            }
            if (s.Times.Count >= MaxFramesPerSecond && time - s.Times[0] < second) return;
            // Events from different processor cores can arrive slightly out of order.
            if (time < s.Last) time = s.Last;
            if (time - s.Last > 2 * second) s.Times.Clear(); // paused, start over
            s.Times.Add(time);
            s.Last = time;
            int old = 0;
            while (old + 1 < s.Times.Count && s.Times[old + 1] <= time - second) old++;
            s.Times.RemoveRange(0, old);
        }

        public List<AppSample> Read(long now, Func<int, string> exeName)
        {
            var result = new List<AppSample>();
            foreach (var pid in new List<int>(processes.Keys))
            {
                var p = processes[pid];
                foreach (var key in new List<ulong>(p.Runtime.Keys))
                    if (now - p.Runtime[key].Last > 2 * second) p.Runtime.Remove(key);

                Surface best = null; // an app can have several surfaces; the busiest is the game itself
                foreach (var s in p.Runtime.Values)
                    if (s.Times.Count >= 2 && (best == null || s.Times.Count > best.Times.Count)) best = s;
                if (best == null && p.Runtime.Count == 0) best = p.Kernel;

                if (best == null || now - best.Last > 2 * second || best.Times.Count < 2)
                {
                    p.Reading = null;
                    if (p.Runtime.Count == 0 && now - p.Kernel.Last > 5 * second) processes.Remove(pid);
                    continue;
                }

                var times = best.Times.ToArray();
                double fps = Rate(times, second);
                if (fps == 0) continue;
                if (p.Reading == null || now - p.ReadAt >= second / 2) // twice a second stays readable
                {
                    string exe = p.Reading != null ? p.Reading.Exe : exeName(pid);
                    if (exe == "") continue; // already closed
                    p.Reading = new AppSample { Pid = pid, Exe = exe, Fps = fps, Stamp = best.Last };
                    p.ReadAt = now;
                }
                double instant = Rate(times, second / 10);
                p.Reading.Frames = times;
                p.Reading.InstantFps = instant > 0 ? instant : fps;
                result.Add(p.Reading);
            }
            return result;
        }

        /// <summary>
        /// Frames per second over the newest stretch of the given length. The frame gap that crosses the start
        /// of that stretch counts for the part inside it; ignoring it would read too high after a stutter.
        /// </summary>
        double Rate(long[] times, long length)
        {
            int last = times.Length - 1, i = last;
            long start = times[last] - length;
            while (i > 0 && times[i] > start) i--;
            if (times[i] > start) // not that much history yet
                return times[last] == times[i] ? 0 : (double)(last - i) * second / (times[last] - times[i]);
            double outside = (double)(start - times[i]) / (times[i + 1] - times[i]);
            return (last - i - outside) * second / length;
        }
    }

    /// <summary>
    /// Listens to the events Windows itself emits when an app shows a frame (Event Tracing for Windows).
    /// Nothing is injected into games. Windows allows this for administrators and "Performance Log Users".
    /// </summary>
    public class WindowsSource : IFpsSource, IDisposable
    {
        static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
        static readonly Guid D3D9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");
        static readonly Guid Kernel = new Guid("802EC45A-1E99-4B83-9920-87C98277BA9D");
        const ushort DxgiPresent = 42, DxgiPresentOverlay = 55, D3D9Present = 1, KernelPresent = 184;

        readonly string name;
        readonly FrameCounter counter = new FrameCounter(Stopwatch.Frequency);
        readonly object gate = new object();
        readonly EventCallback callback; // kept here so it is not collected while Windows uses it
        ulong session, consumer;
        long flushed;

        public string Problem { get; private set; }
        public bool NeedsAdmin { get; private set; }

        public WindowsSource(string sessionName)
        {
            name = sessionName;
            callback = OnEvent;
            uint error = Start();
            if (error == 0) return;
            NeedsAdmin = error == 5;
            Problem = NeedsAdmin
                ? "Windows needs your permission before an app can measure FPS."
                : "Windows could not start measuring FPS (error " + error + ").";
            Dispose();
        }

        uint Start()
        {
            // A session outlives an app that crashed, so clear a leftover one first.
            Control(0, 1);
            IntPtr props = Properties();
            try
            {
                uint error = StartTrace(out session, name, props);
                if (error != 0) { session = 0; return error; }
            }
            finally { Marshal.FreeHGlobal(props); }

            uint e = Enable(Dxgi, 0x2, DxgiPresent, DxgiPresentOverlay);
            if (e == 0) e = Enable(D3D9, 0x2, D3D9Present);
            if (e == 0) e = Enable(Kernel, 0x8000000, KernelPresent);
            if (e != 0) return e;

            // EVENT_TRACE_LOGFILEW, 64-bit layout
            IntPtr log = Marshal.AllocHGlobal(448), logger = Marshal.StringToHGlobalUni(name);
            try
            {
                Zero(log, 448);
                Marshal.WriteIntPtr(log, 8, logger);
                Marshal.WriteInt32(log, 28, 0x10001100); // real time, event records, raw timestamps
                Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(callback));
                consumer = OpenTrace(log);
                if (consumer == ulong.MaxValue) { consumer = 0; return (uint)Marshal.GetLastWin32Error(); }
            }
            finally { Marshal.FreeHGlobal(log); Marshal.FreeHGlobal(logger); }

            ulong handle = consumer;
            new Thread(delegate() { ProcessTrace(new[] { handle }, 1, IntPtr.Zero, IntPtr.Zero); })
            { IsBackground = true, Name = "FPS events" }.Start();
            return 0;
        }

        void OnEvent(IntPtr record)
        {
            // EVENT_RECORD, 64-bit layout
            int pid = Marshal.ReadInt32(record, 12);
            long time = Marshal.ReadInt64(record, 16);
            int provider = Marshal.ReadInt32(record, 24);
            ushort id = (ushort)Marshal.ReadInt16(record, 40);
            ulong surface = 0;

            if (provider == KernelStart) { if (id != KernelPresent) return; }
            else
            {
                bool dxgi = provider == DxgiStart;
                if (dxgi ? id != DxgiPresent && id != DxgiPresentOverlay : provider != D3D9Start || id != D3D9Present) return;
                // The data begins with the swap chain pointer, then the flags.
                bool is32 = (Marshal.ReadInt16(record, 4) & 0x20) != 0;
                int pointer = is32 ? 4 : 8;
                if ((ushort)Marshal.ReadInt16(record, 86) < pointer + 4) return;
                IntPtr data = Marshal.ReadIntPtr(record, 96);
                surface = is32 ? (uint)Marshal.ReadInt32(data) : (ulong)Marshal.ReadInt64(data);
                if (dxgi && (Marshal.ReadInt32(data, pointer) & 1) != 0) return; // DXGI_PRESENT_TEST shows nothing
                if (surface == 0) return;
            }
            lock (gate) counter.Add(pid, surface, time);
        }

        static readonly int DxgiStart = First(Dxgi), D3D9Start = First(D3D9), KernelStart = First(Kernel);
        static int First(Guid g) { return BitConverter.ToInt32(g.ToByteArray(), 0); }

        public List<AppSample> Read()
        {
            if (session == 0) return null;
            long now = Stopwatch.GetTimestamp();
            if (now - flushed > Stopwatch.Frequency / 5)
            {
                Control(session, 3); // hand over events now instead of when Windows' buffer fills up
                flushed = now;
            }
            lock (gate) return counter.Read(now, Native.ExeName);
        }

        public void Dispose()
        {
            if (session != 0) Control(session, 1);
            if (consumer != 0) CloseTrace(consumer);
            session = consumer = 0;
        }

        uint Enable(Guid provider, ulong keyword, params ushort[] ids)
        {
            // Ask only for the events used, so that measuring costs next to nothing.
            IntPtr list = Marshal.AllocHGlobal(4 + 2 * ids.Length), filter = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.WriteInt16(list, 0, 1); // include
                Marshal.WriteInt16(list, 2, (short)ids.Length);
                for (int i = 0; i < ids.Length; i++) Marshal.WriteInt16(list, 4 + 2 * i, (short)ids[i]);
                Marshal.WriteInt64(filter, 0, list.ToInt64());
                Marshal.WriteInt32(filter, 8, 4 + 2 * ids.Length);
                Marshal.WriteInt32(filter, 12, unchecked((int)0x80000200)); // filter by event id
                var p = new EnableParameters { Version = 2, Filter = filter, FilterCount = 1 };
                return EnableTraceEx2(session, ref provider, 1, 4, keyword, 0, 0, ref p);
            }
            finally { Marshal.FreeHGlobal(list); Marshal.FreeHGlobal(filter); }
        }

        const int PropertiesSize = 120, NameRoom = 512;

        static IntPtr Properties()
        {
            // EVENT_TRACE_PROPERTIES, 64-bit layout, followed by room for the session name
            IntPtr p = Marshal.AllocHGlobal(PropertiesSize + NameRoom);
            Zero(p, PropertiesSize + NameRoom);
            Marshal.WriteInt32(p, 0, PropertiesSize + NameRoom);
            Marshal.WriteInt32(p, 40, 1);         // timestamps from the same clock as Stopwatch
            Marshal.WriteInt32(p, 44, 0x20000);
            Marshal.WriteInt32(p, 48, 64);        // buffer size in KB
            Marshal.WriteInt32(p, 64, 0x100);     // real time, no file
            Marshal.WriteInt32(p, 68, 1);
            Marshal.WriteInt32(p, 116, PropertiesSize);
            return p;
        }

        void Control(ulong handle, uint action) // 1 = stop, 3 = flush
        {
            IntPtr p = Properties();
            ControlTrace(handle, handle == 0 ? name : null, p, action);
            Marshal.FreeHGlobal(p);
        }

        static void Zero(IntPtr p, int size) { Marshal.Copy(new byte[size], 0, p, size); }

        [StructLayout(LayoutKind.Sequential)]
        struct EnableParameters
        {
            public uint Version, Property, Flags;
            public Guid Source;
            public IntPtr Filter;
            public uint FilterCount;
        }

        delegate void EventCallback(IntPtr record);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint StartTrace(out ulong handle, string name, IntPtr props);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint ControlTrace(ulong handle, string name, IntPtr props, uint action);
        [DllImport("advapi32.dll")] static extern uint EnableTraceEx2(ulong handle, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, ref EnableParameters p);
        [DllImport("advapi32.dll", EntryPoint = "OpenTraceW", SetLastError = true)] static extern ulong OpenTrace(IntPtr log);
        [DllImport("advapi32.dll")] static extern uint ProcessTrace(ulong[] handles, uint count, IntPtr start, IntPtr end);
        [DllImport("advapi32.dll")] static extern uint CloseTrace(ulong handle);
    }
}
