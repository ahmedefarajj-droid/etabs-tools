using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EtabsTools
{
    static class Theme
    {
        public static readonly Color Navy = Color.FromArgb(22, 44, 74);
        public static readonly Color NavySub = Color.FromArgb(160, 184, 214);
        public static readonly Color Back = Color.FromArgb(242, 244, 248);
        public static readonly Color Card = Color.White;
        public static readonly Color Border = Color.FromArgb(222, 227, 234);
        public static readonly Color Text = Color.FromArgb(30, 36, 44);
        public static readonly Color Muted = Color.FromArgb(105, 115, 130);
        public static readonly Color Accent = Color.FromArgb(11, 107, 203);
        public static readonly Color Ok = Color.FromArgb(22, 128, 61);
        public static readonly Color Bad = Color.FromArgb(190, 40, 40);
        public static readonly Color Warn = Color.FromArgb(196, 110, 0);
        public static readonly Color UltTag = Color.FromArgb(225, 236, 252);
        public static readonly Color WrkTag = Color.FromArgb(225, 245, 233);
        public static readonly Color EnvTag = Color.FromArgb(243, 232, 252);

        public static Font F(float size, FontStyle s = FontStyle.Regular) => new Font("Segoe UI", size, s);

        public static Button Primary(string text, int w)
        {
            var b = new Button { Text = text, Width = w, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Accent, ForeColor = Color.White, Font = F(9.5f, FontStyle.Bold), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        public static Button Secondary(string text, int w, Color back, Color fore, Color border)
        {
            var b = new Button { Text = text, Width = w, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, Font = F(9.5f), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = border;
            return b;
        }
    }

    /// <summary>White card with a title and a thin border.</summary>
    class Card : Panel
    {
        public readonly Panel Body;
        public Card(string title, int width)
        {
            Width = width; BackColor = Theme.Card; Padding = new Padding(14, 10, 14, 12); Margin = new Padding(0, 0, 0, 12);
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            var t = new Label { Text = title, Font = Theme.F(10.5f, FontStyle.Bold), ForeColor = Theme.Text, AutoSize = true, Location = new Point(14, 10) };
            Body = new Panel { Location = new Point(14, 38), Width = width - 28, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Card };
            Controls.Add(t); Controls.Add(Body);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }

    public class CombosForm : Form
    {
        const string None = "(none)";
        readonly IComboTarget _builder;
        readonly string[] _cases;

        CheckedListBox _dList, _lList;
        readonly Dictionary<Role, ComboBox> _single = new Dictionary<Role, ComboBox>();
        TextBox _alpha;
        CheckBox _ult, _wrk, _wind, _seis, _earth, _temp, _special, _skipMirror, _replace;
        DataGridView _grid;
        Label _info, _counts, _updateLabel;
        Button _updateBtn;
        readonly HashSet<string> _off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // combos the user un-ticked
        bool _showingResults;
        string _inputError;

        public CombosForm(IComboTarget builder)
        {
            _builder = builder;
            _cases = builder.GetLoadCases();

            Text = "Load Combinations — ETABS Tools";
            Size = new Size(1240, 860);
            MinimumSize = new Size(1000, 640);
            StartPosition = FormStartPosition.CenterScreen;
            Font = Theme.F(9f);
            BackColor = Theme.Back;

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(14, 14, 14, 0), BackColor = Theme.Back };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 404));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            body.Controls.Add(BuildLeft(), 0, 0);
            body.Controls.Add(BuildRight(), 1, 0);

            Controls.Add(body);
            Controls.Add(BuildFooter());
            Controls.Add(BuildHeader());

            AutoDetect();
            RefreshPreview();
            Shown += (s, e) => { _grid.ClearSelection(); CheckUpdateSilently(); };
        }

        // ================================================================== layout
        Control BuildHeader()
        {
            var h = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = Theme.Navy };
            h.Controls.Add(new Label { Text = "Load Combinations", ForeColor = Color.White, AutoSize = true, Font = Theme.F(16f, FontStyle.Bold), Location = new Point(18, 8) });
            h.Controls.Add(new Label { Text = "ECP 203  •  ETABS Tools v" + AppInfo.Version + "  •  Created by " + AppInfo.Author, ForeColor = Theme.NavySub, AutoSize = true, Font = Theme.F(9f), Location = new Point(21, 40) });

            _updateBtn = Theme.Secondary("⟳  Check for updates", 170, Theme.Navy, Color.White, Theme.NavySub);
            _updateBtn.Margin = new Padding(10, 0, 0, 0);
            _updateBtn.Click += (s, e) => DoUpdate();
            _updateLabel = new Label { AutoSize = true, ForeColor = Theme.NavySub, Font = Theme.F(8.5f), Margin = new Padding(0, 10, 0, 0) };
            var right = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, Width = 420, Padding = new Padding(0, 16, 18, 0), BackColor = Theme.Navy, WrapContents = false };
            right.Controls.Add(_updateBtn); right.Controls.Add(_updateLabel);
            h.Controls.Add(right);
            return h;
        }

        Control BuildLeft()
        {
            var col = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Back, Margin = new Padding(0, 0, 12, 0) };
            const int W = 368;

            // ---- Load cases card
            var c1 = new Card("1   Load cases", W);
            var g = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Width = W - 28, BackColor = Theme.Card };
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            g.Controls.Add(Small("D  —  Dead loads"), 0, 0);
            g.Controls.Add(Small("L  —  Live"), 1, 0);
            _dList = CaseList(); _lList = CaseList();
            g.Controls.Add(_dList, 0, 1); g.Controls.Add(_lList, 1, 1);
            int row = 2, colIx = 0;
            foreach (var r in new[] { Role.Wx, Role.Wy, Role.RespX, Role.RespY, Role.E, Role.TPos, Role.TNeg })
            {
                var cell = new Panel { Width = (W - 28) / 2 - 6, Height = 50, Margin = new Padding(0, 6, 6, 0), BackColor = Theme.Card };
                cell.Controls.Add(new Label { Text = ComboDef.RoleText(r), Location = new Point(0, 0), AutoSize = true, ForeColor = Theme.Muted, Font = Theme.F(8.5f) });
                var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(0, 20), Width = cell.Width - 4, FlatStyle = FlatStyle.Flat };
                cb.Items.Add(None); cb.Items.AddRange(_cases); cb.SelectedIndex = 0;
                cb.SelectedIndexChanged += (s, e) => RefreshPreview();
                cell.Controls.Add(cb);
                _single[r] = cb;
                g.Controls.Add(cell, colIx, row);
                if (++colIx == 2) { colIx = 0; row++; }
            }
            c1.Body.Controls.Add(g);
            col.Controls.Add(c1);

            // ---- Options card
            var c2 = new Card("2   Options", W);
            var o = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Width = W - 28, BackColor = Theme.Card };
            o.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); o.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            var ap = new Panel { Height = 34, Width = W - 28, BackColor = Theme.Card, Margin = new Padding(0, 0, 0, 6) };
            ap.Controls.Add(new Label { Text = "α  live-load factor in seismic combos", AutoSize = true, Location = new Point(0, 8), ForeColor = Theme.Text });
            _alpha = new TextBox { Width = 70, Location = new Point(262, 4), Font = Theme.F(10f), TextAlign = HorizontalAlignment.Center, BorderStyle = BorderStyle.FixedSingle };
            _alpha.TextChanged += (s, e) => RefreshPreview();
            ap.Controls.Add(_alpha);
            o.Controls.Add(ap, 0, 0); o.SetColumnSpan(ap, 2);

            _ult = Toggle("Ultimate", true); _wrk = Toggle("Working", true);
            _wind = Toggle("Wind", true); _seis = Toggle("Seismic", true);
            _earth = Toggle("Earth / water (E)", false); _temp = Toggle("Temperature", false);
            _special = Toggle("Seismic + earth (special)", true); _skipMirror = Toggle("Skip  − RESP  duplicates", true);
            _replace = Toggle("Replace existing names", true);
            var toggles = new[] { _ult, _wrk, _wind, _seis, _earth, _temp, _special, _skipMirror, _replace };
            for (int i = 0; i < toggles.Length; i++) o.Controls.Add(toggles[i], i % 2, 1 + i / 2);
            c2.Body.Controls.Add(o);
            col.Controls.Add(c2);

            var tip = new Label
            {
                Text = "−RESP combos give the same results as +RESP in ETABS (spectrum results are ±), so they are skipped by default.",
                ForeColor = Theme.Muted, Font = Theme.F(8.25f), MaximumSize = new Size(W, 0), AutoSize = true, Margin = new Padding(2, 0, 0, 0)
            };
            col.Controls.Add(tip);
            return col;
        }

        Control BuildRight()
        {
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Padding = new Padding(14, 46, 14, 14) };
            card.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, card.Width - 1, card.Height - 1); };
            card.Controls.Add(new Label { Text = "3   Preview", Font = Theme.F(10.5f, FontStyle.Bold), ForeColor = Theme.Text, AutoSize = true, Location = new Point(14, 12) });
            _counts = new Label { AutoSize = true, ForeColor = Theme.Muted, Location = new Point(120, 15), Font = Theme.F(9f) };
            card.Controls.Add(_counts);
            var none = LinkButton("Select none"); none.Click += (s, e) => SetAll(false);
            var all = LinkButton("Select all"); all.Click += (s, e) => SetAll(true);
            var ultOnly = LinkButton("Ultimate only"); ultOnly.Click += (s, e) => SetWhere(n => n.StartsWith("ULT") || n == ComboBuilder.EnvUlt);
            var wrkOnly = LinkButton("Working only"); wrkOnly.Click += (s, e) => SetWhere(n => n.StartsWith("WRK") || n == ComboBuilder.EnvWrk);
            var btns = new FlowLayoutPanel { Anchor = AnchorStyles.Top | AnchorStyles.Right, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false, BackColor = Theme.Card };
            btns.Controls.AddRange(new Control[] { none, all, wrkOnly, ultOnly });
            card.Controls.Add(btns);
            card.Resize += (s, e) => btns.Location = new Point(card.Width - btns.Width - 14, 8);

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, BorderStyle = BorderStyle.None,
                BackgroundColor = Theme.Card, GridColor = Theme.Border, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, EnableHeadersVisualStyles = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, ColumnHeadersHeight = 34,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
            };
            _grid.RowTemplate.Height = 28;
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Back;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            _grid.ColumnHeadersDefaultCellStyle.Font = Theme.F(8.75f, FontStyle.Bold);
            _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 230, 250);
            _grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            _grid.DefaultCellStyle.ForeColor = Theme.Text;
            _grid.DefaultCellStyle.Font = Theme.F(9.25f);
            _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Use", HeaderText = "", FillWeight = 5 });
            _grid.Columns.Add("Name", "NAME"); _grid.Columns.Add("Type", "TYPE"); _grid.Columns.Add("Combo", "COMBINATION"); _grid.Columns.Add("Status", "STATUS");
            _grid.Columns["Name"].FillWeight = 13; _grid.Columns["Type"].FillWeight = 8; _grid.Columns["Combo"].FillWeight = 50; _grid.Columns["Status"].FillWeight = 24;
            foreach (var cn in new[] { "Name", "Type", "Combo", "Status" }) _grid.Columns[cn].ReadOnly = true;
            _grid.Columns["Name"].DefaultCellStyle.Font = Theme.F(9.25f, FontStyle.Bold);
            _grid.Columns["Type"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _grid.Columns["Type"].DefaultCellStyle.Font = Theme.F(8f, FontStyle.Bold);
            // a tick changes immediately (not when the cell loses focus)
            _grid.CurrentCellDirtyStateChanged += (s, e) => { if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            _grid.CellValueChanged += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 0 || _showingResults) return;
                string n = (string)_grid.Rows[e.RowIndex].Cells["Name"].Value;
                if ((bool)(_grid.Rows[e.RowIndex].Cells[0].Value ?? false)) _off.Remove(n); else _off.Add(n);
                UpdateCounts();
            };
            card.Controls.Add(_grid);
            return card;
        }

        Control BuildFooter()
        {
            var f = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = Theme.Back };
            var create = Theme.Primary("Create in ETABS", 170);
            create.Click += (s, e) => DoCreate();
            var close = Theme.Secondary("Close", 100, Color.White, Theme.Text, Theme.Border);
            close.Click += (s, e) => Close();
            _info = new Label { AutoSize = true, Font = Theme.F(9.5f), Location = new Point(18, 24) };
            f.Controls.Add(create); f.Controls.Add(close); f.Controls.Add(_info);
            f.Resize += (s, e) =>
            {
                create.Location = new Point(f.Width - create.Width - 14, 14);
                close.Location = new Point(create.Left - close.Width - 10, 14);
            };
            return f;
        }

        static Label Small(string t) => new Label { Text = t, AutoSize = true, ForeColor = Theme.Muted, Font = Theme.F(8.5f), Margin = new Padding(0, 0, 0, 3) };

        CheckedListBox CaseList()
        {
            var l = new CheckedListBox { Width = 164, Height = 124, CheckOnClick = true, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 0, 6, 4), Font = Theme.F(9f) };
            l.Items.AddRange(_cases);
            // ItemCheck fires before the check changes, so refresh after it. Skip while the form is
            // still being built (AutoDetect ticks items before the window exists).
            l.ItemCheck += (s, e) => { if (IsHandleCreated) BeginInvoke((Action)RefreshPreview); };
            return l;
        }

        CheckBox Toggle(string t, bool v)
        {
            var c = new CheckBox { Text = t, Checked = v, AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(0, 4, 0, 4), Cursor = Cursors.Hand };
            c.CheckedChanged += (s, e) => RefreshPreview();
            return c;
        }

        // ================================================================== logic
        /// <summary>Pre-selects load cases by common names. The user should always review it.</summary>
        void AutoDetect()
        {
            for (int i = 0; i < _cases.Length; i++)
            {
                string n = Norm(_cases[i]);
                if (n == "DEAD" || n == "D" || n == "DL" || n.Contains("COVER") || n.Contains("WALL") || n.Contains("STAIR") ||
                    n == "SDL" || n.Contains("SUPERDEAD") || n.Contains("FINISH"))
                    _dList.SetItemChecked(i, true);
                if (n == "LIVE" || n == "L" || n == "LL" || n.StartsWith("LIVE"))
                    _lList.SetItemChecked(i, true);
            }
            Pick(Role.Wx, "WX", "WINDX");
            Pick(Role.Wy, "WY", "WINDY");
            Pick(Role.RespX, "RESPX", "RSX", "SPECX");
            Pick(Role.RespY, "RESPY", "RSY", "SPECY");
            Pick(Role.E, "EARTH", "EP", "SOIL", "WATER", "E");
            Pick(Role.TPos, "T+", "TEMP+", "TPOS", "T(+)");
            Pick(Role.TNeg, "T-", "TEMP-", "TNEG", "T(-)");

            _wind.Checked = _single[Role.Wx].SelectedIndex > 0 || _single[Role.Wy].SelectedIndex > 0;
            _earth.Checked = _single[Role.E].SelectedIndex > 0;
            _temp.Checked = _single[Role.TPos].SelectedIndex > 0 || _single[Role.TNeg].SelectedIndex > 0;
        }

        static string Norm(string s) => s.ToUpperInvariant().Replace(" ", "").Replace("_", "");

        void Pick(Role r, params string[] keys)
        {
            var cb = _single[r];
            foreach (var k in keys)
                for (int i = 0; i < _cases.Length; i++)
                    if (Norm(_cases[i]) == Norm(k)) { cb.SelectedIndex = i + 1; return; }
        }

        ComboOptions Options(out string alphaError)
        {
            alphaError = null;
            var o = new ComboOptions
            {
                Ultimate = _ult.Checked, Working = _wrk.Checked, Wind = _wind.Checked, Seismic = _seis.Checked,
                Earth = _earth.Checked, Temp = _temp.Checked, Special = _special.Checked, SkipRsMirrors = _skipMirror.Checked
            };
            double a;
            string txt = (_alpha.Text ?? "").Trim().Replace(',', '.');
            if (!double.TryParse(txt, NumberStyles.Float, CultureInfo.InvariantCulture, out a) || a <= 0 || a > 1)
                alphaError = "Enter α (0 < α ≤ 1)";
            else o.Alpha = a;
            return o;
        }

        Dictionary<Role, List<string>> Map()
        {
            var m = new Dictionary<Role, List<string>>
            {
                [Role.D] = _dList.CheckedItems.Cast<string>().ToList(),
                [Role.L] = _lList.CheckedItems.Cast<string>().ToList()
            };
            foreach (var kv in _single)
                m[kv.Key] = kv.Value.SelectedIndex > 0 ? new List<string> { (string)kv.Value.SelectedItem } : new List<string>();
            return m;
        }

        List<string> Validate(List<ComboDef> combos, Dictionary<Role, List<string>> map, string alphaError)
        {
            var errs = new List<string>();
            foreach (var r in combos.SelectMany(c => c.Terms.Select(t => t.Role)).Distinct())
                if (map[r].Count == 0) errs.Add("Select a load case for " + ComboDef.RoleText(r));
            if (alphaError != null && combos.Any(c => c.Terms.Any(t => t.TimesAlpha))) errs.Add(alphaError);
            var both = map[Role.D].Intersect(map[Role.L], StringComparer.OrdinalIgnoreCase).ToList();
            if (both.Count > 0) errs.Add("In both D and L: " + string.Join(", ", both));
            return errs;
        }

        string WithAlpha(string f, ComboOptions o, string aErr) =>
            aErr == null ? f.Replace("α", "(" + o.Alpha.ToString("0.###", CultureInfo.InvariantCulture) + ")") : f;

        void AddRow(string name, string type, string formula, string status, Color statusColor)
        {
            int i = _grid.Rows.Add(!_off.Contains(name), name, type, formula, status);
            var tc = _grid.Rows[i].Cells["Type"].Style;
            tc.BackColor = type == "ULT" ? Theme.UltTag : type == "WRK" ? Theme.WrkTag : Theme.EnvTag;
            tc.SelectionBackColor = tc.BackColor;
            tc.ForeColor = type == "ULT" ? Theme.Accent : type == "WRK" ? Theme.Ok : Color.FromArgb(120, 60, 170);
            tc.SelectionForeColor = tc.ForeColor;
            _grid.Rows[i].Cells["Status"].Style.ForeColor = statusColor;
        }

        static Button LinkButton(string t)
        {
            var b = new Button { Text = t, AutoSize = true, FlatStyle = FlatStyle.Flat, ForeColor = Theme.Accent, BackColor = Theme.Card, Font = Theme.F(8.75f), Cursor = Cursors.Hand, Margin = new Padding(2, 0, 2, 0) };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Theme.UltTag;
            return b;
        }

        IEnumerable<string> GridNames() => _grid.Rows.Cast<DataGridViewRow>().Select(r => (string)r.Cells["Name"].Value);

        void SetAll(bool on) => SetWhere(n => on);

        /// <summary>Ticks the rows whose name passes the test and un-ticks the rest.</summary>
        void SetWhere(Func<string, bool> keep)
        {
            if (_showingResults) RefreshPreview();
            foreach (var n in GridNames().ToList()) { if (keep(n)) _off.Remove(n); else _off.Add(n); }
            _showingResults = true;   // block CellValueChanged while we set values
            foreach (DataGridViewRow r in _grid.Rows) r.Cells[0].Value = !_off.Contains((string)r.Cells["Name"].Value);
            _showingResults = false;
            UpdateCounts();
        }

        void UpdateCounts()
        {
            var names = GridNames().ToList();
            var on = names.Where(n => !_off.Contains(n)).ToList();
            int u = on.Count(n => n.StartsWith("ULT")), w = on.Count(n => n.StartsWith("WRK")), e = on.Count(n => n.StartsWith("ENV"));
            _counts.Text = on.Count + " of " + names.Count + " selected   •   " + u + " ULT  •  " + w + " WRK  •  " + e + " ENV";
            int sel = u + w;
            if (_inputError != null) { _info.ForeColor = Theme.Bad; _info.Text = "⚠  " + _inputError; }
            else if (sel == 0) { _info.ForeColor = Theme.Bad; _info.Text = "⚠  Nothing selected"; }
            else { _info.ForeColor = Theme.Ok; _info.Text = "✓  Ready to create " + sel + " combinations" + (e > 0 ? " + " + e + " envelope" + (e > 1 ? "s" : "") : ""); }
        }

        void RefreshPreview()
        {
            if (_grid == null || _alpha == null) return;
            string aErr;
            var o = Options(out aErr);
            var combos = ComboFilter.Select(o);
            var errs = Validate(combos, Map(), aErr);

            _showingResults = true;
            _grid.SuspendLayout();
            _grid.Rows.Clear();
            foreach (var c in combos)
                AddRow(c.Name, c.IsUltimate ? "ULT" : "WRK", WithAlpha(c.Formula, o, aErr), "", Theme.Muted);
            if (combos.Any(c => c.IsUltimate)) AddRow(ComboBuilder.EnvUlt, "ENV", "Envelope of all ultimate combos", "", Theme.Muted);
            if (combos.Any(c => !c.IsUltimate)) AddRow(ComboBuilder.EnvWrk, "ENV", "Envelope of all working combos", "", Theme.Muted);
            _grid.ResumeLayout();
            _grid.ClearSelection();

            _showingResults = false;
            _inputError = errs.Count > 0 ? errs[0] : null;
            UpdateCounts();
        }

        void DoCreate()
        {
            string aErr;
            var o = Options(out aErr);
            if (_showingResults) { RefreshPreview(); }
            var combos = ComboFilter.Select(o).Where(c => !_off.Contains(c.Name)).ToList();
            bool envU = combos.Any(c => c.IsUltimate) && !_off.Contains(ComboBuilder.EnvUlt);
            bool envW = combos.Any(c => !c.IsUltimate) && !_off.Contains(ComboBuilder.EnvWrk);
            var map = Map();
            var errs = Validate(combos, map, aErr);
            if (errs.Count > 0) { MessageBox.Show(string.Join("\n", errs), "Check inputs", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (combos.Count == 0) { MessageBox.Show("No combinations are ticked.", "Load Combinations"); return; }

            int envCount = (envU ? 1 : 0) + (envW ? 1 : 0);
            if (MessageBox.Show("Create " + combos.Count + " combinations" + (envCount > 0 ? " + " + envCount + " envelope(s)" : "") + " in the ETABS model?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            Cursor = Cursors.WaitCursor;
            List<ComboResult> res;
            try { res = _builder.Create(combos, map, o.Alpha, _replace.Checked, envU, envW); }
            finally { Cursor = Cursors.Default; }

            _showingResults = true;
            _grid.Rows.Clear();
            foreach (var r in res)
            {
                string type = r.Name.StartsWith("ENV") ? "ENV" : r.Name.StartsWith("ULT") ? "ULT" : "WRK";
                var col = r.Ok ? Theme.Ok : r.Status.StartsWith("Skipped") ? Theme.Warn : Theme.Bad;
                AddRow(r.Name, type, WithAlpha(r.Formula, o, null), (r.Ok ? "✓  " : "✗  ") + r.Status, col);
            }
            int ok = res.Count(r => r.Ok), bad = res.Count - ok;
            _info.ForeColor = bad == 0 ? Theme.Ok : Theme.Bad;
            _info.Text = bad == 0 ? "✓  " + ok + " created in ETABS" : "⚠  " + ok + " created, " + bad + " not created — see Status";
        }

        // ================================================================== update
        void CheckUpdateSilently()
        {
            if (!UpdateService.IsConfigured) { _updateLabel.Text = "v" + AppInfo.Version; return; }
            Task.Run(() =>
            {
                try { return UpdateService.CheckForUpdate(); } catch { return null; }
            }).ContinueWith(t =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() =>
                {
                    if (t.Result != null) { _updateLabel.Text = "New version " + t.Result + " available"; _updateLabel.ForeColor = Color.FromArgb(255, 210, 120); _updateBtn.Text = "⬇  Update now"; }
                    else _updateLabel.Text = "Up to date  •  v" + AppInfo.Version;
                }));
            });
        }

        void DoUpdate()
        {
            if (!UpdateService.IsConfigured)
            {
                MessageBox.Show("The update source (GitHub repository) is not set up yet in this version.", "Update", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Cursor = Cursors.WaitCursor;
            try
            {
                string v = UpdateService.CheckForUpdate();
                if (v == null) { MessageBox.Show("You already have the latest version (v" + AppInfo.Version + ").", "Update"); return; }
                if (MessageBox.Show("Version " + v + " is available (you have v" + AppInfo.Version + ").\n\nDownload it now?\n" +
                                    "It installs automatically after you close ETABS.", "Update",
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                UpdateService.DownloadAndScheduleInstall();
                MessageBox.Show("Update downloaded.\n\nClose ETABS — the update installs by itself, then open ETABS again.", "Update",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Update failed:\n" + ex.Message, "Update", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { Cursor = Cursors.Default; }
        }
    }
}
