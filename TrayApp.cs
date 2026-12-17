using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GpuRescue
{
    class HotkeyWindow : NativeWindow
    {
        public event Action<int> Pressed;
        public HotkeyWindow() { CreateHandle(new CreateParams()); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && Pressed != null) Pressed(m.WParam.ToInt32());
            base.WndProc(ref m);
        }
    }

    class TrayApp : ApplicationContext
    {
        const int ID_DRIVER = 1, ID_POWER = 2, ID_FULL = 3;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly HotkeyWindow hw = new HotkeyWindow();
        readonly System.Windows.Forms.Timer enforce = new System.Windows.Forms.Timer();
        readonly SynchronizationContext ui;
        readonly EventWaitHandle showEvt;
        RegisteredWaitHandle rwh;
        AppSettings S;
        SettingsForm form;
        int busy;
        DateTime lastEnforceNote = DateTime.MinValue;
        ToolStripMenuItem miDriver, miPower, miFull, miSettings, miLog, miExit, miGpu;
        readonly System.Windows.Forms.Timer gpuTimer = new System.Windows.Forms.Timer();

        public TrayApp(bool silentStart)
        {
            ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            S = AppSettings.Load(); Loc.Lang = S.Language;
            try { if (S.UltimateGuid.Length > 0) PowerManager.Learned = new Guid(S.UltimateGuid); } catch { }

            tray.Icon = LoadIcon();
            tray.Text = "GPU Rescue";
            tray.ContextMenuStrip = BuildMenu();
            tray.DoubleClick += delegate { ShowSettings(); };
            tray.Visible = true;

            hw.Pressed += OnHotkey;
            string failed = RegisterHotkeys();
            ApplyRuntime();
            GpuMonitor.Start();
            gpuTimer.Interval = 2000; gpuTimer.Tick += delegate { RefreshTray(); }; gpuTimer.Start();

            showEvt = new EventWaitHandle(false, EventResetMode.AutoReset, "Global\\GpuRescue_Show");
            rwh = ThreadPool.RegisterWaitForSingleObject(showEvt, delegate { ui.Post(delegate { ShowSettings(); }, null); }, null, -1, false);

            enforce.Interval = 10000;
            enforce.Tick += delegate { EnforceTick(); };
            enforce.Start();

            // Windows 11 прячет новые значки в «лишних»: просим показывать значок на панели
            System.Windows.Forms.Timer promo = new System.Windows.Forms.Timer(); promo.Interval = 4000;
            promo.Tick += delegate { promo.Stop(); promo.Dispose(); PromoteIcon(); };
            promo.Start();

            if (S.ApplyOnStart) ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        PowerManager.Apply(S);
                        if (S.PlanKind == 1 && PowerManager.FellBack) ui.Post(delegate { Balloon(Loc.T("act.err"), Loc.T("err.ultimate"), ToolTipIcon.Warning); }, null);
                    }
                    catch (Exception ex) { Log.Write("Startup apply: " + ex); }
                });

            string msg = Loc.F("tip.driver", S.HkDriver) + "\n" + Loc.F("tip.power", S.HkPower) + "\n" + Loc.F("tip.full", S.HkFull);
            if (failed.Length > 0) msg += "\n⚠ " + Loc.F("hk.busy", failed);
            if (!silentStart || failed.Length > 0) Balloon(Loc.T("app.started"), msg, failed.Length > 0 ? ToolTipIcon.Warning : ToolTipIcon.Info);
            Log.Write((Environment.Is64BitProcess ? "[x64] " : "[x86] ") + "Started. Hotkeys: " + S.HkDriver + " / " + S.HkPower + " / " + S.HkFull + (failed.Length > 0 ? "; NOT registered: " + failed : ""));
        }

        static Icon LoadIcon()
        {
            try { using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")) return new Icon(st, SystemInformation.SmallIconSize); }
            catch { return SystemIcons.Application; }
        }

        ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            miGpu = new ToolStripMenuItem("") { Enabled = false };
            m.Items.Add(miGpu); m.Items.Add(new ToolStripSeparator());
            m.Opening += delegate { RefreshTray(); };
            miDriver = new ToolStripMenuItem("", null, delegate { DoDriver(); });
            miPower = new ToolStripMenuItem("", null, delegate { DoPower(); });
            miFull = new ToolStripMenuItem("", null, delegate { DoFull(); });
            miFull.Font = new Font(miFull.Font, FontStyle.Bold);
            m.Items.Add(miFull); m.Items.Add(miDriver); m.Items.Add(miPower);
            m.Items.Add(new ToolStripSeparator());
            miSettings = new ToolStripMenuItem("", null, delegate { ShowSettings(); }); m.Items.Add(miSettings);
            miLog = new ToolStripMenuItem("", null, delegate { try { Process.Start("notepad.exe", "\"" + Log.FilePath + "\""); } catch { } }); m.Items.Add(miLog);
            m.Items.Add(new ToolStripSeparator());
            miExit = new ToolStripMenuItem("", null, delegate { ExitApp(); }); m.Items.Add(miExit);
            UpdateMenuHints();
            return m;
        }

        void UpdateMenuHints()
        {
            miFull.Text = Loc.T("menu.full"); miDriver.Text = Loc.T("menu.driver"); miPower.Text = Loc.T(S.PlanKind == 1 ? "menu.power" : "menu.power.hi");
            miSettings.Text = Loc.T("menu.settings"); miLog.Text = Loc.T("menu.log"); miExit.Text = Loc.T("menu.exit");
            miDriver.ShortcutKeyDisplayString = S.HkDriver.ToString();
            miPower.ShortcutKeyDisplayString = S.HkPower.ToString();
            miFull.ShortcutKeyDisplayString = S.HkFull.ToString();
            RefreshTray();
        }

        void RefreshTray()
        {
            string baseTip = Loc.F("tray.tip", S.HkFull);
            GpuStats g = GpuMonitor.Latest;
            bool show = S.ShowGpu;
            miGpu.Visible = show;
            string tip = baseTip;
            if (show)
            {
                miGpu.Text = GpuMonitor.Format(g, false);
                if (g.Ok) tip = GpuMonitor.Format(g, true) + "\n" + baseTip;
            }
            if (tip.Length > 127) tip = tip.Substring(0, 127);
            try { tray.Text = tip; } catch { }
        }

        public string GpuLine { get { return S.ShowGpu ? GpuMonitor.Format(GpuMonitor.Latest, false) : ""; } }

        // ---------- горячие клавиши ----------
        string RegisterHotkeys()
        {
            Native.UnregisterHotKey(hw.Handle, ID_DRIVER); Native.UnregisterHotKey(hw.Handle, ID_POWER); Native.UnregisterHotKey(hw.Handle, ID_FULL);
            List<string> bad = new List<string>();
            Reg(ID_DRIVER, S.HkDriver, bad); Reg(ID_POWER, S.HkPower, bad); Reg(ID_FULL, S.HkFull, bad);
            return string.Join(", ", bad.ToArray());
        }
        void Reg(int id, HotKeyDef h, List<string> bad)
        {
            if (!Native.RegisterHotKey(hw.Handle, id, h.Mods | Native.MOD_NOREPEAT, (uint)h.Key)) bad.Add(h.ToString());
        }
        void OnHotkey(int id)
        {
            if (id == ID_DRIVER) DoDriver(); else if (id == ID_POWER) DoPower(); else if (id == ID_FULL) DoFull();
        }

        // ---------- действия ----------
        public void DoDriver() { Run("act.driver", delegate(AppSettings s) { DriverWork(s); }); }
        public void DoPower() { Run("act.power", delegate(AppSettings s) { PowerWork(s); }); }
        public void DoFull() { Run("act.full", delegate(AppSettings s) { PowerWork(s); DriverWork(s); }); }

        static void PowerWork(AppSettings s)
        {
            if (!PowerManager.Apply(s)) throw new Exception(Loc.T("err.plan"));
            if (s.PlanKind == 1 && PowerManager.FellBack) throw new Exception(Loc.T("err.ultimate"));
        }

        static void DriverWork(AppSettings s)
        {
            GpuMonitor.Paused = true;
            try { DriverWorkCore(s); }
            finally { GpuMonitor.Paused = false; }
        }

        static void DriverWorkCore(AppSettings s)
        {
            List<string> apps = s.RestartNvidiaApp ? NvidiaApp.StopAll() : new List<string>();
            string detail; bool ok = GpuDriver.Restart(out detail);
            Log.Write("Driver restart: " + (ok ? "OK" : "FAILED") + " | " + detail.Replace("\r\n", " ; "));
            if (s.DeepRestart) NvidiaApp.RestartServices();
            Thread.Sleep(3000);
            if (apps.Count > 0) NvidiaApp.Launch(apps);
            if (!ok) throw new Exception(Loc.F("err.driver", detail));
        }

        static string LogName(string k) { return k == "act.driver" ? "Driver restart" : k == "act.power" ? "Power mode" : "Full fix"; }

        delegate void Work(AppSettings s);
        void Run(string titleKey, Work work)
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) { Log.Write("Skipped " + LogName(titleKey) + ": another operation is already running."); return; }
            AppSettings snap = S.Clone();
            Thread t = new Thread(delegate()
            {
                try
                {
                    if (snap.Sound) Sound.Start();
                    work(snap);
                    if (snap.Sound) Sound.Ok();
                    Log.Write(LogName(titleKey) + ": done");
                    if (snap.Notify) ui.Post(delegate { Balloon("GPU Rescue", Loc.F("act.done", Loc.T(titleKey)), ToolTipIcon.Info); }, null);
                }
                catch (Exception ex)
                {
                    Log.Write(LogName(titleKey) + ": ERROR " + ex.Message);
                    if (snap.Sound) Sound.Fail();
                    ui.Post(delegate { Balloon(Loc.T("act.err"), ex.Message, ToolTipIcon.Error); }, null);
                }
                finally { Interlocked.Exchange(ref busy, 0); }
            });
            t.IsBackground = true; t.Start();
        }

        void Balloon(string title, string text, ToolTipIcon icon)
        {
            try { tray.BalloonTipTitle = title; tray.BalloonTipText = text; tray.BalloonTipIcon = icon; tray.ShowBalloonTip(4000); } catch { }
        }

        // ---------- контроль плана питания ----------
        void EnforceTick()
        {
            if (!S.EnforcePlan || busy != 0) return;
            try
            {
                if (PowerManager.GetActive() == PowerManager.Target(S)) return;
            }
            catch { return; }
            AppSettings snap = S.Clone();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Log.Write("Power plan was switched by the system - restoring the selected plan.");
                    PowerManager.EnsureActive(snap);
                    if (snap.Notify && (DateTime.Now - lastEnforceNote).TotalMinutes > 5)
                    {
                        lastEnforceNote = DateTime.Now;
                        ui.Post(delegate { Balloon("GPU Rescue", Loc.T("enforce.note"), ToolTipIcon.Info); }, null);
                    }
                }
                catch (Exception ex) { Log.Write("Enforce: " + ex.Message); }
            });
        }

        void ApplyRuntime()
        {
            GpuMonitor.Enabled = S.ShowGpu;
            Native.SetThreadExecutionState(Native.ES_CONTINUOUS | (S.KeepAwake ? (Native.ES_SYSTEM_REQUIRED | Native.ES_DISPLAY_REQUIRED) : 0));
            UpdateMenuHints();
        }

        public string ApplySettings(AppSettings ns)
        {
            bool planChanged = S.PlanKind != ns.PlanKind;
            S = ns; S.Save(); Loc.Lang = S.Language;
            if (planChanged)
            {
                PowerManager.ResetEffective();
                AppSettings snap = S.Clone();
                ThreadPool.QueueUserWorkItem(delegate { try { PowerManager.Apply(snap); } catch (Exception ex) { Log.Write("Plan change: " + ex.Message); } });
            }
            string failed = RegisterHotkeys();
            ApplyRuntime();
            return failed;
        }

        // ---------- окно / значок ----------
        public void ReopenSettings() { ui.Post(delegate { ShowSettings(); }, null); }

        public void ShowSettings()
        {
            if (form == null || form.IsDisposed) form = new SettingsForm(this, S.Clone());
            form.Show(); if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
        }

        void PromoteIcon()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings", true))
                {
                    if (k == null) return;
                    foreach (string n in k.GetSubKeyNames())
                        using (RegistryKey sub = k.OpenSubKey(n, true))
                        {
                            string p = sub == null ? null : sub.GetValue("ExecutablePath") as string;
                            if (p != null && p.EndsWith("GpuRescue.exe", StringComparison.OrdinalIgnoreCase)) sub.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                        }
                }
            }
            catch (Exception ex) { Log.Write("PromoteIcon: " + ex.Message); }
        }

        void ExitApp()
        {
            Native.SetThreadExecutionState(Native.ES_CONTINUOUS);
            enforce.Stop(); gpuTimer.Stop(); GpuMonitor.Stop();
            Native.UnregisterHotKey(hw.Handle, ID_DRIVER); Native.UnregisterHotKey(hw.Handle, ID_POWER); Native.UnregisterHotKey(hw.Handle, ID_FULL);
            if (rwh != null) rwh.Unregister(null);
            tray.Visible = false; tray.Dispose();
            if (form != null && !form.IsDisposed) form.Close();
            ExitThread();
        }
    }
}
