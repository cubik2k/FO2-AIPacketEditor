// Fallout 2 AI Packet Editor - główne okno: stałe pakietów w scripts\headers\aipacket.h.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AiPacketEditor
{
    public sealed partial class MainForm
    {
        public AiHeader Header { get { return header; } }

        /// <summary>Domyślnie [root]\scripts\headers\aipacket.h, chyba że w ścieżkach gry wskazano inny plik.</summary>
        void LoadHeader()
        {
            header = null;
            string path = file == null ? null : paths.Resolve(file.Path).AiPacketH;
            if (path == null || !File.Exists(path)) return;
            try { header = AiHeader.Load(path); }
            catch (Exception ex) { stFile.Text = "Nie udało się wczytać aipacket.h: " + ex.Message; }
        }

        string DataSummary()
        {
            string s = game != null ? game.Summary() : "brak danych gry";
            return s + "; " + (header != null ? "aipacket.h: " + header.Defines.Count + " stałych" : "brak aipacket.h");
        }

        /// <summary>Dopisuje do aipacket.h stałą #define AI_... (numer) dla bieżącego pakietu.</summary>
        public void AddToHeader()
        {
            if (file == null || current == null) return;
            if (header == null)
            {
                if (Ask("Nie znaleziono pliku aipacket.h." + Environment.NewLine +
                        "Otworzyć ścieżki do plików gry, żeby go wskazać?", MessageBoxButtons.YesNo, DialogResult.No) != DialogResult.Yes) return;
                EditPaths();
                if (header == null || current == null) return;
            }
            int? n = current.Number;
            if (!n.HasValue) { Warn("Pakiet nie ma poprawnego numeru packet_num."); return; }
            try { header = AiHeader.Load(header.Path); }   // świeży stan z dysku
            catch (Exception ex) { Warn("Nie udało się wczytać aipacket.h:" + Environment.NewLine + ex.Message); return; }

            string name = HeaderDialog(current, n.Value);
            if (name == null) return;
            name = name.Trim().ToUpperInvariant();
            if (!AiHeader.IsValidName(name)) { Warn("Nazwa stałej musi zaczynać się od AI_ i mieć tylko litery A-Z, cyfry i znak _."); return; }
            if (header.ByName(name) != null) { Warn("Stała " + name + " już jest w aipacket.h."); return; }

            string backup = null;
            string line;
            try
            {
                if (!backedUp.Contains(header.Path))
                {
                    backup = header.Path + ".bak_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                    File.Copy(header.Path, backup, true);
                    backedUp.Add(header.Path);
                }
                line = header.Add(name, n.Value);
                header.Save();
            }
            catch (Exception ex)
            {
                Warn("Zapis aipacket.h nie powiódł się:" + Environment.NewLine + ex.Message);
                LoadHeader();
                return;
            }
            RunValidation(false);
            UpdateNameLabel();
            stFile.Text = "Dopisano do aipacket.h: " + line.Trim() + (backup != null ? "   |   kopia: " + Path.GetFileName(backup) : "");
        }

        string HeaderDialog(AiPacket p, int number)
        {
            if (Quiet) return TestPromptAnswer;
            using (var dlg = new Form())
            {
                dlg.Text = "Dodaj pakiet do aipacket.h";
                dlg.Font = Font;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MinimizeBox = false;
                dlg.MaximizeBox = false;
                dlg.ShowInTaskbar = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.ClientSize = new Size(620, 238);

                List<AiDefine> same = header.ByNumber(number);
                var info = new Label
                {
                    Left = 12, Top = 10, Width = 596, Height = 52,
                    Text = "Pakiet [" + p.Name + "], numer " + number + "." + Environment.NewLine +
                           "Stała zostanie dopisana za ostatnią stałą AI_ w pliku:" + Environment.NewLine + header.Path
                };
                var lbl = new Label { Left = 12, Top = 70, AutoSize = true, Text = "Nazwa stałej:" };
                var tb = new TextBox
                {
                    Left = 12, Top = 90, Width = 596, CharacterCasing = CharacterCasing.Upper,
                    Text = AiHeader.SuggestName(p.Name)
                };
                var preview = new Label
                {
                    Left = 12, Top = 122, Width = 596, Height = 22, Font = new Font("Consolas", 10f),
                    BackColor = SystemColors.Window, BorderStyle = BorderStyle.FixedSingle
                };
                var warn = new Label { Left = 12, Top = 150, Width = 596, Height = 40, ForeColor = Color.Firebrick };
                var ok = new Button { Text = "Dopisz", DialogResult = DialogResult.OK, Left = 452, Top = 200, Width = 75 };
                var cancel = new Button { Text = "Anuluj", DialogResult = DialogResult.Cancel, Left = 533, Top = 200, Width = 75 };

                EventHandler refresh = delegate
                {
                    string name = tb.Text.Trim();
                    preview.Text = header.FormatLine(name, number);
                    string w = "";
                    bool valid = AiHeader.IsValidName(name);
                    if (!valid) w = "Nazwa musi zaczynać się od AI_ i mieć tylko litery A-Z, cyfry i znak _.";
                    else if (header.ByName(name) != null) { w = "Stała " + name + " już jest w pliku."; valid = false; }
                    else if (same.Count > 0)
                        w = "Uwaga: numer " + number + " ma już stałą " + string.Join(", ", same.Select(d => d.Name).ToArray()) +
                            ". Dopisanie utworzy drugą nazwę dla tego samego numeru.";
                    warn.Text = w;
                    ok.Enabled = valid;
                };
                tb.TextChanged += refresh;
                refresh(null, EventArgs.Empty);

                dlg.Controls.AddRange(new Control[] { info, lbl, tb, preview, warn, ok, cancel });
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                return dlg.ShowDialog(this) == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }
    }
}
