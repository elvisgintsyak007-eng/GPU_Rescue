using System;
using System.Threading;
using System.Windows.Forms;

namespace GpuRescue
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            string a0 = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (a0 == "--enable-autostart") return AutoStart.Enable() ? 0 : 1;
            if (a0 == "--disable-autostart") { AutoStart.Disable(); return 0; }

            bool created;
            using (Mutex mutex = new Mutex(true, "Global\\GpuRescue_SingleInstance", out created))
            {
                if (!created)
                {
                    try { EventWaitHandle.OpenExisting("Global\\GpuRescue_Show").Set(); } catch { }
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Write("UI exception: " + e.Exception); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Write("Fatal: " + e.ExceptionObject); };
                Application.Run(new TrayApp(a0 == "--autostart"));
            }
            return 0;
        }
    }
}
