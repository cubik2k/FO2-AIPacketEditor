// Fallout 2 AI Packet Editor - testy uruchamiane przez Build.ps1 przed zbudowaniem programu.
// Użycie: AIPacketEditor_SelfTest.exe --temp=<folder roboczy> <ai.txt> [<ai.txt> ...]
// Oryginalne pliki ai.txt są tylko czytane; zapis testujemy na kopii w folderze roboczym.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace AiPacketEditor
{
    static class SelfTest
    {
        static int failures;

        static void Check(bool cond, string what)
        {
            Console.WriteLine((cond ? "[OK]    " : "[BŁĄD]  ") + what);
            if (!cond) failures++;
        }

        [STAThread]
        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            string tempRoot = args.Where(a => a.StartsWith("--temp=")).Select(a => a.Substring(7)).FirstOrDefault() ?? Path.GetTempPath();
            List<string> files = args.Where(a => !a.StartsWith("--")).ToList();
            string temp = Path.Combine(tempRoot, "AIPacketEditor_test_" + DateTime.Now.Ticks);
            Directory.CreateDirectory(temp);
            try
            {
                TestModel();
                TestValidator();
                foreach (string a in files) TestRoundTrip(a, temp);
                string src = files.FirstOrDefault(File.Exists);
                if (src != null)
                {
                    TestGameData(src);
                    TestHeaderModel(src, temp);
                    TestPaths(src, temp);
                    TestUi(src, temp);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[WYJĄTEK] " + ex);
                failures++;
            }
            finally
            {
                try { Directory.Delete(temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            Console.WriteLine(failures == 0 ? "Wszystkie testy zaliczone." : "Niezaliczone testy: " + failures);
            return failures == 0 ? 0 : 1;
        }

        static void TestModel()
        {
            AiFile t = AiFile.Parse("[B]\r\nb=1\r\nd=2\r\n\r\n[A]\r\nx=1");
            Check(t.Packets.Count == 2 && !t.FinalNewline, "Model: dwie sekcje, brak końcowego entera");
            AiPacket pb = t.Packets[0];
            pb.Set("c", "5");
            Check(pb.Lines[1] == "c=5", "Model: nowy klucz wstawiony alfabetycznie w środek");
            pb.Set("a", "0");
            Check(pb.Lines[0] == "a=0", "Model: nowy klucz wstawiony na początek");
            pb.Set("z", "9");
            Check(pb.Lines[pb.Lines.Count - 1] == "z=9", "Model: nowy klucz dopisany na koniec");
            pb.Remove("d");
            Check(!pb.Has("d") && pb.Dirty, "Model: usunięcie klucza");
            t.InsertSorted(Schema.CreateDefault("AA", 7));
            Check(t.Packets[0].Name == "AA", "Model: nowy pakiet wstawiony alfabetycznie");
            AiFile t2 = AiFile.Parse(t.Serialize());
            Check(t2.Packets.Count == 3 && t2.Find("A").Get("x") == "1" && t2.Find("AA").Get("packet_num") == "7",
                "Model: po dodaniu pakietu sekcje dalej poprawnie oddzielone");
            AiPacket def = t2.Find("AA");
            Check(Schema.Validate(AiFile.Parse(def.ToText("\r\n")), null).Count(i => i.Error) == 0, "Model: pakiet domyślny nie ma błędów");
        }

        static void TestValidator()
        {
            AiFile v = AiFile.Parse("[P1]\r\npacket_num=5\r\nsecondary_freq=0\r\nattack_who=nobody\r\nhurt_too_much=blind, legs\r\n" +
                                    "chem_primary_desire=1,2,3,4\r\ndistance=random\r\n\r\n[P2]\r\npacket_num=5\r\n");
            List<Issue> iss = Schema.Validate(v, null);
            Check(iss.Any(i => i.Error && i.Key == "secondary_freq"), "Walidacja: secondary_freq=0 to błąd");
            Check(iss.Any(i => i.Error && i.Key == "attack_who"), "Walidacja: nieznana wartość attack_who to błąd");
            Check(iss.Any(i => i.Error && i.Key == "hurt_too_much"), "Walidacja: nieznany warunek hurt_too_much to błąd");
            Check(iss.Any(i => i.Error && i.Key == "chem_primary_desire"), "Walidacja: więcej niż 3 PID-y to błąd");
            Check(iss.Any(i => !i.Error && i.Key == "distance"), "Walidacja: distance=random to ostrzeżenie");
            Check(iss.Count(i => i.Error && i.Key == "packet_num" && i.Text.Contains("5")) == 2, "Walidacja: powtórzony numer pakietu w obu pakietach");
        }

        static void TestRoundTrip(string path, string temp)
        {
            if (!File.Exists(path)) { Console.WriteLine("[POMINIĘTO] brak pliku " + path); return; }
            byte[] orig = File.ReadAllBytes(path);
            AiFile f = AiFile.Load(path);
            string outp = Path.Combine(temp, "roundtrip.txt");
            f.Save(outp);
            Check(orig.SequenceEqual(File.ReadAllBytes(outp)), "Zapis bez zmian odtwarza plik 1:1: " + path + " (" + f.Packets.Count + " pakietów)");
            List<Issue> iss = Schema.Validate(f, null);
            Console.WriteLine("        błędy: " + iss.Count(i => i.Error) + ", ostrzeżenia: " + iss.Count(i => !i.Error));
            foreach (Issue i in iss.Where(x => x.Error).Take(5))
                Console.WriteLine("        - [" + i.Packet.Name + "] " + i.Key + ": " + i.Text);
        }

        static void TestGameData(string src)
        {
            GameData g = GameData.Load(src);
            Console.WriteLine("        dane gry: " + g.Summary());
            Check(g.CombatMsgs.Count > 0, "Dane gry: wczytano combatai.msg");
            Check(g.ProFiles == 0 || g.Critters.Count == g.ProFiles, "Dane gry: odczyt plików PRO postaci");
            if (g.ItemNames.Count > 0) Check(g.ItemNames.ContainsKey(40), "Dane gry: itempid.h zawiera PID 40 (Stimpak)");
        }

        static void TestPaths(string src, string temp)
        {
            string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(src)));
            ResolvedPaths auto = new GamePaths().Resolve(src);
            Check(string.Equals(auto.Root, root, StringComparison.OrdinalIgnoreCase), "Ścieżki: automatyczny folder data to folder nad ai.txt: " + auto.Root);
            Check(auto.ProDir == Path.Combine(root, "proto", "critters"), "Ścieżki: automatyczny folder PRO postaci");
            var manual = new GamePaths { Language = "english", ProDir = @"X:\pro" };
            ResolvedPaths rm = manual.Resolve(src);
            Check(rm.MsgDir == Path.Combine(root, "text", "english", "game") && rm.ProDir == @"X:\pro", "Ścieżki: ręczny język i folder PRO");
            string game = Path.GetDirectoryName(root);
            if (Directory.Exists(Path.Combine(game, "data")))
                Check(string.Equals(GamePaths.FixRoot(game), Path.Combine(game, "data"), StringComparison.OrdinalIgnoreCase),
                    "Ścieżki: wskazanie folderu gry zamienia się na jego folder data");

            string iniPath = Path.Combine(temp, "test.ini");
            var ini = new IniFile();
            ini.Set("AIPacketEditor", "LastFile", src);
            manual.ToIni(ini, "Paths:" + src);
            ini.Save(iniPath);
            IniFile back = IniFile.Load(iniPath);
            GamePaths gp = GamePaths.FromIni(back, "Paths:" + src);
            Check(back.Get("AIPacketEditor", "LastFile") == src && gp.Language == "english" && gp.ProDir == @"X:\pro" && gp.DataRoot == null,
                "Ścieżki: zapis i odczyt ustawień w INI");
            new GamePaths().ToIni(back, "Paths:" + src);
            Check(!back.HasSection("Paths:" + src), "Ścieżki: puste ustawienia usuwają sekcję z INI");

            // ai.txt z jednego moda, folder data z drugiego, o podobnej nazwie.
            var modB = new GamePaths { DataRoot = @"C:\Games\Mod_B\data" };
            Check(MainForm.AiMismatch(@"C:\Games\Mod\data\data\ai.txt", modB) != null,
                "Ścieżki: ai.txt z innego moda niż folder data jest wykrywany");
            Check(MainForm.AiMismatch(@"C:\Games\Mod_B\data\data\ai.txt", modB) == null,
                "Ścieżki: ai.txt z folderu data nie daje ostrzeżenia");
            Check(!MainForm.IsUnder(@"C:\Games\Mod_B2\data\ai.txt", @"C:\Games\Mod_B"),
                "Ścieżki: folder o podobnej nazwie nie jest traktowany jako ten sam");
            Check(MainForm.ExpectedAi(modB) == @"C:\Games\Mod_B\data\data\ai.txt",
                "Ścieżki: ai.txt wyliczany z folderu data");
        }

        static string HeaderOf(string src)
        {
            return Path.Combine(GameData.Load(src).DataRoot, "scripts", "headers", "aipacket.h");
        }

        static void TestHeaderModel(string src, string temp)
        {
            Check(AiHeader.SuggestName("WM1 Nuke Temple Monk") == "AI_WM1_NUKE_TEMPLE_MONK", "aipacket.h: propozycja nazwy z nazwy sekcji");
            Check(AiHeader.SuggestName("Żołnierz BoS (kopia)") == "AI_ZOLNIERZ_BOS_KOPIA", "aipacket.h: propozycja nazwy bez polskich znaków");
            Check(AiHeader.IsValidName("AI_X_1") && !AiHeader.IsValidName("X_1") && !AiHeader.IsValidName("AI_x y"), "aipacket.h: sprawdzanie nazwy stałej");

            string hp = HeaderOf(src);
            if (!File.Exists(hp)) { Console.WriteLine("[POMINIĘTO] brak " + hp); return; }
            byte[] orig = File.ReadAllBytes(hp);
            AiHeader h = AiHeader.Load(hp);
            Check(Encoding.GetEncoding(28591).GetBytes(h.Serialize()).SequenceEqual(orig), "aipacket.h: odczyt i zapis bez zmian 1:1 (" + h.Defines.Count + " stałych)");
            AiDefine last = h.Defines.OrderBy(d => d.Line).Last();
            string line = h.Add("AI_ZZZ_TEST", 999);
            string lastLine = h.Lines[last.Line];
            Check(h.Lines[last.Line + 1] == line && line.IndexOf('(') == lastLine.IndexOf('(') && line.EndsWith("(999)"),
                "aipacket.h: nowa stała za ostatnią, nawias w tej samej kolumnie: " + line);
            Check(h.ByName("AI_ZZZ_TEST") != null && h.ByNumber(999).Count == 1, "aipacket.h: nowa stała widoczna po dodaniu");
            string longLine = h.FormatLine("AI_BARDZO_DLUGA_NAZWA_STALEJ_KTORA_PRZEKRACZA_KOLUMNE", 5);
            Check(longLine.Contains("KOLUMNE (5)"), "aipacket.h: długa nazwa dostaje jedną spację przed liczbą");
        }

        static MainForm NewForm()
        {
            var form = new MainForm
            {
                Quiet = true, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ShowInTaskbar = false
            };
            form.Show();
            Application.DoEvents();
            return form;
        }

        static void TestUi(string src, string temp)
        {
            // 1. Oryginał tylko do odczytu: przegląd wszystkich pakietów z danymi gry.
            using (MainForm form = NewForm())
            {
                Check(form.OpenFile(src), "Okno: otwarcie " + src);
                foreach (AiPacket p in form.CurrentFile.Packets.ToList()) form.TestSelect(p);
                Check(!form.CurrentFile.IsDirty, "Okno: przejrzenie wszystkich pakietów niczego nie zmienia");
                AiPacket withUsers = form.CurrentFile.Packets.FirstOrDefault(p => p.Number.HasValue &&
                    form.Game.CrittersUsing(p.Number.Value).Count > 0);
                if (withUsers != null)
                {
                    form.TestSelect(withUsers);
                    Check(form.TestCritterCount > 0, "Okno: lista postaci dla pakietu [" + withUsers.Name + "]: " + form.TestCritterCount);
                }
                Check(form.TestRangeCount(0).Length > 0, "Okno: licznik tekstów zakresu ataku: " + form.TestRangeCount(0));
                form.TestFilter("attack_who=closest");
                Check(form.TestListCount > 0 && form.TestListCount < form.CurrentFile.Packets.Count, "Okno: filtr klucz=wartość: " + form.TestListCount);
                form.TestFilter("");
                form.Close();
            }

            // 2. Edycja i zapis na kopii.
            string dir = Path.Combine(temp, "data");
            Directory.CreateDirectory(dir);
            string copy = Path.Combine(dir, "ai.txt");
            File.Copy(src, copy);
            string srcHeader = HeaderOf(src);
            string headerCopy = Path.Combine(temp, "scripts", "headers", "aipacket.h");
            if (File.Exists(srcHeader))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(headerCopy));
                File.Copy(srcHeader, headerCopy);
            }
            using (MainForm form = NewForm())
            {
                Check(form.OpenFile(copy), "Okno: otwarcie kopii");
                Check(form.Game.CombatMsgs.Count == 0 && form.Game.ProFiles == 0, "Ścieżki: kopia bez danych gry obok nie ma tekstów ani PRO postaci");
                Check(!File.Exists(headerCopy) || form.Header != null, "Ścieżki: aipacket.h znaleziony automatycznie w <data>\\scripts\\headers");
                form.TestSetPaths(new GamePaths { DataRoot = GameData.Load(src).DataRoot, AiPacketH = File.Exists(headerCopy) ? headerCopy : null });
                Check(form.Game.CombatMsgs.Count > 0 && form.Game.ProFiles > 0, "Ścieżki: dane gry z ustawionego folderu data (" + form.Game.Summary() + ")");
                if (File.Exists(headerCopy))
                    Check(form.Header != null && string.Equals(form.Header.Path, Path.GetFullPath(headerCopy), StringComparison.OrdinalIgnoreCase),
                        "Ścieżki: aipacket.h z ręcznie ustawionej ścieżki");
                int n = form.CurrentFile.Packets.Count;
                AiPacket first = form.CurrentFile.Packets[0];
                form.TestSelect(first);
                form.TestSetInt("aggression", 77);
                Check(first.Get("aggression") == "77" && form.CurrentFile.IsDirty, "Okno: zmiana liczby trafia do pakietu");
                form.TestSetPresent("attack_who", false);
                Check(!first.Has("attack_who"), "Okno: odznaczenie usuwa klucz");
                form.TestSetPresent("attack_who", true);
                Check(first.Has("attack_who"), "Okno: zaznaczenie dodaje klucz");
                form.TestSetCombo("attack_who", "strongest");
                Check(first.Get("attack_who") == "strongest", "Okno: wybór z listy");
                form.TestSetFlag("crippled_legs", true);
                Check((first.Get("hurt_too_much") ?? "").Contains("crippled_legs"), "Okno: flaga hurt_too_much");
                form.TestEditRange(0, 1, "2040");
                Check(first.Get("attack_start") == "2040", "Okno: edycja zakresu komunikatów");

                form.TestPromptAnswer = "ZZZ Test";
                form.NewPacket();
                AiPacket np = form.CurrentFile.Find("ZZZ Test");
                int maxOther = form.CurrentFile.Packets.Where(x => x != np).Max(x => x.Number ?? 0);
                Check(np != null && form.CurrentPacket == np && np.Number == maxOther + 1, "Okno: nowy pakiet z wolnym numerem " + (np != null ? np.Number : null));

                if (File.Exists(headerCopy))
                {
                    Check(form.Header != null && form.Issues.Any(i => i.Packet == np && i.Text.Contains("aipacket.h")),
                        "Okno: pakiet bez stałej ma ostrzeżenie o aipacket.h");
                    byte[] before = File.ReadAllBytes(headerCopy);
                    form.TestPromptAnswer = "AI_ZZZ_TEST";
                    form.AddToHeader();
                    AiHeader h2 = AiHeader.Load(headerCopy);
                    AiDefine d2 = h2.ByName("AI_ZZZ_TEST");
                    Check(d2 != null && d2.Number == np.Number, "Okno: stała dopisana do aipacket.h na dysku: " + (d2 != null ? h2.Lines[d2.Line] : "brak"));
                    Check(h2.Lines.Count == AiHeader.Load(srcHeader).Lines.Count + 1 && h2.Lines.Last().StartsWith("#endif"),
                        "Okno: reszta aipacket.h bez zmian, #endif na końcu");
                    Check(Directory.GetFiles(Path.GetDirectoryName(headerCopy), "aipacket.h.bak_*").Length == 1 &&
                          File.ReadAllBytes(Directory.GetFiles(Path.GetDirectoryName(headerCopy), "aipacket.h.bak_*")[0]).SequenceEqual(before),
                        "Okno: kopia aipacket.h przed pierwszym dopisaniem");
                    Check(!form.Issues.Any(i => i.Packet == np && i.Text.Contains("aipacket.h")), "Okno: po dopisaniu ostrzeżenie znika");
                    form.TestPromptAnswer = "AI_ZZZ_TEST";
                    form.AddToHeader();
                    Check(form.LastWarning != null && form.LastWarning.Contains("już jest"), "Okno: odrzucenie powtórzonej stałej");
                }

                form.TestPromptAnswer = "ZZZ Test 2";
                form.DuplicatePacket();
                AiPacket dup = form.CurrentFile.Find("ZZZ Test 2");
                Check(dup != null && dup.Number == np.Number + 1, "Okno: duplikat dostaje kolejny numer");

                form.TestApplyRaw("[ZZZ Test 3]\r\naggression=1\r\npacket_num=999");
                Check(form.CurrentPacket.Name == "ZZZ Test 3" && form.CurrentPacket.Get("aggression") == "1", "Okno: zastosowanie tekstu sekcji");

                form.TestPromptAnswer = "ZZZ Test";
                form.DuplicatePacket();
                Check(form.LastWarning != null && form.LastWarning.Contains("już istnieje"), "Okno: odrzucenie powtórzonej nazwy");

                Check(form.SaveCurrent(), "Okno: zapis");
                AiFile re = AiFile.Load(copy);
                Check(re.Packets.Count == n + 2 && re.Find("ZZZ Test 3") != null && re.Packets[0].Get("aggression") == "77",
                    "Okno: zapisany plik zawiera zmiany");
                Check(Directory.GetFiles(dir, "ai.txt.bak_*").Length == 1, "Okno: kopia oryginału przed pierwszym zapisem");
                Check(form.SaveCurrent() && Directory.GetFiles(dir, "ai.txt.bak_*").Length == 1, "Okno: drugi zapis nie robi kolejnej kopii");

                form.TestSelect(form.CurrentFile.Find("ZZZ Test 3"));
                form.DeletePacket();
                Check(form.CurrentFile.Find("ZZZ Test 3") == null && form.CurrentFile.IsDirty, "Okno: usunięcie pakietu");

                List<DiffRow> diffs = MainForm.Compare(form.CurrentFile, AiFile.Load(src));
                Check(diffs.Any(d => d.Key == "aggression") && diffs.Any(d => d.Name == "ZZZ Test" && d.TheirValue == "brak pakietu"),
                    "Porównanie: wykrywa zmienioną wartość i nowy pakiet (" + diffs.Count + " różnic)");

                // Zmiana folderu data w ścieżkach przełącza edytowany ai.txt.
                string mod2 = Path.Combine(temp, "mod2");
                string mod2Ai = Path.Combine(mod2, "data", "ai.txt");
                Directory.CreateDirectory(Path.GetDirectoryName(mod2Ai));
                File.Copy(src, mod2Ai);
                var p2 = new GamePaths { DataRoot = mod2 };
                Check(MainForm.AiMismatch(form.CurrentFile.Path, p2) != null, "Ścieżki: otwarty ai.txt nie pasuje do nowego folderu data");
                form.ApplyPaths(p2, MainForm.ExpectedAi(p2));
                Check(MainForm.SamePath(form.CurrentFile.Path, mod2Ai) && MainForm.AiMismatch(form.CurrentFile.Path, p2) == null,
                    "Ścieżki: po OK otwiera się ai.txt z ustawionego folderu data: " + form.CurrentFile.Path);
                form.Close();
            }
        }
    }
}
