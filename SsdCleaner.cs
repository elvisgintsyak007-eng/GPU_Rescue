using System;
using System.Collections.Generic;
using System.IO;
using System.ServiceProcess;

namespace GpuRescue
{
    /// <summary>Что и где разрешено удалять: папка, маски имён файлов, заходить ли в подпапки.</summary>
    class CleanTarget
    {
        public string Root; public string[] Patterns; public bool Recurse, Cache;
        public CleanTarget(string root, string[] patterns, bool recurse, bool cache) { Root = root; Patterns = patterns; Recurse = recurse; Cache = cache; }
    }

    class CleanItem { public string Path; public long Size; public bool Cache; internal CleanTarget T; }

    class CleanResult { public int Deleted, Skipped; public long Freed; public bool Stopped, RestartFailed; }

    /// <summary>
    /// Безопасная очистка файлов, которыми драйвер NVIDIA раздувает запись на SSD.
    /// Правила: только папки и имена из белого списка (ниже), только файлы (папки не трогаются), ни разу не заходим в симлинки / junction,
    /// системные файлы пропускаем, перед удалением всё проверяется ещё раз, занятые файлы пропускаются, всё пишется в журнал.
    /// Реестр, Windows, хранилище драйверов, профили настроек NVIDIA (Drs) и сам драйвер не затрагиваются.
    /// </summary>
    static class SsdCleaner
    {
        public const string ServiceName = "NVDisplay.ContainerLocalSystem";   // служба «NVIDIA Display Container LS»

        static List<CleanTarget> Targets(bool caches)
        {
            string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            List<CleanTarget> t = new List<CleanTarget>();
            // журнал, который драйверы 621.14 / 621.24 переписывают без остановки: ...\nvtopps\nct\nvlog.nvlgstg
            t.Add(new CleanTarget(Path.Combine(pd, @"NVIDIA Corporation\nvtopps"), new string[] { "*.nvlgstg", "nvlog*" }, true, false));
            if (caches)   // кэши шейдеров: драйвер и игры пересоздают их сами
            {
                t.Add(new CleanTarget(Path.Combine(la, @"NVIDIA\DXCache"), new string[] { "*" }, false, true));
                t.Add(new CleanTarget(Path.Combine(la, @"NVIDIA\GLCache"), new string[] { "*" }, false, true));
            }
            return t;
        }

        // ---------- проверки ----------
        /// <summary>Простая маска: * и ?, без учёта регистра.</summary>
        internal static bool Wild(string name, string pattern) { return WildAt(name, 0, pattern, 0); }

        static bool WildAt(string s, int i, string p, int j)
        {
            while (j < p.Length)
            {
                if (p[j] == '*') { for (int k = i; k <= s.Length; k++) if (WildAt(s, k, p, j + 1)) return true; return false; }
                if (i >= s.Length) return false;
                if (p[j] != '?' && char.ToLowerInvariant(p[j]) != char.ToLowerInvariant(s[i])) return false;
                i++; j++;
            }
            return i == s.Length;
        }

        /// <summary>Путь лежит строго внутри папки root (после нормализации, так что "..\" не поможет).</summary>
        internal static bool Under(string root, string path)
        {
            string r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string p = Path.GetFullPath(path);
            return p.Length > r.Length && p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Ни сама папка root, ни одна папка на пути от неё к файлу не является симлинком / junction.</summary>
        internal static bool NoReparseInChain(string root, string dir)
        {
            char sep = Path.DirectorySeparatorChar;
            string r = Path.GetFullPath(root).TrimEnd(sep), d = Path.GetFullPath(dir).TrimEnd(sep);
            while (true)
            {
                if ((new DirectoryInfo(d).Attributes & FileAttributes.ReparsePoint) != 0) return false;
                if (string.Equals(d, r, StringComparison.OrdinalIgnoreCase)) return true;
                DirectoryInfo up = Directory.GetParent(d);
                if (up == null) return false;
                d = up.FullName.TrimEnd(sep);
                if (d.Length < r.Length) return false;
            }
        }

        internal static bool IsSafe(CleanTarget t, FileInfo f)
        {
            try
            {
                if ((f.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory | FileAttributes.System)) != 0) return false;
                if (!Under(t.Root, f.FullName)) return false;
                bool name = false;
                foreach (string p in t.Patterns) if (Wild(f.Name, p)) { name = true; break; }
                return name && NoReparseInChain(t.Root, f.DirectoryName);
            }
            catch { return false; }
        }

        // ---------- поиск ----------
        public static List<CleanItem> Scan(bool caches) { return Scan(Targets(caches)); }

        internal static List<CleanItem> Scan(List<CleanTarget> targets)
        {
            List<CleanItem> res = new List<CleanItem>();
            foreach (CleanTarget t in targets) Walk(t, t.Root, 0, res);
            return res;
        }

        static void Walk(CleanTarget t, string dir, int depth, List<CleanItem> res)
        {
            if (depth > 6 || res.Count >= 5000) return;
            try
            {
                DirectoryInfo di = new DirectoryInfo(dir);
                if (!di.Exists || (di.Attributes & FileAttributes.ReparsePoint) != 0) return;
                foreach (FileInfo f in di.GetFiles())
                    if (IsSafe(t, f)) { CleanItem it = new CleanItem(); it.Path = f.FullName; it.Size = f.Length; it.Cache = t.Cache; it.T = t; res.Add(it); }
                if (t.Recurse) foreach (DirectoryInfo d in di.GetDirectories()) Walk(t, d.FullName, depth + 1, res);
            }
            catch (Exception ex) { Log.Write("Cleanup scan " + dir + ": " + ex.Message); }
        }

        // ---------- удаление ----------
        public static CleanResult Clean(bool caches, bool stopService) { return Clean(Targets(caches), stopService ? ServiceName : null); }

        /// <summary>
        /// Служба останавливается только если есть что удалять (и только по просьбе), а в конце запускается обратно, что бы ни случилось.
        /// Файлы, которые остались занятыми, пропускаются.
        /// </summary>
        internal static CleanResult Clean(List<CleanTarget> targets, string service)
        {
            CleanResult r = new CleanResult();
            List<CleanItem> items = Scan(targets);
            if (items.Count == 0) return r;
            ServiceController sc = null; bool wasRunning = false;
            try
            {
                if (service != null)
                {
                    try
                    {
                        sc = new ServiceController(service);
                        if (sc.Status == ServiceControllerStatus.Running)
                        {
                            wasRunning = true;
                            sc.Stop(); sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(25));
                            r.Stopped = true; Log.Write("Cleanup: service stopped: " + service);
                        }
                    }
                    catch (Exception ex) { Log.Write("Cleanup: could not stop " + service + " (" + ex.Message + ") - only files that are not in use will be deleted."); }
                }
                foreach (CleanItem it in items)
                {
                    try
                    {
                        FileInfo f = new FileInfo(it.Path);
                        if (!f.Exists) continue;
                        if (!IsSafe(it.T, f)) { r.Skipped++; Log.Write("Cleanup: no longer passes the safety check, skipped: " + it.Path); continue; }
                        long size = f.Length;
                        f.Delete();
                        r.Deleted++; r.Freed += size;
                        Log.Write("Cleanup: deleted " + it.Path + " (" + SsdFmt.Bytes(size) + ")");
                    }
                    catch (Exception ex) { r.Skipped++; Log.Write("Cleanup: skipped " + it.Path + ": " + ex.Message); }
                }
            }
            finally
            {
                if (sc != null)
                {
                    try
                    {
                        if (wasRunning)
                        {
                            sc.Refresh();
                            if (sc.Status != ServiceControllerStatus.Running)
                            {
                                if (sc.Status == ServiceControllerStatus.Stopped) sc.Start();
                                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(25));
                            }
                            Log.Write("Cleanup: service started again: " + service);
                        }
                    }
                    catch (Exception ex) { r.RestartFailed = true; Log.Write("Cleanup: COULD NOT START " + service + " again: " + ex.Message); }
                    sc.Dispose();
                }
            }
            return r;
        }
    }
}
