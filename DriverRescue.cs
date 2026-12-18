using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace GpuRescue
{
    /// <summary>Установленный драйвер видеоадаптера (из реестра, класс Display).</summary>
    class DisplayDrv
    {
        public string Inf = "", Provider = "", Version = "", MatchId = "", Desc = "", Vendor = "";
    }

    /// <summary>
    /// Откат на стабильный драйвер: 1) проверка источника, 2) удаление текущего драйвера из системы и из DriverStore
    /// (pnputil /delete-driver /uninstall /force), 3) уборка остатков, 4) установка стабильного драйвера, 5) проверка результата.
    /// Это "DDU-lite": работает в обычном режиме Windows, без Safe Mode и без чистки реестра.
    /// </summary>
    /// <summary>Как показывать версию драйвера: NVIDIA - привычный номер (610.74), а не внутренний номер Windows (32.0.16.1074).</summary>
    static class DriverName
    {
        /// <summary>Чистое преобразование 32.0.16.1074 -> 610.74; null, если формат не подходит.</summary>
        public static string ToNvidia(string winVer)
        {
            if (string.IsNullOrEmpty(winVer)) return null;
            string[] p = winVer.Trim().Split(new char[] { '.' });
            if (p.Length != 4) return null;
            int a, b; if (!int.TryParse(p[2], out a) || !int.TryParse(p[3], out b)) return null;
            string d = p[2] + p[3].PadLeft(4, '0');
            if (d.Length < 5) return null;
            d = d.Substring(d.Length - 5);
            return d.Substring(0, 3) + "." + d.Substring(3);
        }

        /// <summary>Версия стабильного драйвера из указанного источника: имя установщика (552.22-...exe), DriverVer в .inf или в папке. "" - не удалось определить.</summary>
        public static string StableFromSource(string path)
        {
            try
            {
                path = (path ?? "").Trim().Trim('"');
                if (path.Length == 0) return "";
                if (File.Exists(path))
                {
                    if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(Path.GetFileName(path), @"^(\d{3}\.\d{2})");
                        return m.Success ? m.Groups[1].Value : "";
                    }
                    if (path.EndsWith(".inf", StringComparison.OrdinalIgnoreCase)) return FromInf(path);
                    return "";
                }
                if (Directory.Exists(path))
                {
                    foreach (string f in Directory.GetFiles(path, "nv*.inf", SearchOption.AllDirectories))
                    {
                        string v = FromInf(f); if (v.Length > 0) return v;
                    }
                }
            }
            catch { }
            return "";
        }

        static string FromInf(string inf)
        {
            string t = File.ReadAllText(inf);
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(t, @"DriverVer\s*=\s*[^,\r\n]*,\s*(\d+\.\d+\.\d+\.\d+)");
            if (!m.Success) return "";
            return ToNvidia(m.Groups[1].Value) ?? m.Groups[1].Value;
        }

        /// <summary>Что показать как «Стабильный»: версия из указанного источника (+ тип по имени файла); если источник не указан или не читается - версия после последнего отката.</summary>
        public static string StableText(AppSettings st, string path)
        {
            string v = StableFromSource(path);
            if (v.Length > 0) { int k = GuessKind(path); return k > 0 ? v + " \u00b7 " + KindName(k) : v; }
            if (st.KnownGood.Length > 0) return Describe(st.KnownGood, st.KnownGoodKind);
            return Loc.T("v.none");
        }

        /// <summary>32.0.16.1074 -> 610.74 (последние 5 цифр третьей и четвёртой частей). Для не-NVIDIA или неожиданного формата возвращает исходную строку.</summary>
        public static string Nice(string winVer)
        {
            if (string.IsNullOrEmpty(winVer)) return winVer ?? "";
            try
            {
                List<DisplayDrv> t = DriverRescue.Targets(DriverRescue.Installed());
                if (t.Count == 0 || t[0].Vendor != "NVIDIA") return winVer;
                return ToNvidia(winVer) ?? winVer;
            }
            catch { return winVer; }
        }

        public static string KindName(int kind) { return Loc.T(kind == 1 ? "k.1" : kind == 2 ? "k.2" : "k.0"); }

        /// <summary>Версия + тип: "610.74 · Game Ready".</summary>
        public static string Describe(string winVer, int kind)
        {
            string v = Nice(winVer);
            return kind == 1 || kind == 2 ? v + " \u00b7 " + KindName(kind) : v;
        }

        /// <summary>Угадывает тип по имени установщика NVIDIA: ...-nsd-dch-whql.exe = Studio, ...-dch-whql.exe = Game Ready. Иначе 0.</summary>
        public static int GuessKind(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return 0;
                string n = Path.GetFileName(path).ToLowerInvariant();
                if (!n.EndsWith(".exe")) return 0;
                if (n.Contains("-nsd-") || n.Contains("studio")) return 2;
                if (n.Contains("desktop-win") || n.Contains("-dch-") || n.Contains("game")) return 1;
            }
            catch { }
            return 0;
        }
    }

    static class DriverRescue
    {
        const string ClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

        static string S(RegistryKey k, string n) { object v = k.GetValue(n); return v == null ? "" : v.ToString(); }

        public static List<DisplayDrv> Installed()
        {
            List<DisplayDrv> r = new List<DisplayDrv>();
            try
            {
                using (RegistryKey b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey c = b.OpenSubKey(ClassKey))
                {
                    if (c == null) return r;
                    foreach (string n in c.GetSubKeyNames())
                    {
                        int dummy; if (!int.TryParse(n, out dummy)) continue;
                        using (RegistryKey k = c.OpenSubKey(n))
                        {
                            if (k == null) continue;
                            DisplayDrv d = new DisplayDrv();
                            d.Inf = S(k, "InfPath"); d.Provider = S(k, "ProviderName"); d.Version = S(k, "DriverVersion");
                            d.MatchId = S(k, "MatchingDeviceId"); d.Desc = S(k, "DriverDesc");
                            if (d.Inf.Length == 0) continue;
                            string m = d.MatchId.ToUpperInvariant();
                            d.Vendor = m.Contains("VEN_10DE") ? "NVIDIA" : m.Contains("VEN_1002") ? "AMD" : m.Contains("VEN_8086") ? "Intel" : "";
                            r.Add(d);
                        }
                    }
                }
            }
            catch (Exception ex) { Log.Write("Installed(): " + ex.Message); }
            return r;
        }

        /// <summary>Какие драйверы трогаем: приоритет NVIDIA, затем AMD, затем Intel (чтобы на ноутбуке не сносить iGPU вместе с dGPU).</summary>
        public static List<DisplayDrv> Targets(List<DisplayDrv> all)
        {
            foreach (string v in new string[] { "NVIDIA", "AMD", "Intel" })
            {
                List<DisplayDrv> l = all.FindAll(delegate(DisplayDrv x) { return x.Vendor == v && x.Provider.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) < 0; });
                if (l.Count > 0) return l;
            }
            return new List<DisplayDrv>();
        }

        public static string CurrentVersion()
        {
            List<DisplayDrv> t = Targets(Installed());
            return t.Count > 0 ? t[0].Version : "";
        }

        static string Pnp()
        {
            string w = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!Environment.Is64BitProcess && Environment.Is64BitOperatingSystem) return Path.Combine(w, @"Sysnative\pnputil.exe");
            return Path.Combine(Environment.SystemDirectory, "pnputil.exe");
        }

        /// <summary>Проверка пути к стабильному драйверу (папка с .inf или установщик .exe).</summary>
        public static bool ValidSource(string p, out string why)
        {
            why = "";
            if (string.IsNullOrEmpty(p)) { why = Loc.T("pf.nopath"); return false; }
            try
            {
                if (Directory.Exists(p))
                {
                    if (Directory.GetFiles(p, "*.inf", SearchOption.AllDirectories).Length == 0) { why = Loc.T("pf.noinf"); return false; }
                    return true;
                }
                if (File.Exists(p))
                {
                    if (!p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !p.EndsWith(".inf", StringComparison.OrdinalIgnoreCase)) { why = Loc.T("pf.notexe"); return false; }
                    return true;
                }
            }
            catch (Exception ex) { why = ex.Message; return false; }
            why = Loc.F("pf.nofound", p); return false;
        }

        /// <summary>Проверка без изменений в системе. ok=false - откат запускать нельзя.</summary>
        public static string Preflight(AppSettings s, out bool ok)
        {
            StringBuilder sb = new StringBuilder();
            string why; ok = true;
            if (!ValidSource(s.StablePath, out why)) { sb.AppendLine(Loc.F("pf.bad", why)); ok = false; }
            else sb.AppendLine(Loc.F("pf.src", s.StablePath));
            if (!File.Exists(Pnp())) { sb.AppendLine(Loc.F("pf.bad", Loc.T("pf.pnp"))); ok = false; }
            List<DisplayDrv> t = Targets(Installed());
            if (t.Count == 0) sb.AppendLine(Loc.T("pf.none"));
            foreach (DisplayDrv d in t) sb.AppendLine(Loc.F("pf.remove", d.Desc, d.Version, d.Inf));
            if (IsPending()) sb.AppendLine(Loc.T("pf.pending"));
            if (ok) sb.AppendLine(Loc.T("pf.ready"));
            return sb.ToString().Trim();
        }

        static bool OkCode(int rc) { return rc == 0 || rc == 3010 || rc == 1641; }

        // ---------- память операции (реестр HKLM\\SOFTWARE\\GPU Rescue) ----------
        const string OwnKey = @"SOFTWARE\GPU Rescue";
        static RegistryKey HK() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }

        public static bool IsPending()
        {
            try { using (RegistryKey b = HK()) using (RegistryKey k = b.OpenSubKey(OwnKey)) return k != null && Convert.ToInt32(k.GetValue("PendingRollback", 0)) == 1; }
            catch { return false; }
        }
        static int PendingTries()
        {
            try { using (RegistryKey b = HK()) using (RegistryKey k = b.OpenSubKey(OwnKey)) return k == null ? 0 : Convert.ToInt32(k.GetValue("PendingTries", 0)); }
            catch { return 0; }
        }
        static void SetPending(bool on, int tries)
        {
            try
            {
                using (RegistryKey b = HK()) using (RegistryKey k = b.CreateSubKey(OwnKey))
                {
                    k.SetValue("PendingRollback", on ? 1 : 0, RegistryValueKind.DWord);
                    k.SetValue("PendingTries", tries, RegistryValueKind.DWord);
                    if (on) k.SetValue("PendingSince", DateTime.Now.ToString("s"), RegistryValueKind.String);
                }
                Log.Write("Pending rollback flag: " + (on ? "SET (try " + tries + ")" : "cleared"));
            }
            catch (Exception ex) { Log.Write("SetPending: " + ex.Message); }
        }

        // ---------- этапы ----------
        /// <summary>Удаляет драйверы производителя из системы и из DriverStore. Возвращает число неудач.</summary>
        static int RemoveCurrent(out string vendor)
        {
            List<DisplayDrv> targets = Targets(Installed());
            vendor = targets.Count > 0 ? targets[0].Vendor : "";
            List<string> infs = new List<string>();
            foreach (DisplayDrv d in targets) if (!infs.Contains(d.Inf)) infs.Add(d.Inf);
            string o; int failed = 0;
            foreach (string inf in infs)
            {
                int rc = Proc.Run(Pnp(), "/delete-driver \"" + inf + "\" /uninstall /force", out o, 180000);
                Log.Write("pnputil /delete-driver " + inf + " -> " + rc + " | " + Tail(o));
                if (!OkCode(rc)) failed++;
            }
            Thread.Sleep(2500);
            return failed;
        }

        /// <summary>Ставит стабильный драйвер (файл .inf, .exe или папку) и проверяет, что драйвер производителя появился.</summary>
        static string InstallAndVerify(AppSettings s, int failed)
        {
            string p = s.StablePath, o; int rc;
            if (Directory.Exists(p))
                rc = Proc.Run(Pnp(), "/add-driver \"" + Path.Combine(p, "*.inf") + "\" /subdirs /install", out o, 600000);
            else if (p.EndsWith(".inf", StringComparison.OrdinalIgnoreCase))
                rc = Proc.Run(Pnp(), "/add-driver \"" + p + "\" /install", out o, 600000);   // только этот INF, соседние драйверы в папке не трогаются
            else
                rc = Proc.Run(p, (s.InstallArgs ?? "").Trim(), out o, 1500000);
            Log.Write("Install " + Path.GetFileName(p) + " -> " + rc + " | " + Tail(o));

            Proc.Run(Pnp(), "/scan-devices", out o, 120000);   // привязать драйвер из хранилища к устройству
            Thread.Sleep(3000);

            List<DisplayDrv> after = Targets(Installed());
            if (after.Count == 0)
                throw new Exception(Loc.F("rb.fail", Loc.T("rb.noafter") + (failed > 0 ? " (" + failed + " x delete failed)" : "")));
            Log.Write("Driver now: " + after[0].Version + " (" + after[0].Inf + ")");
            return after[0].Version;
        }

        /// <summary>Полный откат. Бросает исключение с понятным текстом. Возвращает версию драйвера, либо "" если установка отложена до перезагрузки.</summary>
        public static string Rollback(AppSettings s)
        {
            bool ok; string rep = Preflight(s, out ok);
            Log.Write("Rollback preflight: " + rep.Replace("\r\n", " ; "));
            if (!ok) throw new Exception(rep);

            List<DisplayDrv> t0 = Targets(Installed());
            Log.Write("Rollback START. Current driver: " + (t0.Count > 0 ? t0[0].Version : "none"));

            // ПАМЯТЬ ОПЕРАЦИИ: с этого момента, даже если ПК перезагрузится или установка сорвётся,
            // стабильный драйвер будет доставлен при следующем старте Windows (задача планировщика от SYSTEM, до входа в систему).
            SetPending(true, 0);
            AutoStart.EnsureResume();

            // запретить Windows ставить драйвер самой - иначе после удаления она подтянет "самый свежий"
            if (s.BlockWu) WuBlock.Set(true);

            List<string> apps = s.RestartNvidiaApp ? NvidiaApp.StopAll() : new List<string>();

            string vendor; int failed = RemoveCurrent(out vendor);
            if (s.CleanLeftovers && vendor == "NVIDIA") Leftovers();

            string o;
            if (s.RebootBeforeInstall)
            {
                Log.Write("Removal done. Installation is deferred to the next Windows start; restarting.");
                Proc.Run("shutdown", "/r /t 10 /c \"GPU Rescue: stable driver will be installed at startup\"", out o, 10000);
                return "";
            }

            string ver = InstallAndVerify(s, failed);   // при ошибке флаг остаётся - продолжим при старте Windows
            SetPending(false, 0);
            if (apps.Count > 0) NvidiaApp.Launch(apps);
            Log.Write("Rollback DONE: " + ver);
            if (s.RebootAfter) Proc.Run("shutdown", "/r /t 20 /c \"GPU Rescue: driver rollback\"", out o, 10000);
            return ver;
        }

        /// <summary>Продолжение прерванного отката (при старте Windows или при запуске программы). null = делать нечего.</summary>
        public static string ResumeCore(AppSettings s)
        {
            using (Mutex m = new Mutex(false, "Global\\GpuRescue_Resume"))
            {
                bool got = false;
                try { got = m.WaitOne(0); } catch (AbandonedMutexException) { got = true; }
                if (!got) return null;
                try
                {
                    if (!IsPending()) return null;
                    int tries = PendingTries() + 1;
                    if (tries > 5) { SetPending(false, 0); throw new Exception(Loc.F("rb.fail", Loc.T("rb.giveup"))); }
                    SetPending(true, tries);
                    Log.Write("RESUME: finishing the interrupted rollback (try " + tries + ")");

                    string why;
                    if (!ValidSource(s.StablePath, out why)) throw new Exception(Loc.F("rb.fail", why));
                    if (s.BlockWu) WuBlock.Set(true);
                    string vendor; int failed = RemoveCurrent(out vendor);   // убрать то, что Windows успела поставить сама
                    if (s.CleanLeftovers && vendor == "NVIDIA") Leftovers();
                    string ver = InstallAndVerify(s, failed);
                    SetPending(false, 0);
                    Log.Write("RESUME DONE: " + ver);
                    return ver;
                }
                finally { try { m.ReleaseMutex(); } catch { } }
            }
        }

        /// <summary>Запуск с ключом --resume (задача планировщика при старте системы, без окна).</summary>
        public static int Resume()
        {
            try
            {
                AppSettings s = AppSettings.Load(); Loc.Lang = s.Language;
                if (!IsPending()) return 0;
                ResumeCore(s); return 0;
            }
            catch (Exception ex) { Log.Write("Resume failed: " + ex.Message); return 1; }
        }

        static string Tail(string o)
        {
            o = (o ?? "").Trim().Replace("\r\n", " ; ");
            return o.Length > 400 ? o.Substring(o.Length - 400) : o;
        }

        static void Leftovers()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] dirs = {
                Path.Combine(pd, @"NVIDIA Corporation\Downloader"),
                Path.Combine(pf, @"NVIDIA Corporation\Installer2"),
                Path.Combine(la, @"NVIDIA\DXCache"),
                Path.Combine(la, @"NVIDIA\GLCache")
            };
            foreach (string d in dirs)
            {
                try { if (Directory.Exists(d)) { Directory.Delete(d, true); Log.Write("Deleted leftover: " + d); } }
                catch (Exception ex) { Log.Write("Leftover not deleted " + d + ": " + ex.Message); }
            }
        }
    }

    /// <summary>
    /// Запрет автоматической установки драйверов из Windows Update / поиска устройств.
    /// Включается политиками (как в gpedit): после этого Windows сама не подменит стабильный драйвер "самым свежим".
    /// </summary>
    static class WuBlock
    {
        const string Policy = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        const string Search = @"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching";
        const string Own = @"SOFTWARE\GPU Rescue";

        static RegistryKey Base() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }

        public static void Set(bool on)
        {
            try
            {
                using (RegistryKey b = Base())
                using (RegistryKey own = b.CreateSubKey(Own))
                {
                    bool ours = Convert.ToInt32(own.GetValue("WuBlockSet", 0)) == 1;
                    if (on)
                    {
                        using (RegistryKey sk = b.CreateSubKey(Search))
                        {
                            if (!ours) own.SetValue("WuBlockPrevSearch", Convert.ToInt32(sk.GetValue("SearchOrderConfig", 1)), RegistryValueKind.DWord);
                            sk.SetValue("SearchOrderConfig", 0, RegistryValueKind.DWord);
                            sk.SetValue("DriverUpdateWizardWuSearchEnabled", 0, RegistryValueKind.DWord);
                        }
                        using (RegistryKey pk = b.CreateSubKey(Policy)) pk.SetValue("ExcludeWUDriversInQualityUpdate", 1, RegistryValueKind.DWord);
                        own.SetValue("WuBlockSet", 1, RegistryValueKind.DWord);
                        if (!ours) Log.Write("Windows driver auto-install: BLOCKED");
                    }
                    else if (ours)
                    {
                        using (RegistryKey sk = b.CreateSubKey(Search))
                        {
                            sk.SetValue("SearchOrderConfig", Convert.ToInt32(own.GetValue("WuBlockPrevSearch", 1)), RegistryValueKind.DWord);
                            try { sk.DeleteValue("DriverUpdateWizardWuSearchEnabled", false); } catch { }
                        }
                        using (RegistryKey pk = b.OpenSubKey(Policy, true)) { if (pk != null) try { pk.DeleteValue("ExcludeWUDriversInQualityUpdate", false); } catch { } }
                        own.SetValue("WuBlockSet", 0, RegistryValueKind.DWord);
                        Log.Write("Windows driver auto-install: restored");
                    }
                }
            }
            catch (Exception ex) { Log.Write("WuBlock: " + ex.Message); }
        }
    }
}
