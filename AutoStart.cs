using System;
using System.IO;
using System.Security;
using System.Text;
using System.Windows.Forms;

namespace GpuRescue
{
    /// <summary>
    /// Автозапуск через Планировщик заданий с правами администратора:
    /// запускается при входе в Windows без окна UAC (обычная запись в Run так не умеет).
    /// </summary>
    static class AutoStart
    {
        const string TaskName = "GPU Rescue";

        public static bool IsEnabled()
        {
            string o; return Proc.Run("schtasks", "/Query /TN \"" + TaskName + "\"", out o, 15000) == 0;
        }

        public static bool Enable()
        {
            string exe = Application.ExecutablePath;
            string xml =
"<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
"<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
"  <RegistrationInfo><Description>GPU Rescue: hotkeys to recover the graphics driver</Description></RegistrationInfo>\r\n" +
"  <Triggers><LogonTrigger><Enabled>true</Enabled><Delay>PT5S</Delay></LogonTrigger></Triggers>\r\n" +
"  <Principals><Principal id=\"Author\"><GroupId>S-1-5-32-545</GroupId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
"  <Settings>\r\n" +
"    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
"    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
"    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
"    <AllowHardTerminate>true</AllowHardTerminate>\r\n" +
"    <StartWhenAvailable>true</StartWhenAvailable>\r\n" +
"    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n" +
"    <Enabled>true</Enabled>\r\n" +
"    <Hidden>false</Hidden>\r\n" +
"    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
"    <Priority>6</Priority>\r\n" +
"  </Settings>\r\n" +
"  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>--autostart</Arguments></Exec></Actions>\r\n" +
"</Task>";
            string tmp = Path.Combine(Path.GetTempPath(), "gpurescue_task_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(tmp, xml, Encoding.Unicode);
                string o; int rc = Proc.Run("schtasks", "/Create /TN \"" + TaskName + "\" /XML \"" + tmp + "\" /F", out o, 20000);
                Log.Write("Autostart enabled: code " + rc + " " + o.Trim());
                return rc == 0;
            }
            finally { try { File.Delete(tmp); } catch { } }
        }

        public static void Disable()
        {
            string o; int rc = Proc.Run("schtasks", "/Delete /TN \"" + TaskName + "\" /F", out o, 15000);
            Log.Write("Autostart disabled: code " + rc);
        }
    }
}
