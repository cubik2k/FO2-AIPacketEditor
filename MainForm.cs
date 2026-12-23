// Fallout 2 AI Packet Editor - główne okno: pola i budowa interfejsu.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace AiPacketEditor
{
    sealed class FieldRow
    {
        public FieldDef Def;
        public CheckBox Present;
        public Control Editor;
        public NumericUpDown Num;
        public ComboBox Combo;
        public TextBox Text;
        public CheckBox[] Flags;
        public Label Desc;
    }

    public sealed class DiffRow
    {
        public AiPacket Mine;
        public AiPacket Theirs;
        public string Name, Key, MineValue, TheirValue;
    }

    public sealed partial class MainForm : Form
    {
        public const string Version = "1.2";
        public const string DocUrl = "https://fodev.net/files/fo2/ai_txt.html";
        public const string RepoUrl = "https://github.com/cubik2k/FO2-AIPacketEditor";

        public bool Quiet;              // tryb testów: bez okien dialogowych
        public string StartFile;
        public string TestPromptAnswer;
        public string LastWarning;

        AiFile file;
        GameData game;
        AiHeader header;            // scripts\headers\aipacket.h, null gdy nie znaleziono
        GamePaths paths = new GamePaths();  // ścieżki do plików gry dla otwartego ai.txt
        AiPacket current;
        bool loading;
        readonly HashSet<string> backedUp = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<Issue> issues = new List<Issue>();
        readonly Dictionary<AiPacket, int[]> issueCounts = new Dictionary<AiPacket, int[]>();
        readonly string iniPath;

        TextBox filterBox;
        ListView packetList;
        Label nameLabel;
        TabControl tabs;
        TabPage tabParams, tabMsgs, tabCritters, tabRaw, tabIssues;
        readonly List<FieldRow> rows = new List<FieldRow>();
        DataGridView rangeGrid;
        TextBox msgPreview;
        ListView critterList;
        Label critterNote;
        TextBox rawBox;
        ListView issueList;
        Label issueSummary;
        ToolStripStatusLabel stFile, stInfo;
        readonly ToolTip tip = new ToolTip { AutoPopDelay = 15000 };
        SplitContainer split;
        int sortColumn;
        bool sortDesc;

        public AiFile CurrentFile { get { return file; } }
        public AiPacket CurrentPacket { get { return current; } }
        public GameData Game { get { return game; } }
        public List<Issue> Issues { get { return issues; } }

        public MainForm()
        {
            Font = new Font("Segoe UI", 9f);
            Size = new Size(1320, 860);
            MinimumSize = new Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;
            iniPath = Path.Combine(Application.StartupPath, "AIPacketEditor.ini");
            BuildUi();
            UpdateTitle();
        }

        static ToolStripMenuItem Item(string text, Keys keys, EventHandler h)
        {
            var i = new ToolStripMenuItem(text);
            if (keys != Keys.None) i.ShortcutKeys = keys;
            i.Click += h;
            return i;
        }

        void BuildUi()
        {
            var menu = new MenuStrip();
            var mFile = new ToolStripMenuItem("&Plik");
            mFile.DropDownItems.Add(Item("&Otwórz ai.txt...", Keys.Control | Keys.O, delegate { OpenWithDialog(); }));
            mFile.DropDownItems.Add(Item("&Zapisz", Keys.Control | Keys.S, delegate { SaveCurrent(); }));
            mFile.DropDownItems.Add(Item("Zapisz &jako...", Keys.Control | Keys.Shift | Keys.S, delegate { SaveAs(); }));
            mFile.DropDownItems.Add(Item("&Wczytaj ponownie z dysku", Keys.None, delegate { Reload(); }));
            mFile.DropDownItems.Add(new ToolStripSeparator());
            mFile.DropDownItems.Add(Item("Odśwież &dane gry (combatai.msg, PRO postaci, aipacket.h)", Keys.None, delegate { ReloadGameData(); }));
            mFile.DropDownItems.Add(Item("Ś&cieżki do plików gry...", Keys.Control | Keys.P, delegate { EditPaths(); }));
            mFile.DropDownItems.Add(new ToolStripSeparator());
            mFile.DropDownItems.Add(Item("Za&kończ", Keys.None, delegate { Close(); }));

            var mPacket = new ToolStripMenuItem("P&akiet");
            mPacket.DropDownItems.Add(Item("&Nowy pakiet...", Keys.Control | Keys.N, delegate { NewPacket(); }));
            mPacket.DropDownItems.Add(Item("&Duplikuj pakiet...", Keys.Control | Keys.D, delegate { DuplicatePacket(); }));
            mPacket.DropDownItems.Add(Item("&Zmień nazwę...", Keys.F2, delegate { RenamePacket(); }));
            mPacket.DropDownItems.Add(Item("&Usuń pakiet", Keys.Control | Keys.Delete, delegate { DeletePacket(); }));
            mPacket.DropDownItems.Add(new ToolStripSeparator());
            mPacket.DropDownItems.Add(Item("Dodaj do &aipacket.h...", Keys.Control | Keys.H, delegate { AddToHeader(); }));

            var mTools = new ToolStripMenuItem("&Narzędzia");
            mTools.DropDownItems.Add(Item("&Sprawdź plik", Keys.F5, delegate { tabs.SelectedTab = tabIssues; RunValidation(true); }));
            mTools.DropDownItems.Add(Item("&Porównaj z innym ai.txt...", Keys.None, delegate { CompareWithFile(); }));

            var mHelp = new ToolStripMenuItem("Pomo&c");
            mHelp.DropDownItems.Add(Item("Dokumentacja formatu ai.txt (fodev.net)", Keys.None, delegate { OpenDoc(); }));
            mHelp.DropDownItems.Add(Item("&O programie", Keys.None, delegate { About(); }));

            menu.Items.AddRange(new ToolStripItem[] { mFile, mPacket, mTools, mHelp });

            var status = new StatusStrip();
            stFile = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            stInfo = new ToolStripStatusLabel();
            status.Items.Add(stFile);
            status.Items.Add(stInfo);

            split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };

            // --- lewa strona: lista pakietów ---
            packetList = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false,
                MultiSelect = false, GridLines = true
            };
            packetList.Columns.Add("Nazwa pakietu", 205);
            packetList.Columns.Add("Nr", 50, HorizontalAlignment.Right);
            packetList.Columns.Add("Uwagi", 60, HorizontalAlignment.Right);
            packetList.SelectedIndexChanged += PacketList_SelectedIndexChanged;
            packetList.ColumnClick += PacketList_ColumnClick;
            packetList.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) { DeletePacket(); e.Handled = true; } };
            var hint = new Label
            {
                Dock = DockStyle.Top, Height = 36, ForeColor = Color.DimGray, Padding = new Padding(2, 3, 2, 0),
                Text = "Filtr: część nazwy, numer pakietu albo klucz=wartość, np. attack_who=closest"
            };
            filterBox = new TextBox { Dock = DockStyle.Top };
            filterBox.TextChanged += delegate { RebuildList(); };
            split.Panel1.Controls.Add(packetList);
            split.Panel1.Controls.Add(hint);
            split.Panel1.Controls.Add(filterBox);

            // --- prawa strona: zakładki ---
            nameLabel = new Label
            {
                Dock = DockStyle.Top, Height = 38, Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6, 0, 0, 0)
            };
            tabs = new TabControl { Dock = DockStyle.Fill };
            BuildParamsTab();
            BuildMsgsTab();
            BuildCrittersTab();
            BuildRawTab();
            BuildIssuesTab();
            tabs.SelectedIndexChanged += delegate { OnTabChanged(); };
            split.Panel2.Controls.Add(tabs);
            split.Panel2.Controls.Add(nameLabel);

            Controls.Add(split);
            Controls.Add(status);
            Controls.Add(menu);
            MainMenuStrip = menu;
            split.Panel1MinSize = 220;
            split.SplitterDistance = 345;
        }

        void BuildParamsTab()
        {
            tabParams = new TabPage("Parametry AI");
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var tbl = new TableLayoutPanel
            {
                ColumnCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top, Padding = new Padding(6)
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            string group = null;
            int r = 0;
            foreach (FieldDef f in Schema.Fields)
            {
                if (f.Group != group)
                {
                    group = f.Group;
                    var gl = new Label
                    {
                        Text = group, AutoSize = true, Font = new Font(Font.FontFamily, 10f, FontStyle.Bold),
                        ForeColor = Color.FromArgb(40, 70, 120), Margin = new Padding(3, r == 0 ? 3 : 16, 3, 4)
                    };
                    tbl.RowCount = r + 1;
                    tbl.Controls.Add(gl, 0, r);
                    tbl.SetColumnSpan(gl, 3);
                    r++;
                }
                FieldRow row = CreateRow(f);
                tbl.RowCount = r + 1;
                tbl.Controls.Add(row.Present, 0, r);
                tbl.Controls.Add(row.Editor, 1, r);
                tbl.Controls.Add(row.Desc, 2, r);
                r++;
                rows.Add(row);
            }
            var foot = new Label
            {
                AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(3, 16, 3, 3),
                Text = "Zaznaczony klucz jest zapisany w pakiecie, odznaczony zostanie z pakietu usunięty. " +
                       "Zakresy komunikatów edytujesz w zakładce \"Komunikaty walki\"."
            };
            tbl.RowCount = r + 1;
            tbl.Controls.Add(foot, 0, r);
            tbl.SetColumnSpan(foot, 3);
            scroll.Controls.Add(tbl);
            tabParams.Controls.Add(scroll);
            tabs.TabPages.Add(tabParams);
        }

        FieldRow CreateRow(FieldDef f)
        {
            var row = new FieldRow { Def = f };
            row.Present = new CheckBox { Text = f.Key, AutoSize = true, Margin = new Padding(3, 5, 3, 3) };
            tip.SetToolTip(row.Present, f.Label + Environment.NewLine + "Zaznaczone: klucz jest w pakiecie. Odznaczone: klucz zostanie usunięty.");
            row.Desc = new Label
            {
                AutoSize = true, MaximumSize = new Size(640, 0), Margin = new Padding(3, 5, 3, 5),
                ForeColor = Color.FromArgb(70, 70, 70)
            };
            switch (f.Kind)
            {
                case FieldKind.Int:
                    row.Num = new NumericUpDown { Minimum = int.MinValue, Maximum = int.MaxValue, Width = 130 };
                    row.Num.ValueChanged += delegate { WriteRow(row); };
                    row.Editor = row.Num;
                    break;
                case FieldKind.Flags:
                    var flow = new FlowLayoutPanel
                    {
                        AutoSize = true, WrapContents = true, MaximumSize = new Size(295, 0), Margin = new Padding(0)
                    };
                    row.Flags = new CheckBox[Schema.HurtFlags.Length];
                    for (int i = 0; i < Schema.HurtFlags.Length; i++)
                    {
                        var cb = new CheckBox { Text = Schema.HurtFlags[i], AutoSize = true };
                        tip.SetToolTip(cb, Schema.HurtFlagDesc[i]);
                        cb.CheckedChanged += delegate { WriteRow(row); };
                        row.Flags[i] = cb;
                        flow.Controls.Add(cb);
                    }
                    row.Editor = flow;
                    break;
                case FieldKind.PidList:
                    row.Text = new TextBox { Width = 280 };
                    row.Text.TextChanged += delegate { WriteRow(row); };
                    row.Editor = row.Text;
                    break;
                default:
                    row.Combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = 280, MaxDropDownItems = 25 };
                    FillCombo(row);
                    row.Combo.TextChanged += delegate { WriteRow(row); };
                    row.Editor = row.Combo;
                    break;
            }
            row.Present.CheckedChanged += delegate
            {
                row.Editor.Enabled = row.Present.Checked;
                WriteRow(row);
            };
            row.Editor.Enabled = false;
            UpdateRowDesc(row);
            return row;
        }

        void FillCombo(FieldRow row)
        {
            row.Combo.Items.Clear();
            if (row.Def.Options != null)
            {
                foreach (EnumOption o in row.Def.Options) row.Combo.Items.Add(o.Value);
            }
            else
            {
                foreach (string s in Schema.TypeList(row.Def.Kind, game)) row.Combo.Items.Add(s);
            }
        }

        void BuildMsgsTab()
        {
            tabMsgs = new TabPage("Komunikaty walki");
            var sp = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            rangeGrid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, RowHeadersVisible = false, MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = SystemColors.Window
            };
            AddCol("Kategoria", 150, true);
            AddCol("Od (_start)", 70, false);
            AddCol("Do (_end)", 70, false);
            AddCol("Tekstów", 55, true);
            AddCol("Przykładowy tekst z combatai.msg", 380, true);
            foreach (RangeDef rd in Schema.Ranges)
            {
                int i = rangeGrid.Rows.Add(rd.Label, "", "", "", "");
                rangeGrid.Rows[i].Tag = rd;
            }
            rangeGrid.CellValidating += RangeGrid_CellValidating;
            rangeGrid.CellEndEdit += RangeGrid_CellEndEdit;
            rangeGrid.CurrentCellChanged += delegate { UpdateMsgPreview(); };
            var note = new Label
            {
                Dock = DockStyle.Top, Height = 40, ForeColor = Color.DimGray, Padding = new Padding(3, 4, 3, 0),
                Text = "Numery wskazują linie w text\\<język>\\game\\combatai.msg. Puste pole usuwa klucz z pakietu. " +
                       "Silnik zwiększa hit_groin_end o 1 po odczycie, więc zakres krocza w grze jest o jeden tekst dłuższy."
            };
            msgPreview = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 9.5f), BackColor = SystemColors.Window
            };
            sp.Panel1.Controls.Add(rangeGrid);
            sp.Panel2.Controls.Add(msgPreview);
            sp.Panel2.Controls.Add(note);
            tabMsgs.Controls.Add(sp);
            tabs.TabPages.Add(tabMsgs);
        }

        void AddCol(string header, int weight, bool ro)
        {
            var c = new DataGridViewTextBoxColumn
            {
                HeaderText = header, FillWeight = weight, ReadOnly = ro, SortMode = DataGridViewColumnSortMode.NotSortable
            };
            if (ro) c.DefaultCellStyle.ForeColor = Color.FromArgb(60, 60, 60);
            rangeGrid.Columns.Add(c);
        }

        void BuildCrittersTab()
        {
            tabCritters = new TabPage("Postacie z pakietem");
            critterNote = new Label { Dock = DockStyle.Top, Height = 44, ForeColor = Color.DimGray, Padding = new Padding(3, 4, 3, 0) };
            critterList = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
            critterList.Columns.Add("PID", 90, HorizontalAlignment.Right);
            critterList.Columns.Add("Plik PRO", 110);
            critterList.Columns.Add("Nazwa (pro_crit.msg)", 320);
            critterList.Columns.Add("Drużyna", 70, HorizontalAlignment.Right);
            tabCritters.Controls.Add(critterList);
            tabCritters.Controls.Add(critterNote);
            tabs.TabPages.Add(tabCritters);
        }

        void BuildRawTab()
        {
            tabRaw = new TabPage("Tekst sekcji");
            rawBox = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false,
                Font = new Font("Consolas", 10f), AcceptsReturn = true
            };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38, Padding = new Padding(3) };
            var apply = new Button { Text = "Zastosuj zmiany", AutoSize = true };
            apply.Click += delegate { ApplyRaw(); };
            var revert = new Button { Text = "Przywróć", AutoSize = true };
            revert.Click += delegate { if (current != null) rawBox.Text = current.ToText(file.NewLine); };
            var lbl = new Label
            {
                AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(10, 8, 3, 3),
                Text = "Pierwsza linia to [nazwa sekcji], dalej linie klucz=wartość. Zmiany trafią do pakietu po kliknięciu \"Zastosuj zmiany\"."
            };
            bar.Controls.Add(apply);
            bar.Controls.Add(revert);
            bar.Controls.Add(lbl);
            tabRaw.Controls.Add(rawBox);
            tabRaw.Controls.Add(bar);
            tabs.TabPages.Add(tabRaw);
        }

        void BuildIssuesTab()
        {
            tabIssues = new TabPage("Sprawdzenie pliku");
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(3) };
            var again = new Button { Text = "Sprawdź ponownie (F5)", AutoSize = true };
            again.Click += delegate { RunValidation(true); };
            issueSummary = new Label { AutoSize = true, Margin = new Padding(10, 8, 3, 3) };
            top.Controls.Add(again);
            top.Controls.Add(issueSummary);
            issueList = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
            issueList.Columns.Add("Waga", 90);
            issueList.Columns.Add("Pakiet", 200);
            issueList.Columns.Add("Klucz", 150);
            issueList.Columns.Add("Opis", 620);
            issueList.DoubleClick += delegate
            {
                if (issueList.SelectedItems.Count == 0) return;
                var iss = (Issue)issueList.SelectedItems[0].Tag;
                GoToPacket(iss.Packet, iss.Key);
            };
            tabIssues.Controls.Add(issueList);
            tabIssues.Controls.Add(top);
            tabs.TabPages.Add(tabIssues);
        }
    }
}
