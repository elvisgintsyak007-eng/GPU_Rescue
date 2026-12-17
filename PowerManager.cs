using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace GpuRescue
{
    static class PowerManager
    {
        public static readonly Guid HighPerf = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        public static readonly Guid Ultimate = new Guid("e9a42b02-d5df-448d-aa00-03f14749eb61");
        static readonly Regex GuidRx = new Regex(@"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}");
        static readonly object Gate = new object();
        static Guid? effective;
        /// <summary>true, если нужна была «Максимальная производительность», но Windows её не дала.</summary>
        public static volatile bool FellBack;

        /// <summary>GUID копии плана «Максимальная производительность», созданной на этом ПК (Windows присваивает новый GUID).</summary>
        public static Guid? Learned;

        public static void ResetEffective() { lock (Gate) { effective = null; } }

        public static Guid Target(AppSettings s)
        {
            Guid? e = effective;
            if (e.HasValue) return e.Value;
            if (s.PlanKind == 1) return Learned.HasValue ? Learned.Value : Ultimate;
            return HighPerf;
        }

        public static Guid GetActive()
        {
            IntPtr p;
            if (Native.PowerGetActiveScheme(IntPtr.Zero, out p) != 0 || p == IntPtr.Zero) return Guid.Empty;
            try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); }
            finally { Native.LocalFree(p); }
        }

        static string List() { string o; Proc.Run("powercfg", "/list", out o, 15000); return o; }
        static bool Exists(Guid g) { return List().IndexOf(g.ToString(), StringComparison.OrdinalIgnoreCase) >= 0; }

        static Guid? ParseGuid(string text)
        {
            Match m = GuidRx.Match(text ?? "");
            if (!m.Success) return null;
            try { return new Guid(m.Value); } catch { return null; }
        }

        /// <summary>Ищет уже существующий план «Максимальная производительность» (в т.ч. копии, созданные раньше).</summary>
        static Guid? FindUltimateByName()
        {
            foreach (string line in List().Split(new char[] { '\n' }))
            {
                string l = line.ToLowerInvariant();
                if (l.Contains("ultimate") || l.Contains("максимальная"))
                {
                    Guid? g = ParseGuid(line);
                    if (g.HasValue) return g;
                }
            }
            return null;
        }

        static Guid EnsureHigh()
        {
            if (Exists(HighPerf)) return HighPerf;
            string o; Proc.Run("powercfg", "-duplicatescheme " + HighPerf, out o, 15000);
            Guid? g = ParseGuid(o);
            return g.HasValue && Exists(g.Value) ? g.Value : Guid.Empty;
        }

        static Guid EnsureUltimate()
        {
            if (Learned.HasValue && Exists(Learned.Value)) return Learned.Value;
            if (Exists(Ultimate)) return Ultimate;
            Guid? found = FindUltimateByName();
            if (!found.HasValue)
            {
                string o; Proc.Run("powercfg", "-duplicatescheme " + Ultimate, out o, 15000);
                found = ParseGuid(o);
                if (found.HasValue && !Exists(found.Value)) found = null;
            }
            if (!found.HasValue) return Guid.Empty;
            Learned = found; AppSettings.SaveUltimate(found.Value.ToString());
            Log.Write("Ultimate Performance plan GUID: " + found.Value);
            return found.Value;
        }

        /// <summary>Быстрая проверка: если активна не та схема - вернуть нужную.</summary>
        public static bool EnsureActive(AppSettings s)
        {
            lock (Gate)
            {
                Guid t = Target(s);
                if (GetActive() == t) return true;
                if (effective.HasValue && Proc.Run("powercfg", "/setactive " + t) == 0 && GetActive() == t) return true;
                return ApplyCore(s);
            }
        }

        /// <summary>Полное применение: схема + отключение таймеров сна + ASPM.</summary>
        public static bool Apply(AppSettings s) { lock (Gate) { return ApplyCore(s); } }

        static bool ApplyCore(AppSettings s)
        {
            Guid use = Guid.Empty;
            FellBack = false;
            if (s.PlanKind == 1)
            {
                use = EnsureUltimate();
                if (use == Guid.Empty) { FellBack = true; Log.Write("Ultimate Performance plan is not available - falling back to High performance."); }
            }
            if (use == Guid.Empty) use = EnsureHigh();
            if (use == Guid.Empty) use = GetActive();   // схему создать нельзя - правим текущую
            effective = use == Guid.Empty ? (Guid?)null : use;
            Proc.Run("powercfg", "/setactive " + use);

            if (s.DisableTimers)
            {
                string[] t = { "monitor", "standby", "hibernate", "disk" };
                foreach (string n in t)
                {
                    Proc.Run("powercfg", "/change " + n + "-timeout-ac 0");
                    Proc.Run("powercfg", "/change " + n + "-timeout-dc 0");
                }
                Proc.Run("powercfg", "/setacvalueindex SCHEME_CURRENT SUB_SLEEP HYBRIDSLEEP 0");
                Proc.Run("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_SLEEP HYBRIDSLEEP 0");
            }
            if (s.DisableAspm)
            {
                Proc.Run("powercfg", "/setacvalueindex SCHEME_CURRENT SUB_PCIEXPRESS ASPM 0");
                Proc.Run("powercfg", "/setdcvalueindex SCHEME_CURRENT SUB_PCIEXPRESS ASPM 0");
            }
            Proc.Run("powercfg", "/setactive SCHEME_CURRENT");
            bool ok = GetActive() == use;
            Log.Write("Power plan: active " + GetActive() + ", required " + use + " -> " + (ok ? "OK" : "MISMATCH"));
            return ok;
        }
    }
}
