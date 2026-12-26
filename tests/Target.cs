using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace JustFps
{
    /// <summary>A small window that shows frames at a known rate, to check the measuring against.</summary>
    static class Target
    {
        /// <summary>Prints the clock time of every frame it showed. api: "dx11" or "opengl".</summary>
        public static int Run(string api, double fps, double seconds)
        {
            using (var form = new Quiet { Text = "FPS test " + api, ClientSize = new System.Drawing.Size(240, 120), StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-9000, -9000) })
            {
                form.Show();
                Action present = api == "opengl" ? OpenGl(form.Handle) : Dx11(form.Handle);
                var clock = Stopwatch.StartNew();
                int frames = 0;
                var log = new System.Text.StringBuilder();
                while (clock.Elapsed.TotalSeconds < seconds)
                {
                    double due = frames / fps;
                    while (true)
                    {
                        double left = due - clock.Elapsed.TotalSeconds;
                        if (left <= 0) break;
                        if (left > 0.003) Thread.Sleep(1); else Thread.SpinWait(50);
                    }
                    log.Append(Stopwatch.GetTimestamp()).Append(' ');
                    present();
                    frames++;
                    if (frames % 10 == 0) Application.DoEvents();
                }
                Console.WriteLine(log.ToString().Trim());
            }
            return 0;
        }

        class Quiet : Form { protected override bool ShowWithoutActivation { get { return true; } } }

        // --- Direct3D 11 ---
        [StructLayout(LayoutKind.Sequential)]
        struct SwapDesc
        {
            public int Width, Height, RateNum, RateDen, Format, Scan, Scaling, Samples, Quality, Usage, Buffers;
            public IntPtr Window;
            public int Windowed, Effect, Flags;
        }

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDeviceAndSwapChain(IntPtr adapter, int driver, IntPtr software, int flags, IntPtr levels, int levelCount,
            int sdk, ref SwapDesc desc, out IntPtr swap, out IntPtr device, out int level, out IntPtr context);

        delegate int PresentCall(IntPtr self, int interval, int flags);

        static Action Dx11(IntPtr window)
        {
            var d = new SwapDesc { Format = 28, Samples = 1, Usage = 0x20, Buffers = 2, Window = window, Windowed = 1, Effect = 0 };
            IntPtr swap, device, context;
            int level;
            Marshal.ThrowExceptionForHR(D3D11CreateDeviceAndSwapChain(IntPtr.Zero, 1, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, ref d, out swap, out device, out level, out context));
            IntPtr method = Marshal.ReadIntPtr(Marshal.ReadIntPtr(swap), 8 * IntPtr.Size);
            var call = (PresentCall)Marshal.GetDelegateForFunctionPointer(method, typeof(PresentCall));
            int n = 0;
            return delegate
            {
                if (n++ % 3 == 0) call(swap, 0, 1); // a "test" present shows nothing and must not be counted
                Marshal.ThrowExceptionForHR(call(swap, 0, 0));
            };
        }

        // --- OpenGL ---
        [StructLayout(LayoutKind.Sequential)]
        struct Pfd
        {
            public short Size, Version;
            public int Flags;
            public byte Type, Color, R, Rs, G, Gs, B, Bs, A, As, Acc, AccR, AccG, AccB, AccA, Depth, Stencil, Aux, Layer, Reserved;
            public int LayerMask, VisibleMask, DamageMask;
        }

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(IntPtr dc, ref Pfd p);
        [DllImport("gdi32.dll")] static extern bool SetPixelFormat(IntPtr dc, int format, ref Pfd p);
        [DllImport("gdi32.dll")] static extern bool SwapBuffers(IntPtr dc);
        [DllImport("opengl32.dll")] static extern IntPtr wglCreateContext(IntPtr dc);
        [DllImport("opengl32.dll")] static extern bool wglMakeCurrent(IntPtr dc, IntPtr rc);
        [DllImport("opengl32.dll")] static extern IntPtr wglGetProcAddress(string name);
        [DllImport("opengl32.dll")] static extern void glClearColor(float r, float g, float b, float a);
        [DllImport("opengl32.dll")] static extern void glClear(int mask);
        delegate bool Interval(int n);

        static Action OpenGl(IntPtr window)
        {
            IntPtr dc = GetDC(window);
            var p = new Pfd { Size = 40, Version = 1, Flags = 0x25, Color = 32, Depth = 24 };
            if (!SetPixelFormat(dc, ChoosePixelFormat(dc, ref p), ref p)) throw new Exception("pixel format");
            if (!wglMakeCurrent(dc, wglCreateContext(dc))) throw new Exception("context");
            IntPtr f = wglGetProcAddress("wglSwapIntervalEXT");
            if (f != IntPtr.Zero) ((Interval)Marshal.GetDelegateForFunctionPointer(f, typeof(Interval)))(0);
            int n = 0;
            return delegate
            {
                glClearColor((n++ % 60) / 60f, 0.4f, 0.5f, 1);
                glClear(0x4000);
                SwapBuffers(dc);
            };
        }
    }
}
