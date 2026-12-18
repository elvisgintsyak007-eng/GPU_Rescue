using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace GpuRescue
{
    /// <summary>Программа, которая держит постоянную связь с видеодрайвером (3ds Max, Blender, Photoshop...).</summary>
    public class GuardedProgram
    {
        public bool Enabled = true;     // участвует в «защите»
        public bool SaveCopy = true;    // перед закрытием сохранить копию документа с префиксом
        public HotKeyDef SaveKeys = new HotKeyDef(HotKeyDef.CTRL | HotKeyDef.SHIFT, Keys.S);   // «Сохранить как» в этой программе
        public string Exe = "";

        public string Name
        {
            get { try { return Path.GetFileNameWithoutExtension(Exe); } catch { return Exe; } }
        }

        public GuardedProgram Clone()
        {
            GuardedProgram g = (GuardedProgram)MemberwiseClone();
            g.SaveKeys = new HotKeyDef(SaveKeys.Mods, SaveKeys.Key);
            return g;
        }

        /// <summary>Строка для реестра: включено \t копия \t клавиши \t путь.</summary>
        public string Serialize()
        {
            return (Enabled ? "1" : "0") + "\t" + (SaveCopy ? "1" : "0") + "\t" + SaveKeys + "\t" + Exe;
        }

        public static GuardedProgram Parse(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            string[] p = line.Split(new char[] { '\t' }, 4);
            if (p.Length < 4 || p[3].Trim().Length == 0) return null;
            GuardedProgram g = new GuardedProgram();
            g.Enabled = p[0] != "0"; g.SaveCopy = p[1] != "0";
            HotKeyDef h = HotKeyDef.Parse(p[2]); if (h != null) g.SaveKeys = h;
            g.Exe = p[3].Trim();
            return g;
        }
    }

    /// <summary>
    /// Перед перезапуском / откатом драйвера: для каждой запущенной программы из списка
    /// 1) сохраняет копию открытого документа с префиксом "_" (через окно «Сохранить как» программы, в ту же папку),
    /// 2) принудительно закрывает программу - после сброса драйвера она всё равно зависла бы.
    /// </summary>
    static class ProgramGuard
    {
        /// <summary>Сообщение для пользователя (текст, это предупреждение?). Назначается из TrayApp.</summary>
        public static Action<string, bool> Report;

        enum Res { NoWindow, Hung, Saved, SavedUnverified, Failed }

        // ---------------------------------------------------------------- публичный вход

        /// <summary>Обрабатывает все включённые программы из списка. Вызывается из рабочего потока.</summary>
        public static void CloseAll(AppSettings s)
        {
            if (s == null || !s.GuardEnabled || s.Programs == null || s.Programs.Count == 0) return;
            List<string> lines = new List<string>(); bool warn = false;
            foreach (GuardedProgram g in s.Programs)
            {
                if (!g.Enabled || string.IsNullOrEmpty(g.Exe)) continue;
                try { Handle(g, s, lines, ref warn); }
                catch (Exception ex) { Log.Write("Guard " + g.Name + ": " + ex); }
            }
            Send(lines, warn, s);
        }

        /// <summary>Кнопка «Проверить»: то же самое, но для одной программы (даже если она выключена в списке).</summary>
        public static void CloseOne(GuardedProgram g, AppSettings s)
        {
            List<string> lines = new List<string>(); bool warn = false;
            try { Handle(g, s, lines, ref warn); }
            catch (Exception ex) { Log.Write("Guard " + g.Name + ": " + ex); }
            if (lines.Count == 0) lines.Add(Loc.F("g.notrun", g.Name));
            Send(lines, warn, s);
        }

        static void Send(List<string> lines, bool warn, AppSettings s)
        {
            if (lines.Count == 0 || Report == null) return;
            if (!warn && !s.Notify) return;
            string t = string.Join("\n", lines.ToArray());
            if (t.Length > 240) t = t.Substring(0, 237) + "...";
            try { Report(t, warn); } catch { }
        }

        // ---------------------------------------------------------------- одна программа

        static void Handle(GuardedProgram g, AppSettings s, List<string> lines, ref bool warn)
        {
            List<Process> procs = Find(g.Exe);
            if (procs.Count == 0) return;
            Log.Write("Guard: " + g.Name + " is running (" + procs.Count + " process(es)).");

            bool mayClose = true;
            string shown = g.Name;
            if (g.SaveCopy)
            {
                // сохраняем копию из процесса, у которого есть окно (если их несколько - из каждого)
                foreach (Process p in procs)
                {
                    string info;
                    Res r = SaveCopyOf(p, g, s, out info);
                    switch (r)
                    {
                        case Res.Saved:
                            Log.Write("Guard: copy saved: " + info);
                            lines.Add(Loc.F("g.saved", info));
                            break;
                        case Res.SavedUnverified:
                            Log.Write("Guard: copy saved (folder not detected): " + info);
                            lines.Add(Loc.F("g.savedunk", info));
                            break;
                        case Res.Hung:
                            Log.Write("Guard: " + g.Name + " (PID " + p.Id + ") is not responding - no copy possible.");
                            lines.Add(Loc.F("g.hung", shown)); warn = true;
                            break;
                        case Res.Failed:
                            Log.Write("Guard: copy of " + g.Name + " FAILED: " + info);
                            warn = true;
                            if (s.GuardForce) lines.Add(Loc.F("g.failkilled", shown, info));
                            else { lines.Add(Loc.F("g.fail", shown, info)); mayClose = false; }
                            break;
                        default: break;   // NoWindow - документа нет, сохранять нечего
                    }
                }
            }

            if (!mayClose) { Log.Write("Guard: " + g.Name + " left open (copy failed, force-close-anyway is off)."); return; }
            int n = Kill(g.Exe);
            if (n > 0) { Log.Write("Guard: " + g.Name + " closed (" + n + " process(es))."); if (!g.SaveCopy) lines.Add(Loc.F("g.closed", shown)); }
        }

        // ---------------------------------------------------------------- принудительное закрытие

        static int Kill(string exe)
        {
            int count = 0;
            foreach (Process p in Find(exe))
            {
                try { if (!p.HasExited) { p.Kill(); count++; } } catch (Exception ex) { Log.Write("Guard kill " + p.Id + ": " + ex.Message); }
                try { p.WaitForExit(3000); } catch { }
                p.Dispose();
            }
            // что осталось (в том числе дочерние процессы) - добиваем через taskkill вместе с деревом
            foreach (Process p in Find(exe))
            {
                try { if (!p.HasExited) { string o; Proc.Run("taskkill", "/F /T /PID " + p.Id, out o, 8000); Log.Write("Guard taskkill " + p.Id + ": " + o.Trim().Replace("\r\n", " ; ")); } } catch { }
                p.Dispose();
            }
            return count;
        }

        static List<Process> Find(string exe)
        {
            List<Process> r = new List<Process>();
            string name; try { name = Path.GetFileNameWithoutExtension(exe); } catch { return r; }
            int me = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName(name))
            {
                bool take = false;
                try
                {
                    if (p.Id != me)
                    {
                        string f = ImagePath(p.Id);
                        take = f == null || string.Equals(f, exe, StringComparison.OrdinalIgnoreCase);   // путь не прочитался - считаем совпадением по имени
                    }
                }
                catch { }
                if (take) r.Add(p); else p.Dispose();
            }
            return r;
        }

        public static string ImagePath(int pid)
        {
            IntPtr h = W.OpenProcess(0x1000, false, pid);   // PROCESS_QUERY_LIMITED_INFORMATION
            if (h == IntPtr.Zero) return null;
            try
            {
                StringBuilder sb = new StringBuilder(1024); int n = sb.Capacity;
                return W.QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString() : null;
            }
            finally { W.CloseHandle(h); }
        }

        // ---------------------------------------------------------------- сохранение копии

        static Res SaveCopyOf(Process p, GuardedProgram g, AppSettings s, out string info)
        {
            info = "";
            IntPtr main = MainWindow(p);
            if (main == IntPtr.Zero) return Res.NoWindow;
            if (!Responsive(main)) return Res.Hung;

            uint pid = (uint)p.Id;
            string prefix = SafePrefix(s.CopyPrefix);
            int waitMs = Math.Max(5, Math.Min(600, s.SaveWait)) * 1000;
            DateTime t0 = DateTime.Now;

            if (!Foreground(main, pid)) { info = "could not bring the window to the foreground"; return Res.Failed; }
            WaitModifiersReleased();   // пользователь ещё может держать Ctrl+Alt от хоткея GPU Rescue

            HashSet<IntPtr> before = new HashSet<IntPtr>(Dialogs(pid));
            SendChord(g.SaveKeys);
            Log.Write("Guard: sent " + g.SaveKeys + " to " + g.Name + " (window: " + Title(main) + ")");

            // 1. ждём окно «Сохранить как»
            IntPtr dlg = IntPtr.Zero, edit = IntPtr.Zero;
            DateTime end = DateTime.Now.AddMilliseconds(8000);
            while (DateTime.Now < end)
            {
                Thread.Sleep(150);
                foreach (IntPtr d in Dialogs(pid))
                {
                    if (before.Contains(d)) continue;
                    IntPtr e = FileNameEdit(d);
                    if (e != IntPtr.Zero) { dlg = d; edit = e; break; }
                }
                if (dlg != IntPtr.Zero) break;
            }
            if (dlg == IntPtr.Zero)
            {
                info = "the Save As window did not appear (check the Save As hotkey for this program)";
                CloseStrayDialogs(pid, before);
                return Res.Failed;
            }
            Thread.Sleep(250);   // дать окну дорисоваться и подставить имя

            // 2. имя и папка
            string orig = (GetText(edit) ?? "").Trim();
            string folder = DialogFolder(dlg);
            string name;
            try { name = Path.GetFileName(orig); } catch { name = orig; }
            if (name == null || name.Trim().Length == 0) name = "Untitled_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string newName = prefix + name;
            Log.Write("Guard: Save As window: name='" + orig + "', folder='" + (folder ?? "?") + "' -> '" + newName + "'");

            if (!SetText(edit, newName)) { W.PostMessage(dlg, 0x0010, IntPtr.Zero, IntPtr.Zero); info = "could not type the name into the Save As window"; return Res.Failed; }
            IntPtr ok = W.GetDlgItem(dlg, 1);   // IDOK = «Сохранить»
            if (ok == IntPtr.Zero) { W.PostMessage(dlg, 0x0010, IntPtr.Zero, IntPtr.Zero); info = "the Save button was not found"; return Res.Failed; }
            W.PostMessage(ok, 0xF5, IntPtr.Zero, IntPtr.Zero);   // BM_CLICK

            // 3. ждём завершения: подтверждение замены файла -> «Да», окно закрылось, файл появился и перестал расти
            HashSet<IntPtr> answered = new HashSet<IntPtr>();
            end = DateTime.Now.AddMilliseconds(waitMs);
            long lastSize = -1; int stable = 0, calm = 0; string found = null;
            while (DateTime.Now < end)
            {
                Thread.Sleep(250);
                foreach (IntPtr d in Dialogs(pid))
                {
                    if (d == dlg || answered.Contains(d)) continue;
                    IntPtr yes = W.GetDlgItem(d, 6);   // IDYES - «Файл уже существует. Заменить?»
                    if (yes != IntPtr.Zero && W.IsWindowVisible(yes)) { W.PostMessage(yes, 0xF5, IntPtr.Zero, IntPtr.Zero); answered.Add(d); Log.Write("Guard: confirmed the overwrite prompt."); }
                }
                if (W.IsWindow(dlg)) continue;   // окно ещё открыто (идёт подтверждение)

                if (folder != null)
                {
                    found = FindCopy(folder, newName, t0);
                    if (found == null) continue;
                    long sz; try { sz = new FileInfo(found).Length; } catch { continue; }
                    if (sz == lastSize) stable++; else { stable = 0; lastSize = sz; }
                    if (stable >= 2 && Responsive(main)) { info = found; return Res.Saved; }
                }
                else
                {
                    // папка неизвестна: считаем сохранение успешным, когда окно закрыто и программа снова отзывается
                    if (Responsive(main)) calm++; else calm = 0;
                    if (calm >= 6) { info = prefix + name; return Res.SavedUnverified; }
                }
            }
            if (W.IsWindow(dlg)) W.PostMessage(dlg, 0x0010, IntPtr.Zero, IntPtr.Zero);   // WM_CLOSE: не оставляем окно висеть
            info = folder != null ? "timed out waiting for " + Path.Combine(folder, newName) : "timed out";
            return Res.Failed;
        }

        static string SafePrefix(string p)
        {
            if (string.IsNullOrEmpty(p)) return "_";
            StringBuilder sb = new StringBuilder();
            char[] bad = Path.GetInvalidFileNameChars();
            foreach (char c in p) if (Array.IndexOf(bad, c) < 0) sb.Append(c);
            return sb.Length == 0 ? "_" : sb.ToString();
        }

        /// <summary>Ищет сохранённую копию: точное имя либо имя + расширение (если в окне имя было без расширения), изменённую после начала.</summary>
        static string FindCopy(string folder, string newName, DateTime since)
        {
            try
            {
                string exact = Path.Combine(folder, newName);
                if (File.Exists(exact) && File.GetLastWriteTime(exact) >= since.AddSeconds(-2)) return exact;
                if (Path.GetExtension(newName).Length == 0)
                    foreach (string f in Directory.GetFiles(folder, newName + ".*"))
                        if (File.GetLastWriteTime(f) >= since.AddSeconds(-2)) return f;
            }
            catch { }
            return null;
        }

        // ---------------------------------------------------------------- окна

        static IntPtr MainWindow(Process p)
        {
            try { p.Refresh(); IntPtr h = p.MainWindowHandle; if (h != IntPtr.Zero && W.IsWindowVisible(h)) return h; } catch { }
            IntPtr best = IntPtr.Zero; uint pid = (uint)p.Id;
            W.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint wp; W.GetWindowThreadProcessId(h, out wp);
                if (wp == pid && W.IsWindowVisible(h) && W.GetWindow(h, 4) == IntPtr.Zero && Title(h).Length > 0) { best = h; return false; }   // GW_OWNER = 4
                return true;
            }, IntPtr.Zero);
            return best;
        }

        static bool Responsive(IntPtr h)
        {
            IntPtr res;
            return W.SendMessageTimeout(h, 0, IntPtr.Zero, IntPtr.Zero, 0x2 /*SMTO_ABORTIFHUNG*/, 1500, out res) != IntPtr.Zero;
        }

        static string Title(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(512); W.GetWindowText(h, sb, sb.Capacity); return sb.ToString();
        }

        static string ClassOf(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(256); W.GetClassName(h, sb, sb.Capacity); return sb.ToString();
        }

        /// <summary>Видимые диалоги (#32770) процесса.</summary>
        static List<IntPtr> Dialogs(uint pid)
        {
            List<IntPtr> r = new List<IntPtr>();
            W.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint wp; W.GetWindowThreadProcessId(h, out wp);
                if (wp == pid && W.IsWindowVisible(h) && ClassOf(h) == "#32770") r.Add(h);
                return true;
            }, IntPtr.Zero);
            return r;
        }

        /// <summary>Поле «Имя файла» в стандартном окне сохранения (Vista+ и старом стиле). IntPtr.Zero - это не окно сохранения.</summary>
        static IntPtr FileNameEdit(IntPtr dlg)
        {
            IntPtr cbx = W.FindWindowEx(dlg, IntPtr.Zero, "ComboBoxEx32", null);
            if (cbx != IntPtr.Zero)
            {
                IntPtr cb = W.FindWindowEx(cbx, IntPtr.Zero, "ComboBox", null);
                IntPtr e = cb != IntPtr.Zero ? W.FindWindowEx(cb, IntPtr.Zero, "Edit", null) : IntPtr.Zero;
                if (e != IntPtr.Zero) return e;
            }
            IntPtr old = W.GetDlgItem(dlg, 0x480);   // edt1 в окнах старого стиля
            if (old != IntPtr.Zero && ClassOf(old) == "Edit") return old;
            return IntPtr.Zero;
        }

        /// <summary>Текущая папка окна (из адресной строки: «Address: C:\Dir»). null - не удалось определить.</summary>
        static string DialogFolder(IntPtr dlg)
        {
            string found = null;
            W.EnumChildWindows(dlg, delegate(IntPtr h, IntPtr l)
            {
                if (ClassOf(h) != "ToolbarWindow32") return true;
                string t = Title(h);
                int i = t.IndexOf(": ", StringComparison.Ordinal);
                if (i > 0)
                {
                    string d = t.Substring(i + 2).Trim();
                    try { if (d.Length > 2 && Path.IsPathRooted(d) && Directory.Exists(d)) { found = d; return false; } } catch { }
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        static string GetText(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(2048); IntPtr res;
            if (W.SendMessageTimeoutSb(h, 0x000D, new IntPtr(sb.Capacity), sb, 0x2, 2000, out res) == IntPtr.Zero) return null;   // WM_GETTEXT
            return sb.ToString();
        }

        static bool SetText(IntPtr h, string t)
        {
            IntPtr res;
            return W.SendMessageTimeoutStr(h, 0x000C, IntPtr.Zero, t, 0x2, 2000, out res) != IntPtr.Zero;   // WM_SETTEXT
        }

        /// <summary>Закрывает незнакомые новые диалоги, оставшиеся после неудачной попытки (чтобы окно «Сохранить как» не висело).</summary>
        static void CloseStrayDialogs(uint pid, HashSet<IntPtr> before)
        {
            foreach (IntPtr d in Dialogs(pid)) if (!before.Contains(d) && FileNameEdit(d) != IntPtr.Zero) W.PostMessage(d, 0x0010, IntPtr.Zero, IntPtr.Zero);
        }

        // ---------------------------------------------------------------- ввод

        static bool Foreground(IntPtr h, uint pid)
        {
            if (W.IsIconic(h)) W.ShowWindow(h, 9);   // SW_RESTORE
            for (int i = 0; i < 6; i++)
            {
                if (FgPid() == pid) return true;
                IntPtr fg = W.GetForegroundWindow(); uint dummy;
                uint fgThread = fg != IntPtr.Zero ? W.GetWindowThreadProcessId(fg, out dummy) : 0;
                uint me = W.GetCurrentThreadId();
                if (fgThread != 0 && fgThread != me) W.AttachThreadInput(me, fgThread, true);
                W.BringWindowToTop(h); W.SetForegroundWindow(h);
                if (fgThread != 0 && fgThread != me) W.AttachThreadInput(me, fgThread, false);
                Thread.Sleep(200);
            }
            return FgPid() == pid;
        }

        static uint FgPid()
        {
            IntPtr fg = W.GetForegroundWindow(); if (fg == IntPtr.Zero) return 0;
            uint p; W.GetWindowThreadProcessId(fg, out p); return p;
        }

        static void WaitModifiersReleased()
        {
            int[] vk = { 0x11, 0x12, 0x10, 0x5B, 0x5C };
            DateTime end = DateTime.Now.AddMilliseconds(3000);
            while (DateTime.Now < end)
            {
                bool down = false;
                foreach (int k in vk) if ((W.GetAsyncKeyState(k) & 0x8000) != 0) down = true;
                if (!down) break;
                Thread.Sleep(50);
            }
            Thread.Sleep(100);
        }

        static void SendChord(HotKeyDef h)
        {
            List<ushort> mods = new List<ushort>();
            if ((h.Mods & HotKeyDef.CTRL) != 0) mods.Add(0x11);
            if ((h.Mods & HotKeyDef.ALT) != 0) mods.Add(0x12);
            if ((h.Mods & HotKeyDef.SHIFT) != 0) mods.Add(0x10);
            ushort key = (ushort)(int)h.Key;
            List<Native.INPUT> seq = new List<Native.INPUT>();
            foreach (ushort m in mods) seq.Add(Ki(m, false));
            seq.Add(Ki(key, false)); seq.Add(Ki(key, true));
            for (int i = mods.Count - 1; i >= 0; i--) seq.Add(Ki(mods[i], true));
            W.SendInput((uint)seq.Count, seq.ToArray(), Marshal.SizeOf(typeof(Native.INPUT)));
        }

        static Native.INPUT Ki(ushort vk, bool up)
        {
            Native.INPUT i = new Native.INPUT(); i.type = 1;
            i.u.ki.wVk = vk; i.u.ki.wScan = (ushort)W.MapVirtualKey(vk, 0);
            i.u.ki.dwFlags = up ? 2u : 0u;
            if (vk == 0x2E || vk == 0x2D || (vk >= 0x21 && vk <= 0x28)) i.u.ki.dwFlags |= 1u;   // KEYEVENTF_EXTENDEDKEY для Del/Ins/стрелок/PgUp...
            return i;
        }

        // ---------------------------------------------------------------- Win32

        static class W
        {
            public delegate bool EnumProc(IntPtr h, IntPtr l);
            [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
            [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc p, IntPtr l);
            [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
            [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
            [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
            [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
            [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
            [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
            [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
            [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
            [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
            [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
            [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
            [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr dlg, int id);
            [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
            [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
            [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, Native.INPUT[] inputs, int size);
            [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
            [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
            [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeoutStr(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint timeout, out IntPtr result);
            [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeoutSb(IntPtr h, uint msg, IntPtr w, StringBuilder l, uint flags, uint timeout, out IntPtr result);
            [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);
            [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        }
    }
}
