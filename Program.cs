using System;
using System.Threading;
using System.Windows.Forms;

namespace GpuRescue
{
    static class Program
    {
        /// <summary>Закрывает уже запущенные копии GpuRescue другой версии. true - если что-то закрыто.</summary>
        static bool CloseOtherVersions()
        {
            bool any = false;
            try
            {
                Version me = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                int myId = System.Diagnostics.Process.GetCurrentProcess().Id;
                foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcessesByName("GpuRescue"))
                {
                    try
                    {
                        if (p.Id == myId) continue;
                        System.Diagnostics.FileVersionInfo fi = System.Diagnostics.FileVersionInfo.GetVersionInfo(p.MainModule.FileName);
                        string v = fi.FileMajorPart + "." + fi.FileMinorPart + "." + fi.FileBuildPart;
                        if (fi.FileMajorPart == me.Major && fi.FileMinorPart == me.Minor && fi.FileBuildPart == me.Build) continue;
                        Log.Write("Closing other version " + v + " (" + p.MainModule.FileName + ")");
                        p.Kill(); p.WaitForExit(5000); any = true;
                    }
                    catch (Exception ex) { Log.Write("CloseOtherVersions: " + ex.Message); }
                }
            }
            catch { }
            return any;
        }

        [STAThread]
        static int Main(string[] args)
        {
            string a0 = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (a0 == "--enable-autostart") return AutoStart.Enable() ? 0 : 1;
            if (a0 == "--disable-autostart") { AutoStart.Disable(); return 0; }
            if (a0 == "--resume") return DriverRescue.Resume();
            if (a0 == "--enable-resume") return AutoStart.EnableResume() ? 0 : 1;
            if (a0 == "--disable-resume") { AutoStart.DisableResume(); return 0; }
            if (a0 == "--watch") return Watchdog.Run(args);
            if (a0 == "--restore-wu") { WuBlock.Set(false); return 0; }

            bool created;
            using (Mutex mutex = new Mutex(true, "Global\\GpuRescue_SingleInstance", out created))
            {
                if (!created)
                {
                    // запущена другая версия (например, старая после обновления) - закрываем её и продолжаем; та же версия - просто показываем её окно
                    if (!CloseOtherVersions())
                    {
                        try { EventWaitHandle.OpenExisting("Global\\GpuRescue_Show").Set(); } catch { }
                        return 0;
                    }
                    bool got = false;
                    try { got = mutex.WaitOne(10000); } catch (AbandonedMutexException) { got = true; }
                    if (!got) return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Write("UI exception: " + e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Write("Fatal: " + e.ExceptionObject); };
                AppDomain.CurrentDomain.ProcessExit += delegate { Log.Write("Process exiting."); };
                Application.Run(new TrayApp(a0 == "--autostart"));
            }
            return 0;
        }
    }
}
