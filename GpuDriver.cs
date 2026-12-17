using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace GpuRescue
{
    /// <summary>
    /// Перезапуск драйвера видеокарты через SetupAPI (то же, что "pnputil /restart-device" / devcon restart).
    /// Не требует клавиши Win. Если не получилось - откат на отключение/включение устройства,
    /// затем на эмуляцию Win+Ctrl+Shift+B.
    /// </summary>
    static class GpuDriver
    {
        static Guid DisplayClass = new Guid("4d36e968-e325-11ce-bfc1-08002be10318");
        const uint DIGCF_PRESENT = 0x2, DIF_PROPERTYCHANGE = 0x12;
        const uint DICS_ENABLE = 1, DICS_DISABLE = 2, DICS_PROPCHANGE = 3, DICS_FLAG_GLOBAL = 1;
        const uint SPDRP_DEVICEDESC = 0, SPDRP_HARDWAREID = 1;
        static readonly IntPtr INVALID = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)] struct SP_DEVINFO_DATA { public uint cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct SP_CLASSINSTALL_HEADER { public uint cbSize; public uint InstallFunction; }
        [StructLayout(LayoutKind.Sequential)] struct SP_PROPCHANGE_PARAMS { public SP_CLASSINSTALL_HEADER Header; public uint StateChange; public uint Scope; public uint HwProfile; }

        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr SetupDiGetClassDevs(ref Guid cls, IntPtr enumerator, IntPtr hwnd, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SP_DEVINFO_DATA data);
        [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceRegistryPropertyW", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool SetupDiGetDeviceRegistryProperty(IntPtr set, ref SP_DEVINFO_DATA data, uint prop, out uint regType, byte[] buf, uint size, out uint required);
        [DllImport("setupapi.dll", EntryPoint = "SetupDiSetClassInstallParamsW", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool SetupDiSetClassInstallParams(IntPtr set, ref SP_DEVINFO_DATA data, ref SP_PROPCHANGE_PARAMS p, uint size);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiCallClassInstaller(uint func, IntPtr set, ref SP_DEVINFO_DATA data);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        static string Prop(IntPtr set, ref SP_DEVINFO_DATA d, uint prop, bool multi)
        {
            byte[] buf = new byte[4096]; uint t, req;
            if (!SetupDiGetDeviceRegistryProperty(set, ref d, prop, out t, buf, (uint)buf.Length, out req)) return "";
            string s = Encoding.Unicode.GetString(buf, 0, (int)Math.Min(req, (uint)buf.Length));
            return multi ? s.Replace('\0', '|') : s.TrimEnd(new char[] { '\0' });
        }

        static bool Change(IntPtr set, ref SP_DEVINFO_DATA d, uint state)
        {
            SP_PROPCHANGE_PARAMS p = new SP_PROPCHANGE_PARAMS();
            p.Header.cbSize = (uint)Marshal.SizeOf(typeof(SP_CLASSINSTALL_HEADER));
            p.Header.InstallFunction = DIF_PROPERTYCHANGE;
            p.StateChange = state; p.Scope = DICS_FLAG_GLOBAL; p.HwProfile = 0;
            if (!SetupDiSetClassInstallParams(set, ref d, ref p, (uint)Marshal.SizeOf(typeof(SP_PROPCHANGE_PARAMS)))) return false;
            return SetupDiCallClassInstaller(DIF_PROPERTYCHANGE, set, ref d);
        }

        public static bool Restart(out string detail)
        {
            try { return RestartCore(out detail); }
            catch (Exception ex)
            {
                Log.Write("SetupAPI path failed: " + ex);
                detail = "SetupAPI error: " + ex.Message;
                return Fallback(ref detail);
            }
        }

        static bool RestartCore(out string detail)
        {
            StringBuilder log = new StringBuilder();
            bool any = false;
            Guid cls = DisplayClass;
            IntPtr set = SetupDiGetClassDevs(ref cls, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT);
            if (set == INVALID || set == IntPtr.Zero) { detail = "SetupDiGetClassDevs failed: " + Marshal.GetLastWin32Error(); return Fallback(ref detail); }
            try
            {
                List<SP_DEVINFO_DATA> nv = new List<SP_DEVINFO_DATA>(), other = new List<SP_DEVINFO_DATA>();
                List<string> nvNames = new List<string>(), otherNames = new List<string>();
                for (uint i = 0; ; i++)
                {
                    SP_DEVINFO_DATA d = new SP_DEVINFO_DATA(); d.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA));
                    if (!SetupDiEnumDeviceInfo(set, i, ref d)) break;
                    string hw = Prop(set, ref d, SPDRP_HARDWAREID, true).ToUpperInvariant();
                    string name = Prop(set, ref d, SPDRP_DEVICEDESC, false);
                    if (hw.Contains("VEN_10DE")) { nv.Add(d); nvNames.Add(name); }
                    else if (hw.StartsWith("PCI\\")) { other.Add(d); otherNames.Add(name); }
                }
                // NVIDIA в приоритете; если её нет - перезапускаем остальные PCI-видеоадаптеры (AMD/Intel)
                List<SP_DEVINFO_DATA> targets = nv.Count > 0 ? nv : other;
                List<string> names = nv.Count > 0 ? nvNames : otherNames;
                if (targets.Count == 0) log.AppendLine("No PCI display adapters found.");
                for (int i = 0; i < targets.Count; i++)
                {
                    SP_DEVINFO_DATA d = targets[i];
                    if (Change(set, ref d, DICS_PROPCHANGE)) { any = true; log.AppendLine("Restarted: " + names[i]); continue; }
                    int e1 = Marshal.GetLastWin32Error();
                    log.AppendLine("PROPCHANGE failed (" + e1 + "), trying disable/enable: " + names[i]);
                    bool dis = Change(set, ref d, DICS_DISABLE);
                    Thread.Sleep(1500);
                    bool en = Change(set, ref d, DICS_ENABLE);
                    if (en) { any = true; log.AppendLine("Device disabled/enabled: " + names[i]); }
                    else log.AppendLine("Could not re-enable the device (error " + Marshal.GetLastWin32Error() + "), disable=" + dis);
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            detail = log.ToString().Trim();
            if (!any) return Fallback(ref detail);
            return true;
        }

        static bool Fallback(ref string detail)
        {
            bool ok = Native.SendWinCtrlShiftB();
            detail += (detail.Length > 0 ? " | " : "") + "Fallback Win+Ctrl+Shift+B: " + (ok ? "sent" : "failed");
            return ok;
        }
    }
}
