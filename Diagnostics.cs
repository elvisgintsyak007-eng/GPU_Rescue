using System;
using System.Text;
using Microsoft.Win32;

namespace GpuRescue
{
    /// <summary>Поиск причин, по которым клавиша Win может не работать на уровне Windows.</summary>
    static class KeyDiag
    {
        const string KbPath = @"SYSTEM\CurrentControlSet\Control\Keyboard Layout";
        const string PolPath = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";

        public static string Inspect(out bool fixable)
        {
            StringBuilder sb = new StringBuilder(); fixable = false;
            using (RegistryKey lm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            {
                using (RegistryKey k = lm.OpenSubKey(KbPath))
                {
                    byte[] map = k == null ? null : k.GetValue("Scancode Map") as byte[];
                    if (map != null)
                    {
                        bool win = false;
                        for (int i = 0; i + 1 < map.Length; i++)
                            if ((map[i] == 0x5B || map[i] == 0x5C) && map[i + 1] == 0xE0) win = true;
                        sb.AppendLine(Loc.T("d.scan") + (win ? Loc.T("d.scanwin") : "."));
                        fixable = true;
                    }
                }
                Check(lm, "HKLM", sb, ref fixable);
            }
            Check(Registry.CurrentUser, "HKCU", sb, ref fixable);
            if (sb.Length == 0) sb.AppendLine(Loc.T("d.none"));
            sb.AppendLine();
            sb.AppendLine(Loc.T("d.more"));
            sb.AppendLine(Loc.T("d.sw"));
            sb.AppendLine(Loc.T("d.hw"));
            return sb.ToString();
        }

        static void Check(RegistryKey root, string name, StringBuilder sb, ref bool fixable)
        {
            using (RegistryKey k = root.OpenSubKey(PolPath))
            {
                if (k == null) return;
                object nw = k.GetValue("NoWinKeys");
                if (nw != null && Convert.ToInt32(nw) != 0) { sb.AppendLine(Loc.F("d.nowin", name)); fixable = true; }
                object dh = k.GetValue("DisabledHotkeys");
                if (dh != null && dh.ToString().Length > 0) { sb.AppendLine(Loc.F("d.dishk", name, dh)); fixable = true; }
            }
        }

        public static void Fix()
        {
            using (RegistryKey lm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            {
                using (RegistryKey k = lm.OpenSubKey(KbPath, true)) { if (k != null) try { k.DeleteValue("Scancode Map", false); } catch (Exception ex) { Log.Write(ex.Message); } }
                Clean(lm);
            }
            Clean(Registry.CurrentUser);
            Log.Write("Win key diagnostics: blocks removed.");
        }

        static void Clean(RegistryKey root)
        {
            using (RegistryKey k = root.OpenSubKey(PolPath, true))
            {
                if (k == null) return;
                try { k.DeleteValue("NoWinKeys", false); k.DeleteValue("DisabledHotkeys", false); } catch (Exception ex) { Log.Write(ex.Message); }
            }
        }
    }
}
