// Fallout 2 AI Packet Editor - główne okno: sprawdzanie, pliki, porównanie, pomocnicze.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace AiPacketEditor
{
    public sealed partial class MainForm
    {
        // ---------------- sprawdzanie ----------------

        void RunValidation(bool fillList)
        {
            if (file == null) return;
            issues = Schema.Validate(file, game, header);
            issueCounts.Clear();
            foreach (Issue i in issues)
            {
                int[] c;
                if (!issueCounts.TryGetValue(i.Packet, out c)) issueCounts[i.Packet] = c = new int[2];
                c[i.Error ? 0 : 1]++;
            }
            packetList.BeginUpdate();
            foreach (ListViewItem it in packetList.Items) StyleItem(it);
            packetList.EndUpdate();
            int errors = issues.Count(x => x.Error);
            stInfo.Text = "Pakietów: " + file.Packets.Count + "   Błędy: " + errors + "   Ostrzeżenia: " + (issues.Count - errors);
            if (fillList || tabs.SelectedTab == tabIssues) FillIssueList();
        }

        void FillIssueList()
        {
            issueList.BeginUpdate();
            try
            {
                issueList.Items.Clear();
                foreach (Issue i in issues.OrderBy(x => x.Error ? 0 : 1))
                {
                    var it = new ListViewItem(new[] { i.Error ? "Błąd" : "Ostrzeżenie", i.Packet.Name, i.Key ?? "", i.Text }) { Tag = i };
                    if (i.Error) it.ForeColor = Color.Firebrick;
                    issueList.Items.Add(it);
                }
            }
            finally { issueList.EndUpdate(); }
            int errors = issues.Count(x => x.Error);
            issueSummary.Text = issues.Count == 0
                ? "Nie znaleziono problemów."
                : "Błędy: " + errors + ", ostrzeżenia: " + (issues.Count - errors) + ". Dwuklik przenosi do pakietu.";
        }

        void OnTabChanged()
        {
            if (tabs.SelectedTab == tabIssues) RunValidation(true);
            else if (tabs.SelectedTab == tabRaw && current != null) rawBox.Text = current.ToText(file.NewLine);
            else if (tabs.SelectedTab == tabMsgs) UpdateMsgPreview();
        }

        // ---------------- pliki ----------------

        public bool OpenFile(string path)
        {
            if (!ConfirmDiscard()) return false;
            AiFile f;
            try { f = AiFile.Load(path); }
            catch (Exception ex)
            {
                Warn("Nie udało się wczytać pliku:" + Environment.NewLine + ex.Message);
                return false;
            }
            paths = LoadPaths(f.Path);
            file = f;
            current = null;
            LoadGameData();
            RunValidation(false);
            RebuildList();
            AiPacket first = packetList.Items.Count > 0 ? (AiPacket)packetList.Items[0].Tag : null;
            if (first != null) SelectInList(first, false);
            if (current == null) ShowPacket(first);
            if (tabs.SelectedTab == tabIssues) FillIssueList();
            SaveIni(file.Path);
            UpdateTitle();
            string mismatch = AiMismatch(file.Path, paths);
            stFile.Text = (mismatch != null ? "UWAGA: " + mismatch + " Popraw w Plik > Ścieżki do plików gry.   |   " : "") +
                          file.Path + "   |   " + DataSummary();
            return true;
        }

        void LoadGameData()
        {
            try { game = GameData.Load(file.Path, paths); }
            catch (Exception ex)
            {
                game = null;
                stFile.Text = "Nie udało się wczytać danych gry: " + ex.Message;
            }
            bool was = loading;
            loading = true;
            try
            {
                foreach (FieldRow row in rows)
                {
                    if (row.Def.Kind != FieldKind.BodyType && row.Def.Kind != FieldKind.GeneralType) continue;
                    string keep = row.Combo.Text;
                    FillCombo(row);
                    row.Combo.Text = keep;
                }
            }
            finally { loading = was; }
            LoadHeader();
        }

        void ReloadGameData()
        {
            if (file == null) return;
            LoadGameData();
            ShowPacket(current);
            RunValidation(false);
            stFile.Text = "Dane gry: " + DataSummary();
        }

        void Reload()
        {
            if (file == null) return;
            Validate();
            if (file.IsDirty && Ask("Odrzucić niezapisane zmiany i wczytać plik z dysku?", MessageBoxButtons.YesNo, DialogResult.Yes) != DialogResult.Yes) return;
            string path = file.Path;
            string keepName = current != null ? current.Name : null;
            file = null;
            if (!OpenFile(path)) return;
            AiPacket p = keepName == null ? null : file.Find(keepName);
            if (p != null) GoToPacket(p, null);
        }

        void OpenWithDialog()
        {
            string path = PickFile("Wybierz plik ai.txt");
            if (path != null) OpenFile(path);
        }

        string PickFile(string title)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = title;
                dlg.Filter = "Pakiety AI (ai.txt)|ai.txt;*.txt|Wszystkie pliki|*.*";
                if (file != null) dlg.InitialDirectory = Path.GetDirectoryName(file.Path);
                return dlg.ShowDialog(this) == DialogResult.OK ? dlg.FileName : null;
            }
        }

        public bool SaveCurrent()
        {
            if (file == null) return false;
            return SaveTo(file.Path);
        }

        void SaveAs()
        {
            if (file == null) return;
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "Zapisz ai.txt jako";
                dlg.Filter = "Pakiety AI (ai.txt)|ai.txt;*.txt|Wszystkie pliki|*.*";
                dlg.InitialDirectory = Path.GetDirectoryName(file.Path);
                dlg.FileName = Path.GetFileName(file.Path);
                if (dlg.ShowDialog(this) == DialogResult.OK) SaveTo(dlg.FileName);
            }
        }

        public bool SaveTo(string path)
        {
            Validate();
            if (file == null) return false;
            RunValidation(false);
            int errors = issues.Count(x => x.Error);
            if (errors > 0 && Ask("Plik ma " + errors + " błędów (lista w zakładce \"Sprawdzenie pliku\"). Zapisać mimo to?",
                    MessageBoxButtons.YesNo, DialogResult.Yes) != DialogResult.Yes) return false;
            string backup = null;
            try
            {
                string full = Path.GetFullPath(path);
                if (File.Exists(full) && !backedUp.Contains(full))
                {
                    backup = full + ".bak_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                    File.Copy(full, backup, true);
                    backedUp.Add(full);
                }
                file.Save(full);
            }
            catch (Exception ex)
            {
                Warn("Zapis nie powiódł się:" + Environment.NewLine + ex.Message);
                return false;
            }
            SaveIni(file.Path);
            RunValidation(false);
            RebuildList();
            UpdateTitle();
            stFile.Text = "Zapisano " + file.Path + (backup != null ? "   |   kopia oryginału: " + Path.GetFileName(backup) : "");
            return true;
        }

        bool ConfirmDiscard()
        {
            Validate();
            if (file == null || !file.IsDirty) return true;
            DialogResult r = Ask("Zapisać zmiany w pliku" + Environment.NewLine + file.Path + "?", MessageBoxButtons.YesNoCancel, DialogResult.No);
            if (r == DialogResult.Yes) return SaveCurrent();
            return r == DialogResult.No;
        }

        void UpdateTitle()
        {
            string t = "Fallout 2 AI Packet Editor " + Version;
            if (file != null) t += " - " + file.Path + (file.IsDirty ? " *" : "");
            Text = t;
        }

        // ---------------- porównanie dwóch plików ai.txt ----------------

        public static List<DiffRow> Compare(AiFile a, AiFile b)
        {
            var list = new List<DiffRow>();
            foreach (AiPacket p in a.Packets)
            {
                AiPacket q = b.Find(p.Name);
                if (q == null)
                {
                    list.Add(new DiffRow { Mine = p, Name = p.Name, Key = "", MineValue = "jest (nr " + p.Get("packet_num") + ")", TheirValue = "brak pakietu" });
                    continue;
                }
                var keys = new List<string>();
                foreach (var kv in p.Pairs()) if (!keys.Contains(kv.Key, StringComparer.OrdinalIgnoreCase)) keys.Add(kv.Key);
                foreach (var kv in q.Pairs()) if (!keys.Contains(kv.Key, StringComparer.OrdinalIgnoreCase)) keys.Add(kv.Key);
                foreach (string k in keys)
                {
                    string va = p.Get(k), vb = q.Get(k);
                    if (va == vb) continue;
                    list.Add(new DiffRow { Mine = p, Theirs = q, Name = p.Name, Key = k, MineValue = va ?? "(brak)", TheirValue = vb ?? "(brak)" });
                }
            }
            foreach (AiPacket q in b.Packets)
            {
                if (a.Find(q.Name) != null) continue;
                list.Add(new DiffRow { Theirs = q, Name = q.Name, Key = "", MineValue = "brak pakietu", TheirValue = "jest (nr " + q.Get("packet_num") + ")" });
            }
            return list;
        }

        void CompareWithFile()
        {
            if (file == null) return;
            Validate();
            string path = PickFile("Wybierz drugi plik ai.txt do porównania");
            if (path == null) return;
            AiFile other;
            try { other = AiFile.Load(path); }
            catch (Exception ex) { Warn("Nie udało się wczytać pliku:" + Environment.NewLine + ex.Message); return; }
            List<DiffRow> diffs = Compare(file, other);

            var dlg = new Form
            {
                Text = "Porównanie: " + file.Path + "  <->  " + path, Size = new Size(1100, 680),
                StartPosition = FormStartPosition.CenterParent, Font = Font, ShowInTaskbar = false
            };
            var lv = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, HideSelection = false };
            lv.Columns.Add("Pakiet", 230);
            lv.Columns.Add("Klucz", 160);
            lv.Columns.Add("Ten plik", 300);
            lv.Columns.Add("Drugi plik", 300);
            Action fill = delegate
            {
                lv.BeginUpdate();
                lv.Items.Clear();
                foreach (DiffRow d in diffs)
                    lv.Items.Add(new ListViewItem(new[] { d.Name, d.Key, d.MineValue, d.TheirValue }) { Tag = d });
                lv.EndUpdate();
            };
            fill();
            lv.DoubleClick += delegate
            {
                if (lv.SelectedItems.Count == 0) return;
                var d = (DiffRow)lv.SelectedItems[0].Tag;
                if (d.Mine != null && file.Packets.Contains(d.Mine)) GoToPacket(d.Mine, d.Key);
            };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(3) };
            var take = new Button { Text = "Przejmij zaznaczone z drugiego pliku", AutoSize = true };
            var info = new Label
            {
                AutoSize = true, Margin = new Padding(10, 8, 3, 3),
                Text = "Różnic: " + diffs.Count + ". Dwuklik przenosi do pakietu. Przejęcie kopiuje wartość albo brakujący pakiet; niczego nie usuwa."
            };
            take.Click += delegate
            {
                int done = 0;
                foreach (ListViewItem it in lv.SelectedItems)
                {
                    var d = (DiffRow)it.Tag;
                    if (d.Theirs == null) continue;
                    if (d.Key.Length == 0 && d.Mine == null)
                    {
                        if (file.Find(d.Theirs.Name) != null) continue;
                        AiPacket np = d.Theirs.CloneAs(d.Theirs.Name);
                        file.InsertSorted(np);
                        d.Mine = np;
                    }
                    else if (d.Key.Length > 0 && d.Mine != null && file.Packets.Contains(d.Mine))
                    {
                        string v = d.Theirs.Get(d.Key);
                        if (v == null) d.Mine.Remove(d.Key); else d.Mine.Set(d.Key, v);
                    }
                    else continue;
                    diffs.Remove(d);
                    done++;
                }
                fill();
                ShowPacket(current ?? (file.Packets.Count > 0 ? file.Packets[0] : null));
                RunValidation(false);
                RebuildList();
                UpdateTitle();
                info.Text = "Przejęto: " + done + ". Pozostało różnic: " + diffs.Count + ".";
            };
            bar.Controls.Add(take);
            bar.Controls.Add(info);
            dlg.Controls.Add(lv);
            dlg.Controls.Add(bar);
            dlg.Show(this);
        }

        // ---------------- pomocnicze ----------------

        DialogResult Ask(string text, MessageBoxButtons buttons, DialogResult quietAnswer)
        {
            if (Quiet) return quietAnswer;
            return MessageBox.Show(this, text, "AI Packet Editor", buttons, MessageBoxIcon.Question);
        }

        void Warn(string text)
        {
            LastWarning = text;
            if (!Quiet) MessageBox.Show(this, text, "AI Packet Editor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        string Prompt(string title, string label, string value)
        {
            if (Quiet) return TestPromptAnswer;
            using (var dlg = new Form())
            {
                dlg.Text = title;
                dlg.Font = Font;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MinimizeBox = false;
                dlg.MaximizeBox = false;
                dlg.ShowInTaskbar = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.ClientSize = new Size(460, 128);
                var lbl = new Label { Text = label, Left = 12, Top = 10, Width = 436, Height = 36 };
                var tb = new TextBox { Left = 12, Top = 50, Width = 436, Text = value };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 292, Top = 88, Width = 75 };
                var cancel = new Button { Text = "Anuluj", DialogResult = DialogResult.Cancel, Left = 373, Top = 88, Width = 75 };
                dlg.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                return dlg.ShowDialog(this) == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }

        void OpenDoc()
        {
            try { Process.Start(DocUrl); }
            catch (Exception ex) { Warn("Nie udało się otworzyć przeglądarki: " + ex.Message); }
        }

        void About()
        {
            MessageBox.Show(this,
                "Fallout 2 AI Packet Editor " + Version + Environment.NewLine + Environment.NewLine +
                "Edytor pakietów AI z pliku data\\ai.txt." + Environment.NewLine +
                "Zapis zachowuje układ pliku, a przed pierwszym zapisem w sesji tworzy kopię ai.txt.bak_<data>." +
                Environment.NewLine + Environment.NewLine + "Opis formatu: " + DocUrl +
                Environment.NewLine + "Strona programu: " + RepoUrl + Environment.NewLine + Environment.NewLine +
                "Autor: cubik2k. Licencja MIT.",
                "O programie", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        IniFile ReadIni()
        {
            try { return IniFile.Load(iniPath); }
            catch (IOException) { return new IniFile(); }
            catch (UnauthorizedAccessException) { return new IniFile(); }
        }

        void WriteIni(IniFile ini)
        {
            if (Quiet) return;
            try { ini.Save(iniPath); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        string IniGet(string key)
        {
            return ReadIni().Get("AIPacketEditor", key);
        }

        void SaveIni(string path)
        {
            if (Quiet) return;
            IniFile ini = ReadIni();
            ini.Set("AIPacketEditor", "LastFile", path);
            WriteIni(ini);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (Quiet) return;
            string start = StartFile ?? IniGet("LastFile");
            if (StartFile == null && start != null)
            {
                // Ostatni plik leży poza folderem data z jego ustawień: proponujemy ai.txt z tego folderu.
                GamePaths saved = LoadPaths(start);
                string expected = ExpectedAi(saved);
                if (AiMismatch(start, saved) != null && expected != null && File.Exists(expected) &&
                    Ask("Ostatnio otwarty plik:" + Environment.NewLine + start + Environment.NewLine + Environment.NewLine +
                        "leży poza folderem data z ustawień ścieżek:" + Environment.NewLine + saved.DataRoot.Trim() + Environment.NewLine + Environment.NewLine +
                        "Otworzyć zamiast niego " + expected + "?", MessageBoxButtons.YesNo, DialogResult.Yes) == DialogResult.Yes)
                {
                    ApplyPathsOnStart(saved, expected);
                    return;
                }
            }
            if (start != null && File.Exists(start)) OpenFile(start);
            else
            {
                UpdateNameLabel();
                stFile.Text = "Otwórz plik ai.txt (Plik > Otwórz, Ctrl+O). Zwykle leży w <folder gry>\\data\\data\\ai.txt.";
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!ConfirmDiscard()) e.Cancel = true;
            base.OnFormClosing(e);
        }

        // ---------------- wejścia dla testów ----------------

        public void TestSelect(AiPacket p) { GoToPacket(p, null); }
        public void TestSetInt(string key, long value) { rows.First(r => r.Def.Key == key).Num.Value = value; }
        public void TestSetCombo(string key, string value) { rows.First(r => r.Def.Key == key).Combo.Text = value; }
        public void TestSetPresent(string key, bool present) { rows.First(r => r.Def.Key == key).Present.Checked = present; }

        public void TestSetFlag(string flag, bool on)
        {
            FieldRow row = rows.First(r => r.Def.Kind == FieldKind.Flags);
            row.Present.Checked = true;
            row.Flags.First(c => c.Text == flag).Checked = on;
        }

        public void TestApplyRaw(string text)
        {
            rawBox.Text = text;
            ApplyRaw();
        }

        public void TestEditRange(int rowIndex, int column, string value)
        {
            rangeGrid.Rows[rowIndex].Cells[column].Value = value;
            RangeGrid_CellEndEdit(rangeGrid, new DataGridViewCellEventArgs(column, rowIndex));
        }

        public string TestRangeCount(int rowIndex) { return Convert.ToString(rangeGrid.Rows[rowIndex].Cells[3].Value); }
        public int TestCritterCount { get { return critterList.Items.Count; } }
        public int TestListCount { get { return packetList.Items.Count; } }
        public void TestFilter(string text) { filterBox.Text = text; }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var form = new MainForm();
            if (args.Length > 0) form.StartFile = args[0];
            Application.Run(form);
        }
    }
}
