using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace GpuRescue
{
    /// <summary>
    /// Сторож: отдельный невидимый процесс следит за основной программой. Если она закрылась НЕ через «Выход»
    /// (аварийно, в том числе из-за драйвера), он запускает её снова. Установщик и удаление гасят его через taskkill.
    /// </summary>
    static class Watchdog
    {
        static string Flag { get { return Path.Combine(Log.Dir, "clean-exit.flag"); } }
        static string Stamp { get { return Path.Combine(Log.Dir, "restart.stamp"); } }

        public static void Start()
        {
            try
            {
                try { File.Delete(Flag); } catch { }
                ProcessStartInfo psi = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--watch " + Process.GetCurrentProcess().Id);
                psi.UseShellExecute = false; psi.CreateNoWindow = true;
                Process.Start(psi);
            }
            catch (Exception ex) { Log.Write("Watchdog start: " + ex.Message); }
        }

        public static void MarkClean() { try { Directory.CreateDirectory(Log.Dir); File.WriteAllText(Flag, "1"); } catch { } }

        public static int Run(string[] args)
        {
            int pid;
            if (args.Length < 2 || !int.TryParse(args[1], out pid)) return 1;
            try
            {
                using (Process p = Process.GetProcessById(pid)) p.WaitForExit();
            }
            catch { }
            Thread.Sleep(3000);   // даём время установщику убить и сторожа, если идёт обновление
            if (File.Exists(Flag)) return 0;
            // защита от цикла падений: не чаще раза в 30 секунд
            try
            {
                if (File.Exists(Stamp) && (DateTime.Now - File.GetLastWriteTime(Stamp)).TotalSeconds < 30) { Log.Write("Watchdog: crash loop, not restarting."); return 2; }
                Directory.CreateDirectory(Log.Dir); File.WriteAllText(Stamp, DateTime.Now.ToString("o"));
            }
            catch { }
            Log.Write("Watchdog: GPU Rescue stopped unexpectedly - starting it again.");
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--autostart");
                psi.UseShellExecute = false;
                Process.Start(psi);
            }
            catch (Exception ex) { Log.Write("Watchdog restart failed: " + ex.Message); }
            return 0;
        }
    }
}
