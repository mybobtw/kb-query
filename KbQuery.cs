using System;
using System.Collections.Generic;
using System.Data;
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

namespace KbQuery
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
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    class MainForm : Form
    {
        static readonly Regex KbRx = new Regex(@"KB\d+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        Label lblSys, lblStatus;
        TextBox txtSearch, txtBatch, txtResult;
        Button btnCompare, btnRefresh, btnExport;
        DataGridView grid;
        DataTable table;
        DataView view;
        Dictionary<string, Item> all = new Dictionary<string, Item>();
        bool loading;

        public MainForm()
        {
            Text = "Windows KB 更新查詢";
            Font = new Font("Microsoft JhengHei UI", 9f);
            Size = new Size(1000, 720);
            StartPosition = FormStartPosition.CenterScreen;
            try
            {
                using (var st = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("WRAP-logo.png"))
                using (var src = new Bitmap(st))
                using (var bmp = new Bitmap(src, new Size(32, 32)))
                    Icon = Icon.FromHandle(bmp.GetHicon());
            }
            catch { }
            BuildUi();
            lblSys.Text = ReadSystemInfo();
            Shown += delegate { Reload(); };
        }

        void BuildUi()
        {
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(8) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            lblSys = new Label { AutoSize = true, Font = new Font(Font, FontStyle.Bold), Anchor = AnchorStyles.Left, Margin = new Padding(8, 0, 0, 0) };
            var head = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 0, 0, 6) };
            try
            {
                using (var st = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("WRAP-logo.png"))
                    if (st != null)
                        head.Controls.Add(new PictureBox { Image = Image.FromStream(st), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(48, 48) });
            }
            catch { }
            head.Controls.Add(lblSys);
            root.Controls.Add(head, 0, 0);

            var searchRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            searchRow.Controls.Add(new Label { Text = "關鍵字篩選（KB 或描述）：", AutoSize = true, Margin = new Padding(0, 6, 0, 0) });
            txtSearch = new TextBox { Width = 320 };
            txtSearch.TextChanged += delegate { ApplyFilter(); };
            searchRow.Controls.Add(txtSearch);
            root.Controls.Add(searchRow, 0, 1);

            var box = new GroupBox { Text = "批次比對（貼上多個 KB，以逗號、空白或換行分隔）", Dock = DockStyle.Fill };
            var inner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            txtBatch = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, AcceptsReturn = true };
            btnCompare = new Button { Text = "比對 >>", AutoSize = true, Anchor = AnchorStyles.None };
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
                DataSource = view
            };
            AddCol("KB", "KB編號", 110, DataGridViewAutoSizeColumnMode.None, null);
            AddCol("InstalledOn", "安裝日期", 110, DataGridViewAutoSizeColumnMode.None, "yyyy-MM-dd");
            AddCol("Source", "來源（QFE / WUA）", 130, DataGridViewAutoSizeColumnMode.None, null);
            AddCol("Description", "更新描述", 100, DataGridViewAutoSizeColumnMode.Fill, null);
            root.Controls.Add(grid, 0, 3);

            var bottom = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            btnRefresh = new Button { Text = "重新整理", AutoSize = true };
            btnRefresh.Click += delegate { Reload(); };
            btnExport = new Button { Text = "匯出 CSV", AutoSize = true };
            btnExport.Click += delegate { ExportCsv(); };
            lblStatus = new Label { AutoSize = true, Margin = new Padding(12, 7, 0, 0) };
            bottom.Controls.Add(btnRefresh);
            bottom.Controls.Add(btnExport);
            bottom.Controls.Add(lblStatus);
            root.Controls.Add(bottom, 0, 4);

            Controls.Add(root);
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
            if (loading) return;
            loading = true;
            btnRefresh.Enabled = btnExport.Enabled = btnCompare.Enabled = false;
            lblStatus.Text = "查詢中...";
            QueryResult res;
            try { res = await Task.Run(() => Query()); }
            catch (Exception ex) { res = new QueryResult(); res.Warnings.Add(ex.Message); }

            all = res.Items;
            table.BeginLoadData();
            table.Clear();
            foreach (var it in all.Values)
            {
                string src = it.Qfe && it.Wua ? "QFE + WUA" : (it.Qfe ? "QFE" : "WUA");
                table.Rows.Add(it.KB, it.Date.HasValue ? (object)it.Date.Value : DBNull.Value, src, it.Desc);
            }
            table.EndLoadData();
            ApplyFilter();

            loading = false;
            btnRefresh.Enabled = btnExport.Enabled = btnCompare.Enabled = true;
            if (res.Warnings.Count > 0)
                lblStatus.Text += "　⚠ " + string.Join("；", res.Warnings);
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
            string nl = Environment.NewLine;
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
                    using (var w = new StreamWriter(dlg.FileName, false, new UTF8Encoding(true)))
                    {
                        w.WriteLine("KB編號,安裝日期,來源,更新描述");
                        foreach (DataRowView r in view)
                        {
                            string d = r["InstalledOn"] is DateTime ? ((DateTime)r["InstalledOn"]).ToString("yyyy-MM-dd") : "";
                            w.WriteLine(string.Join(",", new[] { Csv(r["KB"]), Csv(d), Csv(r["Source"]), Csv(r["Description"]) }));
                        }
                    }
                    MessageBox.Show(this, "已匯出：" + dlg.FileName, Text);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "匯出失敗：" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        static string Csv(object o)
        {
            string s = Convert.ToString(o) ?? "";
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}
