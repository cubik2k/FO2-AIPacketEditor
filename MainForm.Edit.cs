// Fallout 2 AI Packet Editor - główne okno: pola parametrów, lista pakietów, wyświetlanie i edycja.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace AiPacketEditor
{
    public sealed partial class MainForm
    {
        // ---------------- pola parametrów ----------------

        void UpdateRowDesc(FieldRow row)
        {
            FieldDef f = row.Def;
            string text = f.Label + ". " + f.Desc;
            string extra = null;
            if (row.Combo != null)
            {
                string v = row.Combo.Text.Trim();
                if (f.Options != null)
                {
                    EnumOption o = Schema.FindOption(f, v);
                    if (o != null)
                        extra = (o.Ignored ? "UWAGA: " : "") + o.Desc + (o.Code != null ? " (kod " + o.Code + ")" : "");
                    else if (v.Length > 0) extra = "UWAGA: nieznana wartość.";
                }
                else if (v.Length > 0 && !Schema.TypeList(f.Kind, game).Contains(v, StringComparer.OrdinalIgnoreCase))
                    extra = "UWAGA: tego typu nie ma na liście.";
            }
            else if (f.Kind == FieldKind.PidList && row.Text != null && game != null)
                extra = game.DescribePids(row.Text.Text);
            row.Desc.Text = extra == null ? text : text + Environment.NewLine + "Wybrane: " + extra;
        }

        string RowValue(FieldRow row)
        {
            switch (row.Def.Kind)
            {
                case FieldKind.Int:
                    return ((long)row.Num.Value).ToString(CultureInfo.InvariantCulture);
                case FieldKind.Flags:
                    var parts = new List<string>();
                    foreach (CheckBox cb in row.Flags) if (cb.Checked) parts.Add(cb.Text);
                    return string.Join(", ", parts.ToArray());
                case FieldKind.PidList:
                    return row.Text.Text.Trim();
                default:
                    return row.Combo.Text.Trim();
            }
        }

        void WriteRow(FieldRow row)
        {
            UpdateRowDesc(row);
            if (loading || current == null) return;
            if (row.Present.Checked) current.Set(row.Def.Key, RowValue(row));
            else current.Remove(row.Def.Key);
            AfterEdit();
        }

        void LoadRow(FieldRow row, AiPacket p)
        {
            string v = p == null ? null : p.Get(row.Def.Key);
            row.Present.Enabled = p != null;
            row.Present.Checked = v != null;
            row.Editor.Enabled = v != null;
            string shown = v ?? row.Def.Default ?? "";
            switch (row.Def.Kind)
            {
                case FieldKind.Int:
                    long n;
                    if (!Schema.TryInt(shown, out n) && !Schema.TryInt(row.Def.Default, out n)) n = 0;
                    n = Math.Max(int.MinValue, Math.Min(int.MaxValue, n));
                    row.Num.Value = n;
                    break;
                case FieldKind.Flags:
                    var set = new HashSet<string>(shown.Split(',').Select(x => x.Trim()), StringComparer.OrdinalIgnoreCase);
                    foreach (CheckBox cb in row.Flags) cb.Checked = set.Contains(cb.Text);
                    break;
                case FieldKind.PidList:
                    row.Text.Text = shown;
                    break;
                default:
                    row.Combo.Text = shown;
                    break;
            }
            UpdateRowDesc(row);
        }

        // ---------------- lista pakietów ----------------

        static bool Matches(AiPacket p, string flt)
        {
            if (flt.Length == 0) return true;
            int eq = flt.IndexOf('=');
            if (eq > 0)
            {
                string key = flt.Substring(0, eq).Trim(), val = flt.Substring(eq + 1).Trim();
                string v = p.Get(key);
                return v != null && (val.Length == 0 || v.IndexOf(val, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            if (p.Name.IndexOf(flt, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            int? n = p.Number;
            return n.HasValue && n.Value.ToString(CultureInfo.InvariantCulture) == flt;
        }

        void RebuildList()
        {
            packetList.BeginUpdate();
            try
            {
                packetList.Items.Clear();
                if (file == null) return;
                string flt = filterBox.Text.Trim();
                var items = new List<ListViewItem>();
                foreach (AiPacket p in file.Packets)
                {
                    if (!Matches(p, flt)) continue;
                    var it = new ListViewItem(new[] { p.Name, "", "" }) { Tag = p };
                    StyleItem(it);
                    items.Add(it);
                }
                items.Sort(CompareItems);
                packetList.Items.AddRange(items.ToArray());
            }
            finally { packetList.EndUpdate(); }
            if (current != null) SelectInList(current, false);
        }

        void StyleItem(ListViewItem it)
        {
            var p = (AiPacket)it.Tag;
            int[] c;
            if (!issueCounts.TryGetValue(p, out c)) c = new int[2];
            int? n = p.Number;
            it.Text = p.Name;
            it.SubItems[1].Text = n.HasValue ? n.Value.ToString(CultureInfo.InvariantCulture) : "?";
            it.SubItems[2].Text = c[0] > 0 ? c[0] + " bł." : (c[1] > 0 ? c[1] + " ost." : "");
            it.ForeColor = p.Dirty ? Color.Blue : SystemColors.WindowText;
            it.BackColor = c[0] > 0 ? Color.FromArgb(255, 226, 226) : SystemColors.Window;
        }

        int CompareItems(ListViewItem a, ListViewItem b)
        {
            var pa = (AiPacket)a.Tag;
            var pb = (AiPacket)b.Tag;
            int r;
            if (sortColumn == 1) r = (pa.Number ?? int.MinValue).CompareTo(pb.Number ?? int.MinValue);
            else if (sortColumn == 2) r = Weight(pa).CompareTo(Weight(pb));
            else r = 0;
            if (r == 0) r = string.Compare(pa.Name, pb.Name, StringComparison.OrdinalIgnoreCase);
            return sortDesc ? -r : r;
        }

        int Weight(AiPacket p)
        {
            int[] c;
            return issueCounts.TryGetValue(p, out c) ? c[0] * 1000 + c[1] : 0;
        }

        void PacketList_ColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (e.Column == sortColumn) sortDesc = !sortDesc;
            else { sortColumn = e.Column; sortDesc = e.Column == 2; }
            RebuildList();
        }

        void PacketList_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (packetList.SelectedItems.Count != 1) return;
            var p = (AiPacket)packetList.SelectedItems[0].Tag;
            if (p == current) return;
            Validate();
            ShowPacket(p);
        }

        void SelectInList(AiPacket p, bool clearFilter)
        {
            ListViewItem found = FindItem(p);
            if (found == null && clearFilter && filterBox.Text.Length > 0)
            {
                filterBox.Text = "";
                found = FindItem(p);
            }
            if (found == null) return;
            found.Selected = true;
            found.Focused = true;
            found.EnsureVisible();
        }

        ListViewItem FindItem(AiPacket p)
        {
            foreach (ListViewItem it in packetList.Items) if (it.Tag == p) return it;
            return null;
        }

        void GoToPacket(AiPacket p, string key)
        {
            if (p == null) return;
            SelectInList(p, true);
            if (current != p) ShowPacket(p);
            if (!string.IsNullOrEmpty(key) && Schema.FindRange(key) != null)
            {
                tabs.SelectedTab = tabMsgs;
                return;
            }
            if (tabs.SelectedTab == tabIssues || !string.IsNullOrEmpty(key)) tabs.SelectedTab = tabParams;
            FieldRow row = rows.FirstOrDefault(x => string.Equals(x.Def.Key, key, StringComparison.OrdinalIgnoreCase));
            if (row != null) row.Present.Focus();
        }

        // ---------------- wyświetlanie pakietu ----------------

        void ShowPacket(AiPacket p)
        {
            current = p;
            loading = true;
            try
            {
                UpdateNameLabel();
                foreach (FieldRow row in rows) LoadRow(row, p);
                FillRangeGrid();
                FillCritters();
                rawBox.Text = p == null ? "" : p.ToText(file.NewLine);
            }
            finally { loading = false; }
            UpdateMsgPreview();
        }

        void UpdateNameLabel()
        {
            if (current == null) { nameLabel.Text = file == null ? "Otwórz plik ai.txt (Plik > Otwórz)" : ""; return; }
            int? n = current.Number;
            string def = "";
            if (n.HasValue && header != null)
            {
                List<AiDefine> defs = header.ByNumber(n.Value);
                def = defs.Count > 0 ? ", " + string.Join(", ", defs.Select(d => d.Name).ToArray()) : ", brak w aipacket.h";
            }
            nameLabel.Text = current.Name + "    (pakiet nr " + (n.HasValue ? n.Value.ToString(CultureInfo.InvariantCulture) : "?") + def + ")";
        }

        void FillRangeGrid()
        {
            foreach (DataGridViewRow r in rangeGrid.Rows)
            {
                var rd = (RangeDef)r.Tag;
                r.Cells[1].Value = current == null ? "" : (current.Get(rd.StartKey) ?? "");
                r.Cells[2].Value = current == null ? "" : (current.Get(rd.EndKey) ?? "");
                r.Cells[1].ReadOnly = current == null;
                r.Cells[2].ReadOnly = current == null;
                UpdateRangeRow(r);
            }
        }

        static bool TryRange(DataGridViewRow r, out long a, out long b)
        {
            bool okA = Schema.TryInt(Convert.ToString(r.Cells[1].Value), out a);
            bool okB = Schema.TryInt(Convert.ToString(r.Cells[2].Value), out b);
            return okA && okB;
        }

        void UpdateRangeRow(DataGridViewRow r)
        {
            long a, b;
            if (!TryRange(r, out a, out b) || game == null || game.CombatMsgs.Count == 0)
            {
                r.Cells[3].Value = "";
                r.Cells[4].Value = "";
                return;
            }
            int count = 0;
            string sample = "";
            for (long id = a; id <= b && id - a <= 5000; id++)
            {
                string t;
                if (!game.CombatMsgs.TryGetValue((int)id, out t)) continue;
                count++;
                if (sample.Length == 0 && t.Length > 0) sample = t;
            }
            r.Cells[3].Value = count.ToString(CultureInfo.InvariantCulture);
            r.Cells[4].Value = sample;
            r.Cells[3].Style.ForeColor = count == 0 ? Color.Firebrick : Color.Empty;
        }

        void UpdateMsgPreview()
        {
            if (msgPreview == null) return;
            DataGridViewRow r = rangeGrid.CurrentRow ?? (rangeGrid.Rows.Count > 0 ? rangeGrid.Rows[0] : null);
            if (r == null || current == null) { msgPreview.Text = ""; return; }
            var rd = (RangeDef)r.Tag;
            var sb = new StringBuilder();
            long a, b;
            if (!TryRange(r, out a, out b))
                sb.Append(rd.Label + ": zakres nie jest ustawiony.");
            else if (game == null || game.CombatMsgs.Count == 0)
                sb.Append("Nie znaleziono combatai.msg. Program szuka go w <folder data>\\text\\<język>\\game, obok folderu z ai.txt.");
            else
            {
                sb.AppendLine(rd.Label + ": linie " + a + "-" + b + " w combatai.msg");
                sb.AppendLine();
                int shown = 0;
                for (long id = a; id <= b && id - a <= 5000; id++)
                {
                    string t;
                    if (!game.CombatMsgs.TryGetValue((int)id, out t)) continue;
                    sb.AppendLine("{" + id + "}  " + t);
                    shown++;
                }
                if (shown == 0) sb.AppendLine("W tym zakresie nie ma żadnego tekstu, więc NPC nic nie powie.");
            }
            msgPreview.Text = sb.ToString();
        }

        void RangeGrid_CellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            if (e.ColumnIndex != 1 && e.ColumnIndex != 2) return;
            string s = Convert.ToString(e.FormattedValue).Trim();
            long n;
            if (s.Length > 0 && !Schema.TryInt(s, out n))
            {
                rangeGrid.Rows[e.RowIndex].ErrorText = "Wpisz liczbę całkowitą albo zostaw puste pole (klucz zostanie usunięty).";
                e.Cancel = true;
            }
            else rangeGrid.Rows[e.RowIndex].ErrorText = "";
        }

        void RangeGrid_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (loading || current == null || (e.ColumnIndex != 1 && e.ColumnIndex != 2)) return;
            DataGridViewRow r = rangeGrid.Rows[e.RowIndex];
            var rd = (RangeDef)r.Tag;
            string key = e.ColumnIndex == 1 ? rd.StartKey : rd.EndKey;
            string s = Convert.ToString(r.Cells[e.ColumnIndex].Value).Trim();
            if (s.Length == 0) current.Remove(key); else current.Set(key, s);
            UpdateRangeRow(r);
            AfterEdit();
            UpdateMsgPreview();
        }

        void FillCritters()
        {
            critterList.BeginUpdate();
            try
            {
                critterList.Items.Clear();
                if (current == null) { critterNote.Text = ""; return; }
                int? n = current.Number;
                if (game == null || game.ProFiles == 0)
                {
                    critterNote.Text = "Nie znaleziono wypakowanych plików PRO postaci (<folder data>\\proto\\critters). " +
                                       "Postacie zapisane tylko w master.dat i critter.dat nie są tu widoczne.";
                    return;
                }
                List<CritterInfo> list = n.HasValue ? game.CrittersUsing(n.Value) : new List<CritterInfo>();
                foreach (CritterInfo c in list)
                {
                    critterList.Items.Add(new ListViewItem(new[]
                    {
                        "0x" + c.Pid.ToString("X8"), c.File, c.Name, c.Team.ToString(CultureInfo.InvariantCulture)
                    }));
                }
                critterNote.Text = "Pakiet nr " + (n.HasValue ? n.Value.ToString(CultureInfo.InvariantCulture) : "?") +
                                   " jest ustawiony w " + list.Count + " z " + game.ProFiles + " plików PRO w " + game.ProDir + "." +
                                   Environment.NewLine + "Postacie zapisane tylko w master.dat i critter.dat nie są tu widoczne.";
            }
            finally { critterList.EndUpdate(); }
        }

        // ---------------- edycja ----------------

        void AfterEdit()
        {
            RunValidation(false);
            UpdateNameLabel();
            UpdateTitle();
            if (current != null && tabs.SelectedTab == tabRaw && !rawBox.Focused) rawBox.Text = current.ToText(file.NewLine);
        }

        void ApplyRaw()
        {
            if (current == null) return;
            List<string> lines = rawBox.Text.Replace("\r\n", "\n").Split('\n').ToList();
            while (lines.Count > 0 && lines[lines.Count - 1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
            int h = lines.FindIndex(l => l.Trim().Length > 0);
            string name;
            if (h < 0 || !AiFile.TryParseHeader(lines[h], out name) || name.Length == 0)
            {
                Warn("Pierwsza niepusta linia musi mieć postać [nazwa pakietu].");
                return;
            }
            List<string> body = lines.Skip(h + 1).ToList();
            string dummy;
            if (body.Any(l => AiFile.TryParseHeader(l, out dummy)))
            {
                Warn("W tym polu może być tylko jedna sekcja.");
                return;
            }
            AiPacket other = file.Find(name);
            if (other != null && other != current)
            {
                Warn("Pakiet o nazwie [" + name + "] już istnieje.");
                return;
            }
            if (name != current.Name)
            {
                current.Rename(name);
                file.StructureDirty = true;
            }
            if (!body.SequenceEqual(current.Lines))
            {
                current.Lines = body;
                current.Dirty = true;
            }
            AiPacket p = current;
            ShowPacket(p);
            RunValidation(false);
            RebuildList();
            AfterEdit();
            stFile.Text = "Zastosowano tekst sekcji [" + p.Name + "].";
        }

        bool CheckNewName(string name, AiPacket except)
        {
            if (name == null) return false;
            name = name.Trim();
            if (name.Length == 0) { Warn("Nazwa nie może być pusta."); return false; }
            if (name.IndexOfAny(new[] { '[', ']', '=', '\r', '\n' }) >= 0) { Warn("Nazwa nie może zawierać znaków [ ] ani =."); return false; }
            AiPacket other = file.Find(name);
            if (other != null && other != except) { Warn("Pakiet o nazwie [" + name + "] już istnieje."); return false; }
            return true;
        }

        void AddPacket(AiPacket p)
        {
            file.InsertSorted(p);
            ShowPacket(p);
            RunValidation(false);
            RebuildList();
            SelectInList(p, true);
            UpdateTitle();
            tabs.SelectedTab = tabParams;
            stFile.Text = "Dodano pakiet [" + p.Name + "] z numerem " + p.Number +
                          ". Aby postać go używała, wpisz ten numer w polu AI packet jej pliku PRO.";
            if (header != null && Ask("Dodano pakiet [" + p.Name + "] z numerem " + p.Number + "." + Environment.NewLine + Environment.NewLine +
                    "Dopisać jego stałą do " + header.Path + "?", MessageBoxButtons.YesNo, DialogResult.No) == DialogResult.Yes)
                AddToHeader();
        }

        public void NewPacket()
        {
            if (file == null) return;
            string name = Prompt("Nowy pakiet AI", "Nazwa sekcji nowego pakietu:", "");
            if (!CheckNewName(name, null)) return;
            AddPacket(Schema.CreateDefault(name.Trim(), file.NextFreeNumber()));
        }

        public void DuplicatePacket()
        {
            if (file == null || current == null) return;
            string name = Prompt("Duplikuj pakiet", "Nazwa kopii pakietu [" + current.Name + "]:", current.Name + " (kopia)");
            if (!CheckNewName(name, null)) return;
            AiPacket p = current.CloneAs(name.Trim());
            p.Set("packet_num", file.NextFreeNumber().ToString(CultureInfo.InvariantCulture));
            AddPacket(p);
        }

        public void RenamePacket()
        {
            if (file == null || current == null) return;
            string name = Prompt("Zmień nazwę", "Nowa nazwa sekcji. Silnik korzysta z numeru pakietu, więc zmiana nazwy nie psuje postaci.", current.Name);
            if (name == null || name.Trim() == current.Name) return;
            if (!CheckNewName(name, current)) return;
            current.Rename(name.Trim());
            file.StructureDirty = true;
            RunValidation(false);
            RebuildList();
            AfterEdit();
        }

        public void DeletePacket()
        {
            if (file == null || current == null) return;
            int? n = current.Number;
            int users = game != null && n.HasValue ? game.CrittersUsing(n.Value).Count : 0;
            string msg = "Usunąć pakiet [" + current.Name + "]?";
            if (users > 0)
                msg += Environment.NewLine + Environment.NewLine + "Używa go " + users +
                       " postaci z wypakowanych plików PRO. Po usunięciu zostaną bez pakietu AI.";
            if (Ask(msg, MessageBoxButtons.YesNo, DialogResult.Yes) != DialogResult.Yes) return;
            int idx = file.Packets.IndexOf(current);
            file.Packets.Remove(current);
            file.StructureDirty = true;
            AiPacket next = file.Packets.Count == 0 ? null : file.Packets[Math.Min(idx, file.Packets.Count - 1)];
            ShowPacket(next);
            RunValidation(false);
            RebuildList();
            UpdateTitle();
        }
    }
}
