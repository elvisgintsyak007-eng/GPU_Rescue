using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace GpuRescue
{
    /// <summary>
    /// Не даёт внутренним жёстким дискам (HDD) парковать головки: раз в несколько секунд в корень диска пишется один байт
    /// (как в KeepAliveHD). SSD не затрагиваются. Файл .gpurescue-keepalive удаляется при выключении функции и при выходе.
    /// </summary>
    static class HddKeep
    {
        const string FileName = ".gpurescue-keepalive";
        static readonly object L = new object();
        static System.Threading.Timer timer;
        static List<string> letters = new List<string>();
        static DateTime lastScan = DateTime.MinValue;
        static int sec; static byte tick;

        public static bool Active { get { return timer != null; } }
        public static int Seconds { get { return sec; } }
        public static bool Covers(string letters2) { lock (L) { foreach (string l in letters2.Split(' ')) if (letters.Contains(l)) return true; return false; } }

        public static void Configure(AppSettings s)
        {
            lock (L)
            {
                StopLocked();
                if (!s.HddKeep) return;
                sec = Math.Max(2, Math.Min(30, s.HddKeepSec));
                timer = new System.Threading.Timer(Tick, null, 1000, sec * 1000);
                Log.Write("HDD keep-alive on: a tiny write every " + sec + " s to internal hard disks.");
            }
        }

        public static void Stop() { lock (L) StopLocked(); }

        static void StopLocked()
        {
            if (timer != null) { timer.Dispose(); timer = null; Log.Write("HDD keep-alive off."); }
            foreach (string l in letters) { try { File.Delete(l + "\\" + FileName); } catch { } }
            letters = new List<string>(); lastScan = DateTime.MinValue;
        }

        static void Tick(object o)
        {
            lock (L)
            {
                if (timer == null) return;
                try
                {
                    if ((DateTime.UtcNow - lastScan).TotalMinutes >= 10) { letters = SsdMonitor.HddLetters(); lastScan = DateTime.UtcNow; }
                    tick++;
                    foreach (string l in letters)
                    {
                        try
                        {
                            string p = l + "\\" + FileName; bool isNew = !File.Exists(p);
                            using (FileStream fs = new FileStream(p, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite, 512, FileOptions.WriteThrough))
                            { fs.Position = 0; fs.WriteByte(tick); fs.Flush(true); }
                            if (isNew) File.SetAttributes(p, FileAttributes.Hidden);
                        }
                        catch { }   // диск отключён / только чтение / нет места - пропускаем
                    }
                }
                catch (Exception ex) { Log.Write("HDD keep-alive: " + ex.Message); }
            }
        }
    }
}
