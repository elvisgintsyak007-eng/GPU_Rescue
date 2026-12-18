using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;

namespace GpuRescue
{
    class GpuStats
    {
        public bool Ok, Pending;
        public string Name = "";
        public double Watts, LimitW;
        public int Temp, Util, ClockMHz;
    }

    /// <summary>
    /// Мониторинг через NVML (nvml.dll из драйвера NVIDIA). Опрос идёт в отдельном потоке:
    /// если драйвер завис или перезапускается, интерфейс и горячие клавиши не блокируются.
    /// </summary>
    static class GpuMonitor
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string file, IntPtr hFile, uint flags);
        [DllImport("kernel32.dll")] static extern uint SetErrorMode(uint mode);
        [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr h);
        static readonly object sampleLock = new object();
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)] static extern IntPtr GetProcAddress(IntPtr h, string name);

        [StructLayout(LayoutKind.Sequential)] struct NvmlUtil { public uint gpu, memory; }
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FVoid();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FHandle(uint index, out IntPtr dev);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FUInt(IntPtr dev, out uint v);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FTyped(IntPtr dev, int type, out uint v);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FUtil(IntPtr dev, out NvmlUtil u);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FName(IntPtr dev, StringBuilder sb, uint len);

        static IntPtr lib; static bool libTried, inited;
        static FVoid fInit, fShutdown; static FHandle fHandle; static FUInt fPower, fLimit; static FTyped fTemp, fClock; static FUtil fUtil; static FName fName;
        static IntPtr dev; static string devName = "";
        static DateTime nextTry = DateTime.MinValue;
        static Thread thread; static volatile bool stop;

        public static volatile bool Enabled = true;
        public static volatile bool Paused = false;
        static volatile GpuStats latest = new GpuStats { Pending = true };
        public static GpuStats Latest { get { return latest; } }

        public static void Start()
        {
            if (thread != null) return;
            thread = new Thread(Loop) { IsBackground = true, Name = "GpuMonitor" };
            thread.Start();
        }
        public static void Stop() { stop = true; }

        /// <summary>Перед перезапуском/откатом драйвера: дожидается текущего опроса, закрывает NVML и выгружает nvml.dll
        /// (старые хэндлы после перезагрузки драйвера недействительны и могли ронять процесс).</summary>
        public static void Suspend()
        {
            Paused = true;
            lock (sampleLock) { Unload(); }
            latest = new GpuStats { Pending = true };
        }

        /// <summary>После перезапуска драйвера: опрос возобновится заново, с чистой загрузкой NVML через delayMs.</summary>
        public static void Resume(int delayMs)
        {
            lock (sampleLock) { nextTry = DateTime.Now.AddMilliseconds(delayMs); }
            Paused = false;
        }

        static void Unload()
        {
            try { if (fShutdown != null && inited) fShutdown(); } catch { }
            inited = false; dev = IntPtr.Zero;
            if (lib != IntPtr.Zero)
            {
                try { FreeLibrary(lib); } catch { }
                lib = IntPtr.Zero; libTried = false;
                fInit = null; fShutdown = null; fHandle = null; fPower = null; fLimit = null; fTemp = null; fClock = null; fUtil = null; fName = null;
            }
        }

        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        static void Loop()
        {
            while (!stop)
            {
                try { lock (sampleLock) { if (Enabled && !Paused) latest = Sample(); } }
                catch (Exception ex) { Log.Write("GpuMonitor: " + ex.Message); try { lock (sampleLock) { Unload(); nextTry = DateTime.Now.AddSeconds(5); } } catch { } }
                Thread.Sleep(2000);
            }
        }

        static Delegate G(string name, Type t)
        {
            IntPtr p = GetProcAddress(lib, name);
            return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer(p, t);
        }

        /// <summary>Разрядность и корректность DLL по заголовку PE - для журнала.</summary>
        static string PeInfo(string path)
        {
            try
            {
                using (FileStream f = File.OpenRead(path))
                {
                    byte[] b = new byte[64];
                    if (f.Read(b, 0, 64) < 64 || b[0] != (byte)'M' || b[1] != (byte)'Z') return "NOT a valid DLL (no MZ header)";
                    f.Seek(BitConverter.ToInt32(b, 60), SeekOrigin.Begin);
                    byte[] h = new byte[6];
                    if (f.Read(h, 0, 6) < 6 || h[0] != (byte)'P' || h[1] != (byte)'E') return "NOT a valid DLL (no PE signature)";
                    int m = BitConverter.ToUInt16(h, 4);
                    return m == 0x8664 ? "x64" : m == 0x14C ? "x86 (32-bit)" : m == 0xAA64 ? "ARM64" : "machine 0x" + m.ToString("X");
                }
            }
            catch (Exception ex) { return "unreadable: " + ex.Message; }
        }

        static bool Load()
        {
            if (lib != IntPtr.Zero) return true;
            if (libTried) return false;
            libTried = true;

            string sys = Environment.SystemDirectory;
            List<string> cands = new List<string>();
            cands.Add(Path.Combine(sys, "nvml.dll"));
            try
            {
                DirectoryInfo[] ds = new DirectoryInfo(Path.Combine(sys, @"DriverStore\FileRepository")).GetDirectories("nv*");
                Array.Sort(ds, delegate(DirectoryInfo a, DirectoryInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
                int n = 0;
                foreach (DirectoryInfo d in ds) { string f = Path.Combine(d.FullName, "nvml.dll"); if (File.Exists(f)) { cands.Add(f); n++; } }
                Log.Write("  DriverStore: " + ds.Length + " NVIDIA folders, " + n + " with nvml.dll");
            }
            catch { }
            cands.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvml.dll"));

            Log.Write("NVML search (64-bit process: " + Environment.Is64BitProcess + ")");
            uint oldMode = SetErrorMode(0x0001 | 0x8000);   // без системных окон "Bad Image"
            try
            {
                foreach (string c in cands)
                {
                    if (!File.Exists(c)) { Log.Write("  not present: " + c); continue; }
                    string info = "";
                    try { info = new FileInfo(c).Length + " bytes, version \"" + FileVersionInfo.GetVersionInfo(c).FileVersion + "\", PE: " + PeInfo(c); } catch { }
                    IntPtr h = LoadLibraryEx(c, IntPtr.Zero, 0x8);
                    if (h == IntPtr.Zero) { Log.Write("  load failed (error " + Marshal.GetLastWin32Error() + "): " + c + " [" + info + "]"); continue; }
                    lib = h;
                    fInit = (FVoid)G("nvmlInit_v2", typeof(FVoid)); fShutdown = (FVoid)G("nvmlShutdown", typeof(FVoid));
                    fHandle = (FHandle)G("nvmlDeviceGetHandleByIndex_v2", typeof(FHandle));
                    fPower = (FUInt)G("nvmlDeviceGetPowerUsage", typeof(FUInt)); fLimit = (FUInt)G("nvmlDeviceGetEnforcedPowerLimit", typeof(FUInt));
                    fTemp = (FTyped)G("nvmlDeviceGetTemperature", typeof(FTyped)); fClock = (FTyped)G("nvmlDeviceGetClockInfo", typeof(FTyped));
                    fUtil = (FUtil)G("nvmlDeviceGetUtilizationRates", typeof(FUtil)); fName = (FName)G("nvmlDeviceGetName", typeof(FName));
                    if (fInit == null || fHandle == null || fPower == null) { Log.Write("  required NVML functions missing: " + c); lib = IntPtr.Zero; continue; }
                    Log.Write("  NVML loaded: " + c + " [" + info + "]");
                    return true;
                }
            }
            finally { SetErrorMode(oldMode); }
            Log.Write("NVML is not usable - falling back to nvidia-smi.");
            return false;
        }

        // ---- запасной вариант: nvidia-smi.exe ----
        static string smiPath; static bool smiLogged; static DateTime smiNext = DateTime.MinValue;
        static GpuStats SampleSmi()
        {
            GpuStats s = new GpuStats();
            if (smiPath == null)
            {
                smiPath = "";
                string[] c = { Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvidia-smi.exe") };
                foreach (string f in c) if (File.Exists(f)) { smiPath = f; break; }
                Log.Write("nvidia-smi: " + (smiPath.Length > 0 ? smiPath : "not found"));
            }
            if (smiPath.Length == 0 || DateTime.Now < smiNext) return s;
            string o;
            int rc = Proc.Run(smiPath, "--query-gpu=name,power.draw,power.limit,temperature.gpu,utilization.gpu,clocks.gr --format=csv,noheader,nounits", out o, 6000);
            string line = "";
            foreach (string l in o.Split(new char[] { '\n' })) if (l.Trim().Length > 0) { line = l.Trim(); break; }
            string[] p = line.Split(new char[] { ',' });
            double w, lim, t, u, clk;
            if (rc != 0 || p.Length < 6 || !D(p[1], out w))
            {
                smiNext = DateTime.Now.AddSeconds(60);
                if (!smiLogged) { smiLogged = true; Log.Write("nvidia-smi failed (code " + rc + "): " + o.Trim()); }
                return s;
            }
            D(p[2], out lim); D(p[3], out t); D(p[4], out u); D(p[5], out clk);
            s.Name = p[0].Trim(); s.Watts = w; s.LimitW = lim; s.Temp = (int)t; s.Util = (int)u; s.ClockMHz = (int)clk; s.Ok = true;
            return s;
        }
        static bool D(string x, out double v) { return double.TryParse(x.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

        static bool EnsureInit()
        {
            if (inited) return true;
            if (!Load() || DateTime.Now < nextTry) return false;
            if (fInit() != 0 || fHandle(0, out dev) != 0) { nextTry = DateTime.Now.AddSeconds(3); return false; }
            StringBuilder sb = new StringBuilder(96);
            if (fName != null && fName(dev, sb, 96) == 0) devName = sb.ToString();
            inited = true;
            return true;
        }

        static void Reset()
        {
            try { if (fShutdown != null) fShutdown(); } catch { }
            inited = false; nextTry = DateTime.Now.AddSeconds(3);
        }

        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        static GpuStats Sample()
        {
            GpuStats s = new GpuStats();
            try
            {
                if (!Load()) return SampleSmi();
                if (!EnsureInit()) return s;
                uint mw, v;
                if (fPower(dev, out mw) != 0) { Reset(); return s; }
                s.Watts = mw / 1000.0;
                if (fLimit != null && fLimit(dev, out v) == 0) s.LimitW = v / 1000.0;
                if (fTemp != null && fTemp(dev, 0, out v) == 0) s.Temp = (int)v;
                if (fClock != null && fClock(dev, 0, out v) == 0) s.ClockMHz = (int)v;
                NvmlUtil u; if (fUtil != null && fUtil(dev, out u) == 0) s.Util = (int)u.gpu;
                s.Name = devName; s.Ok = true;
            }
            catch (Exception ex) { Log.Write("GpuMonitor sample: " + ex.Message); Reset(); }
            return s;
        }

        static string ShortName(string n) { return n.Replace("NVIDIA GeForce ", "").Replace("NVIDIA ", "").Trim(); }

        public static string Format(GpuStats g, bool shortForm)
        {
            if (g.Pending) return Loc.T("gpu.wait");
            if (!g.Ok) return Loc.T("gpu.na");
            int w = (int)Math.Round(g.Watts), lim = (int)Math.Round(g.LimitW);
            if (shortForm) return Loc.F("gpu.tip", ShortName(g.Name), w, lim, g.Temp, g.Util);
            return Loc.F("gpu.line", ShortName(g.Name), w, lim, g.Temp, g.Util, g.ClockMHz);
        }
    }
}
