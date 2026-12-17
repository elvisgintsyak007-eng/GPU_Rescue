using System;
using System.Drawing;
using System.Windows.Forms;

namespace GpuRescue
{
    /// <summary>Поле для записи сочетания клавиш: нажмите нужную комбинацию.</summary>
    class HotKeyBox : TextBox
    {
        public HotKeyDef Value;
        public HotKeyBox(HotKeyDef v) { Value = v; ReadOnly = true; Text = v.ToString(); Width = 200; BackColor = SystemColors.Window; ShortcutsEnabled = false; }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode, mod = keyData & Keys.Modifiers;
            if (key == Keys.Tab && mod == Keys.None) return base.ProcessCmdKey(ref msg, keyData);
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin) return true;
            uint m = 0;
            if ((mod & Keys.Control) != 0) m |= HotKeyDef.CTRL;
            if ((mod & Keys.Alt) != 0) m |= HotKeyDef.ALT;
            if ((mod & Keys.Shift) != 0) m |= HotKeyDef.SHIFT;
            if (m == 0) { System.Media.SystemSounds.Beep.Play(); return true; }   // обязательно нужен модификатор
            Value = new HotKeyDef(m, key); Text = Value.ToString();
            return true;
        }
    }

    /// <summary>Флажок с текстом, который переносится на следующую строку (обычный CheckBox обрезает длинный текст).</summary>
    class WrapCheck : TableLayoutPanel
    {
        readonly CheckBox box = new CheckBox { AutoSize = true, Margin = new Padding(3, 2, 0, 0) };
        readonly Label lbl = new Label { AutoSize = true, MaximumSize = new Size(465, 0), Margin = new Padding(0, 3, 3, 3) };
        public WrapCheck(string text, bool v)
        {
            AutoSize = true; ColumnCount = 2; RowCount = 1; Margin = new Padding(0, 1, 0, 1);
            box.Checked = v; lbl.Text = text;
            Controls.Add(box, 0, 0); Controls.Add(lbl, 1, 0);
            lbl.Click += delegate { box.Checked = !box.Checked; };
        }
        public bool Checked { get { return box.Checked; } set { box.Checked = value; } }
    }

    class SettingsForm : Form
    {
        readonly TrayApp app; readonly AppSettings s; readonly string oldLang;
        HotKeyBox hk1, hk2, hk3;
        Label gpuLbl;
        WrapCheck cGpu, cNv, cDeep, cTimers, cAspm, cKeep, cEnforce, cOnStart, cAuto, cSound, cNotify;
        ComboBox cbPlan, cbLang;

        public SettingsForm(TrayApp app, AppSettings cur)
        {
            this.app = app; s = cur; oldLang = cur.Language;
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96F, 96F);
            Font = new Font("Segoe UI", 9F);
            Text = Loc.T("f.title");
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(10);
            try { Icon = new Icon(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"), SystemInformation.IconSize); } catch { }

            FlowLayoutPanel root = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };

            gpuLbl = new Label { AutoSize = true, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), MaximumSize = new Size(520, 0), Margin = new Padding(3, 0, 3, 8), ForeColor = Color.FromArgb(76, 140, 0) };
            root.Controls.Add(gpuLbl);
            System.Windows.Forms.Timer gt = new System.Windows.Forms.Timer { Interval = 1000 };
            gt.Tick += delegate { string t = app.GpuLine; gpuLbl.Visible = t.Length > 0; gpuLbl.Text = t; };
            gt.Start(); FormClosed += delegate { gt.Stop(); gt.Dispose(); };
            { string t0 = app.GpuLine; gpuLbl.Visible = t0.Length > 0; gpuLbl.Text = t0; }

            // горячие клавиши
            hk1 = new HotKeyBox(s.HkDriver); hk2 = new HotKeyBox(s.HkPower); hk3 = new HotKeyBox(s.HkFull);
            TableLayoutPanel t1 = Table(2);
            AddRow(t1, Loc.T("l.hkDriver"), hk1); AddRow(t1, Loc.T("l.hkPower"), hk2); AddRow(t1, Loc.T("l.hkFull"), hk3);
            Label hint = new Label { Text = Loc.T("hint.hk"), AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(500, 0) };
            t1.Controls.Add(hint, 0, 3); t1.SetColumnSpan(hint, 2);
            root.Controls.Add(Group(Loc.T("g.hotkeys"), t1));

            // драйвер
            TableLayoutPanel t2 = Table(1);
            cNv = Check(Loc.T("c.nv"), s.RestartNvidiaApp);
            cDeep = Check(Loc.T("c.deep"), s.DeepRestart);
            t2.Controls.Add(cNv); t2.Controls.Add(cDeep);
            root.Controls.Add(Group(Loc.T("g.driver"), t2));

            // питание
            TableLayoutPanel t3 = Table(1);
            cbPlan = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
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
            root.Controls.Add(Group(Loc.T("g.power"), t3));

            // общее
            TableLayoutPanel t4 = Table(1);
            cAuto = Check(Loc.T("c.auto"), AutoStart.IsEnabled());
            cSound = Check(Loc.T("c.sound"), s.Sound);
            cGpu = Check(Loc.T("c.gpu"), s.ShowGpu);
            cNotify = Check(Loc.T("c.notify"), s.Notify);
            cbLang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            cbLang.Items.Add("English"); cbLang.Items.Add("Русский"); cbLang.SelectedIndex = s.Language == "ru" ? 1 : 0;
            FlowLayoutPanel lr = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
            lr.Controls.Add(new Label { Text = Loc.T("l.lang"), AutoSize = true, Margin = new Padding(3, 6, 3, 0) }); lr.Controls.Add(cbLang);
            t4.Controls.Add(cAuto); t4.Controls.Add(cSound); t4.Controls.Add(cNotify); t4.Controls.Add(cGpu); t4.Controls.Add(lr);
            root.Controls.Add(Group(Loc.T("g.general"), t4));

            // тесты и сервис
            FlowLayoutPanel tools = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
            tools.Controls.Add(Btn(Loc.T("b.testDriver"), delegate { app.DoDriver(); }));
            tools.Controls.Add(Btn(Loc.T("b.testPower"), delegate { app.DoPower(); }));
            tools.Controls.Add(Btn(Loc.T("b.win"), delegate { WinDiag(); }));
            tools.Controls.Add(Btn(Loc.T("b.log"), delegate { try { System.Diagnostics.Process.Start("notepad.exe", "\"" + Log.FilePath + "\""); } catch { } }));
            root.Controls.Add(tools);

            FlowLayoutPanel ok = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Width = 520, Margin = new Padding(0, 6, 0, 0) };
            Button bClose = Btn(Loc.T("b.close"), delegate { Close(); });
            Button bSave = Btn(Loc.T("b.save"), delegate { Save(); });
            ok.Controls.Add(bClose); ok.Controls.Add(bSave);
            root.Controls.Add(ok);
            AcceptButton = bSave; CancelButton = bClose;
            Controls.Add(root);
        }

        void Save()
        {
            HotKeyDef[] hs = { hk1.Value, hk2.Value, hk3.Value };
            if (hs[0].SameAs(hs[1]) || hs[0].SameAs(hs[2]) || hs[1].SameAs(hs[2])) { MessageBox.Show(this, Loc.T("m.dup"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            s.HkDriver = hk1.Value; s.HkPower = hk2.Value; s.HkFull = hk3.Value;
            s.RestartNvidiaApp = cNv.Checked; s.DeepRestart = cDeep.Checked; s.PlanKind = cbPlan.SelectedIndex;
            s.DisableTimers = cTimers.Checked; s.DisableAspm = cAspm.Checked; s.KeepAwake = cKeep.Checked;
            s.EnforcePlan = cEnforce.Checked; s.ApplyOnStart = cOnStart.Checked; s.Sound = cSound.Checked; s.Notify = cNotify.Checked; s.ShowGpu = cGpu.Checked; s.Language = cbLang.SelectedIndex == 1 ? "ru" : "en";

            if (cAuto.Checked != AutoStart.IsEnabled())
            {
                bool okA = cAuto.Checked ? AutoStart.Enable() : true;
                if (!cAuto.Checked) AutoStart.Disable();
                if (!okA) MessageBox.Show(this, Loc.T("m.autofail"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            string failed = app.ApplySettings(s.Clone());
            if (failed.Length > 0) MessageBox.Show(this, Loc.F("m.busy", failed), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else { Close(); if (s.Language != oldLang) app.ReopenSettings(); }
        }

        void WinDiag()
        {
            bool fixable; string report = KeyDiag.Inspect(out fixable);
            if (!fixable) { MessageBox.Show(this, report, Loc.T("d.title"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            DialogResult r = MessageBox.Show(this, report + "\n" + Loc.T("d.ask"), Loc.T("d.title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r == DialogResult.Yes) { KeyDiag.Fix(); MessageBox.Show(this, Loc.T("d.done"), Loc.T("d.title"), MessageBoxButtons.OK, MessageBoxIcon.Information); }
        }

        // ---- помощники ----
        static TableLayoutPanel Table(int cols)
        {
            TableLayoutPanel t = new TableLayoutPanel { AutoSize = true, ColumnCount = cols, Dock = DockStyle.Fill };
            if (cols == 1) t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            return t;
        }
        static void AddRow(TableLayoutPanel t, string label, Control c)
        {
            t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 12, 6) });
            t.Controls.Add(c);
        }
        static GroupBox Group(string title, Control inner)
        {
            GroupBox g = new GroupBox { Text = title, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 4, 8, 6), Width = 520, Margin = new Padding(0, 0, 0, 6) };
            inner.Dock = DockStyle.Fill; g.Controls.Add(inner); return g;
        }
        static WrapCheck Check(string text, bool v) { return new WrapCheck(text, v); }
        static Button Btn(string text, EventHandler h)
        {
            Button b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 2, 8, 2), Margin = new Padding(3) };
            b.Click += h; return b;
        }
    }
}
