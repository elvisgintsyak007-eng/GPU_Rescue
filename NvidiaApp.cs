using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.ServiceProcess;
using System.Threading;

namespace GpuRescue
{
    static class NvidiaApp
    {
        static readonly string[] MainNames = { "NVIDIA app", "NVIDIA GeForce Experience" };
        static readonly string[] HelperNames = { "NVIDIA Overlay", "NVIDIA Share", "NVIDIA Web Helper", "NVIDIA app" , "NVIDIA GeForce Experience" };

        /// <summary>Закрывает NVIDIA App / GeForce Experience (если запущены). Возвращает пути для повторного запуска.</summary>
        public static List<string> StopAll()
        {
            List<string> paths = new List<string>();
            foreach (string n in MainNames)
                foreach (Process p in Process.GetProcessesByName(n))
                {
                    try { string f = p.MainModule.FileName; if (!paths.Contains(f)) paths.Add(f); } catch { }
                    p.Dispose();
                }
            foreach (string n in HelperNames)
                foreach (Process p in Process.GetProcessesByName(n))
                {
                    try { p.Kill(); p.WaitForExit(3000); } catch { }
                    p.Dispose();
                }
            if (paths.Count > 0) Log.Write("NVIDIA App stopped: " + string.Join("; ", paths.ToArray()));
            return paths;
        }

        /// <summary>Запуск через explorer.exe - приложение стартует с обычными правами пользователя, а не от администратора.</summary>
        public static void Launch(List<string> paths)
        {
            foreach (string f in paths)
            {
                try { Process.Start("explorer.exe", "\"" + f + "\""); Log.Write("Launched: " + f); }
                catch (Exception ex) { Log.Write("Could not launch " + f + ": " + ex.Message); }
            }
        }

        public static void RestartServices()
        {
            string[] names = { "NVDisplay.ContainerLocalSystem" };
            foreach (string n in names)
            {
                try
                {
                    using (ServiceController sc = new ServiceController(n))
                    {
                        if (sc.Status == ServiceControllerStatus.Running)
                        {
                            sc.Stop(); sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                        }
                        sc.Start(); sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                        Log.Write("Service restarted: " + n);
                    }
                }
                catch (Exception ex) { Log.Write("Service " + n + ": " + ex.Message); }
            }
        }
    }
}
