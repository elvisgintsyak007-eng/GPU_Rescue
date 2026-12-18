using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GpuRescue
{
    /// <summary>Поле для записи сочетания клавиш: нажмите нужную комбинацию.</summary>
    class HotKeyBox : TextBox
    {
        public HotKeyDef Value; public bool AllowBare; public event EventHandler Changed;
        public HotKeyBox(HotKeyDef v) { Value = v; ReadOnly = true; Text = v.ToString(); Width = 185; BackColor = SystemColors.Window; ShortcutsEnabled = false; }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode, mod = keyData & Keys.Modifiers;
            if (key == Keys.Tab && mod == Keys.None) return base.ProcessCmdKey(ref msg, keyData);
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin) return true;
            uint m = 0;
            if ((mod & Keys.Control) != 0) m |= HotKeyDef.CTRL;
            if ((mod & Keys.Alt) != 0) m |= HotKeyDef.ALT;
            if ((mod & Keys.Shift) != 0) m |= HotKeyDef.SHIFT;
            if (m == 0 && !AllowBare) { System.Media.SystemSounds.Beep.Play(); return true; }   // обязательно нужен модификатор
            Value = new HotKeyDef(m, key); Text = Value.ToString();
            if (Changed != null) Changed(this, EventArgs.Empty);
            return true;
        }
    }

    /// <summary>Флажок с текстом, который переносится на следующую строку (обычный CheckBox обрезает длинный текст).</summary>
    class WrapCheck : TableLayoutPanel
    {
        readonly CheckBox box = new CheckBox { AutoSize = true, Margin = new Padding(3, 2, 0, 0) };
        readonly Label lbl = new Label { AutoSize = true, MaximumSize = new Size(SettingsForm.W - 24, 0), Margin = new Padding(0, 3, 3, 3) };
        public WrapCheck(string text, bool v)
        {
            AutoSize = true; ColumnCount = 2; RowCount = 1; Margin = new Padding(0, 1, 0, 1);
            box.Checked = v; lbl.Text = text;
            Controls.Add(box, 0, 0); Controls.Add(lbl, 1, 0);
            lbl.Click += delegate { box.Checked = !box.Checked; };
        }
        public bool Checked { get { return box.Checked; } set { box.Checked = value; } }
        public event EventHandler CheckedChanged { add { box.CheckedChanged += value; } remove { box.CheckedChanged -= value; } }
    }

    class SettingsForm : Form
    {
        public static readonly Color Bg = Color.FromArgb(236, 232, 216);      // тёплый бежевый фон окна и вкладок
        static readonly Color Muted = Color.FromArgb(105, 102, 92);           // цвет подсказок
        public const int W = 430;   // единая ширина содержимого всех вкладок: длинный текст переносится, а не растягивает окно
        readonly TrayApp app; readonly AppSettings s;
        HotKeyBox hk1, hk2, hk3, hk4;
        TextBox tbPath, tbArgs; Label curLbl; ComboBox cbKind; bool kindInit;
        WrapCheck cWu, cConfirm, cClean, cReboot, cWatch, cDefer;
        Label gpuLbl;
        WrapCheck cGpu, cNv, cDeep, cTimers, cAspm, cKeep, cEnforce, cOnStart, cAuto, cSound, cNotify;
        ComboBox cbPlan, cbLang;
        // вкладка «Программы»
        ListView lvProg; WrapCheck cGuard, cPCopy, cPForce; HotKeyBox hkSave; TextBox tbPrefix; NumericUpDown nWait;
        Button bPRem, bPTest, bPKeys; bool progLoading;
        TabControl tabs;
        public Point? RestoreLoc; public Size RestoreSize; public int StartTab;   // для мгновенной смены языка: окно перерисовывается на том же месте

        public SettingsForm(TrayApp app, AppSettings cur)
        {
            this.app = app; s = cur;
            SuspendLayout();   // чтобы масштаб DPI применился ко всем элементам сразу
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96F, 96F);
            Font = new Font("Segoe UI", 9F);
            BackColor = Bg;
            {
                Version av = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                Text = Loc.T("f.title") + "  (v" + av.Major + "." + av.Minor + "." + av.Build + ")";
            }
            FormBorderStyle = FormBorderStyle.Sizable; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            Padding = new Padding(6); ClientSize = new Size(500, 720);
            // меняется только высота; окно не выше рабочей области экрана, содержимое вкладок прокручивается
            Load += delegate
            {
                if (RestoreLoc.HasValue) { Size = RestoreSize; Location = RestoreLoc.Value; }
                else
                {
                    Rectangle wa = Screen.FromControl(this).WorkingArea;
                    if (Height > wa.Height - 20) Height = wa.Height - 20;
                    if (Width > wa.Width - 20) Width = wa.Width - 20;
                    Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
                }
                MaximumSize = Size.Empty;
                MinimumSize = new Size(Width, Math.Min(Height, 380));
                MaximumSize = new Size(Width, 4000);
                if (StartTab > 0 && StartTab < tabs.TabPages.Count) tabs.SelectedIndex = StartTab;
            };
            try { Icon = new Icon(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"), SystemInformation.IconSize); } catch { }

            tabs = new TabControl { Dock = DockStyle.Fill };
            FlowLayoutPanel pgKeys = Page(tabs, Loc.T("tab.keys")), pgRb = Page(tabs, Loc.T("tab.rollback")),
                            pgPow = Page(tabs, Loc.T("tab.power")), pgPrg = Page(tabs, Loc.T("tab.progs"));

            gpuLbl = new Label { AutoSize = true, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), MaximumSize = new Size(520, 0), Margin = new Padding(3, 0, 3, 8), ForeColor = Color.FromArgb(76, 140, 0) };
            gpuLbl.Dock = DockStyle.Top; gpuLbl.MaximumSize = new Size(0, 0); gpuLbl.Margin = new Padding(0); gpuLbl.Padding = new Padding(6, 4, 6, 6);
            System.Windows.Forms.Timer gt = new System.Windows.Forms.Timer { Interval = 1000 };
            gt.Tick += delegate { string t = app.GpuLine; gpuLbl.Visible = t.Length > 0; gpuLbl.Text = t; };
            gt.Start(); FormClosed += delegate { gt.Stop(); gt.Dispose(); };
            { string t0 = app.GpuLine; gpuLbl.Visible = t0.Length > 0; gpuLbl.Text = t0; }

            // горячие клавиши
            hk1 = new HotKeyBox(s.HkDriver); hk2 = new HotKeyBox(s.HkPower); hk3 = new HotKeyBox(s.HkFull); hk4 = new HotKeyBox(s.HkRollback);
            TableLayoutPanel t1 = Table(2);
            AddRow(t1, Loc.T("l.hkDriver"), hk1); AddRow(t1, Loc.T("l.hkPower"), hk2); AddRow(t1, Loc.T("l.hkFull"), hk3); AddRow(t1, Loc.T("l.hkRollback"), hk4);
            Label hint = new Label { Text = Loc.T("hint.hk"), AutoSize = true, ForeColor = Muted, MaximumSize = new Size(W, 0) };
            t1.Controls.Add(hint, 0, 4); t1.SetColumnSpan(hint, 2);
            pgKeys.Controls.Add(Group(Loc.T("g.hotkeys"), t1));

            // откат на стабильный драйвер
            TableLayoutPanel tr = Table(1);
            curLbl = new Label { AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), MaximumSize = new Size(W, 0), Margin = new Padding(3, 2, 3, 6) };
            curLbl.Text = LineFor(s);
            tr.Controls.Add(curLbl);
            {
                string cv = DriverRescue.CurrentVersion();
                cbKind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
                cbKind.Items.Add(Loc.T("k.0")); cbKind.Items.Add(Loc.T("k.1")); cbKind.Items.Add(Loc.T("k.2"));
                cbKind.SelectedIndex = cv.Length > 0 ? TrayApp.CurrentKind(s, cv) : 0; cbKind.Enabled = cv.Length > 0;
                cbKind.SelectedIndexChanged += delegate
                {
                    string c2 = DriverRescue.CurrentVersion(); if (c2.Length == 0) return;
                    s.DriverKind = cbKind.SelectedIndex; s.DriverKindVer = c2; if (s.KnownGood == c2) s.KnownGoodKind = s.DriverKind;
                    app.SetCurrentKind(s.DriverKind); curLbl.Text = LineFor(s);
                };
                FlowLayoutPanel kr = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
                kr.Controls.Add(new Label { Text = Loc.T("l.kind"), AutoSize = true, Margin = new Padding(3, 6, 3, 0) }); kr.Controls.Add(cbKind);
                tr.Controls.Add(kr);
                tr.Controls.Add(new Label { Text = Loc.T("hint.kind"), AutoSize = true, ForeColor = Muted, MaximumSize = new Size(W, 0), Margin = new Padding(3, 2, 3, 6) });
            }
            tr.Controls.Add(new Label { Text = Loc.T("l.stable"), AutoSize = true, MaximumSize = new Size(W, 0), Margin = new Padding(3, 0, 3, 2) });
            tbPath = new TextBox { Width = W, Text = s.StablePath ?? "", Margin = new Padding(3, 0, 3, 3) };
            tbPath.TextChanged += delegate { curLbl.Text = LineFor(s); };
            tr.Controls.Add(tbPath);
            TableLayoutPanel br = Grid();
            br.Controls.Add(Wide(Loc.T("b.folder"), delegate { BrowseFolder(); }));
            br.Controls.Add(Wide(Loc.T("b.file"), delegate { BrowseFile(); }));
            Button bCheck = Wide(Loc.T("b.check"), delegate { CheckRollback(); });
            br.Controls.Add(bCheck); br.SetColumnSpan(bCheck, 2);
            tr.Controls.Add(br);
            tr.Controls.Add(new Label { Text = Loc.T("l.args"), AutoSize = true, MaximumSize = new Size(W, 0), Margin = new Padding(3, 4, 3, 2) });
            tbArgs = new TextBox { Width = W, Text = s.InstallArgs ?? "", Margin = new Padding(3, 0, 3, 3) };
            tr.Controls.Add(tbArgs);
            tr.Controls.Add(new Label { Text = Loc.T("hint.stable"), AutoSize = true, ForeColor = Muted, MaximumSize = new Size(W, 0), Margin = new Padding(3, 2, 3, 4) });
            cWu = Check(Loc.T("c.wu"), s.BlockWu); cConfirm = Check(Loc.T("c.confirm"), s.ConfirmDouble);
            cClean = Check(Loc.T("c.clean"), s.CleanLeftovers); cReboot = Check(Loc.T("c.reboot"), s.RebootAfter); cWatch = Check(Loc.T("c.watch"), s.WatchDriver); cDefer = Check(Loc.T("c.defer"), s.RebootBeforeInstall);
            tr.Controls.Add(cWu); tr.Controls.Add(cDefer); tr.Controls.Add(cConfirm); tr.Controls.Add(cClean); tr.Controls.Add(cReboot); tr.Controls.Add(cWatch);
            pgRb.Controls.Add(Group(Loc.T("g.rollback"), tr));

            // драйвер
            TableLayoutPanel t2 = Table(1);
            cNv = Check(Loc.T("c.nv"), s.RestartNvidiaApp);
            cDeep = Check(Loc.T("c.deep"), s.DeepRestart);
            t2.Controls.Add(cNv); t2.Controls.Add(cDeep);
            pgPow.Controls.Add(Group(Loc.T("g.driver"), t2));

            // питание
            TableLayoutPanel t3 = Table(1);
            cbPlan = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 270 };
            cbPlan.Items.Add(Loc.T("plan.high")); cbPlan.Items.Add(Loc.T("plan.ult"));
            cbPlan.SelectedIndex = s.PlanKind == 1 ? 1 : 0;
            FlowLayoutPanel pr = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
            pr.Controls.Add(new Label { Text = Loc.T("l.plan"), AutoSize = true, Margin = new Padding(3, 6, 3, 0) }); pr.Controls.Add(cbPlan);
            cTimers = Check(Loc.T("c.timers"), s.DisableTimers);
            cAspm = Check(Loc.T("c.aspm"), s.DisableAspm);
            cKeep = Check(Loc.T("c.keep"), s.KeepAwake);
            cEnforce = Check(Loc.T("c.enforce"), s.EnforcePlan);
            cOnStart = Check(Loc.T("c.onstart"), s.ApplyOnStart);
            t3.Controls.Add(pr); t3.Controls.Add(cTimers); t3.Controls.Add(cAspm); t3.Controls.Add(cKeep); t3.Controls.Add(cEnforce); t3.Controls.Add(cOnStart);
            pgPow.Controls.Add(Group(Loc.T("g.power"), t3));
            BuildProgramsPage(pgPrg);

            // общее
            TableLayoutPanel t4 = Table(1);
            cAuto = Check(Loc.T("c.auto"), AutoStart.IsEnabled());
            cSound = Check(Loc.T("c.sound"), s.Sound);
            cGpu = Check(Loc.T("c.gpu"), s.ShowGpu);
            cNotify = Check(Loc.T("c.notify"), s.Notify);
            cbLang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            cbLang.Items.Add("English"); cbLang.Items.Add("Русский"); cbLang.SelectedIndex = s.Language == "ru" ? 1 : 0;
            cbLang.SelectedIndexChanged += delegate { SwitchLang(); };   // язык меняется сразу, без «Сохранить»
            FlowLayoutPanel lr = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
            lr.Controls.Add(new Label { Text = Loc.T("l.lang"), AutoSize = true, Margin = new Padding(3, 6, 3, 0) }); lr.Controls.Add(cbLang);
            t4.Controls.Add(cAuto); t4.Controls.Add(cSound); t4.Controls.Add(cNotify); t4.Controls.Add(cGpu); t4.Controls.Add(lr);
            pgKeys.Controls.Add(Group(Loc.T("g.general"), t4));

            // тесты и сервис
            TableLayoutPanel tools = Grid(); tools.Margin = new Padding(8, 2, 0, 0);
            tools.Controls.Add(Wide(Loc.T("b.testDriver"), delegate { app.DoDriver(); }));
            tools.Controls.Add(Wide(Loc.T("b.testPower"), delegate { app.DoPower(); }));
            tools.Controls.Add(Wide(Loc.T("b.win"), delegate { WinDiag(); }));
            tools.Controls.Add(Wide(Loc.T("b.log"), delegate { try { System.Diagnostics.Process.Start("notepad.exe", "\"" + Log.FilePath + "\""); } catch { } }));
            pgKeys.Controls.Add(tools);

            Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(6, 6, 6, 4) };
            FlowLayoutPanel ok = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            Button bClose = Btn(Loc.T("b.close"), delegate { Close(); });
            Button bSave = Btn(Loc.T("b.save"), delegate { Save(); });
            ok.Controls.Add(bClose); ok.Controls.Add(bSave);
            bottom.Controls.Add(ok);
            AcceptButton = bSave; CancelButton = bClose;
            Controls.Add(tabs); Controls.Add(bottom); Controls.Add(gpuLbl);   // порядок важен для Dock: Fill, затем Bottom, затем Top
            ResumeLayout(false); PerformLayout();
        }

        // ---------- вкладка «Программы» ----------
        GuardedProgram SelProg() { return lvProg.SelectedItems.Count == 1 ? lvProg.SelectedItems[0].Tag as GuardedProgram : null; }

        void FillProgList(GuardedProgram select)
        {
            progLoading = true;
            lvProg.Items.Clear();
            foreach (GuardedProgram g in s.Programs)
            {
                ListViewItem it = new ListViewItem(g.Name) { Checked = g.Enabled, Tag = g };
                it.SubItems.Add(g.Exe); it.ToolTipText = g.Exe;
                lvProg.Items.Add(it);
                if (g == select) it.Selected = true;
            }
            progLoading = false;
            ProgSelChanged();
        }

        void ProgSelChanged()
        {
            GuardedProgram g = SelProg();
            progLoading = true;
            bool on = g != null;
            cPCopy.Enabled = on; hkSave.Enabled = on; bPRem.Enabled = on; bPTest.Enabled = on; bPKeys.Enabled = on;
            if (on) { cPCopy.Checked = g.SaveCopy; hkSave.Value = g.SaveKeys; hkSave.Text = g.SaveKeys.ToString(); }
            progLoading = false;
        }

        void AddProgram(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return;
            foreach (GuardedProgram x in s.Programs) if (string.Equals(x.Exe, exe, StringComparison.OrdinalIgnoreCase)) { FillProgList(x); return; }
            GuardedProgram g = new GuardedProgram(); g.Exe = exe;
            s.Programs.Add(g); FillProgList(g);
        }

        void BuildProgramsPage(FlowLayoutPanel pg)
        {
            TableLayoutPanel t = Table(1);
            cGuard = Check(Loc.T("c.guard"), s.GuardEnabled);
            t.Controls.Add(cGuard);
            t.Controls.Add(new Label { Text = Loc.T("hint.progs"), AutoSize = true, ForeColor = Muted, MaximumSize = new Size(W, 0), Margin = new Padding(3, 2, 3, 6) });

            lvProg = new ListView { View = View.Details, CheckBoxes = true, FullRowSelect = true, HideSelection = false, MultiSelect = false, Width = W, Height = 130, Margin = new Padding(3, 0, 3, 3), HeaderStyle = ColumnHeaderStyle.Nonclickable, ShowItemToolTips = true };
            lvProg.Columns.Add(Loc.T("col.name"), 130); lvProg.Columns.Add(Loc.T("col.path"), W - 130 - 24);
            lvProg.ItemChecked += delegate(object o, ItemCheckedEventArgs e) { if (progLoading) return; GuardedProgram g = e.Item.Tag as GuardedProgram; if (g != null) g.Enabled = e.Item.Checked; };
            lvProg.SelectedIndexChanged += delegate { ProgSelChanged(); };
            t.Controls.Add(lvProg);

            TableLayoutPanel br = Grid();
            br.Controls.Add(Wide(Loc.T("b.padd"), delegate
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Filter = "Programs (*.exe)|*.exe|All files (*.*)|*.*";
                    if (d.ShowDialog(this) == DialogResult.OK) AddProgram(d.FileName);
                }
            }));
            Button bRun = null;
            bRun = Wide(Loc.T("b.prun"), delegate { ShowRunning(bRun); });
            br.Controls.Add(bRun);
            bPRem = Wide(Loc.T("b.prem"), delegate
            {
                GuardedProgram g = SelProg(); if (g == null) return;
                s.Programs.Remove(g); FillProgList(null);
            });
            br.Controls.Add(bPRem);
            bPTest = Wide(Loc.T("b.ptest"), delegate { TestProgram(); });
            br.Controls.Add(bPTest);
            t.Controls.Add(br);

            // выбранная программа
            TableLayoutPanel ts = Table(1);
            cPCopy = Check(Loc.T("c.pcopy"), true);
            cPCopy.CheckedChanged += delegate { if (progLoading) return; GuardedProgram g = SelProg(); if (g != null) g.SaveCopy = cPCopy.Checked; };
            ts.Controls.Add(cPCopy);
            hkSave = new HotKeyBox(new HotKeyDef(HotKeyDef.CTRL | HotKeyDef.SHIFT, Keys.S)) { AllowBare = true };
            hkSave.Changed += delegate { if (progLoading) return; GuardedProgram g = SelProg(); if (g != null) g.SaveKeys = hkSave.Value; };
            bPKeys = Btn(Loc.T("b.pkeys"), delegate
            {
                GuardedProgram g = SelProg(); if (g == null) return;
                g.SaveKeys = new HotKeyDef(HotKeyDef.CTRL | HotKeyDef.SHIFT, Keys.S); ProgSelChanged();
            });
            FlowLayoutPanel kr = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, MaximumSize = new Size(W, 0), Margin = new Padding(0) };
            kr.Controls.Add(new Label { Text = Loc.T("l.pkeys"), AutoSize = true, Margin = new Padding(3, 6, 3, 0) }); kr.Controls.Add(hkSave); kr.Controls.Add(bPKeys);
            ts.Controls.Add(kr);
            t.Controls.Add(new Label { Text = Loc.T("g.sel"), AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Margin = new Padding(3, 8, 3, 2) });
            t.Controls.Add(ts);

            // общее для копий
            t.Controls.Add(new Label { Text = Loc.T("hint.pcopy"), AutoSize = true, ForeColor = Muted, MaximumSize = new Size(W, 0), Margin = new Padding(3, 2, 3, 6) });
            tbPrefix = new TextBox { Width = 60, Text = s.CopyPrefix ?? "_", MaxLength = 20 };
            nWait = new NumericUpDown { Minimum = 5, Maximum = 600, Value = Math.Max(5, Math.Min(600, s.SaveWait)), Width = 60 };
            FlowLayoutPanel fr = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, MaximumSize = new Size(W, 0), Margin = new Padding(0) };
            fr.Controls.Add(new Label { Text = Loc.T("l.prefix"), AutoSize = true, Margin = new Padding(3, 6, 3, 0) }); fr.Controls.Add(tbPrefix);
            fr.Controls.Add(new Label { Text = Loc.T("l.pwait"), AutoSize = true, Margin = new Padding(12, 6, 3, 0) }); fr.Controls.Add(nWait);
            t.Controls.Add(fr);
            cPForce = Check(Loc.T("c.pforce"), s.GuardForce);
            t.Controls.Add(cPForce);

            pg.Controls.Add(Group(Loc.T("g.progs"), t));
            FillProgList(null);
        }

        void ShowRunning(Button anchor)
        {
            ContextMenuStrip m = new ContextMenuStrip();
            List<string> seen = new List<string>();
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            int me = System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcesses())
            {
                try
                {
                    if (p.Id == me || p.MainWindowHandle == IntPtr.Zero || p.MainWindowTitle.Length == 0) continue;
                    string f = ProgramGuard.ImagePath(p.Id);
                    if (f == null || f.StartsWith(win, StringComparison.OrdinalIgnoreCase) || seen.Contains(f.ToLowerInvariant())) continue;
                    seen.Add(f.ToLowerInvariant());
                    string title = p.MainWindowTitle; if (title.Length > 60) title = title.Substring(0, 57) + "...";
                    string exe = f;
                    m.Items.Add(System.IO.Path.GetFileName(f) + "  -  " + title, null, delegate { AddProgram(exe); });
                }
                catch { }
                finally { p.Dispose(); }
                if (m.Items.Count >= 40) break;
            }
            if (m.Items.Count == 0) { ToolStripItem none = m.Items.Add(Loc.T("prun.none")); none.Enabled = false; }
            m.Show(anchor, new Point(0, anchor.Height));
        }

        void TestProgram()
        {
            GuardedProgram g = SelProg(); if (g == null) return;
            if (MessageBox.Show(this, Loc.F("p.testask", g.Name), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Collect();
            app.DoGuardTest(g.Clone(), s.Clone());
        }

        /// <summary>Переносит значения из элементов окна в объект настроек (без проверок и без записи).</summary>
        void Collect()
        {
            s.HkDriver = hk1.Value; s.HkPower = hk2.Value; s.HkFull = hk3.Value; s.HkRollback = hk4.Value;
            s.StablePath = tbPath.Text.Trim().Trim('"'); s.InstallArgs = tbArgs.Text.Trim();
            s.BlockWu = cWu.Checked; s.ConfirmDouble = cConfirm.Checked; s.CleanLeftovers = cClean.Checked; s.RebootAfter = cReboot.Checked; s.WatchDriver = cWatch.Checked; s.RebootBeforeInstall = cDefer.Checked;
            s.RestartNvidiaApp = cNv.Checked; s.DeepRestart = cDeep.Checked; s.PlanKind = cbPlan.SelectedIndex;
            s.DisableTimers = cTimers.Checked; s.DisableAspm = cAspm.Checked; s.KeepAwake = cKeep.Checked;
            s.GuardEnabled = cGuard.Checked; s.GuardForce = cPForce.Checked; s.CopyPrefix = tbPrefix.Text.Length > 0 ? tbPrefix.Text : "_"; s.SaveWait = (int)nWait.Value;
            s.EnforcePlan = cEnforce.Checked; s.ApplyOnStart = cOnStart.Checked; s.Sound = cSound.Checked; s.Notify = cNotify.Checked; s.ShowGpu = cGpu.Checked; s.Language = cbLang.SelectedIndex == 1 ? "ru" : "en";
        }

        string LineFor(AppSettings st)
        {
            string c = DriverRescue.CurrentVersion();
            return Loc.F("l.cur", c.Length > 0 ? DriverName.Describe(c, TrayApp.CurrentKind(st, c)) : Loc.T("v.none"), DriverName.StableText(st, tbPath != null ? tbPath.Text : st.StablePath));
        }

        void SwitchLang()
        {
            string nl = cbLang.SelectedIndex == 1 ? "ru" : "en";
            if (nl == Loc.Lang) return;
            Collect();                       // несохранённые правки переносятся в новое окно
            app.SwitchLanguage(s.Clone(), Location, Size, tabs.SelectedIndex, this);
        }

        void Save()
        {
            HotKeyDef[] hs = { hk1.Value, hk2.Value, hk3.Value, hk4.Value };
            bool dup = false;
            for (int i = 0; i < hs.Length; i++) for (int j = i + 1; j < hs.Length; j++) if (hs[i].SameAs(hs[j])) dup = true;
            if (dup) { MessageBox.Show(this, Loc.T("m.dup"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Collect();

            if (cAuto.Checked != AutoStart.IsEnabled())
            {
                bool okA = cAuto.Checked ? AutoStart.Enable() : true;
                if (!cAuto.Checked) AutoStart.Disable();
                if (!okA) MessageBox.Show(this, Loc.T("m.autofail"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            string failed = app.ApplySettings(s.Clone());
            if (failed.Length > 0) MessageBox.Show(this, Loc.F("m.busy", failed), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else Close();
        }

        void BrowseFolder()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                if (tbPath.Text.Length > 0 && System.IO.Directory.Exists(tbPath.Text)) d.SelectedPath = tbPath.Text;
                if (d.ShowDialog(this) == DialogResult.OK) tbPath.Text = d.SelectedPath;
            }
        }

        void BrowseFile()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Driver (*.inf;*.exe)|*.inf;*.exe|All files (*.*)|*.*";
                if (d.ShowDialog(this) == DialogResult.OK) tbPath.Text = d.FileName;
            }
        }

        void CheckRollback()
        {
            AppSettings t = s.Clone(); t.StablePath = tbPath.Text.Trim().Trim('"');
            bool ok; string rep = DriverRescue.Preflight(t, out ok);
            MessageBox.Show(this, rep, Loc.T("g.rollback"), MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        void WinDiag()
        {
            bool fixable; string report = KeyDiag.Inspect(out fixable);
            if (!fixable) { MessageBox.Show(this, report, Loc.T("d.title"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            DialogResult r = MessageBox.Show(this, report + "\n" + Loc.T("d.ask"), Loc.T("d.title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r == DialogResult.Yes) { KeyDiag.Fix(); MessageBox.Show(this, Loc.T("d.done"), Loc.T("d.title"), MessageBoxButtons.OK, MessageBoxIcon.Information); }
        }

        // ---- помощники ----
        static FlowLayoutPanel Page(TabControl tc, string title)
        {
            TabPage tp = new TabPage(title) { UseVisualStyleBackColor = false, BackColor = Bg };
            FlowLayoutPanel f = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(4) };
            tp.Controls.Add(f); tc.TabPages.Add(tp); return f;
        }
        static TableLayoutPanel Table(int cols)
        {
            TableLayoutPanel t = new TableLayoutPanel { AutoSize = true, ColumnCount = cols, Dock = DockStyle.Fill };
            if (cols == 1) t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            return t;
        }
        static void AddRow(TableLayoutPanel t, string label, Control c)
        {
            t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 6, 6), MaximumSize = new Size(W - 200, 0) });
            t.Controls.Add(c);
        }
        static GroupBox Group(string title, Control inner)
        {
            GroupBox g = new GroupBox { Text = title, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 4, 8, 6), MinimumSize = new Size(W + 24, 0), MaximumSize = new Size(W + 24, 0), Margin = new Padding(0, 0, 0, 6) };
            inner.Dock = DockStyle.None; inner.Location = new Point(9, 20); g.Controls.Add(inner); return g;
        }
        static WrapCheck Check(string text, bool v) { return new WrapCheck(text, v); }
        static TableLayoutPanel Grid()
        {
            TableLayoutPanel t = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Width = W, Margin = new Padding(0) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, W / 2)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, W / 2));
            return t;
        }
        /// <summary>Кнопка на всю ширину ячейки.</summary>
        static Button Wide(string text, EventHandler h)
        {
            Button b = Btn(text, h); b.AutoSize = false; b.Height = 30; b.Dock = DockStyle.Fill; return b;
        }
        static Button Btn(string text, EventHandler h)
        {
            Button b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 2, 8, 2), Margin = new Padding(3) };
            b.Click += h; return b;
        }
    }
}
