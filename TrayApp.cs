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
        const int ID_DRIVER = 1, ID_POWER = 2, ID_FULL = 3, ID_ROLLBACK = 4;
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
        ToolStripMenuItem miDriver, miPower, miFull, miSettings, miLog, miExit, miGpu, miRollback;
        DateTime rbArmed = DateTime.MinValue;
        string lastDriverVer = "";
        readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer gpuTimer = new System.Windows.Forms.Timer();

        public TrayApp(bool silentStart)
        {
            ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            S = AppSettings.Load(); Loc.Lang = S.Language;
            try { if (S.UltimateGuid.Length > 0) PowerManager.Learned = new Guid(S.UltimateGuid); } catch { }

            ProgramGuard.Report = delegate(string text, bool warn) { ui.Post(delegate { Balloon("GPU Rescue", text, warn ? ToolTipIcon.Warning : ToolTipIcon.Info); }, null); };
            SsdMonitor.Report = delegate(string text, bool warn) { ui.Post(delegate { if (warn && S.Sound) Sound.Fail(); Balloon("GPU Rescue", text, warn ? ToolTipIcon.Warning : ToolTipIcon.Info); }, null); };
            tray.Icon = LoadIcon();
            tray.Text = "GPU Rescue";
            tray.ContextMenuStrip = BuildMenu();
            tray.DoubleClick += delegate { ShowSettings(); };
            tray.Visible = true;

            Watchdog.Start();
            hw.Pressed += OnHotkey;
            string failed = RegisterHotkeys();
            ApplyRuntime();
            GpuMonitor.Start();
            gpuTimer.Interval = 2000; gpuTimer.Tick += delegate { RefreshTray(); }; gpuTimer.Start();

            showEvt = new EventWaitHandle(false, EventResetMode.AutoReset, "Global\\GpuRescue_Show");
            rwh = ThreadPool.RegisterWaitForSingleObject(showEvt, delegate { ui.Post(delegate { ShowSettings(); }, null); }, null, -1, false);

            if (S.BlockWu) ThreadPool.QueueUserWorkItem(delegate { WuBlock.Set(true); });
            ThreadPool.QueueUserWorkItem(delegate { AutoStart.EnsureResume(); });
            lastDriverVer = DriverRescue.CurrentVersion();
            SsdMonitor.Configure(S); HddKeep.Configure(S); SsdMonitor.OnDriverVersion(lastDriverVer);   // v1.2.0: наблюдение за записью на SSD
            if (DriverRescue.IsPending()) Run("act.rollback", delegate(AppSettings sn) { ResumeWork(sn); });   // незавершённый откат - довести до конца
            watch.Interval = 30000; watch.Tick += delegate { WatchTick(); }; watch.Start();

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

            string msg = Loc.F("tip.driver", S.HkDriver) + "\n" + Loc.F("tip.power", S.HkPower) + "\n" + Loc.F("tip.full", S.HkFull) + "\n" + Loc.F("tip.rollback", S.HkRollback);
            if (failed.Length > 0) msg += "\n⚠ " + Loc.F("hk.busy", failed);
            if (!silentStart) ui.Post(delegate { ShowSettings(); }, null);   // запуск вручную - сразу открыть окно настроек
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
            miRollback = new ToolStripMenuItem("", null, delegate { MenuRollback(); });
            m.Items.Add(miFull); m.Items.Add(miDriver); m.Items.Add(miPower); m.Items.Add(miRollback);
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
            miRollback.Text = Loc.T("menu.rollback"); miRollback.ShortcutKeyDisplayString = S.HkRollback.ToString();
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
            Native.UnregisterHotKey(hw.Handle, ID_DRIVER); Native.UnregisterHotKey(hw.Handle, ID_POWER); Native.UnregisterHotKey(hw.Handle, ID_FULL); Native.UnregisterHotKey(hw.Handle, ID_ROLLBACK);
            List<string> bad = new List<string>();
            Reg(ID_DRIVER, S.HkDriver, bad); Reg(ID_POWER, S.HkPower, bad); Reg(ID_FULL, S.HkFull, bad); Reg(ID_ROLLBACK, S.HkRollback, bad);
            return string.Join(", ", bad.ToArray());
        }
        void Reg(int id, HotKeyDef h, List<string> bad)
        {
            if (!Native.RegisterHotKey(hw.Handle, id, h.Mods | Native.MOD_NOREPEAT, (uint)h.Key)) bad.Add(h.ToString());
        }
        void OnHotkey(int id)
        {
            if (id == ID_DRIVER) DoDriver(); else if (id == ID_POWER) DoPower(); else if (id == ID_FULL) DoFull(); else if (id == ID_ROLLBACK) OnRollbackHotkey();
        }

        // ---------- действия ----------
        public void DoDriver() { Run("act.driver", delegate(AppSettings s) { DriverWork(s); }); }
        public void DoPower() { Run("act.power", delegate(AppSettings s) { PowerWork(s); }); }
        public void DoFull() { Run("act.full", delegate(AppSettings s) { PowerWork(s); DriverWork(s); }); }

        // ---------- откат на стабильный драйвер ----------
        void OnRollbackHotkey()
        {
            string why;
            if (!DriverRescue.ValidSource(S.StablePath, out why))
            {
                if (S.Sound) Sound.Fail();
                Balloon(Loc.T("act.err"), Loc.T("rb.nopath") + "\n" + why, ToolTipIcon.Error);
                ShowSettings(); return;
            }
            if (S.ConfirmDouble)
            {
                if ((DateTime.Now - rbArmed).TotalSeconds > 6)
                {
                    rbArmed = DateTime.Now;
                    if (S.Sound) Sound.Start();
                    Balloon("GPU Rescue", Loc.F("rb.arm", S.HkRollback), ToolTipIcon.Warning);
                    return;
                }
                rbArmed = DateTime.MinValue;
            }
            DoRollback();
        }

        void MenuRollback()
        {
            string why;
            if (!DriverRescue.ValidSource(S.StablePath, out why)) { MessageBox.Show(Loc.T("rb.nopath") + "\n" + why, "GPU Rescue", MessageBoxButtons.OK, MessageBoxIcon.Warning); ShowSettings(); return; }
            if (MessageBox.Show(Loc.T("rb.confirm"), "GPU Rescue", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes) DoRollback();
        }

        /// <summary>Кнопка «Проверить на выбранной»: сохранить копию и закрыть одну программу.</summary>
        public void DoGuardTest(GuardedProgram g, AppSettings st) { Run("act.guard", delegate(AppSettings sn) { ProgramGuard.CloseOne(g, st); }); }

        public void DoRollback() { Run("act.rollback", delegate(AppSettings s) { RollbackWork(s); }); }

        /// <summary>Очистка файлов журнала NVIDIA (вкладка SSD): идёт через общую очередь действий, поэтому не пересекается с перезапуском драйвера и откатом.</summary>
        public void DoSsdClean(bool caches, bool stopService) { Run("act.clean", delegate(AppSettings s) { CleanWork(caches, stopService); }); }

        void CleanWork(bool caches, bool stopService)
        {
            GpuMonitor.Suspend();
            try
            {
                CleanResult r = SsdCleaner.Clean(caches, stopService);
                string msg = r.Deleted == 0 && r.Skipped == 0 ? Loc.T("cl.none") : Loc.F("cl.done", r.Deleted, SsdFmt.Bytes(r.Freed)) + (r.Skipped > 0 ? " " + Loc.F("cl.skipped", r.Skipped) : "");
                ui.Post(delegate { Balloon("GPU Rescue", msg, r.Skipped > 0 ? ToolTipIcon.Warning : ToolTipIcon.Info); }, null);
                if (r.RestartFailed) throw new Exception(Loc.T("cl.norestart"));
            }
            finally { GpuMonitor.Resume(4000); }
        }

        void RollbackWork(AppSettings s)
        {
            GpuMonitor.Suspend();
            try
            {
                ProgramGuard.CloseAll(s);   // программы с доступом к видеодрайверу: сохранить копию и закрыть
                string ver = DriverRescue.Rollback(s);
                if (ver.Length == 0) { ui.Post(delegate { Balloon("GPU Rescue", Loc.T("rb.deferred"), ToolTipIcon.Info); }, null); return; }
                lastDriverVer = ver;
                int gk = DriverName.GuessKind(s.StablePath);
                ui.Post(delegate
                {
                    S.KnownGood = ver; S.KnownGoodKind = gk; S.DriverKind = gk; S.DriverKindVer = ver; AppSettings.SaveKnownGood(ver); AppSettings.SaveKinds(gk, ver, gk);
                    Balloon("GPU Rescue", Loc.F(s.RebootAfter ? "rb.okreboot" : "rb.ok", DriverName.Describe(ver, gk)), ToolTipIcon.Info);
                }, null);
            }
            finally { GpuMonitor.Resume(4000); }
        }

        void ResumeWork(AppSettings s)
        {
            GpuMonitor.Suspend();
            try
            {
                string ver = DriverRescue.ResumeCore(s);
                if (ver == null) return;
                lastDriverVer = ver;
                int gk = DriverName.GuessKind(s.StablePath);
                ui.Post(delegate
                {
                    S.KnownGood = ver; S.KnownGoodKind = gk; S.DriverKind = gk; S.DriverKindVer = ver; AppSettings.SaveKnownGood(ver); AppSettings.SaveKinds(gk, ver, gk);
                    Balloon("GPU Rescue", Loc.F("rb.resumed", DriverName.Describe(ver, gk)), ToolTipIcon.Info);
                }, null);
            }
            finally { GpuMonitor.Resume(4000); }
        }

        void WatchTick()
        {
            if (busy != 0 || (!S.WatchDriver && !S.SsdWatch)) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string cur = DriverRescue.CurrentVersion();
                    if (cur.Length == 0 || busy != 0) return;
                    SsdMonitor.OnDriverVersion(cur);   // новая версия драйвера - новое наблюдение за записью на SSD
                    if (lastDriverVer.Length > 0 && cur != lastDriverVer)
                    {
                        string old = lastDriverVer; lastDriverVer = cur;
                        Log.Write("Graphics driver version changed: " + old + " -> " + cur);
                        if (S.WatchDriver && S.StablePath.Length > 0 && cur != S.KnownGood)
                            ui.Post(delegate { if (S.Sound) Sound.Fail(); Balloon(Loc.T("act.err"), Loc.F("rb.changed", DriverName.Nice(old), DriverName.Nice(cur), S.HkRollback), ToolTipIcon.Warning); }, null);
                    }
                    else lastDriverVer = cur;
                }
                catch (Exception ex) { Log.Write("Watch: " + ex.Message); }
            });
        }

        public string CurrentDriverLine()
        {
            string c = DriverRescue.CurrentVersion();
            return Loc.F("l.cur", c.Length > 0 ? DriverName.Describe(c, CurrentKind(S, c)) : Loc.T("v.none"), DriverName.StableText(S, S.StablePath));
        }

        /// <summary>Тип установленного драйвера (0/1/2): известен, только пока версия та же, для которой его указали.</summary>
        public static int CurrentKind(AppSettings s, string winVer) { return s.DriverKindVer == winVer ? s.DriverKind : 0; }

        public void SetCurrentKind(int kind)
        {
            string c = DriverRescue.CurrentVersion();
            if (c.Length == 0) return;
            S.DriverKind = kind; S.DriverKindVer = c;
            if (S.KnownGood == c) S.KnownGoodKind = kind;
            AppSettings.SaveKinds(S.DriverKind, S.DriverKindVer, S.KnownGoodKind);
        }

        public void MarkCurrentAsStable()
        {
            string c = DriverRescue.CurrentVersion();
            if (c.Length == 0) return;
            S.KnownGood = c; S.KnownGoodKind = CurrentKind(S, c); AppSettings.SaveKnownGood(c); AppSettings.SaveKinds(S.DriverKind, S.DriverKindVer, S.KnownGoodKind); lastDriverVer = c;
        }

        static void PowerWork(AppSettings s)
        {
            if (!PowerManager.Apply(s)) throw new Exception(Loc.T("err.plan"));
            if (s.PlanKind == 1 && PowerManager.FellBack) throw new Exception(Loc.T("err.ultimate"));
        }

        static void DriverWork(AppSettings s)
        {
            GpuMonitor.Suspend();
            try { DriverWorkCore(s); }
            finally { GpuMonitor.Resume(4000); }
        }

        static void DriverWorkCore(AppSettings s)
        {
            ProgramGuard.CloseAll(s);   // программы с доступом к видеодрайверу: сохранить копию и закрыть
            List<string> apps = s.RestartNvidiaApp ? NvidiaApp.StopAll() : new List<string>();
            string detail; bool ok = GpuDriver.Restart(out detail);
            Log.Write("Driver restart: " + (ok ? "OK" : "FAILED") + " | " + detail.Replace("\r\n", " ; "));
            if (s.DeepRestart) NvidiaApp.RestartServices();
            Thread.Sleep(3000);
            if (apps.Count > 0) NvidiaApp.Launch(apps);
            if (!ok) throw new Exception(Loc.F("err.driver", detail));
        }

        static string LogName(string k) { return k == "act.driver" ? "Driver restart" : k == "act.power" ? "Power mode" : k == "act.rollback" ? "Driver rollback" : k == "act.guard" ? "Close programs" : k == "act.clean" ? "NVIDIA files cleanup" : "Full fix"; }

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
                    if (snap.Notify && titleKey != "act.rollback" && titleKey != "act.guard" && titleKey != "act.clean") ui.Post(delegate { Balloon("GPU Rescue", Loc.F("act.done", Loc.T(titleKey)), ToolTipIcon.Info); }, null);
                }
                catch (Exception ex)
                {
                    Log.Write(LogName(titleKey) + ": ERROR " + ex.Message);
                    if (snap.Sound) Sound.Fail();
                    ui.Post(delegate { Balloon(Loc.T("act.err"), ex.Message, ToolTipIcon.Error); }, null);
                }
                finally { Interlocked.Exchange(ref busy, 0); ui.Post(delegate { ReviveTray(); }, null); }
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
            SsdMonitor.Configure(S); HddKeep.Configure(S);
            if (planChanged)
            {
                PowerManager.ResetEffective();
                AppSettings snap = S.Clone();
                ThreadPool.QueueUserWorkItem(delegate { try { PowerManager.Apply(snap); } catch (Exception ex) { Log.Write("Plan change: " + ex.Message); } });
            }
            bool wu = S.BlockWu;
            ThreadPool.QueueUserWorkItem(delegate { WuBlock.Set(wu); });
            string failed = RegisterHotkeys();
            ApplyRuntime();
            return failed;
        }

        // ---------- окно / значок ----------
        /// <summary>Мгновенная смена языка: сохраняет язык, обновляет меню трея и пересоздаёт окно настроек на том же месте с теми же правками.</summary>
        public void SwitchLanguage(AppSettings edited, Point loc, Size size, int tab, Form old)
        {
            S.Language = edited.Language; Loc.Lang = S.Language; AppSettings.SaveLanguage(S.Language);
            UpdateMenuHints();
            ui.Post(delegate
            {
                SettingsForm f = new SettingsForm(this, edited);
                f.RestoreLoc = loc; f.RestoreSize = size; f.StartTab = tab;
                form = f; f.Show(); f.Activate();
                if (old != null && !old.IsDisposed) old.Close();
            }, null);
        }

        public void ReopenSettings() { ui.Post(delegate { ShowSettings(); }, null); }

        public void ShowSettings()
        {
            try
            {
                if (form == null || form.IsDisposed) form = new SettingsForm(this, S.Clone());
                form.Show(); if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
                form.TopMost = true; form.TopMost = false;   // вынести поверх других окон
                form.Activate();
            }
            catch (Exception ex)
            {
                Log.Write("ShowSettings: " + ex);
                try { if (form != null && !form.IsDisposed) form.Dispose(); } catch { }
                form = null;
                MessageBox.Show("GPU Rescue: cannot open the settings window.\n\n" + ex.Message + "\n\nLog: " + Log.FilePath, "GPU Rescue", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>После сброса драйвера Windows может потерять значок трея - добавляем его заново.</summary>
        void ReviveTray()
        {
            try { tray.Visible = false; tray.Visible = true; RefreshTray(); PromoteIcon(); Log.Write("Tray icon refreshed."); }
            catch (Exception ex) { Log.Write("ReviveTray: " + ex.Message); }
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
            Watchdog.MarkClean(); Log.Write("Exit requested by the user.");
            Native.SetThreadExecutionState(Native.ES_CONTINUOUS);
            enforce.Stop(); watch.Stop(); gpuTimer.Stop(); GpuMonitor.Stop(); SsdMonitor.Stop(); HddKeep.Stop();
            Native.UnregisterHotKey(hw.Handle, ID_DRIVER); Native.UnregisterHotKey(hw.Handle, ID_POWER); Native.UnregisterHotKey(hw.Handle, ID_FULL); Native.UnregisterHotKey(hw.Handle, ID_ROLLBACK);
            if (rwh != null) rwh.Unregister(null);
            tray.Visible = false; tray.Dispose();
            if (form != null && !form.IsDisposed) form.Close();
            ExitThread();
        }
    }
}
