using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace GpuRescue
{
    /// <summary>Размеры и сроки для экрана и журнала (единицы берутся из Loc).</summary>
    static class SsdFmt
    {
        public static string Bytes(double b)
        {
            string[] u = Loc.T("u.size").Split('|');
            int i = 0;
            while (b >= 1024 && i < u.Length - 1) { b /= 1024; i++; }
            string n = i == 0 ? ((long)b).ToString(CultureInfo.CurrentCulture) : b.ToString(b >= 100 ? "0" : "0.0", CultureInfo.CurrentCulture);
            return n + " " + u[i];
        }

        public static string Span(TimeSpan t)
        {
            string[] u = Loc.T("u.time").Split('|');
            if (t.TotalDays >= 1) return (int)t.TotalDays + " " + u[0] + (t.Hours > 0 ? " " + t.Hours + " " + u[1] : "");
            if (t.TotalHours >= 1) return (int)t.TotalHours + " " + u[1] + (t.Minutes > 0 ? " " + t.Minutes + " " + u[2] : "");
            return Math.Max(1, (int)t.TotalMinutes) + " " + u[2];
        }
    }

    /// <summary>Накопитель: объём, занятое место и (для NVMe) данные SMART.</summary>
    class SsdDrive
    {
        public int Disk, Bus;                          // Bus: 17 = NVMe, 11 = SATA
        public string Model = "", Serial = "", Letters = "", Key = "";
        public bool IsSsd, TypeKnown;
        public long Capacity, TotalBytes, UsedBytes;   // Capacity - весь диск, Total/Used - тома с буквами
        public bool Smart;                             // журнал здоровья NVMe прочитан
        public int WearPct, SparePct, TempC;
        public ulong WrittenBytes, PowerOnHours;
        public byte CritWarn;
        public long D1 = -1, D7 = -1;                  // записано за сутки / за 7 суток по истории (-1: данных ещё нет)
        public TimeSpan D1Span, D7Span;                // за какой срок на самом деле набрана сумма
    }

    /// <summary>Программа, пишущая на диск (по счётчикам Windows, с момента запуска процесса).</summary>
    class SsdWriter
    {
        public string Name = "";
        public ulong Bytes;
        public TimeSpan Running;
        public double PerDay;              // среднее с момента запуска, байт в сутки
        public double NowPerDay = -1;      // между двумя последними замерами (-1: пока нет второго замера)
        public double NowSpan;             // за сколько секунд измерено «сейчас»
        public bool Nvidia, Hot;
    }

    class SsdSnapshot
    {
        public DateTime Time;
        public List<SsdDrive> Drives = new List<SsdDrive>();
        public List<SsdWriter> Writers = new List<SsdWriter>();
        public bool DrivesFailed;
        public double NvidiaPerDay;        // сколько в сутки пишут все программы NVIDIA вместе (сейчас, а если замера ещё нет - в среднем)
    }

    class NvmeHealth
    {
        public byte CritWarn, Spare, SpareThr, Used;
        public int TempC;
        public ulong UnitsRead, UnitsWritten, PowerOnHours;   // единица записи = 1000 секторов по 512 байт
    }

    class HistPoint { public long Ticks; public ulong Bytes; public HistPoint(long t, ulong b) { Ticks = t; Bytes = b; } }

    /// <summary>Низкоуровневый доступ к дискам и счётчикам процессов. Только чтение: никаких команд записи на диск.</summary>
    static class SsdNative
    {
        public static readonly IntPtr Invalid = new IntPtr(-1);
        public const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400, IOCTL_DISK_GET_LENGTH_INFO = 0x0007405C, IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS = 0x00560000;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateFileW")]
        static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(IntPtr h, uint code, byte[] inBuf, int inLen, byte[] outBuf, int outLen, out int returned, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetProcessIoCounters(IntPtr h, out IoCounters c);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetProcessTimes(IntPtr h, out long create, out long exit, out long kernel, out long user);

        [StructLayout(LayoutKind.Sequential)]
        public struct IoCounters { public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes; }

        public static IntPtr Open(string path, uint access) { return CreateFile(path, access, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); }   // share read+write, OPEN_EXISTING

        static byte[] Ioctl(IntPtr h, uint code, byte[] input, int outSize, out int returned)
        {
            byte[] o = new byte[outSize];
            if (!DeviceIoControl(h, code, input, input == null ? 0 : input.Length, o, outSize, out returned, IntPtr.Zero)) return null;
            return o;
        }

        static void Put(byte[] b, int at, uint v) { BitConverter.GetBytes(v).CopyTo(b, at); }

        static string Str(byte[] b, int off)
        {
            if (off <= 0 || off >= b.Length) return "";
            int e = off; while (e < b.Length && b[e] != 0) e++;
            return Encoding.ASCII.GetString(b, off, e - off).Trim();
        }

        /// <summary>Модель, серийный номер, тип шины (STORAGE_DEVICE_DESCRIPTOR).</summary>
        public static void Describe(IntPtr h, SsdDrive d)
        {
            byte[] q = new byte[12];   // StorageDeviceProperty (0), PropertyStandardQuery (0)
            int ret; byte[] o = Ioctl(h, IOCTL_STORAGE_QUERY_PROPERTY, q, 1024, out ret);
            if (o == null || ret < 40) return;
            string vendor = Str(o, BitConverter.ToInt32(o, 12)), product = Str(o, BitConverter.ToInt32(o, 16));
            d.Model = (vendor.Length > 0 && !product.StartsWith(vendor, StringComparison.OrdinalIgnoreCase) ? vendor + " " : "") + product;
            d.Serial = Str(o, BitConverter.ToInt32(o, 24));
            d.Bus = BitConverter.ToInt32(o, 28);
        }

        /// <summary>true - ответ получен; pen = у диска есть штраф на позиционирование (то есть это HDD).</summary>
        public static bool SeekPenalty(IntPtr h, out bool pen)
        {
            pen = false;
            byte[] q = new byte[12]; Put(q, 0, 7);   // StorageDeviceSeekPenaltyProperty
            int ret; byte[] o = Ioctl(h, IOCTL_STORAGE_QUERY_PROPERTY, q, 16, out ret);
            if (o == null || ret < 9) return false;
            pen = o[8] != 0; return true;
        }

        public static long Length(IntPtr h)
        {
            int ret; byte[] o = Ioctl(h, IOCTL_DISK_GET_LENGTH_INFO, null, 8, out ret);
            return o == null || ret < 8 ? 0 : BitConverter.ToInt64(o, 0);
        }

        /// <summary>Номер физического диска, на котором лежит том (например "C:"), или -1.</summary>
        public static int VolumeDisk(string letter)
        {
            IntPtr h = Open(@"\\.\" + letter, 0);
            if (h == Invalid) return -1;
            try
            {
                int ret; byte[] o = Ioctl(h, IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS, null, 1024, out ret);
                if (o == null || ret < 16 || BitConverter.ToInt32(o, 0) < 1) return -1;
                return BitConverter.ToInt32(o, 8);   // первый extent; DISK_EXTENT.DiskNumber
            }
            finally { CloseHandle(h); }
        }

        /// <summary>Журнал здоровья NVMe (log page 02h) через IOCTL_STORAGE_QUERY_PROPERTY. null - диск не ответил.</summary>
        public static NvmeHealth NvmeHealthInfo(IntPtr h)
        {
            uint[] subs = { 0, 0xFFFFFFFF };
            foreach (uint sub in subs)
            {
                byte[] b = new byte[8 + 40 + 512];
                Put(b, 0, 50);    // StorageDeviceProtocolSpecificProperty
                Put(b, 4, 0);     // PropertyStandardQuery
                Put(b, 8, 3);     // ProtocolTypeNvme
                Put(b, 12, 2);    // NVMeDataTypeLogPage
                Put(b, 16, 2);    // NVME_LOG_PAGE_HEALTH_INFO
                Put(b, 20, sub);
                Put(b, 24, 40);   // ProtocolDataOffset = sizeof(STORAGE_PROTOCOL_SPECIFIC_DATA)
                Put(b, 28, 512);  // ProtocolDataLength
                int ret; byte[] o = Ioctl(h, IOCTL_STORAGE_QUERY_PROPERTY, b, b.Length, out ret);
                if (o == null || ret < 8 + 40 + 144) continue;
                int off = 8 + BitConverter.ToInt32(o, 24), len = BitConverter.ToInt32(o, 28);
                if (off < 8 || len < 144 || off + 144 > o.Length) continue;
                NvmeHealth hl = SsdMonitor.ParseNvme(o, off);
                if (hl != null) return hl;
            }
            return null;
        }
    }

    /// <summary>
    /// Следит за записью на SSD: объём диска, износ и общий объём записи (NVMe), а главное - какие программы пишут.
    /// Опрос редкий (по умолчанию раз в 15 минут), ограничен по времени и сам останавливается; чтение счётчиков SSD не изнашивает.
    /// Собственная история - строка в час на диск, это единицы килобайт в сутки.
    /// </summary>
    static class SsdMonitor
    {
        const double GiB = 1073741824.0;
        const string RegPath = @"SOFTWARE\GPU Rescue";

        /// <summary>(текст, предупреждение) - показывается всплывающей подсказкой в трее.</summary>
        public static Action<string, bool> Report;

        static readonly object gate = new object(), sampleLock = new object(), histLock = new object();
        static bool cWatch = true; static int cInterval = 15, cDays = 7, cWarn = 10;
        static string knownVer = "";
        static System.Threading.Timer timer;
        static volatile SsdSnapshot latest;
        static bool loggedFirst;
        static readonly Dictionary<string, DateTime> alerted = new Dictionary<string, DateTime>();

        public static SsdSnapshot Latest { get { return latest; } }
        public static bool Enabled { get { return cWatch; } }
        public static double LimitPerDay { get { return cWarn * GiB; } }

        // ---------- настройки и срок наблюдения ----------
        public static void Configure(AppSettings s)
        {
            cWatch = s.SsdWatch; cInterval = Math.Max(5, Math.Min(240, s.SsdIntervalMin)); cDays = Math.Max(0, Math.Min(60, s.SsdWatchDays)); cWarn = Math.Max(1, Math.Min(1000, s.SsdWarnGbDay));
            lock (gate)
            {
                if (cWatch && Started() == DateTime.MinValue) StartWatchLocked();
                else ApplyTimerLocked();
            }
        }

        /// <summary>Вызывается при старте и при смене версии драйвера: с новым драйвером наблюдение начинается заново.</summary>
        public static void OnDriverVersion(string ver)
        {
            if (string.IsNullOrEmpty(ver)) return;
            knownVer = ver;
            if (!cWatch) return;
            string prev = RegGet("SsdWatchVer");
            if (prev.Length > 0 && prev != ver)
            {
                Log.Write("SSD: graphics driver changed (" + prev + " -> " + ver + ") - a new watch period starts.");
                lock (gate) StartWatchLocked();
            }
            else if (prev.Length == 0) RegSet("SsdWatchVer", ver);
        }

        public static void RestartWatch() { lock (gate) StartWatchLocked(); }

        static void StartWatchLocked()
        {
            RegSet("SsdWatchStart", DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture));
            RegSet("SsdWatchVer", knownVer); RegSet("SsdWatchDone", "");
            Log.Write("SSD watch started (every " + cInterval + " min, " + (cDays > 0 ? cDays + " days" : "no time limit") + ").");
            ApplyTimerLocked();
        }

        static DateTime Started()
        {
            long t; if (!long.TryParse(RegGet("SsdWatchStart"), NumberStyles.Integer, CultureInfo.InvariantCulture, out t) || t <= 0) return DateTime.MinValue;
            try { return new DateTime(t, DateTimeKind.Utc); } catch { return DateTime.MinValue; }
        }

        static bool Done() { return RegGet("SsdWatchDone") == "1"; }

        static bool Expired()
        {
            DateTime st = Started();
            return cDays > 0 && st != DateTime.MinValue && DateTime.UtcNow >= st.AddDays(cDays);
        }

        static void ApplyTimerLocked()
        {
            if (!cWatch || Done()) { StopTimerLocked(); return; }
            if (Expired()) { StopTimerLocked(); ThreadPool.QueueUserWorkItem(delegate { FinishWatch(); }); return; }
            int ms = cInterval * 60000;
            if (timer == null) timer = new System.Threading.Timer(Tick, null, 30000, ms); else timer.Change(30000, ms);
        }

        static void StopTimerLocked() { if (timer != null) timer.Change(Timeout.Infinite, Timeout.Infinite); }

        public static void Stop() { lock (gate) { StopTimerLocked(); if (timer != null) { timer.Dispose(); timer = null; } } }

        static void FinishWatch()
        {
            lock (gate)
            {
                if (Done()) return;
                RegSet("SsdWatchDone", "1"); StopTimerLocked();
            }
            Log.Write("SSD watch finished.");
            if (Report != null) Report(Loc.T("ssd.finished"), false);
        }

        static void Tick(object o)
        {
            try
            {
                if (!cWatch) return;
                if (Expired()) { FinishWatch(); return; }
                Sample(true);
            }
            catch (Exception ex) { Log.Write("SSD watch: " + ex.Message); }
        }

        public static string StatusLine()
        {
            DateTime st = Started();
            if (!cWatch || st == DateTime.MinValue) return Loc.T("ssd.st.off");
            string when = st.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
            if (Done()) return Loc.F("ssd.st.done", when, cDays);
            if (cDays <= 0) return Loc.F("ssd.st.on0", when, cInterval);
            int day = Math.Min(cDays, (int)(DateTime.UtcNow - st).TotalDays + 1);
            return Loc.F("ssd.st.on", when, day, cDays, cInterval);
        }

        // ---------- реестр (только строки, чтобы не пересекаться с AppSettings) ----------
        static string RegGet(string name)
        {
            try
            {
                using (RegistryKey b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey k = b.OpenSubKey(RegPath))
                    return k == null ? "" : (k.GetValue(name) as string) ?? "";
            }
            catch { return ""; }
        }

        static void RegSet(string name, string v)
        {
            try
            {
                using (RegistryKey b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey k = b.CreateSubKey(RegPath))
                    k.SetValue(name, v ?? "", RegistryValueKind.String);
            }
            catch (Exception ex) { Log.Write("SSD state " + name + ": " + ex.Message); }
        }

        // ---------- замер ----------
        /// <summary>Разовый замер в фоне (для кнопки «Обновить» и открытия вкладки); историю и тревоги не трогает.</summary>
        public static void SampleNow(Action<SsdSnapshot> done)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                SsdSnapshot s = null;
                try { s = Sample(false); } catch (Exception ex) { Log.Write("SSD sample: " + ex.Message); }
                if (done != null) done(s);
            });
        }

        static SsdSnapshot Sample(bool record)
        {
            lock (sampleLock)
            {
                DateTime now = DateTime.UtcNow;
                SsdSnapshot s = new SsdSnapshot(); s.Time = DateTime.Now;
                try { s.Drives = ReadDrives(); } catch (Exception ex) { Log.Write("SSD drives: " + ex.Message); }
                s.DrivesFailed = s.Drives.Count == 0;
                foreach (SsdDrive d in s.Drives) { try { AttachHistory(d, now, record); } catch (Exception ex) { Log.Write("SSD history: " + ex.Message); } }
                try { s.Writers = ReadWriters(now); } catch (Exception ex) { Log.Write("SSD writers: " + ex.Message); }
                Evaluate(s, record);
                if (record && !loggedFirst) { loggedFirst = true; LogSummary(s); }
                latest = s;
                return s;
            }
        }

        static void LogSummary(SsdSnapshot s)
        {
            foreach (SsdDrive d in s.Drives)
                Log.Write("SSD: " + d.Model + " (bus " + d.Bus + ") " + d.Letters + (d.Smart ? ", written " + SsdFmt.Bytes(d.WrittenBytes) + ", power-on " + d.PowerOnHours + " h, wear " + d.WearPct + "%" : ", SMART not available"));
            foreach (SsdWriter w in s.Writers) if (w.Nvidia) Log.Write("SSD: " + w.Name + " wrote " + SsdFmt.Bytes(w.Bytes) + " in " + SsdFmt.Span(w.Running));
        }

        // ---------- накопители ----------
        /// <summary>Разбор журнала здоровья NVMe (NVMe spec, SMART / Health Information). o - смещение начала журнала в буфере.</summary>
        public static NvmeHealth ParseNvme(byte[] b, int o)
        {
            if (b == null || o < 0 || b.Length < o + 144) return null;
            NvmeHealth h = new NvmeHealth();
            h.CritWarn = b[o];
            int k = BitConverter.ToUInt16(b, o + 1); h.TempC = k > 273 ? k - 273 : 0;
            h.Spare = b[o + 3]; h.SpareThr = b[o + 4]; h.Used = b[o + 5];
            h.UnitsRead = BitConverter.ToUInt64(b, o + 32);
            h.UnitsWritten = BitConverter.ToUInt64(b, o + 48);
            h.PowerOnHours = BitConverter.ToUInt64(b, o + 128);
            return h;
        }

        /// <summary>Буквы внутренних жёстких дисков (HDD) - для функции «не давать головкам парковаться».</summary>
        public static List<string> HddLetters()
        {
            List<string> r = new List<string>();
            foreach (SsdDrive d in ReadDrives()) if (d.TypeKnown && !d.IsSsd && d.Letters.Length > 0) r.AddRange(d.Letters.Split(' '));
            return r;
        }

        static List<SsdDrive> ReadDrives()
        {
            List<SsdDrive> list = new List<SsdDrive>();
            Dictionary<int, SsdDrive> byNo = new Dictionary<int, SsdDrive>();
            for (int n = 0; n < 16; n++)
            {
                string path = @"\\.\PhysicalDrive" + n;
                IntPtr h = SsdNative.Open(path, SsdNative.GENERIC_READ);
                if (h == SsdNative.Invalid) h = SsdNative.Open(path, 0);
                if (h == SsdNative.Invalid) continue;
                try
                {
                    SsdDrive d = new SsdDrive(); d.Disk = n;
                    SsdNative.Describe(h, d);
                    if (d.Bus == 7 || d.Bus == 14 || d.Bus == 15) continue;   // USB, виртуальные диски
                    bool pen; bool known = SsdNative.SeekPenalty(h, out pen);
                    d.IsSsd = d.Bus == 17 || (known && !pen); d.TypeKnown = d.Bus == 17 || known;
                    d.Capacity = SsdNative.Length(h);
                    if (d.Bus == 17) ReadNvme(h, path, d);
                    d.Key = (d.Model + "|" + (d.Serial.Length > 0 ? d.Serial : "#" + n)).Replace('\r', ' ').Replace('\n', ' ');
                    if (d.Model.Length == 0) d.Model = "Disk " + n;
                    list.Add(d); byNo[n] = d;
                }
                finally { SsdNative.CloseHandle(h); }
            }
            foreach (DriveInfo di in DriveInfo.GetDrives())
            {
                try
                {
                    if (di.DriveType != DriveType.Fixed || !di.IsReady) continue;
                    string letter = di.Name.Substring(0, 2);
                    SsdDrive d; if (!byNo.TryGetValue(SsdNative.VolumeDisk(letter), out d)) continue;
                    d.TotalBytes += di.TotalSize; d.UsedBytes += di.TotalSize - di.TotalFreeSpace;
                    d.Letters += (d.Letters.Length > 0 ? " " : "") + letter;
                }
                catch { }
            }
            return list;
        }

        static void ReadNvme(IntPtr h, string path, SsdDrive d)
        {
            NvmeHealth hl = SsdNative.NvmeHealthInfo(h);
            if (hl == null)
            {
                IntPtr rw = SsdNative.Open(path, SsdNative.GENERIC_READ | SsdNative.GENERIC_WRITE);   // часть драйверов отвечает только на такой хэндл; команд записи мы не шлём
                if (rw != SsdNative.Invalid) { try { hl = SsdNative.NvmeHealthInfo(rw); } finally { SsdNative.CloseHandle(rw); } }
            }
            if (hl == null) return;
            d.Smart = true; d.WearPct = Math.Min(100, (int)hl.Used); d.SparePct = hl.Spare; d.TempC = hl.TempC; d.CritWarn = hl.CritWarn;
            d.WrittenBytes = hl.UnitsWritten * 512000UL; d.PowerOnHours = hl.PowerOnHours;
        }

        // ---------- история записи диска (маленький текстовый файл) ----------
        static readonly Dictionary<string, List<HistPoint>> hist = new Dictionary<string, List<HistPoint>>();
        static readonly Dictionary<string, DateTime> histAppended = new Dictionary<string, DateTime>();
        static bool histLoaded;
        static string HistPath { get { return Path.Combine(Log.Dir, "ssd-history.txt"); } }

        static void LoadHistory()
        {
            if (histLoaded) return;
            histLoaded = true;
            try
            {
                if (!File.Exists(HistPath)) return;
                long cut = DateTime.UtcNow.AddDays(-15).Ticks; int dropped = 0;
                foreach (string line in File.ReadAllLines(HistPath, Encoding.UTF8))
                {
                    string[] p = line.Split('|');
                    long t; ulong b;
                    if (p.Length != 4 || p[0] != "H" || !long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out t) || !ulong.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out b)) { dropped++; continue; }
                    if (t < cut) { dropped++; continue; }
                    List<HistPoint> l; if (!hist.TryGetValue(p[1], out l)) { l = new List<HistPoint>(); hist[p[1]] = l; }
                    l.Add(new HistPoint(t, b));
                }
                if (dropped > 0)   // уборка старых строк - один раз при загрузке
                {
                    StringBuilder sb = new StringBuilder();
                    foreach (KeyValuePair<string, List<HistPoint>> kv in hist) foreach (HistPoint hp in kv.Value) sb.Append("H|" + kv.Key + "|" + hp.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + hp.Bytes.ToString(CultureInfo.InvariantCulture) + Environment.NewLine);
                    File.WriteAllText(HistPath, sb.ToString(), Encoding.UTF8);
                }
            }
            catch (Exception ex) { Log.Write("SSD history load: " + ex.Message); }
        }

        /// <summary>Сколько записано между точкой на краю окна и последней (живой) точкой. false - данных пока мало (меньше 30 минут).</summary>
        public static bool Delta(List<HistPoint> pts, HistPoint live, TimeSpan window, out long bytes, out TimeSpan span)
        {
            bytes = 0; span = TimeSpan.Zero;
            if (pts == null || pts.Count == 0) return false;
            long edge = live.Ticks - window.Ticks;
            HistPoint first = pts[0];
            foreach (HistPoint p in pts) { if (p.Ticks <= edge) first = p; else break; }   // последняя точка не позже края окна
            if (first.Ticks >= live.Ticks) return false;
            span = new TimeSpan(live.Ticks - first.Ticks);
            if (span.TotalMinutes < 30 || live.Bytes < first.Bytes) { span = TimeSpan.Zero; return false; }
            bytes = (long)(live.Bytes - first.Bytes);
            return true;
        }

        static void AttachHistory(SsdDrive d, DateTime now, bool record)
        {
            if (!d.Smart) return;
            LoadHistory();
            lock (histLock)
            {
                string key = d.Key.Replace('|', '/');
                List<HistPoint> l; if (!hist.TryGetValue(key, out l)) { l = new List<HistPoint>(); hist[key] = l; }
                HistPoint live = new HistPoint(now.Ticks, d.WrittenBytes);
                DateTime last;
                if (record && (!histAppended.TryGetValue(key, out last) || (now - last).TotalMinutes >= 55))
                {
                    histAppended[key] = now;
                    if (l.Count == 0 || l[l.Count - 1].Bytes != live.Bytes || (now.Ticks - l[l.Count - 1].Ticks) > TimeSpan.TicksPerHour * 6)
                    {
                        l.Add(live);
                        try { File.AppendAllText(HistPath, "H|" + key + "|" + live.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + live.Bytes.ToString(CultureInfo.InvariantCulture) + Environment.NewLine, Encoding.UTF8); }
                        catch (Exception ex) { Log.Write("SSD history write: " + ex.Message); }
                    }
                }
                long b; TimeSpan sp;
                if (Delta(l, live, TimeSpan.FromHours(24), out b, out sp)) { d.D1 = b; d.D1Span = sp; }
                if (Delta(l, live, TimeSpan.FromDays(7), out b, out sp)) { d.D7 = b; d.D7Span = sp; }
            }
        }

        // ---------- программы, которые пишут ----------
        class Prev { public ulong Bytes; public DateTime Time; public double Now = -1, Span; }
        static Dictionary<string, Prev> prevMap = new Dictionary<string, Prev>();

        public static bool IsNvidia(string name)
        {
            return name.StartsWith("nv", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("nvme", StringComparison.OrdinalIgnoreCase);
        }

        static List<SsdWriter> ReadWriters(DateTime now)
        {
            Dictionary<string, SsdWriter> map = new Dictionary<string, SsdWriter>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, Prev> next = new Dictionary<string, Prev>();
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    int pid = p.Id; if (pid <= 4) continue;
                    IntPtr h = SsdNative.OpenProcess(0x0400, false, pid);          // PROCESS_QUERY_INFORMATION
                    if (h == IntPtr.Zero) h = SsdNative.OpenProcess(0x1000, false, pid);   // PROCESS_QUERY_LIMITED_INFORMATION
                    if (h == IntPtr.Zero) continue;
                    try
                    {
                        SsdNative.IoCounters io; long c, e, k, u;
                        if (!SsdNative.GetProcessIoCounters(h, out io) || !SsdNative.GetProcessTimes(h, out c, out e, out k, out u)) continue;
                        TimeSpan run = now - DateTime.FromFileTimeUtc(c); if (run < TimeSpan.Zero) run = TimeSpan.Zero;
                        string name = p.ProcessName + ".exe";

                        string key = pid + ":" + c; Prev pv;
                        if (prevMap.TryGetValue(key, out pv))
                        {
                            double dt = (now - pv.Time).TotalSeconds;
                            if (dt >= 30 && io.WriteBytes >= pv.Bytes) { pv.Now = (io.WriteBytes - pv.Bytes) / dt * 86400.0; pv.Span = dt; pv.Bytes = io.WriteBytes; pv.Time = now; }
                        }
                        else { pv = new Prev(); pv.Bytes = io.WriteBytes; pv.Time = now; }
                        next[key] = pv;

                        SsdWriter w; if (!map.TryGetValue(name, out w)) { w = new SsdWriter(); w.Name = name; w.Nvidia = IsNvidia(name); map[name] = w; }
                        w.Bytes += io.WriteBytes; if (run > w.Running) w.Running = run;
                        w.PerDay += io.WriteBytes / Math.Max(run.TotalDays, 10.0 / 1440.0);   // меньше 10 минут жизни не считаем: иначе всплеск при запуске даёт огромные «в сутки»
                        if (pv.Now >= 0) { w.NowPerDay = (w.NowPerDay < 0 ? 0 : w.NowPerDay) + pv.Now; w.NowSpan = Math.Max(w.NowSpan, pv.Span); }
                    }
                    finally { SsdNative.CloseHandle(h); }
                }
                catch { }
                finally { p.Dispose(); }
            }
            prevMap = next;

            List<SsdWriter> res = new List<SsdWriter>();
            foreach (SsdWriter w in map.Values) if ((w.Nvidia && w.Bytes >= 1048576UL) || w.Bytes >= 52428800UL) res.Add(w);
            res.Sort(delegate(SsdWriter a, SsdWriter b) { return b.PerDay.CompareTo(a.PerDay); });
            // не больше 10 посторонних программ; программы NVIDIA показываем всегда
            List<SsdWriter> cut = new List<SsdWriter>(); int cnt = 0;
            foreach (SsdWriter w in res) { if (w.Nvidia) cut.Add(w); else if (cnt++ < 10) cut.Add(w); }
            return cut;
        }

        // ---------- тревога ----------
        static void Evaluate(SsdSnapshot s, bool record)
        {
            double thr = cWarn * GiB;
            foreach (SsdWriter w in s.Writers)
            {
                if (!w.Nvidia) continue;
                s.NvidiaPerDay += w.NowPerDay >= 0 ? w.NowPerDay : w.PerDay;
                double eff = w.NowPerDay >= 0 && w.NowSpan >= 300 ? w.NowPerDay : w.PerDay;   // «сейчас» берём, только если оно измерено не меньше чем за 5 минут: короткий всплеск не считается
                if (w.Running.TotalMinutes < 30 || w.Bytes < 2 * GiB || eff < thr) continue;
                w.Hot = true;
                if (!record) continue;
                DateTime last;
                if (alerted.TryGetValue(w.Name, out last) && (DateTime.UtcNow - last).TotalHours < 24) continue;
                alerted[w.Name] = DateTime.UtcNow;
                Log.Write("SSD ALERT: " + w.Name + " wrote " + SsdFmt.Bytes(w.Bytes) + " in " + SsdFmt.Span(w.Running) + " (about " + SsdFmt.Bytes(eff) + " per day, limit " + cWarn + " GB).");
                if (Report != null) Report(Loc.F("ssd.alert", w.Name, SsdFmt.Bytes(w.Bytes), SsdFmt.Span(w.Running), SsdFmt.Bytes(eff)), true);
            }
        }
    }
}
