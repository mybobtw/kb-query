using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KbQuery_x64
{
    class Item
    {
        public string KB;
        public DateTime? Date;
        public bool Qfe, Wua;
        public string Desc = "";
    }

    class QueryResult
    {
        public Dictionary<string, Item> Items = new Dictionary<string, Item>();
        public List<string> Warnings = new List<string>();
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool created;
            using (var m = new System.Threading.Mutex(true, @"Local\KbQuery_x64_Single", out created))
            {
                if (!created)
                {
                    MessageBox.Show("程式已在執行中（請至系統匣開啟）。", "Windows KB 更新查詢");
                    return;
                }
                bool tray = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
                Application.Run(new MainForm(tray));
            }
        }
    }

    class MainForm : Form
    {
        static readonly Regex KbRx = new Regex(@"KB\d+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "KbQuery_x64";

        static readonly Color CBlue = Color.FromArgb(0, 120, 215);
        static readonly Color CGreen = Color.FromArgb(16, 124, 16);
        static readonly Color COrange = Color.FromArgb(202, 81, 0);
        static readonly Color CPurple = Color.FromArgb(104, 33, 122);
        static readonly Color CTeal = Color.FromArgb(0, 128, 128);
        static readonly Color CGray = Color.FromArgb(96, 96, 96);

        Label lblSys, lblStatus;
        TextBox txtSearch, txtBatch, txtResult;
        Button btnCompare, btnRefresh, btnExport;
        CheckBox chkBoot;
        DataGridView grid;
        DataTable table;
        DataView view;
        Dictionary<string, Item> all = new Dictionary<string, Item>();
        NotifyIcon notify;
        bool loading, startHidden;

        static Font UiFont(FontStyle style)
        {
            return new Font("Microsoft JhengHei UI", 14f, style, GraphicsUnit.Pixel);
        }

        static string BuildVersion()
        {
            try
            {
                string v = FileVersionInfo.GetVersionInfo(Application.ExecutablePath).ProductVersion;
                return string.IsNullOrEmpty(v) || v.StartsWith("0.0.0") ? "dev" : v;
            }
            catch { return "dev"; }
        }

        public MainForm(bool startInTray)
        {
            startHidden = startInTray;
            Font = UiFont(FontStyle.Regular);
            Text = "Windows KB 更新查詢  v" + BuildVersion();
            Size = new Size(1100, 800);
            StartPosition = FormStartPosition.CenterScreen;
            try
            {
                using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
                using (var src = new Bitmap(s))
                using (var bmp = new Bitmap(src, new Size(32, 32)))
                    Icon = Icon.FromHandle(bmp.GetHicon());
            }
            catch { }

            BuildUi();
            BuildTray();
            lblSys.Text = ReadSystemInfo();
            chkBoot.Checked = GetAutoStart();

            var boot = new System.Windows.Forms.Timer { Interval = 300 };
            boot.Tick += async delegate { boot.Stop(); boot.Dispose(); await StartupAsync(); };
            boot.Start();
        }

        // 開機隱藏至系統匣：不讓表單在啟動時顯示
        protected override void SetVisibleCore(bool value)
        {
            if (startHidden)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            notify.Visible = false;
            notify.Dispose();
            base.OnFormClosed(e);
        }

        void ShowMain()
        {
            startHidden = false;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        void BuildTray()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("開啟主視窗", null, delegate { ShowMain(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("結束", null, delegate { Close(); });
            notify = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = "Windows KB 更新查詢", ContextMenuStrip = menu, Visible = true };
            notify.DoubleClick += delegate { ShowMain(); };
        }

        // ---------- UI ----------
        static Button MakeBtn(string text, Color c)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlatStyle = FlatStyle.Flat,
                BackColor = c,
                ForeColor = Color.White,
                UseVisualStyleBackColor = false,
                Padding = new Padding(8, 2, 8, 2),
                Margin = new Padding(0, 0, 8, 0)
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        static Label MakeLbl(string text, Color back, Color fore)
        {
            return new Label { Text = text, AutoSize = true, BackColor = back, ForeColor = fore, Padding = new Padding(6, 3, 6, 3), Margin = new Padding(0, 4, 6, 4) };
        }

        void BuildUi()
        {
            Controls.Add(BuildQueryPanel());
        }

        Control BuildQueryPanel()
        {
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(8) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 180));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            lblSys = new Label { AutoSize = true, Font = UiFont(FontStyle.Bold), Anchor = AnchorStyles.Left, Margin = new Padding(8, 0, 0, 0), ForeColor = Color.FromArgb(26, 61, 124) };
            var head = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 0, 0, 6) };
            try
            {
                using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
                    if (s != null)
                        head.Controls.Add(new PictureBox { Image = Image.FromStream(s), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(48, 48) });
            }
            catch { }
            head.Controls.Add(lblSys);
            root.Controls.Add(head, 0, 0);

            var searchRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            searchRow.Controls.Add(MakeLbl("關鍵字篩選（KB 或描述）", Color.FromArgb(222, 236, 249), Color.FromArgb(26, 61, 124)));
            txtSearch = new TextBox { Width = 320 };
            txtSearch.TextChanged += delegate { ApplyFilter(); };
            searchRow.Controls.Add(txtSearch);
            root.Controls.Add(searchRow, 0, 1);

            var box = new GroupBox { Text = "批次比對（貼上多個 KB，以逗號、空白或換行分隔）", Dock = DockStyle.Fill, ForeColor = COrange };
            var inner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, ForeColor = SystemColors.ControlText };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            txtBatch = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, AcceptsReturn = true };
            btnCompare = MakeBtn("比對 >>", COrange);
            btnCompare.Anchor = AnchorStyles.None;
            btnCompare.Click += delegate { Compare(); };
            txtResult = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
            inner.Controls.Add(txtBatch, 0, 0);
            inner.Controls.Add(btnCompare, 1, 0);
            inner.Controls.Add(txtResult, 2, 0);
            box.Controls.Add(inner);
            root.Controls.Add(box, 0, 2);

            table = new DataTable();
            table.Columns.Add("KB", typeof(string));
            table.Columns.Add("InstalledOn", typeof(DateTime));
            table.Columns.Add("Source", typeof(string));
            table.Columns.Add("Description", typeof(string));
            view = new DataView(table) { Sort = "InstalledOn DESC" };

            grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoGenerateColumns = false,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = SystemColors.Window,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                DataSource = view
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = CTeal;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            AddCol("KB", "KB編號", 130, DataGridViewAutoSizeColumnMode.None, null);
            AddCol("InstalledOn", "安裝日期", 130, DataGridViewAutoSizeColumnMode.None, "yyyy-MM-dd");
            AddCol("Source", "來源（QFE / WUA）", 190, DataGridViewAutoSizeColumnMode.None, null);
            AddCol("Description", "更新描述", 100, DataGridViewAutoSizeColumnMode.Fill, null);
            root.Controls.Add(grid, 0, 3);

            var bottom = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
            btnRefresh = MakeBtn("重新整理", CBlue);
            btnRefresh.Click += delegate { Reload(); };
            btnExport = MakeBtn("匯出 CSV", CGreen);
            btnExport.Click += delegate { ExportCsv(); };
            chkBoot = new CheckBox { Text = "隨 Windows 開機自動啟動（隱藏至系統匣）", AutoSize = true, ForeColor = CPurple, Margin = new Padding(12, 6, 0, 0) };
            chkBoot.Click += delegate
            {
                try { SetAutoStart(chkBoot.Checked); }
                catch (Exception ex)
                {
                    chkBoot.Checked = GetAutoStart();
                    MessageBox.Show(this, "設定失敗：" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            lblStatus = new Label { AutoSize = true, Margin = new Padding(12, 6, 0, 0), ForeColor = CGray };
            bottom.Controls.Add(btnRefresh);
            bottom.Controls.Add(btnExport);
            bottom.Controls.Add(chkBoot);
            bottom.Controls.Add(lblStatus);
            root.Controls.Add(bottom, 0, 4);
            return root;
        }

        void AddCol(string prop, string header, int width, DataGridViewAutoSizeColumnMode mode, string fmt)
        {
            var c = new DataGridViewTextBoxColumn
            {
                DataPropertyName = prop,
                HeaderText = header,
                Width = width,
                AutoSizeMode = mode,
                SortMode = DataGridViewColumnSortMode.Automatic
            };
            if (fmt != null) c.DefaultCellStyle.Format = fmt;
            grid.Columns.Add(c);
        }

        // ---------- 開機自動啟動 ----------
        static bool GetAutoStart()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue(RunName) != null;
            }
            catch { return false; }
        }

        static void SetAutoStart(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray");
                else k.DeleteValue(RunName, false);
            }
        }

        // ---------- 啟動環境檢查 ----------
        async Task StartupAsync()
        {
            Task<bool> q = RunQuery();
            List<string[]> issues = await Task.Run(() => CheckEnv());
            if (issues.Count > 0) ShowEnvDialog(issues);
            await q;
        }

        // 每項 { 說明, 安裝／修復指令 }
        static List<string[]> CheckEnv()
        {
            var l = new List<string[]>();
            if (!Environment.Is64BitOperatingSystem)
                l.Add(new[] { "此程式為 x64 版本，需要 64 位元 Windows。", "" });
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Caption FROM Win32_OperatingSystem"))
                using (var c = s.Get())
                    foreach (ManagementBaseObject o in c) o.Dispose();
            }
            catch (Exception ex)
            {
                l.Add(new[] { "WMI 無法使用，QFE 查詢將失敗（" + ex.Message + "）。",
                    "Start-Service winmgmt   # 需以系統管理員身分執行\r\nwinmgmt /verifyrepository\r\nDISM /Online /Cleanup-Image /RestoreHealth" });
            }
            if (Type.GetTypeFromProgID("Microsoft.Update.Session") == null)
                l.Add(new[] { "找不到 Windows Update Agent（Microsoft.Update.Session），WUA 歷史查詢將失敗。",
                    "DISM /Online /Cleanup-Image /RestoreHealth\r\nsfc /scannow   # 皆需以系統管理員身分執行" });
            return l;
        }

        void ShowEnvDialog(List<string[]> issues)
        {
            var msg = new StringBuilder();
            var cmds = new StringBuilder();
            foreach (var i in issues)
            {
                msg.AppendLine("• " + i[0]);
                if (i[1].Length > 0) { cmds.AppendLine("# " + i[0]); cmds.AppendLine(i[1]); cmds.AppendLine(); }
            }
            using (var f = new Form { Text = "環境檢查", Font = UiFont(FontStyle.Regular), StartPosition = FormStartPosition.CenterScreen, Size = new Size(760, 460), TopMost = true, Icon = Icon })
            {
                var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(10) };
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                t.Controls.Add(new Label { Text = "偵測到缺少必要的元件或服務：", AutoSize = true, BackColor = COrange, ForeColor = Color.White, Padding = new Padding(6, 3, 6, 3) }, 0, 0);
                t.Controls.Add(new Label { Text = msg.ToString(), AutoSize = true, MaximumSize = new Size(700, 0), Padding = new Padding(0, 6, 0, 6) }, 0, 1);
                var tb = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Text = cmds.Length > 0 ? "請在 PowerShell（系統管理員）執行：\r\n\r\n" + cmds : "（無可用的安裝指令）" };
                t.Controls.Add(tb, 0, 2);
                var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
                var copy = MakeBtn("複製指令", CBlue);
                copy.Click += delegate { try { Clipboard.SetText(tb.Text); } catch { } };
                var close = MakeBtn("關閉", CGray);
                close.Click += delegate { f.Close(); };
                row.Controls.Add(copy);
                row.Controls.Add(close);
                t.Controls.Add(row, 0, 3);
                f.Controls.Add(t);
                f.ShowDialog();
            }
        }

        // ---------- 系統版本 ----------
        static string ReadSystemInfo()
        {
            try
            {
                using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (k == null) return "系統版本：無法讀取";
                    string name = Convert.ToString(k.GetValue("ProductName"));
                    string ver = Convert.ToString(k.GetValue("DisplayVersion") ?? k.GetValue("ReleaseId"));
                    string build = Convert.ToString(k.GetValue("CurrentBuild"));
                    string ubr = Convert.ToString(k.GetValue("UBR"));
                    int b;
                    // Win11 的 ProductName 仍可能寫 "Windows 10"，以 build 號校正
                    if (int.TryParse(build, out b) && b >= 22000 && name.StartsWith("Windows 10"))
                        name = "Windows 11" + name.Substring("Windows 10".Length);
                    return string.Format("{0}　版本 {1}　組建 {2}.{3}", name, ver, build, ubr);
                }
            }
            catch (Exception ex)
            {
                return "系統版本：讀取失敗（" + ex.Message + "）";
            }
        }

        // ---------- 查詢 ----------
        async void Reload()
        {
            await RunQuery();
        }

        void SetBusy(bool busy)
        {
            btnRefresh.Enabled = btnExport.Enabled = btnCompare.Enabled = !busy;
        }

        // 回傳 false 表示已有查詢進行中而略過
        async Task<bool> RunQuery()
        {
            if (loading) return false;
            loading = true;
            SetBusy(true);
            lblStatus.Text = "查詢中...";
            QueryResult res;
            try { res = await Task.Run(() => Query()); }
            catch (Exception ex) { res = new QueryResult(); res.Warnings.Add(ex.Message); }

            all = res.Items;
            table.BeginLoadData();
            table.Clear();
            foreach (var it in all.Values)
                table.Rows.Add(it.KB, it.Date.HasValue ? (object)it.Date.Value : DBNull.Value, SrcText(it), it.Desc);
            table.EndLoadData();
            ApplyFilter();

            loading = false;
            SetBusy(false);
            if (res.Warnings.Count > 0)
                lblStatus.Text += "　⚠ " + string.Join("；", res.Warnings);
            return true;
        }

        static string SrcText(Item it)
        {
            return it.Qfe && it.Wua ? "QFE + WUA" : (it.Qfe ? "QFE" : "WUA");
        }

        static QueryResult Query()
        {
            var r = new QueryResult();

            // 1) QFE
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT HotFixID, Description, InstalledOn FROM Win32_QuickFixEngineering"))
                using (var coll = s.Get())
                {
                    foreach (ManagementBaseObject o in coll)
                    {
                        try
                        {
                            var m = KbRx.Match(Convert.ToString(o["HotFixID"]) ?? "");
                            if (!m.Success) continue;
                            object d = o["InstalledOn"];
                            DateTime? dt = d is DateTime ? (DateTime?)(DateTime)d : ParseDate(d == null ? null : d.ToString());
                            Merge(r.Items, m.Value, dt, Convert.ToString(o["Description"]), true);
                        }
                        catch { }
                        finally { o.Dispose(); }
                    }
                }
            }
            catch (Exception ex) { r.Warnings.Add("QFE 失敗：" + ex.Message); }

            // 2) WUA 歷史（晚期繫結，不需 Interop DLL）
            try
            {
                Type t = Type.GetTypeFromProgID("Microsoft.Update.Session");
                if (t == null) throw new InvalidOperationException("找不到 Microsoft.Update.Session");
                dynamic session = Activator.CreateInstance(t);
                dynamic searcher = session.CreateUpdateSearcher();
                int total = (int)searcher.GetTotalHistoryCount();
                if (total > 0)
                {
                    dynamic hist = searcher.QueryHistory(0, total);
                    int n = (int)hist.Count;
                    for (int i = 0; i < n; i++)
                    {
                        try
                        {
                            dynamic e = hist[i];
                            if ((int)e.ResultCode != 2) continue;
                            string title = (string)e.Title ?? "";
                            DateTime? dt = null;
                            try
                            {
                                DateTime d = ((DateTime)e.Date).ToLocalTime();
                                if (d.Year > 1990) dt = d;
                            }
                            catch { }
                            foreach (Match m in KbRx.Matches(title))
                                Merge(r.Items, m.Value, dt, title, false);
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex) { r.Warnings.Add("WUA 失敗：" + ex.Message); }

            return r;
        }

        static void Merge(Dictionary<string, Item> dict, string kbRaw, DateTime? date, string desc, bool qfe)
        {
            string kb = kbRaw.ToUpperInvariant();
            Item it;
            if (!dict.TryGetValue(kb, out it)) { it = new Item { KB = kb }; dict[kb] = it; }
            if (qfe) it.Qfe = true; else it.Wua = true;
            if (date.HasValue && (!it.Date.HasValue || date.Value > it.Date.Value)) it.Date = date;
            // WUA 標題較完整，優先；否則用 QFE 描述
            if (!string.IsNullOrWhiteSpace(desc) && (!qfe || string.IsNullOrEmpty(it.Desc))) it.Desc = desc.Trim();
        }

        static DateTime? ParseDate(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim();
            try
            {
                if (Regex.IsMatch(s, "^[0-9A-Fa-f]{16}$"))
                    return DateTime.FromFileTimeUtc(Convert.ToInt64(s, 16)).ToLocalTime();
                DateTime d;
                if (DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.None, out d) ||
                    DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                    return d.Year > 1990 ? (DateTime?)d : null;
            }
            catch { }
            return null;
        }

        // ---------- 篩選 / 比對 ----------
        void ApplyFilter()
        {
            string q = txtSearch.Text.Trim();
            if (q.Length == 0) view.RowFilter = "";
            else
            {
                var sb = new StringBuilder();
                foreach (char c in q)
                {
                    if (c == '\'') sb.Append("''");
                    else if (c == '[' || c == ']' || c == '*' || c == '%') sb.Append('[').Append(c).Append(']');
                    else sb.Append(c);
                }
                string e = sb.ToString();
                view.RowFilter = "KB LIKE '%" + e + "%' OR Description LIKE '%" + e + "%'";
            }
            lblStatus.Text = string.Format("共 {0} 筆，顯示 {1} 筆", all.Count, view.Count);
        }

        void Compare()
        {
            var ok = new List<string>();
            var miss = new List<string>();
            var bad = new List<string>();
            var seen = new HashSet<string>();
            foreach (string tok in Regex.Split(txtBatch.Text, @"[\s,;，、]+"))
            {
                if (tok.Length == 0) continue;
                var m = Regex.Match(tok, @"^(?:KB)?(\d{4,8})$", RegexOptions.IgnoreCase);
                if (!m.Success) { bad.Add(tok); continue; }
                string kb = "KB" + m.Groups[1].Value;
                if (!seen.Add(kb)) continue;
                Item it;
                if (all.TryGetValue(kb, out it))
                    ok.Add(kb + (it.Date.HasValue ? "  (" + it.Date.Value.ToString("yyyy-MM-dd") + ")" : ""));
                else miss.Add(kb);
            }
            var sb = new StringBuilder();
            sb.AppendLine("已安裝 (" + ok.Count + ")：");
            foreach (var s in ok) sb.AppendLine("  ✔ " + s);
            sb.AppendLine("未安裝 (" + miss.Count + ")：");
            foreach (var s in miss) sb.AppendLine("  ✘ " + s);
            if (bad.Count > 0) sb.AppendLine("無法辨識：" + string.Join(", ", bad));
            txtResult.Text = sb.ToString();
        }

        // ---------- 匯出 ----------
        void ExportCsv()
        {
            using (var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "KB_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var rows = view.Cast<DataRowView>().Select(r => new[]
                    {
                        Convert.ToString(r["KB"]),
                        r["InstalledOn"] is DateTime ? ((DateTime)r["InstalledOn"]).ToString("yyyy-MM-dd") : "",
                        Convert.ToString(r["Source"]),
                        Convert.ToString(r["Description"])
                    }).ToList();
                    WriteCsv(dlg.FileName, rows);
                    MessageBox.Show(this, "已匯出：" + dlg.FileName, Text);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "匯出失敗：" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // UTF-8 with BOM，Excel 開啟不亂碼
        static void WriteCsv(string path, IEnumerable<string[]> rows)
        {
            using (var w = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                w.WriteLine("KB編號,安裝日期,來源,更新描述");
                foreach (var r in rows)
                    w.WriteLine(string.Join(",", r.Select(Csv)));
            }
        }

        static string Csv(string s)
        {
            return "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
        }
    }
}
