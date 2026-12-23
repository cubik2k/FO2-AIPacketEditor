// Fallout 2 AI Packet Editor - opis kluczy pakietu AI i sprawdzanie poprawności.
// Źródło: https://fodev.net/files/fo2/ai_txt.html oraz AIBDYMSG.TXT / AIGENMSG.TXT z Fallout 2.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AiPacketEditor
{
    public enum FieldKind { Int, Enum, Flags, PidList, BodyType, GeneralType }

    public sealed class EnumOption
    {
        public readonly string Value;
        public readonly string Code;
        public readonly string Desc;
        public readonly bool Ignored;

        public EnumOption(string value, string code, string desc, bool ignored)
        {
            Value = value; Code = code; Desc = desc; Ignored = ignored;
        }
    }

    public sealed class FieldDef
    {
        public string Key, Label, Group, Desc, Default;
        public FieldKind Kind;
        public EnumOption[] Options;
        public bool Percent, Required, Positive;
    }

    public sealed class RangeDef
    {
        public readonly string Prefix, Label;
        public RangeDef(string prefix, string label) { Prefix = prefix; Label = label; }
        public string StartKey { get { return Prefix + "_start"; } }
        public string EndKey { get { return Prefix + "_end"; } }
    }

    public sealed class Issue
    {
        public bool Error;
        public AiPacket Packet;
        public string Key;
        public string Text;
    }

    public static class Schema
    {
        public static readonly List<FieldDef> Fields = new List<FieldDef>();

        public static readonly RangeDef[] Ranges =
        {
            new RangeDef("attack", "Atak"),
            new RangeDef("move", "Zajmowanie pozycji do ataku"),
            new RangeDef("miss", "Pudło"),
            new RangeDef("run", "Ucieczka"),
            new RangeDef("hit_head", "Trafiony w głowę"),
            new RangeDef("hit_eyes", "Trafiony w oczy"),
            new RangeDef("hit_torso", "Trafiony w tułów"),
            new RangeDef("hit_groin", "Trafiony w krocze"),
            new RangeDef("hit_left_arm", "Trafiony w lewą rękę"),
            new RangeDef("hit_right_arm", "Trafiony w prawą rękę"),
            new RangeDef("hit_left_leg", "Trafiony w lewą nogę"),
            new RangeDef("hit_right_leg", "Trafiony w prawą nogę"),
        };

        public static readonly string[] HurtFlags = { "blind", "crippled", "crippled_arms", "crippled_legs" };
        public static readonly string[] HurtFlagDesc = { "Oślepienie", "Okaleczone ręce i nogi", "Okaleczone ręce", "Okaleczone nogi" };

        // Listy z oryginalnych AIBDYMSG.TXT i AIGENMSG.TXT (gdy pliku nie ma obok ai.txt).
        public static readonly string[] FallbackBodyTypes =
        {
            "Berserk Person", "Boxer", "Cassidy", "Elron", "Gangster", "Ghoul", "Goris", "Junkie", "Kaga", "Lenny",
            "Marcus", "Myron", "None", "Normal Person", "Primitive", "Punk (SF)", "Raider (Khan)", "Raider (Non-Khan)",
            "Robo Brain (Chimp/Ab)", "Robo Brain (Hum/Cyb)", "Robot", "Shi", "Sulik", "Super Mutant (Master Army)",
            "Tough Person", "Wimpy Person"
        };

        public static readonly string[] FallbackGeneralTypes =
        {
            "Badger", "Berserk Person", "Bounty Hunter", "Boxer", "Cassidy", "Chip", "Crazed Robot", "Cyberdog",
            "Dragon (The)", "Elron Guards", "Gangster", "Ghoul", "Goris", "Guard (Normal)", "Guard (Tough)", "Junkie",
            "Kaga (1)", "Kaga (2)", "Kaga (3)", "Kaga (4)", "Kaga (5)", "Khan (Normal)", "Khan (Tough)", "Lenny",
            "Lo Pan", "Marcus", "Myron", "None", "Normal Person", "OZ-7", "OZ-9", "Primitive", "Raider",
            "Raider Captain", "Raider Mercs", "Rat God", "Robo Brain (Chimp/Ab)", "Robo Brain (Hum/Cyb)", "Robot",
            "Ryan", "Shi Guards", "Soldier", "Sulik", "Super Mutant (Master Army)", "The Brain", "Tough Person",
            "Wimpy Person"
        };

        const string GId = "Identyfikacja";
        const string GFight = "Zachowanie w walce";
        const string GRun = "Ucieczka, rany i środki";
        const string GParty = "Członek drużyny gracza";
        const string GMsg = "Komunikaty w walce";

        static Schema()
        {
            Add("packet_num", "Numer pakietu", GId, FieldKind.Int, null,
                "Numer, którym plik PRO postaci wskazuje pakiet. Silnik korzysta z numeru, nie z nazwy sekcji, więc numer musi być unikalny.").Required = true;

            var f = Add("aggression", "Agresja", GFight, FieldKind.Int, "50", "Szansa (0-100%) na agresywne zachowanie w walce.");
            f.Required = true; f.Percent = true;
            Add("max_dist", "Zasięg wrogości", GFight, FieldKind.Int, "10",
                "Odległość od gracza w heksach, w której NPC pozostaje wrogi.").Required = true;
            f = Add("min_to_hit", "Minimalna szansa trafienia", GFight, FieldKind.Int, "20",
                "Najmniejsza szansa trafienia w procentach, przy której NPC w ogóle zaatakuje.");
            f.Required = true; f.Percent = true;
            Add("attack_who", "Wybór celu", GFight, FieldKind.Enum, null, "Kogo NPC wybiera na cel ataku.",
                O("whomever_attacking_me", "0", "Tego, kto go atakuje"),
                O("strongest", "1", "Najsilniejszego"),
                O("weakest", "2", "Najsłabszego"),
                O("whomever", "3", "Kogokolwiek"),
                O("closest", "4", "Najbliższego"));
            Add("best_weapon", "Preferowany rodzaj ataku", GFight, FieldKind.Enum, null, "Jaki rodzaj ataku NPC wybiera najchętniej.",
                O("no_pref", "0", "Bez preferencji"),
                O("melee", "1", "Walka wręcz bronią"),
                O("melee_over_ranged", "2", "Wręcz przed dystansową"),
                O("ranged_over_melee", "3", "Dystansowa przed wręcz"),
                O("ranged", "4", "Broń dystansowa"),
                O("unarmed", "5", "Bez broni"),
                O("unarmed_over_thrown", "6", "Bez broni przed rzucaną"),
                O("random", "7", "Losowo"),
                X("never", "Występuje w danych gry, silnik jej nie rozpoznaje"));
            Add("distance", "Pozycja w walce", GFight, FieldKind.Enum, null, "Jak NPC ustawia się podczas walki.",
                O("stay_close", "0", "Trzyma się blisko gracza"),
                O("charge", "1", "Szarżuje"),
                O("snipe", "2", "Strzela z dystansu"),
                O("on_your_own", "3", "Działa samodzielnie"),
                O("stay", "4", "Zostaje na miejscu"),
                X("random", "Występuje w danych gry, silnik jej nie rozpoznaje"));
            Add("area_attack_mode", "Ogień ciągły (seria)", GFight, FieldKind.Enum, null, "Jak ostrożnie NPC strzela serią w pobliżu sojuszników.",
                O("always", "0", "Zawsze strzela serią"),
                O("sometimes", "1", "Strzela serią bez oglądania się na sojuszników"),
                O("be_sure", "2", "Unika trafienia gracza"),
                O("be_careful", "3", "Uważa, żeby nie trafić gracza"),
                O("be_absolutely_sure", "4", "Za wszelką cenę unika trafienia gracza"),
                X("no_pref", "Występuje w danych gry, silnik jej nie rozpoznaje"));
            f = Add("secondary_freq", "Częstość serii", GFight, FieldKind.Int, "5",
                "Szansa na ogień ciągły wynosi 1/N. Działa przy area_attack_mode sometimes. Nie może być 0.");
            f.Required = true; f.Positive = true;
            f = Add("called_freq", "Częstość strzałów celowanych", GFight, FieldKind.Int, "10",
                "Szansa na strzał w wybraną część ciała wynosi 1/N. Nie może być 0.");
            f.Required = true; f.Positive = true;

            Add("min_hp", "Próg ucieczki (HP)", GRun, FieldKind.Int, "10",
                "Liczba punktów życia, poniżej której NPC zaczyna uciekać.").Required = true;
            Add("run_away_mode", "Tryb ucieczki", GRun, FieldKind.Enum, null,
                "Przy jakich obrażeniach (procent maksymalnych HP) NPC ucieka.",
                O("none", null, "Nieustawione"),
                O("coward", null, "Tchórz, ucieka od razu (0%)"),
                O("finger_hurts", null, "Boli palec (25%)"),
                O("bleeding", null, "Krwawi (40%)"),
                O("not_feeling_good", null, "Źle się czuje (60%)"),
                O("tourniquet", null, "Potrzebna opaska uciskowa (75%)"),
                O("never", null, "Nigdy nie ucieka (100%)"));
            Add("hurt_too_much", "Rany zmuszające do ucieczki", GRun, FieldKind.Flags, "",
                "Stany, po których NPC uznaje, że jest zbyt ranny i ucieka.");
            Add("chem_use", "Używanie środków", GRun, FieldKind.Enum, null, "Kiedy NPC sięga po leki i używki.",
                O("clean", "0", "Nie używa"),
                O("stims_when_hurt_little", "1", "Stimpaki przy lekkich ranach"),
                O("stims_when_hurt_lots", "2", "Stimpaki przy ciężkich ranach"),
                O("sometimes", "3", "Czasami"),
                O("anytime", "4", "W każdej chwili"),
                O("always", "5", "Zawsze"));
            Add("chem_primary_desire", "Ulubione środki (PID)", GRun, FieldKind.PidList, "-1",
                "Do trzech PID-ów przedmiotów oddzielonych przecinkami, albo -1, gdy brak preferencji.");

            Add("disposition", "Postawa w drużynie", GParty, FieldKind.Enum, null,
                "Tryb walki członka drużyny, ustawiany też w rozmowie z towarzyszem.",
                O("none", "-1", "Brak"),
                O("-1", "-1", "Brak (zapis liczbowy, jak none)"),
                O("custom", "0", "Własne ustawienia"),
                O("coward", "1", "Tchórz"),
                O("defensive", "2", "Obrona"),
                O("aggressive", "3", "Agresja"),
                O("berserk", "4", "Szał"));

            Add("body_type", "Typ ciała", GMsg, FieldKind.BodyType, "None",
                "Kategoria okrzyków po trafieniu, z pliku AIBDYMSG.TXT.");
            Add("general_type", "Typ ogólny", GMsg, FieldKind.GeneralType, "None",
                "Kategoria zaczepek w walce, z pliku AIGENMSG.TXT.");
            f = Add("chance", "Szansa komunikatu", GMsg, FieldKind.Int, "15",
                "Szansa (0-100%), że w danej chwili walki pojawi się komunikat.");
            f.Required = true; f.Percent = true;
            Add("font", "Czcionka", GMsg, FieldKind.Int, "101",
                "Czcionka napisów w walce: 101 w wersji US, 102-104 w innych wersjach.").Required = true;
            Add("color", "Kolor tekstu", GMsg, FieldKind.Int, "58",
                "Kolor napisów w walce (w oryginale zawsze 58).").Required = true;
            Add("outline_color", "Kolor obwódki", GMsg, FieldKind.Int, "55",
                "Kolor obwódki napisów (w oryginale zawsze 55).").Required = true;
        }

        static FieldDef Add(string key, string label, string group, FieldKind kind, string def, string desc, params EnumOption[] opts)
        {
            var f = new FieldDef { Key = key, Label = label, Group = group, Kind = kind, Default = def, Desc = desc };
            if (opts != null && opts.Length > 0)
            {
                f.Options = opts;
                if (def == null) f.Default = opts[0].Value;
            }
            Fields.Add(f);
            return f;
        }

        static EnumOption O(string value, string code, string desc) { return new EnumOption(value, code, desc, false); }
        static EnumOption X(string value, string desc) { return new EnumOption(value, null, desc, true); }

        public static FieldDef Find(string key)
        {
            foreach (FieldDef f in Fields)
                if (string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }

        public static RangeDef FindRange(string key)
        {
            foreach (RangeDef r in Ranges)
                if (string.Equals(r.StartKey, key, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(r.EndKey, key, StringComparison.OrdinalIgnoreCase)) return r;
            return null;
        }

        public static EnumOption FindOption(FieldDef f, string value)
        {
            if (f.Options == null || value == null) return null;
            foreach (EnumOption o in f.Options)
                if (string.Equals(o.Value, value.Trim(), StringComparison.OrdinalIgnoreCase)) return o;
            return null;
        }

        public static IList<string> TypeList(FieldKind kind, GameData g)
        {
            if (kind == FieldKind.BodyType)
                return g != null && g.BodyTypes.Count > 0 ? (IList<string>)g.BodyTypes : FallbackBodyTypes;
            return g != null && g.GeneralTypes.Count > 0 ? (IList<string>)g.GeneralTypes : FallbackGeneralTypes;
        }

        public static bool TryInt(string s, out long n)
        {
            return long.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
        }

        /// <summary>Nowy pakiet z sensownymi wartościami startowymi.</summary>
        public static AiPacket CreateDefault(string name, int number)
        {
            var p = new AiPacket { Name = name, Dirty = true };
            p.Trailing.Add("");
            foreach (FieldDef f in Fields)
            {
                if (f.Kind == FieldKind.Flags) continue;
                p.Set(f.Key, f.Key == "packet_num" ? number.ToString(CultureInfo.InvariantCulture) : f.Default);
            }
            p.Set("area_attack_mode", "be_careful");
            p.Set("distance", "on_your_own");
            p.Set("run_away_mode", "bleeding");
            string[,] ranges =
            {
                { "hit_head", "50000", "50000" }, { "hit_left_arm", "50010", "50010" }, { "hit_right_arm", "50020", "50020" },
                { "hit_torso", "50030", "50030" }, { "hit_right_leg", "50060", "50060" }, { "hit_left_leg", "50070", "50070" },
                { "hit_eyes", "50080", "50080" }, { "hit_groin", "50090", "50090" }, { "run", "50100", "50100" },
                { "move", "50110", "50120" }, { "attack", "50130", "50140" }, { "miss", "50150", "50160" }
            };
            for (int i = 0; i < ranges.GetLength(0); i++)
            {
                p.Set(ranges[i, 0] + "_start", ranges[i, 1]);
                p.Set(ranges[i, 0] + "_end", ranges[i, 2]);
            }
            return p;
        }

        // ---------------- sprawdzanie ----------------

        static Issue Err(AiPacket p, string key, string text) { return new Issue { Error = true, Packet = p, Key = key, Text = text }; }
        static Issue Warn(AiPacket p, string key, string text) { return new Issue { Error = false, Packet = p, Key = key, Text = text }; }

        public static List<Issue> Validate(AiFile file, GameData g, AiHeader header = null)
        {
            var list = new List<Issue>();
            var byNum = new Dictionary<int, List<AiPacket>>();
            var byName = new Dictionary<string, List<AiPacket>>(StringComparer.OrdinalIgnoreCase);
            foreach (AiPacket p in file.Packets)
            {
                ValidatePacket(p, g, list);
                int? n = p.Number;
                if (n.HasValue && header != null && header.ByNumber(n.Value).Count == 0)
                    list.Add(Warn(p, "packet_num", "Numer " + n.Value + " nie ma stałej w aipacket.h, więc skrypty nie odwołają się do pakietu po nazwie (Pakiet > Dodaj do aipacket.h)."));
                if (n.HasValue)
                {
                    List<AiPacket> l;
                    if (!byNum.TryGetValue(n.Value, out l)) byNum[n.Value] = l = new List<AiPacket>();
                    l.Add(p);
                }
                List<AiPacket> ln;
                if (!byName.TryGetValue(p.Name, out ln)) byName[p.Name] = ln = new List<AiPacket>();
                ln.Add(p);
            }
            foreach (var kv in byNum)
            {
                if (kv.Value.Count < 2) continue;
                foreach (AiPacket p in kv.Value)
                {
                    AiPacket me = p;
                    string others = string.Join(", ", kv.Value.Where(x => x != me).Select(x => x.Name).ToArray());
                    list.Add(Err(p, "packet_num", "Numer " + kv.Key + " ma też: " + others + ". Postacie dostaną tylko jeden z tych pakietów."));
                }
            }
            foreach (var kv in byName)
            {
                if (kv.Value.Count < 2) continue;
                foreach (AiPacket p in kv.Value)
                    list.Add(Err(p, "", "Nazwa sekcji [" + p.Name + "] powtarza się w pliku."));
            }
            return list;
        }

        static void ValidatePacket(AiPacket p, GameData g, List<Issue> list)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in p.Pairs())
            {
                string key = kv.Key, v = kv.Value;
                if (!seen.Add(key)) { list.Add(Warn(p, key, "Klucz występuje w sekcji więcej niż raz.")); continue; }
                if (FindRange(key) != null)
                {
                    long r;
                    if (!TryInt(v, out r)) list.Add(Err(p, key, "Wartość \"" + v + "\" nie jest liczbą całkowitą."));
                    continue;
                }
                FieldDef f = Find(key);
                if (f == null) { list.Add(Warn(p, key, "Nieznany klucz, silnik go pominie.")); continue; }
                switch (f.Kind)
                {
                    case FieldKind.Int:
                        {
                            long n;
                            if (!TryInt(v, out n)) { list.Add(Err(p, key, "Wartość \"" + v + "\" nie jest liczbą całkowitą.")); break; }
                            if (f.Percent && (n < 0 || n > 100)) list.Add(Warn(p, key, "Wartość " + n + " jest spoza zakresu 0-100%."));
                            if (f.Positive && n <= 0) list.Add(Err(p, key, "Wartość musi być większa od 0, bo silnik losuje szansę 1/N."));
                            if (f.Key == "packet_num" && n < 0) list.Add(Err(p, key, "Numer pakietu nie może być ujemny."));
                            break;
                        }
                    case FieldKind.Enum:
                        {
                            EnumOption o = FindOption(f, v);
                            if (v.Length == 0) list.Add(Warn(p, key, "Pusta wartość."));
                            else if (o == null)
                                list.Add(Err(p, key, "Nieznana wartość \"" + v + "\". Dozwolone: " +
                                    string.Join(", ", f.Options.Where(x => !x.Ignored).Select(x => x.Value).ToArray()) + "."));
                            else if (o.Ignored) list.Add(Warn(p, key, "Wartość \"" + v + "\" występuje w danych gry, ale silnik jej nie rozpoznaje."));
                            break;
                        }
                    case FieldKind.BodyType:
                    case FieldKind.GeneralType:
                        {
                            IList<string> types = TypeList(f.Kind, g);
                            if (!types.Contains(v, StringComparer.OrdinalIgnoreCase))
                                list.Add(Warn(p, key, "Typ \"" + v + "\" nie występuje w " +
                                    (f.Kind == FieldKind.BodyType ? "AIBDYMSG.TXT" : "AIGENMSG.TXT") + "."));
                            break;
                        }
                    case FieldKind.Flags:
                        foreach (string t0 in v.Split(','))
                        {
                            string t = t0.Trim();
                            if (t.Length > 0 && !HurtFlags.Contains(t, StringComparer.OrdinalIgnoreCase))
                                list.Add(Err(p, key, "Nieznany warunek \"" + t + "\". Dozwolone: " + string.Join(", ", HurtFlags) + "."));
                        }
                        break;
                    case FieldKind.PidList:
                        {
                            string[] tokens = v.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
                            if (tokens.Length == 0) list.Add(Warn(p, key, "Pusta lista. Wpisz -1, jeśli NPC nie ma ulubionych środków."));
                            if (tokens.Length > 3) list.Add(Err(p, key, "Lista może mieć najwyżej 3 PID-y."));
                            foreach (string t in tokens)
                            {
                                int pid;
                                if (!int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out pid))
                                    list.Add(Err(p, key, "\"" + t + "\" nie jest numerem PID."));
                                else if (pid != -1 && g != null && g.ItemNames.Count > 0 && !g.ItemNames.ContainsKey(pid))
                                    list.Add(Warn(p, key, "PID " + pid + " nie występuje w itempid.h."));
                            }
                            break;
                        }
                }
            }
            foreach (FieldDef f in Fields)
            {
                if (!f.Required || p.Has(f.Key)) continue;
                if (f.Key == "packet_num") list.Add(Err(p, f.Key, "Brak numeru pakietu, postacie nie mogą go użyć."));
                else list.Add(Warn(p, f.Key, "Brak klucza, a w oryginalnym ai.txt mają go wszystkie pakiety."));
            }
            foreach (RangeDef rd in Ranges)
            {
                string a = p.Get(rd.StartKey), b = p.Get(rd.EndKey);
                if (a == null && b == null) { list.Add(Warn(p, rd.StartKey, "Brak zakresu komunikatów: " + rd.Label + ".")); continue; }
                if (a == null || b == null) { list.Add(Warn(p, a == null ? rd.StartKey : rd.EndKey, "Zakres \"" + rd.Label + "\" ma tylko jeden koniec.")); continue; }
                long x, y;
                if (TryInt(a, out x) && TryInt(b, out y) && x > y)
                    list.Add(Warn(p, rd.StartKey, "Początek zakresu \"" + rd.Label + "\" (" + x + ") jest większy niż koniec (" + y + ")."));
            }
        }
    }
}
