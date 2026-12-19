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

    /// <summary>Горизонтальная шкала с подписью внутри; цвет зависит от заполнения (до 70% зелёная, до 90% жёлтая, дальше красная).</summary>
    class Gauge : Control
    {
        double val; string cap = "";
        public Gauge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Width = SettingsForm.W; Height = 20; Margin = new Padding(3, 1, 3, 3);
        }
        public void Set(double v, string caption) { val = Math.Max(0, Math.Min(1, v)); cap = caption ?? ""; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            e.Graphics.Clear(Color.White);
            Color fill = val < 0.7 ? Color.FromArgb(168, 208, 120) : val < 0.9 ? Color.FromArgb(238, 196, 96) : Color.FromArgb(228, 124, 112);
            int w = (int)Math.Round((Width - 2) * val);
            if (w > 0) using (SolidBrush b = new SolidBrush(fill)) e.Graphics.FillRectangle(b, 1, 1, w, Height - 2);
            using (Pen p = new Pen(Color.FromArgb(160, 156, 140))) e.Graphics.DrawRectangle(p, r);
            TextRenderer.DrawText(e.Graphics, cap, Font, r, Color.FromArgb(40, 40, 40), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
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
        // вкладка «SSD»
        FlowLayoutPanel pgSsd; Label ssdState, ssdHot, ssdNone, ssdScan;
        const int Slots = 6; Gauge gNv; WrapCheck cHdd; NumericUpDown nHdd; bool ssdBusy; System.Windows.Forms.Timer ssdLive;
        TableLayoutPanel[] dSlot = new TableLayoutPanel[Slots]; Label[] dHead = new Label[Slots], dInfo = new Label[Slots]; Gauge[] dSpace = new Gauge[Slots], dWear = new Gauge[Slots];
        ListView lvWr; WrapCheck cSWatch, cSStop, cSCache; NumericUpDown nSInt, nSDays, nSWarn;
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
                            pgPow = Page(tabs, Loc.T("tab.power")), pgPrg = Page(tabs, Loc.T("tab.progs")), pgS = Page(tabs, Loc.T("tab.ssd"));
            pgSsd = pgS;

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
            BuildSsdPage(pgS);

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
            tabs.SelectedIndexChanged += delegate { if (tabs.SelectedTab == pgSsd.Parent) EnsureSsd(); };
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

        // ---------- вкладка «SSD» ----------
        void BuildSsdPage(FlowLayoutPanel pg)
        {
            // шкалы и список программ
            TableLayoutPanel t = Table(1);
            ssdState = new Label { AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), MaximumSize = new Size(W, 0), Margin = new Padding(3, 2, 3, 6), Text = SsdMonitor.StatusLine() };
            ssdHot = new Label { AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), ForeColor = Color.FromArgb(180, 30, 30), MaximumSize = new Size(W, 0), Margin = new Padding(3, 0, 3, 6), Visible = false };
            ssdNone = new Label { AutoSize = true, ForeColor = Muted, MaximumSize = new Size(W, 0), Margin = new Padding(3, 0, 3, 6), Text = Loc.T("ssd.wait") };
            gNv = new Gauge(); gNv.Set(0, Loc.T("ssd.wait"));
            t.Controls.Add(ssdState); t.Controls.Add(gNv); t.Controls.Add(ssdHot); t.Controls.Add(ssdNone);
            for (int i = 0; i < Slots; i++)
            {
                TableLayoutPanel sl = Table(1); sl.Margin = new Padding(0, 0, 0, 6); sl.Visible = false;
                dHead[i] = new Label { AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), MaximumSize = new Size(W, 0), Margin = new Padding(3, 2, 3, 2) };
                dSpace[i] = new Gauge(); dWear[i] = new Gauge();
                dInfo[i] = new Label { AutoSize = true, MaximumSize = new Size(W, 0), Margin = new Padding(3, 0, 3, 2) };
                sl.Controls.Add(dHead[i]); sl.Controls.Add(dSpace[i]); sl.Controls.Add(dWear[i]); sl.Controls.Add(dInfo[i]);
                dSlot[i] = sl; t.Controls.Add(sl);
            }
            t.Controls.Add(new Label { Text = Loc.T("ssd.w.head"), AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold), MaximumSize = new Size(W, 0), Margin = new Padding(3, 4, 3, 2) });
            lvWr = new ListView { View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, Width = W, Height = 150, Margin = new Padding(3, 0, 3, 3), HeaderStyle = ColumnHeaderStyle.Nonclickable };
            lvWr.Columns.Add(Loc.T("col.name"), 118); lvWr.Columns.Add(Loc.T("col.written"), 62, HorizontalAlignment.Right); lvWr.Columns.Add(Loc.T("col.running"), 62, HorizontalAlignment.Right);
            lvWr.Columns.Add(Loc.T("col.perday"), 76, HorizontalAlignment.Right); lvWr.Columns.Add(Loc.T("col.nowday"), 80, HorizontalAlignment.Right);
            t.Controls.Add(lvWr);
            t.Controls.Add(new Label { Text = Loc.T("ssd.w.hint"), AutoSize = true, ForeColor = Muted, MaximumSize = new Size(W, 0), Margin = new Padding(3, 2, 3, 6) });
            TableLayoutPanel br = Grid();
            br.Controls.Add(Wide(Loc.T("b.srefresh"), delegate { RefreshSsd(); }));
            br.Controls.Add(Wide(Loc.T("b.swatch"), delegate { WatchAgain(); }));
            t.Controls.Add(br);
            pg.Controls.Add(Group(Loc.T("g.ssd"), t));

            // очистка
            TableLayoutPanel tc = Table(1);
            tc.Controls.Add(new Label { Text = Loc.T("hint.sclean"), AutoSize = true, ForeColor = Muted, MaximumSize = new Size(W, 0), Margin = new Padding(3, 2, 3, 6) });
            cSStop = Check(Loc.T("c.sstop"), s.SsdCleanStop); cSCache = Check(Loc.T("c.scache"), s.SsdCleanCache);
            tc.Controls.Add(cSStop); tc.Controls.Add(cSCache);
            TableLayoutPanel cb = Grid();
            cb.Controls.Add(Wide(Loc.T("b.sscan"), delegate { ScanNvidia(); }));
            cb.Controls.Add(Wide(Loc.T("b.sclean"), delegate { CleanNvidia(); }));
            tc.Controls.Add(cb);
            ssdScan = new Label { AutoSize = true, MaximumSize = new Size(W, 0), Margin = new Padding(3, 4, 3, 2) };
            tc.Controls.Add(ssdScan);
            pg.Controls.Add(Group(Loc.T("g.sclean"), tc));

            // наблюдение
            TableLayoutPanel tw = Table(1);
            cSWatch = Check(Loc.T("c.swatch"), s.SsdWatch);
            nSInt = new NumericUpDown { Minimum = 5, Maximum = 240, Value = Math.Max(5, Math.Min(240, s.SsdIntervalMin)), Width = 60 };
            nSDays = new NumericUpDown { Minimum = 0, Maximum = 60, Value = Math.Max(0, Math.Min(60, s.SsdWatchDays)), Width = 60 };
            nSWarn = new NumericUpDown { Minimum = 1, Maximum = 1000, Value = Math.Max(1, Math.Min(1000, s.SsdWarnGbDay)), Width = 70 };
            tw.Controls.Add(cSWatch);
            tw.Controls.Add(NumRow(Loc.T("l.sint"), nSInt)); tw.Controls.Add(NumRow(Loc.T("l.sdays"), nSDays)); tw.Controls.Add(NumRow(Loc.T("l.swarn"), nSWarn));
            tw.Controls.Add(new Label { Text = Loc.T("hint.swatch"), AutoSize = true, ForeColor = Muted, MaximumSize = new Size(W, 0), Margin = new Padding(3, 4, 3, 2) });
            pg.Controls.Add(Group(Loc.T("g.swatch"), tw));

            // жёсткие диски
            TableLayoutPanel th = Table(1);
            cHdd = Check(Loc.T("c.hdd"), s.HddKeep);
            nHdd = new NumericUpDown { Minimum = 2, Maximum = 30, Value = Math.Max(2, Math.Min(30, s.HddKeepSec)), Width = 60 };
            th.Controls.Add(cHdd); th.Controls.Add(NumRow(Loc.T("l.hddsec"), nHdd));
            th.Controls.Add(new Label { Text = Loc.T("hint.hdd"), AutoSize = true, ForeColor = Muted, MaximumSize = new Size(W, 0), Margin = new Padding(3, 4, 3, 2) });
            pg.Controls.Add(Group(Loc.T("g.hdd"), th));

            // пока вкладка открыта, данные обновляются сами (это только чтение счётчиков, на диск ничего не пишется)
            ssdLive = new System.Windows.Forms.Timer { Interval = 10000 };
            ssdLive.Tick += delegate { if (Visible && WindowState != FormWindowState.Minimized && tabs.SelectedTab == pgSsd.Parent) RefreshSsd(); };
            ssdLive.Start(); FormClosed += delegate { ssdLive.Stop(); ssdLive.Dispose(); };
        }

        static FlowLayoutPanel NumRow(string text, NumericUpDown n)
        {
            FlowLayoutPanel f = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, MaximumSize = new Size(W, 0), Margin = new Padding(0) };
            f.Controls.Add(new Label { Text = text, AutoSize = true, Margin = new Padding(3, 6, 3, 0) }); f.Controls.Add(n);
            return f;
        }

        /// <summary>Вкладка открыта: показать последние данные и, если они старше двух минут, обновить.</summary>
        void EnsureSsd()
        {
            SsdSnapshot l = SsdMonitor.Latest;
            ssdState.Text = SsdMonitor.StatusLine();
            if (l != null) ShowSsd(l);
            if (l == null || (DateTime.Now - l.Time).TotalSeconds > 120) RefreshSsd();
        }

        void RefreshSsd()
        {
            ssdState.Text = SsdMonitor.StatusLine();
            if (ssdBusy) return;
            ssdBusy = true;
            SsdMonitor.SampleNow(delegate(SsdSnapshot sn) { UiPost(delegate { ssdBusy = false; ShowSsd(sn); }); });
        }

        void UiPost(Action a)
        {
            try { if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(delegate { if (!IsDisposed) a(); })); } catch { }
        }

        void WatchAgain()
        {
            if (!SsdMonitor.Enabled) { MessageBox.Show(this, Loc.T("ssd.needon"), Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            SsdMonitor.RestartWatch(); ssdState.Text = SsdMonitor.StatusLine();
        }

        static string Recent(long bytes, TimeSpan span, TimeSpan window)
        {
            return span < new TimeSpan((long)(window.Ticks * 0.95)) ? Loc.F("ssd.over", SsdFmt.Bytes(bytes), SsdFmt.Span(span)) : SsdFmt.Bytes(bytes);
        }

        static void SetText(Label l, string t) { if (l.Text != t) l.Text = t; }

        void ShowSsd(SsdSnapshot sn)
        {
            if (sn == null) return;
            // запоминаем положение прокрутки: без этого страница прыгала вверх, когда менялись размеры подписей
            Point scroll = new Point(-pgSsd.AutoScrollPosition.X, -pgSsd.AutoScrollPosition.Y);
            pgSsd.SuspendLayout();
            try
            {
                SetText(ssdState, SsdMonitor.StatusLine());
                if (ssdNone.Visible != sn.DrivesFailed) ssdNone.Visible = sn.DrivesFailed;
                SetText(ssdNone, Loc.T("ssd.nodrives"));

                // шкала записи программ NVIDIA: заполнена = предел в сутки
                double lim = SsdMonitor.LimitPerDay;
                if (sn.NvidiaPerDay < 1048576) gNv.Set(0, Loc.F("ssd.nv0", SsdFmt.Bytes(lim)));
                else gNv.Set(sn.NvidiaPerDay / lim, Loc.F("ssd.nv", SsdFmt.Bytes(sn.NvidiaPerDay), SsdFmt.Bytes(sn.NvidiaPerDay / 24), SsdFmt.Bytes(lim)));

                for (int i = 0; i < Slots; i++)
                {
                    if (i >= sn.Drives.Count) { if (dSlot[i].Visible) dSlot[i].Visible = false; continue; }
                    SsdDrive d = sn.Drives[i];
                    bool hdd = d.TypeKnown && !d.IsSsd;
                    SetText(dHead[i], (hdd ? "HDD  " : "") + d.Model + (d.Letters.Length > 0 ? "  [" + d.Letters + "]" : "") + (d.Capacity > 0 ? "  -  " + SsdFmt.Bytes(d.Capacity) : ""));
                    if (d.TotalBytes > 0)
                    {
                        double f = (double)d.UsedBytes / d.TotalBytes;
                        dSpace[i].Set(f, Loc.F("ssd.space", SsdFmt.Bytes(d.UsedBytes), SsdFmt.Bytes(d.TotalBytes), (int)Math.Round(f * 100)));
                    }
                    else dSpace[i].Set(0, Loc.T("ssd.nospace"));
                    if (dWear[i].Visible != d.Smart) dWear[i].Visible = d.Smart;
                    System.Text.StringBuilder info = new System.Text.StringBuilder();
                    if (d.Smart)
                    {
                        dWear[i].Set(d.WearPct / 100.0, Loc.F("ssd.wear", d.WearPct, d.SparePct, d.TempC));
                        double perDay = d.PowerOnHours > 0 ? d.WrittenBytes / (d.PowerOnHours / 24.0) : 0;
                        info.Append(Loc.F("ssd.total", SsdFmt.Bytes(d.WrittenBytes), SsdFmt.Span(TimeSpan.FromHours(d.PowerOnHours)), SsdFmt.Bytes(perDay)));
                        info.Append("\n");
                        if (d.D1 >= 0 || d.D7 >= 0)
                        {
                            if (d.D1 >= 0) info.Append(Loc.F("ssd.d1", Recent(d.D1, d.D1Span, TimeSpan.FromHours(24))));
                            if (d.D1 >= 0 && d.D7 >= 0) info.Append("  ·  ");
                            if (d.D7 >= 0) info.Append(Loc.F("ssd.d7", Recent(d.D7, d.D7Span, TimeSpan.FromDays(7))));
                        }
                        else info.Append(Loc.T("ssd.nohist"));
                        if (d.CritWarn != 0) info.Append("\n" + Loc.F("ssd.crit", d.CritWarn));
                    }
                    else info.Append(hdd ? Loc.T("ssd.hddinfo") : Loc.T("ssd.nosmart"));
                    if (hdd && HddKeep.Active && d.Letters.Length > 0 && HddKeep.Covers(d.Letters)) info.Append("\n" + Loc.F("ssd.hddkept", HddKeep.Seconds));
                    SetText(dInfo[i], info.ToString());
                    if (!dSlot[i].Visible) dSlot[i].Visible = true;
                }

                bool hot = false;
                // список программ обновляется на месте, если набор строк тот же, - иначе список мигает и теряет выделение
                bool same = lvWr.Items.Count == sn.Writers.Count;
                for (int i = 0; same && i < sn.Writers.Count; i++) if (lvWr.Items[i].Text != sn.Writers[i].Name) same = false;
                lvWr.BeginUpdate();
                if (!same) lvWr.Items.Clear();
                for (int i = 0; i < sn.Writers.Count; i++)
                {
                    SsdWriter w = sn.Writers[i];
                    ListViewItem it = same ? lvWr.Items[i] : new ListViewItem(w.Name);
                    string[] cells = { w.Name, SsdFmt.Bytes(w.Bytes), SsdFmt.Span(w.Running), SsdFmt.Bytes(w.PerDay), w.NowPerDay >= 0 ? SsdFmt.Bytes(w.NowPerDay) : "-" };
                    if (same) { for (int c = 1; c < 5; c++) if (it.SubItems[c].Text != cells[c]) it.SubItems[c].Text = cells[c]; }
                    else for (int c = 1; c < 5; c++) it.SubItems.Add(cells[c]);
                    it.ForeColor = w.Hot ? Color.FromArgb(180, 30, 30) : lvWr.ForeColor;
                    if (w.Hot && !hot) { hot = true; SetText(ssdHot, Loc.F("ssd.hot", w.Name, SsdFmt.Bytes(w.NowPerDay >= 0 ? w.NowPerDay : w.PerDay), (int)nSWarn.Value)); }
                    if (!same) lvWr.Items.Add(it);
                }
                lvWr.EndUpdate();
                if (ssdHot.Visible != hot) ssdHot.Visible = hot;
            }
            finally
            {
                pgSsd.ResumeLayout(true);
                pgSsd.AutoScrollPosition = scroll;   // вернуть прокрутку на то же место
            }
        }

        void ScanNvidia()
        {
            bool caches = cSCache.Checked; ssdScan.Text = Loc.T("ssd.wait");
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                List<CleanItem> items = SsdCleaner.Scan(caches);
                UiPost(delegate { ShowScan(items); });
            });
        }

        void ShowScan(List<CleanItem> items)
        {
            if (items.Count == 0) { ssdScan.Text = Loc.T("sc.none"); return; }
            long sum = 0; foreach (CleanItem it in items) sum += it.Size;
            System.Text.StringBuilder sb = new System.Text.StringBuilder(Loc.F("sc.found", items.Count, SsdFmt.Bytes(sum)));
            int n = 0;
            foreach (CleanItem it in items) { if (n++ >= 4) { sb.Append("\n..."); break; } sb.Append("\n" + it.Path + "  (" + SsdFmt.Bytes(it.Size) + ")"); }
            ssdScan.Text = sb.ToString();
        }

        void CleanNvidia()
        {
            bool caches = cSCache.Checked, stop = cSStop.Checked; ssdScan.Text = Loc.T("ssd.wait");
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                List<CleanItem> items = SsdCleaner.Scan(caches);
                UiPost(delegate { ConfirmClean(items, caches, stop); });
            });
        }

        void ConfirmClean(List<CleanItem> items, bool caches, bool stop)
        {
            ShowScan(items);
            if (items.Count == 0) return;
            long sum = 0; foreach (CleanItem it in items) sum += it.Size;
            string q = Loc.F(stop ? "cl.confirm" : "cl.confirm2", items.Count, SsdFmt.Bytes(sum));
            if (MessageBox.Show(this, q, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            app.DoSsdClean(caches, stop);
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
            s.SsdWatch = cSWatch.Checked; s.SsdIntervalMin = (int)nSInt.Value; s.SsdWatchDays = (int)nSDays.Value; s.SsdWarnGbDay = (int)nSWarn.Value;
            s.SsdCleanStop = cSStop.Checked; s.SsdCleanCache = cSCache.Checked; s.HddKeep = cHdd.Checked; s.HddKeepSec = (int)nHdd.Value;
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
