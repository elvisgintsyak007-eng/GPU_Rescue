using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace GpuRescue
{
    static class Log
    {
        static readonly object L = new object();
        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GPU Rescue"); } }
        public static string FilePath { get { return Path.Combine(Dir, "log.txt"); } }
        public static void Write(string msg)
        {
            try
            {
                lock (L)
                {
                    Directory.CreateDirectory(Dir);
                    FileInfo fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > 512 * 1024) { try { File.Delete(FilePath + ".old"); File.Move(FilePath, FilePath + ".old"); } catch { } }
                    File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { }
        }
    }

    static class Proc
    {
        public static int Run(string file, string args, out string output, int timeoutMs)
        {
            StringBuilder sb = new StringBuilder();
            ProcessStartInfo psi = new ProcessStartInfo(file, args);
            psi.UseShellExecute = false; psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            try
            {
                // консольные утилиты (schtasks, powercfg) отвечают в OEM-кодировке
                Encoding oem = Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
                psi.StandardOutputEncoding = oem; psi.StandardErrorEncoding = oem;
            }
            catch { }
            try
            {
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } output = sb.ToString(); return -1; }
                    p.WaitForExit();
                    output = sb.ToString();
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { output = ex.Message; return -2; }
        }
        public static int Run(string file, string args) { string o; return Run(file, args, out o, 20000); }
    }

    static class Sound
    {
        public static void Start() { try { Native.Beep(1000, 90); } catch { } }
        public static void Ok() { try { Native.Beep(1200, 110); Native.Beep(1700, 160); } catch { } }
        public static void Fail() { try { Native.Beep(350, 450); } catch { } }
    }
}
