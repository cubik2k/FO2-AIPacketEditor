// Fallout 2 AI Packet Editor - główne okno: ustawianie ścieżek do plików gry.
// Ustawienia są zapamiętywane w AIPacketEditor.ini osobno dla każdego pliku ai.txt
// (sekcja [Paths:<pełna ścieżka ai.txt>]); bez otwartego pliku w sekcji domyślnej [Paths].
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AiPacketEditor
{
    public sealed partial class MainForm
    {
        const string DefaultPathsSection = "Paths";

        static string PathsSection(string aiPath)
        {
            return aiPath == null ? DefaultPathsSection : "Paths:" + Path.GetFullPath(aiPath);
        }

        GamePaths LoadPaths(string aiPath)
        {
            if (Quiet) return new GamePaths();
            IniFile ini = ReadIni();
            string sec = PathsSection(aiPath);
            return GamePaths.FromIni(ini, ini.HasSection(sec) ? sec : DefaultPathsSection);
        }

        void SavePaths()
        {
            if (Quiet) return;
            IniFile ini = ReadIni();
            paths.ToIni(ini, PathsSection(file == null ? null : file.Path));
            WriteIni(ini);
        }

        public void TestSetPaths(GamePaths p)
        {
            paths = p ?? new GamePaths();
            ReloadGameData();
        }

        public static bool SamePath(string a, string b)
        {
            if (a == null || b == null) return false;
            return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsUnder(string path, string folder)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(folder)) return false;
            string p = Path.GetFullPath(path.Trim());
            string f = Path.GetFullPath(folder.Trim()).TrimEnd('\\') + "\\";
            return p.StartsWith(f, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>ai.txt w folderze data z ustawień: [data]\data\ai.txt; null, gdy folderu nie ustawiono.</summary>
        public static string ExpectedAi(GamePaths g)
        {
            if (g == null || string.IsNullOrWhiteSpace(g.DataRoot)) return null;
            return Path.Combine(g.DataRoot.Trim(), "data", "ai.txt");
        }

        /// <summary>Opis niezgodności: ai.txt leży poza folderem data z ustawień. Null, gdy wszystko się zgadza.</summary>
        public static string AiMismatch(string aiPath, GamePaths g)
        {
            if (aiPath == null || g == null || string.IsNullOrWhiteSpace(g.DataRoot)) return null;
            if (IsUnder(aiPath, g.DataRoot)) return null;
            return "Plik ai.txt leży poza folderem data z ustawień (" + g.DataRoot.Trim() + ").";
        }

        // ---------------- okno ścieżek ----------------

        sealed class PathRow
        {
            public string Title, Hint;
            public bool IsFolder, IsLanguage, IsRoot;
            public string FileFilter;
            public Control Box;
            public Label State;
            public Func<GamePaths, string> Get;
            public Action<GamePaths, string> Set;
            public Func<ResolvedPaths, string> Effective;
            public Func<string, bool> Exists;
        }

        public void EditPaths()
        {
            Validate();
            using (var dlg = new Form())
            {
                dlg.Text = "Ścieżki do plików gry";
                dlg.Font = Font;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MinimizeBox = false;
                dlg.MaximizeBox = false;
                dlg.ShowInTaskbar = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.ClientSize = new Size(820, 640);

                Func<string, bool> dirOk = p => p != null && Directory.Exists(p);
                Func<string, bool> fileOk = p => p != null && File.Exists(p);
                var defs = new List<PathRow>
                {
                    new PathRow { Title = "Folder data gry albo moda", IsFolder = true, IsRoot = true,
                        Hint = "Folder z podfolderami text, proto, scripts i data. Puste pole: folder nad tym, w którym leży ai.txt.",
                        Get = g => g.DataRoot, Set = (g, v) => g.DataRoot = v, Effective = r => r.Root, Exists = dirOk },
                    new PathRow { Title = "Język tekstów (text\\<język>)", IsLanguage = true,
                        Hint = "Folder z combatai.msg i pro_crit.msg. Puste pole: english, a gdy go brak, pierwszy znaleziony.",
                        Get = g => g.Language, Set = (g, v) => g.Language = v, Effective = r => r.MsgDir, Exists = dirOk },
                    new PathRow { Title = "Folder AIBDYMSG.TXT i AIGENMSG.TXT", IsFolder = true,
                        Hint = "Listy typów body_type i general_type. Puste pole: folder z ai.txt (gdy plików brak, lista wbudowana).",
                        Get = g => g.TypesDir, Set = (g, v) => g.TypesDir = v,
                        Effective = r => r.TypesDir, Exists = p => fileOk(p == null ? null : Path.Combine(p, "aibdymsg.txt")) },
                    new PathRow { Title = "Plik itempid.h", FileFilter = "itempid.h|itempid.h;*.h|Wszystkie pliki|*.*",
                        Hint = "Nazwy PID-ów dla chem_primary_desire. Puste pole: <data>\\scripts\\headers\\itempid.h.",
                        Get = g => g.ItemPidH, Set = (g, v) => g.ItemPidH = v, Effective = r => r.ItemPidH, Exists = fileOk },
                    new PathRow { Title = "Plik aipacket.h", FileFilter = "aipacket.h|aipacket.h;*.h|Wszystkie pliki|*.*",
                        Hint = "Stałe AI_... pakietów. Puste pole: <data>\\scripts\\headers\\aipacket.h.",
                        Get = g => g.AiPacketH, Set = (g, v) => g.AiPacketH = v, Effective = r => r.AiPacketH, Exists = fileOk },
                    new PathRow { Title = "Folder PRO postaci", IsFolder = true,
                        Hint = "Pliki *.pro postaci, z których program czyta numer pakietu. Puste pole: <data>\\proto\\critters.",
                        Get = g => g.ProDir, Set = (g, v) => g.ProDir = v, Effective = r => r.ProDir, Exists = dirOk },
                };

                var head = new Label
                {
                    Left = 12, Top = 10, Width = 796, Height = 36,
                    Text = "Puste pole oznacza ścieżkę wyliczaną automatycznie. Pod każdym polem widać ścieżkę, której program użyje." +
                           Environment.NewLine + "Zmiana folderu data przestawia też plik ai.txt na <data>\\data\\ai.txt."
                };
                dlg.Controls.Add(head);

                GamePaths edited = paths.Clone();
                Action refresh = null;

                // --- plik ai.txt ---
                int top = 54;
                var aiLbl = new Label { Left = 12, Top = top + 3, Width = 220, Text = "Plik ai.txt (edytowany)" };
                var aiBox = new TextBox { Left = 236, Top = top, Width = 530, Text = file != null ? file.Path : "" };
                var aiBrowse = new Button { Left = 772, Top = top - 1, Width = 36, Height = aiBox.Height + 2, Text = "..." };
                var aiState = new Label { Left = 236, Top = top + 25, Width = 572, Height = 34 };
                const string aiHint = "Plik pakietów AI do edycji. Puste pole: <data>\\data\\ai.txt z folderu data poniżej.";
                tip.SetToolTip(aiLbl, aiHint);
                tip.SetToolTip(aiState, aiHint);
                aiBox.TextChanged += delegate { refresh(); };
                aiBrowse.Click += delegate
                {
                    string picked = PickAnyFile("Plik ai.txt", "Pakiety AI (ai.txt)|ai.txt;*.txt|Wszystkie pliki|*.*", aiBox.Text);
                    if (picked != null) aiBox.Text = picked;
                };
                dlg.Controls.AddRange(new Control[] { aiLbl, aiBox, aiBrowse, aiState });
                Func<string> aiTarget = delegate
                {
                    string t = aiBox.Text.Trim();
                    if (t.Length > 0) return t;
                    return ExpectedAi(edited) ?? (file != null ? file.Path : null);
                };
                top += 74;

                foreach (PathRow row in defs)
                {
                    PathRow r = row;
                    var lbl = new Label { Left = 12, Top = top + 3, Width = 220, Text = r.Title };
                    tip.SetToolTip(lbl, r.Hint);
                    if (r.IsLanguage)
                    {
                        var cb = new ComboBox { Left = 236, Top = top, Width = 300, DropDownStyle = ComboBoxStyle.DropDown };
                        cb.Text = r.Get(edited) ?? "";
                        cb.DropDown += delegate
                        {
                            cb.Items.Clear();
                            ResolvedPaths rp = edited.Resolve(aiTarget());
                            string text = rp.Root == null ? null : Path.Combine(rp.Root, "text");
                            if (text != null && Directory.Exists(text))
                                foreach (string d in Directory.GetDirectories(text)) cb.Items.Add(Path.GetFileName(d));
                        };
                        cb.TextChanged += delegate { r.Set(edited, cb.Text); refresh(); };
                        r.Box = cb;
                    }
                    else
                    {
                        var tb = new TextBox { Left = 236, Top = top, Width = 530, Text = r.Get(edited) ?? "" };
                        tb.TextChanged += delegate
                        {
                            r.Set(edited, tb.Text);
                            if (r.IsRoot)
                            {
                                // Folder data wyznacza też edytowany ai.txt, gdy obecny leży poza nim.
                                string expected = ExpectedAi(edited);
                                string cur = aiBox.Text.Trim();
                                if (expected != null && File.Exists(expected) && (cur.Length == 0 || !IsUnder(cur, edited.DataRoot)))
                                    aiBox.Text = expected;
                            }
                            refresh();
                        };
                        var browse = new Button { Left = 772, Top = top - 1, Width = 36, Height = tb.Height + 2, Text = "..." };
                        tip.SetToolTip(browse, "Wybierz");
                        browse.Click += delegate
                        {
                            string picked = r.IsFolder ? PickFolder(r.Title, tb.Text) : PickAnyFile(r.Title, r.FileFilter, tb.Text);
                            if (picked == null) return;
                            if (r.IsRoot) picked = GamePaths.FixRoot(picked);
                            tb.Text = picked;
                        };
                        dlg.Controls.Add(browse);
                        r.Box = tb;
                    }
                    r.State = new Label { Left = 236, Top = top + 25, Width = 572, Height = 34, ForeColor = Color.DimGray };
                    tip.SetToolTip(r.State, r.Hint);
                    dlg.Controls.Add(lbl);
                    dlg.Controls.Add(r.Box);
                    dlg.Controls.Add(r.State);
                    top += 74;
                }

                var reset = new Button { Text = "Wszystko automatycznie", AutoSize = true, Left = 12, Top = 600 };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 652, Top = 600, Width = 75 };
                var cancel = new Button { Text = "Anuluj", DialogResult = DialogResult.Cancel, Left = 733, Top = 600, Width = 75 };
                reset.Click += delegate { foreach (PathRow r in defs) r.Box.Text = ""; };
                dlg.Controls.AddRange(new Control[] { reset, ok, cancel });
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;

                refresh = delegate
                {
                    string ai = aiTarget();
                    bool aiFound = ai != null && File.Exists(ai);
                    string mismatch = AiMismatch(ai, edited);
                    aiState.Text = (ai ?? "(brak: wskaż plik albo folder data)") + Environment.NewLine +
                                   (!aiFound ? "nie znaleziono" : mismatch ?? (file != null && SamePath(ai, file.Path) ? "znaleziono, ten plik jest otwarty" : "znaleziono, zostanie otwarty po OK"));
                    aiState.ForeColor = !aiFound ? Color.Firebrick : (mismatch != null ? Color.DarkOrange : Color.DarkGreen);
                    ResolvedPaths rp = edited.Resolve(ai);
                    foreach (PathRow r in defs)
                    {
                        string eff = r.Effective(rp);
                        bool found = r.Exists(eff);
                        r.State.Text = (eff ?? "(nie da się wyliczyć: brak pliku ai.txt i folderu data)") +
                                       Environment.NewLine + (found ? "znaleziono" : "nie znaleziono");
                        r.State.ForeColor = found ? Color.DarkGreen : Color.Firebrick;
                    }
                };
                refresh();

                dlg.FormClosing += (s, e) =>
                {
                    if (dlg.DialogResult != DialogResult.OK) return;
                    string ai = aiTarget();
                    if (ai != null && !File.Exists(ai))
                    {
                        Warn("Nie ma pliku ai.txt:" + Environment.NewLine + ai);
                        e.Cancel = true;
                        return;
                    }
                    string mismatch = AiMismatch(ai, edited);
                    if (mismatch != null && Ask(mismatch + Environment.NewLine + Environment.NewLine +
                            "Pliki gry będą brane z innego folderu niż ai.txt. Zostawić tak?", MessageBoxButtons.YesNo, DialogResult.Yes) != DialogResult.Yes)
                        e.Cancel = true;
                };

                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                ApplyPaths(edited, aiTarget());
            }
        }

        /// <summary>Zapisuje ścieżki; gdy wskazano inny ai.txt niż otwarty, otwiera go.</summary>
        public void ApplyPaths(GamePaths edited, string aiTarget)
        {
            if (aiTarget != null && File.Exists(aiTarget) && (file == null || !SamePath(aiTarget, file.Path)))
            {
                if (!Quiet)
                {
                    IniFile ini = ReadIni();
                    edited.ToIni(ini, PathsSection(aiTarget));
                    WriteIni(ini);
                }
                if (OpenFile(aiTarget))
                {
                    paths = edited;
                    ReloadGameData();
                    stFile.Text = "Otwarto " + file.Path + "   |   " + DataSummary();
                }
                return;
            }
            paths = edited;
            SavePaths();
            if (file == null) return;
            ReloadGameData();
            FillIssueList();
        }

        void ApplyPathsOnStart(GamePaths saved, string ai)
        {
            ApplyPaths(saved.Clone(), ai);
        }

        string PickFolder(string title, string start)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = title;
                dlg.ShowNewFolderButton = false;
                if (!string.IsNullOrWhiteSpace(start) && Directory.Exists(start.Trim())) dlg.SelectedPath = start.Trim();
                else if (file != null) dlg.SelectedPath = Path.GetDirectoryName(file.Path);
                return dlg.ShowDialog(this) == DialogResult.OK ? dlg.SelectedPath : null;
            }
        }

        string PickAnyFile(string title, string filter, string start)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = title;
                dlg.Filter = filter;
                if (!string.IsNullOrWhiteSpace(start) && File.Exists(start.Trim()))
                {
                    dlg.InitialDirectory = Path.GetDirectoryName(start.Trim());
                    dlg.FileName = Path.GetFileName(start.Trim());
                }
                return dlg.ShowDialog(this) == DialogResult.OK ? dlg.FileName : null;
            }
        }
    }
}
