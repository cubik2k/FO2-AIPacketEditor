// Fallout 2 AI Packet Editor - model pliku data\ai.txt.
// Plik trzymamy linia po linii, więc zapis bez zmian odtwarza go bajt w bajt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AiPacketEditor
{
    /// <summary>Jedna sekcja [Nazwa] pliku ai.txt, czyli jeden pakiet AI.</summary>
    public sealed class AiPacket
    {
        public string Name;
        public string HeaderRaw;                       // oryginalna linia nagłówka, null po zmianie nazwy
        public List<string> Lines = new List<string>();    // linie klucz=wartość (i ewentualne komentarze)
        public List<string> Trailing = new List<string>(); // puste linie po sekcji
        public bool Dirty;

        public string HeaderLine { get { return HeaderRaw ?? ("[" + Name + "]"); } }

        public static string KeyOf(string line)
        {
            if (line == null) return null;
            string t = line.Trim();
            if (t.Length == 0 || t[0] == ';' || t[0] == '#') return null;
            int eq = t.IndexOf('=');
            if (eq <= 0) return null;
            return t.Substring(0, eq).Trim();
        }

        public static string ValueOf(string line)
        {
            int eq = line.IndexOf('=');
            return eq < 0 ? "" : line.Substring(eq + 1).Trim();
        }

        public int IndexOf(string key)
        {
            for (int i = 0; i < Lines.Count; i++)
                if (string.Equals(KeyOf(Lines[i]), key, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public bool Has(string key) { return IndexOf(key) >= 0; }

        public string Get(string key)
        {
            int i = IndexOf(key);
            return i < 0 ? null : ValueOf(Lines[i]);
        }

        /// <summary>Ustawia wartość. Nowy klucz trafia na miejsce alfabetyczne, jak w oryginalnym pliku.</summary>
        public void Set(string key, string value)
        {
            if (value == null) value = "";
            int i = IndexOf(key);
            if (i >= 0)
            {
                if (ValueOf(Lines[i]) == value) return;
                Lines[i] = key + "=" + value;
                Dirty = true;
                return;
            }
            int insertAt = -1, lastKey = -1;
            for (int j = 0; j < Lines.Count; j++)
            {
                string k = KeyOf(Lines[j]);
                if (k == null) continue;
                lastKey = j;
                if (insertAt < 0 && string.Compare(k, key, StringComparison.OrdinalIgnoreCase) > 0) insertAt = j;
            }
            if (insertAt < 0) insertAt = lastKey + 1;
            Lines.Insert(insertAt, key + "=" + value);
            Dirty = true;
        }

        public void Remove(string key)
        {
            int i = IndexOf(key);
            if (i < 0) return;
            Lines.RemoveAt(i);
            Dirty = true;
        }

        public IEnumerable<KeyValuePair<string, string>> Pairs()
        {
            foreach (string l in Lines)
            {
                string k = KeyOf(l);
                if (k != null) yield return new KeyValuePair<string, string>(k, ValueOf(l));
            }
        }

        public int? Number
        {
            get
            {
                int n;
                string v = Get("packet_num");
                if (v != null && int.TryParse(v, out n)) return n;
                return null;
            }
        }

        public void Rename(string name)
        {
            if (name == Name) return;
            Name = name;
            HeaderRaw = null;
            Dirty = true;
        }

        public AiPacket CloneAs(string name)
        {
            var p = new AiPacket();
            p.Name = name;
            p.Lines.AddRange(Lines);
            p.Trailing.Add("");
            p.Dirty = true;
            return p;
        }

        public string ToText(string nl)
        {
            var sb = new StringBuilder(HeaderLine);
            foreach (string l in Lines) { sb.Append(nl); sb.Append(l); }
            return sb.ToString();
        }
    }

    /// <summary>Cały plik ai.txt.</summary>
    public sealed class AiFile
    {
        // Latin-1 przenosi każdy bajt 1:1, więc nic się nie przekłamie przy zapisie.
        static readonly Encoding RawEncoding = Encoding.GetEncoding(28591);

        public string Path;
        public List<string> Preamble = new List<string>();
        public List<AiPacket> Packets = new List<AiPacket>();
        public string NewLine = "\r\n";
        public bool FinalNewline;
        public bool StructureDirty;

        public bool IsDirty
        {
            get
            {
                if (StructureDirty) return true;
                foreach (AiPacket p in Packets) if (p.Dirty) return true;
                return false;
            }
        }

        public static bool TryParseHeader(string line, out string name)
        {
            name = null;
            if (line == null) return false;
            string t = line.Trim();
            if (t.Length < 2 || t[0] != '[') return false;
            int c = t.IndexOf(']');
            if (c < 1) return false;
            name = t.Substring(1, c - 1).Trim();
            return true;
        }

        public static AiFile Load(string path)
        {
            AiFile f = Parse(RawEncoding.GetString(File.ReadAllBytes(path)));
            f.Path = System.IO.Path.GetFullPath(path);
            return f;
        }

        public static AiFile Parse(string text)
        {
            var f = new AiFile();
            f.NewLine = text.Contains("\r\n") || !text.Contains("\n") ? "\r\n" : "\n";
            if (text.Length == 0) { f.FinalNewline = false; return f; }
            string[] parts = text.Split('\n');
            f.FinalNewline = text.EndsWith("\n");
            int count = f.FinalNewline ? parts.Length - 1 : parts.Length;
            AiPacket cur = null;
            for (int i = 0; i < count; i++)
            {
                string line = parts[i].TrimEnd('\r');
                string name;
                if (TryParseHeader(line, out name))
                {
                    Close(cur);
                    cur = new AiPacket { Name = name, HeaderRaw = line };
                    f.Packets.Add(cur);
                }
                else if (cur == null) f.Preamble.Add(line);
                else cur.Lines.Add(line);
            }
            Close(cur);
            return f;
        }

        static void Close(AiPacket p)
        {
            if (p == null) return;
            while (p.Lines.Count > 0 && p.Lines[p.Lines.Count - 1].Trim().Length == 0)
            {
                p.Trailing.Insert(0, p.Lines[p.Lines.Count - 1]);
                p.Lines.RemoveAt(p.Lines.Count - 1);
            }
        }

        public string Serialize()
        {
            var all = new List<string>(Preamble);
            for (int i = 0; i < Packets.Count; i++)
            {
                AiPacket p = Packets[i];
                all.Add(p.HeaderLine);
                all.AddRange(p.Lines);
                all.AddRange(p.Trailing);
                if (i < Packets.Count - 1 && p.Trailing.Count == 0) all.Add("");
            }
            return string.Join(NewLine, all.ToArray()) + (FinalNewline ? NewLine : "");
        }

        public void Save(string path)
        {
            File.WriteAllBytes(path, RawEncoding.GetBytes(Serialize()));
            Path = System.IO.Path.GetFullPath(path);
            StructureDirty = false;
            foreach (AiPacket p in Packets) p.Dirty = false;
        }

        public AiPacket Find(string name)
        {
            foreach (AiPacket p in Packets)
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        public int NextFreeNumber()
        {
            int max = -1;
            foreach (AiPacket p in Packets)
            {
                int? n = p.Number;
                if (n.HasValue && n.Value > max) max = n.Value;
            }
            return max + 1;
        }

        /// <summary>Wstawia pakiet w porządku alfabetycznym nazw (tak ułożony jest oryginał).</summary>
        public void InsertSorted(AiPacket p)
        {
            int idx = Packets.FindIndex(x => string.Compare(x.Name, p.Name, StringComparison.OrdinalIgnoreCase) > 0);
            if (idx < 0) Packets.Add(p); else Packets.Insert(idx, p);
            StructureDirty = true;
        }
    }
}
