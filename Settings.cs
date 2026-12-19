using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GpuRescue
{
    public class HotKeyDef
    {
        public const uint ALT = 1, CTRL = 2, SHIFT = 4;
        public uint Mods; public Keys Key;
        public HotKeyDef(uint mods, Keys key) { Mods = mods; Key = key; }
        public bool IsValid { get { return Key != Keys.None && Mods != 0; } }
        public bool SameAs(HotKeyDef o) { return o != null && o.Mods == Mods && o.Key == Key; }
        /// <summary>"Ctrl+Shift+S" -> HotKeyDef (модификаторы необязательны: F12 тоже допустим). null - не разобрать.</summary>
        public static HotKeyDef Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            uint m = 0; Keys key = Keys.None;
            foreach (string raw in text.Split(new char[] { '+' }))
            {
                string p = raw.Trim(); if (p.Length == 0) continue;
                string l = p.ToLowerInvariant();
                if (l == "ctrl") m |= CTRL; else if (l == "alt") m |= ALT; else if (l == "shift") m |= SHIFT;
                else
                {
                    if (p.Length == 1 && char.IsDigit(p[0])) p = "D" + p;
                    try { key = (Keys)Enum.Parse(typeof(Keys), p, true); } catch { return null; }
                }
            }
            return key == Keys.None ? null : new HotKeyDef(m, key);
        }
        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            if ((Mods & CTRL) != 0) sb.Append("Ctrl+");
            if ((Mods & ALT) != 0) sb.Append("Alt+");
            if ((Mods & SHIFT) != 0) sb.Append("Shift+");
            string k = Key.ToString();
            if (k.Length == 2 && k[0] == 'D' && char.IsDigit(k[1])) k = k.Substring(1);
            sb.Append(k);
            return sb.ToString();
        }
    }

    public class AppSettings
    {
        public HotKeyDef HkDriver = new HotKeyDef(HotKeyDef.CTRL | HotKeyDef.ALT, Keys.F10);
        public HotKeyDef HkPower = new HotKeyDef(HotKeyDef.CTRL | HotKeyDef.ALT, Keys.F11);
        public HotKeyDef HkFull = new HotKeyDef(HotKeyDef.CTRL | HotKeyDef.ALT, Keys.F12);
        public HotKeyDef HkRollback = new HotKeyDef(HotKeyDef.CTRL | HotKeyDef.ALT, Keys.F9);

        // v1.1: откат на стабильный драйвер
        public string StablePath = "";                       // папка с .inf или установщик .exe стабильного драйвера
        public string InstallArgs = "-s -noreboot -noeula -clean";   // тихая установка для .exe (NVIDIA)
        public bool BlockWu = true;            // запретить Windows ставить драйверы видеокарты самой
        public bool ConfirmDouble = true;      // откат - только двойным нажатием хоткея
        public bool CleanLeftovers = true;     // удалить остатки NVIDIA (кэши, Installer2)
        public bool RebootAfter = false;       // перезагрузить ПК после отката
        public bool RebootBeforeInstall = false; // удалить драйвер, перезагрузить ПК и поставить стабильный при старте (как DDU)
        public bool WatchDriver = true;        // уведомить, если версия драйвера изменилась
        public string KnownGood = "";
        public int DriverKind = 0;             // 0 = не указан, 1 = Game Ready, 2 = Studio (Windows этого не хранит, NVIDIA публичного способа не даёт)
        public string DriverKindVer = "";      // версия драйвера (как в Windows), к которой относится DriverKind
        public int KnownGoodKind = 0;          // тип стабильного драйвера          // версия драйвера, помеченная как стабильная


        public bool RestartNvidiaApp = true;   // перезапускать NVIDIA App / GeForce Experience, если запущены
        public bool DeepRestart = false;       // дополнительно перезапускать службу NVIDIA Display Container
        public int PlanKind = 1;               // 0 = Высокая производительность, 1 = Максимальная (по умолчанию)
        public bool DisableTimers = true;      // отключить сон / гибернацию / выключение экрана и диска
        public bool DisableAspm = true;        // отключить энергосбережение PCI Express
        public bool KeepAwake = true;          // не давать системе засыпать, пока программа работает
        public bool EnforcePlan = true;        // возвращать выбранный план, если драйвер/Windows переключили на «Сбалансированный»
        public bool ApplyOnStart = true;       // применить режим питания при запуске программы
        public bool Sound = true;
        public bool Notify = true;
        public bool ShowGpu = true;           // показывать мощность/температуру/загрузку GPU
        // v1.1.9: программы, которым нужна связь с видеодрайвером - перед перезапуском/откатом драйвера сохраняются копией и закрываются принудительно
        public List<GuardedProgram> Programs = new List<GuardedProgram>();
        public bool GuardEnabled = true;       // главный выключатель
        public bool GuardForce = false;        // закрывать, даже если копию сохранить не удалось
        public string CopyPrefix = "_";        // префикс имени копии
        public int SaveWait = 45;              // сколько секунд ждать сохранения копии
        // v1.2.0: наблюдение за записью на SSD (редкий опрос, ограниченный по времени)
        public bool SsdWatch = true;           // следить за записью на SSD
        public int SsdIntervalMin = 15;        // как часто опрашивать, минут (5..240)
        public int SsdWatchDays = 7;           // сколько суток наблюдать, потом автостоп; 0 = без ограничения
        public int SsdWarnGbDay = 10;          // предупредить, если процесс NVIDIA пишет больше этого, ГБ в сутки
        public bool SsdCleanStop = true;       // при очистке ненадолго остановить службу NVIDIA Display Container LS, чтобы освободить занятые файлы
        public bool SsdCleanCache = false;     // при очистке удалить ещё и кэши шейдеров NVIDIA
        public bool HddKeep = false;           // не давать жёстким дискам парковать головки (как KeepAliveHD)
        public int HddKeepSec = 5;             // как часто писать крошечный файл, секунд (2..30)
        public string Language = "en";
        public string UltimateGuid = "";      // служебное: GUID копии плана «Максимальная производительность»        // "en" (по умолчанию) или "ru"

        const string KeyPath = @"SOFTWARE\GPU Rescue";

        static RegistryKey Base() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            bool migrate = false;
            try
            {
                using (RegistryKey b = Base())
                using (RegistryKey k = b.OpenSubKey(KeyPath))
                {
                    if (k == null) return s;
                    s.HkDriver = Hk(k, "Driver", s.HkDriver);
                    s.HkPower = Hk(k, "Power", s.HkPower);
                    s.HkFull = Hk(k, "Full", s.HkFull);
                    s.HkRollback = Hk(k, "Rollback", s.HkRollback);
                    s.StablePath = (k.GetValue("StablePath") as string) ?? "";
                    string ia = k.GetValue("InstallArgs") as string; if (ia != null) s.InstallArgs = ia;
                    s.BlockWu = B(k, "BlockWu", s.BlockWu); s.ConfirmDouble = B(k, "ConfirmDouble", s.ConfirmDouble);
                    s.CleanLeftovers = B(k, "CleanLeftovers", s.CleanLeftovers); s.RebootAfter = B(k, "RebootAfter", s.RebootAfter);
                    s.WatchDriver = B(k, "WatchDriver", s.WatchDriver); s.RebootBeforeInstall = B(k, "RebootBeforeInstall", s.RebootBeforeInstall); s.KnownGood = (k.GetValue("KnownGood") as string) ?? "";
                    s.DriverKind = Convert.ToInt32(k.GetValue("DriverKind", 0)); s.DriverKindVer = (k.GetValue("DriverKindVer") as string) ?? ""; s.KnownGoodKind = Convert.ToInt32(k.GetValue("KnownGoodKind", 0));
                    s.RestartNvidiaApp = B(k, "RestartNvidiaApp", s.RestartNvidiaApp);
                    s.DeepRestart = B(k, "DeepRestart", s.DeepRestart);
                    s.PlanKind = Convert.ToInt32(k.GetValue("PlanKind", s.PlanKind));
                    if (Convert.ToInt32(k.GetValue("SchemaVersion", 1)) < 2) { s.PlanKind = 1; migrate = true; }   // v1.3.1: по умолчанию - максимальная производительность
                    s.DisableTimers = B(k, "DisableTimers", s.DisableTimers);
                    s.DisableAspm = B(k, "DisableAspm", s.DisableAspm);
                    s.KeepAwake = B(k, "KeepAwake", s.KeepAwake);
                    s.EnforcePlan = B(k, "EnforcePlan", s.EnforcePlan);
                    s.ApplyOnStart = B(k, "ApplyOnStart", s.ApplyOnStart);
                    s.Sound = B(k, "Sound", s.Sound);
                    s.Notify = B(k, "Notify", s.Notify); s.ShowGpu = B(k, "ShowGpu", s.ShowGpu);
                    s.UltimateGuid = (k.GetValue("UltimateGuid") as string) ?? "";
                    s.GuardEnabled = B(k, "GuardEnabled", s.GuardEnabled); s.GuardForce = B(k, "GuardForce", s.GuardForce);
                    string cp = k.GetValue("CopyPrefix") as string; if (!string.IsNullOrEmpty(cp)) s.CopyPrefix = cp;
                    s.SaveWait = Math.Max(5, Math.Min(600, Convert.ToInt32(k.GetValue("SaveWait", s.SaveWait))));
                    string[] pl = k.GetValue("Programs") as string[];
                    if (pl != null) foreach (string line in pl) { GuardedProgram gp = GuardedProgram.Parse(line); if (gp != null) s.Programs.Add(gp); }
                    s.SsdWatch = B(k, "SsdWatch", s.SsdWatch);
                    s.SsdIntervalMin = Math.Max(5, Math.Min(240, Convert.ToInt32(k.GetValue("SsdIntervalMin", s.SsdIntervalMin))));
                    s.SsdWatchDays = Math.Max(0, Math.Min(60, Convert.ToInt32(k.GetValue("SsdWatchDays", s.SsdWatchDays))));
                    s.SsdWarnGbDay = Math.Max(1, Math.Min(1000, Convert.ToInt32(k.GetValue("SsdWarnGbDay", s.SsdWarnGbDay))));
                    s.SsdCleanStop = B(k, "SsdCleanStop", s.SsdCleanStop); s.SsdCleanCache = B(k, "SsdCleanCache", s.SsdCleanCache);
                    s.HddKeep = B(k, "HddKeep", s.HddKeep); s.HddKeepSec = Math.Max(2, Math.Min(30, Convert.ToInt32(k.GetValue("HddKeepSec", s.HddKeepSec))));
                    string lg = k.GetValue("Language") as string; if (lg == "ru" || lg == "en") s.Language = lg;
                }
            }
            catch (Exception ex) { Log.Write("Settings load: " + ex.Message); }
            if (migrate) s.Save();
            return s;
        }

        public void Save()
        {
            try
            {
                using (RegistryKey b = Base())
                using (RegistryKey k = b.CreateSubKey(KeyPath))
                {
                    SetHk(k, "Driver", HkDriver); SetHk(k, "Power", HkPower); SetHk(k, "Full", HkFull); SetHk(k, "Rollback", HkRollback);
                    k.SetValue("StablePath", StablePath ?? "", RegistryValueKind.String); k.SetValue("InstallArgs", InstallArgs ?? "", RegistryValueKind.String);
                    SetB(k, "BlockWu", BlockWu); SetB(k, "ConfirmDouble", ConfirmDouble); SetB(k, "CleanLeftovers", CleanLeftovers);
                    SetB(k, "RebootAfter", RebootAfter); SetB(k, "WatchDriver", WatchDriver); SetB(k, "RebootBeforeInstall", RebootBeforeInstall); k.SetValue("KnownGood", KnownGood ?? "", RegistryValueKind.String);
                    k.SetValue("DriverKind", DriverKind, RegistryValueKind.DWord); k.SetValue("DriverKindVer", DriverKindVer ?? "", RegistryValueKind.String); k.SetValue("KnownGoodKind", KnownGoodKind, RegistryValueKind.DWord);
                    SetB(k, "RestartNvidiaApp", RestartNvidiaApp); SetB(k, "DeepRestart", DeepRestart);
                    k.SetValue("PlanKind", PlanKind, RegistryValueKind.DWord); k.SetValue("SchemaVersion", 2, RegistryValueKind.DWord);
                    SetB(k, "DisableTimers", DisableTimers); SetB(k, "DisableAspm", DisableAspm);
                    SetB(k, "KeepAwake", KeepAwake); SetB(k, "EnforcePlan", EnforcePlan);
                    SetB(k, "ApplyOnStart", ApplyOnStart); SetB(k, "Sound", Sound); SetB(k, "Notify", Notify); SetB(k, "ShowGpu", ShowGpu);
                    SetB(k, "GuardEnabled", GuardEnabled); SetB(k, "GuardForce", GuardForce);
                    k.SetValue("CopyPrefix", CopyPrefix ?? "_", RegistryValueKind.String); k.SetValue("SaveWait", SaveWait, RegistryValueKind.DWord);
                    List<string> pl = new List<string>(); foreach (GuardedProgram gp in Programs) pl.Add(gp.Serialize());
                    k.SetValue("Programs", pl.ToArray(), RegistryValueKind.MultiString);
                    SetB(k, "SsdWatch", SsdWatch); k.SetValue("SsdIntervalMin", SsdIntervalMin, RegistryValueKind.DWord);
                    k.SetValue("SsdWatchDays", SsdWatchDays, RegistryValueKind.DWord); k.SetValue("SsdWarnGbDay", SsdWarnGbDay, RegistryValueKind.DWord);
                    SetB(k, "SsdCleanStop", SsdCleanStop); SetB(k, "SsdCleanCache", SsdCleanCache);
                    SetB(k, "HddKeep", HddKeep); k.SetValue("HddKeepSec", HddKeepSec, RegistryValueKind.DWord);
                    k.SetValue("Language", Language, RegistryValueKind.String);
                }
            }
            catch (Exception ex) { Log.Write("Settings save: " + ex.Message); }
        }

        public static void SaveUltimate(string guid)
        {
            try { using (RegistryKey b = Base()) using (RegistryKey k = b.CreateSubKey(KeyPath)) k.SetValue("UltimateGuid", guid, RegistryValueKind.String); }
            catch (Exception ex) { Log.Write("SaveUltimate: " + ex.Message); }
        }

        public static void SaveLanguage(string lang)
        {
            try { using (RegistryKey b = Base()) using (RegistryKey k = b.CreateSubKey(KeyPath)) k.SetValue("Language", lang, RegistryValueKind.String); }
            catch (Exception ex) { Log.Write("SaveLanguage: " + ex.Message); }
        }

        public static void SaveKnownGood(string v)
        {
            try { using (RegistryKey b = Base()) using (RegistryKey k = b.CreateSubKey(KeyPath)) k.SetValue("KnownGood", v ?? "", RegistryValueKind.String); }
            catch (Exception ex) { Log.Write("SaveKnownGood: " + ex.Message); }
        }

        public static void SaveKinds(int kind, string ver, int goodKind)
        {
            try
            {
                using (RegistryKey b = Base()) using (RegistryKey k = b.CreateSubKey(KeyPath))
                { k.SetValue("DriverKind", kind, RegistryValueKind.DWord); k.SetValue("DriverKindVer", ver ?? "", RegistryValueKind.String); k.SetValue("KnownGoodKind", goodKind, RegistryValueKind.DWord); }
            }
            catch (Exception ex) { Log.Write("SaveKinds: " + ex.Message); }
        }

        public AppSettings Clone()
        {
            AppSettings c = (AppSettings)MemberwiseClone();
            c.Programs = new List<GuardedProgram>(); foreach (GuardedProgram g in Programs) c.Programs.Add(g.Clone());
            return c;
        }

        static bool B(RegistryKey k, string n, bool d) { return Convert.ToInt32(k.GetValue(n, d ? 1 : 0)) != 0; }
        static void SetB(RegistryKey k, string n, bool v) { k.SetValue(n, v ? 1 : 0, RegistryValueKind.DWord); }
        static HotKeyDef Hk(RegistryKey k, string n, HotKeyDef d)
        {
            object m = k.GetValue("Hk" + n + "Mods"), c = k.GetValue("Hk" + n + "Key");
            if (m == null || c == null) return d;
            HotKeyDef h = new HotKeyDef(Convert.ToUInt32(m), (Keys)Convert.ToInt32(c));
            return h.IsValid ? h : d;
        }
        static void SetHk(RegistryKey k, string n, HotKeyDef h)
        {
            k.SetValue("Hk" + n + "Mods", (int)h.Mods, RegistryValueKind.DWord);
            k.SetValue("Hk" + n + "Key", (int)h.Key, RegistryValueKind.DWord);
        }
    }
}
