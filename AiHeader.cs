// Fallout 2 AI Packet Editor - plik scripts\headers\aipacket.h ze stałymi pakietów AI:
//   #define AI_NUKE_TEMPLE_MONK_GUARD               (191)
// Plik trzymamy linia po linii, więc dopisanie stałej nie zmienia reszty pliku.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AiPacketEditor
{
    public sealed class AiDefine
    {
        public string Name;
        public int Number;
        public int Line;
    }

    public sealed class AiHeader
    {
        static readonly Encoding RawEncoding = Encoding.GetEncoding(28591);
        static readonly Regex DefRx = new Regex(@"^\s*#define\s+(AI_\w+)\s+\(?\s*(-?\d+)\s*\)?", RegexOptions.Compiled);
        static readonly Regex NameRx = new Regex(@"^AI_[A-Z0-9_]+$", RegexOptions.Compiled);
        const int DefaultColumn = 48;

        public string Path;
        public List<string> Lines = new List<string>();
        public string NewLine = "\r\n";
        public bool FinalNewline;
        public List<AiDefine> Defines = new List<AiDefine>();

        public static AiHeader Load(string path)
        {
            string text = RawEncoding.GetString(File.ReadAllBytes(path));
            var h = new AiHeader { Path = System.IO.Path.GetFullPath(path) };
            h.NewLine = text.Contains("\r\n") || !text.Contains("\n") ? "\r\n" : "\n";
            if (text.Length > 0)
            {
                string[] parts = text.Split('\n');
                h.FinalNewline = text.EndsWith("\n");
                int count = h.FinalNewline ? parts.Length - 1 : parts.Length;
                for (int i = 0; i < count; i++) h.Lines.Add(parts[i].TrimEnd('\r'));
            }
            h.Scan();
            return h;
        }

        void Scan()
        {
            Defines.Clear();
            for (int i = 0; i < Lines.Count; i++)
            {
                Match m = DefRx.Match(Lines[i]);
                int n;
                if (m.Success && int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                    Defines.Add(new AiDefine { Name = m.Groups[1].Value, Number = n, Line = i });
            }
        }

        public string Serialize()
        {
            return string.Join(NewLine, Lines.ToArray()) + (FinalNewline ? NewLine : "");
        }

        public void Save()
        {
            File.WriteAllBytes(Path, RawEncoding.GetBytes(Serialize()));
        }

        public AiDefine ByName(string name)
        {
            return Defines.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        public List<AiDefine> ByNumber(int number)
        {
            return Defines.Where(d => d.Number == number).ToList();
        }

        /// <summary>Kolumna nawiasu z liczbą, odczytana z ostatniej stałej w pliku.</summary>
        public int ValueColumn
        {
            get
            {
                for (int i = Defines.Count - 1; i >= 0; i--)
                {
                    string l = Lines[Defines[i].Line];
                    int p = l.IndexOf('(');
                    if (p > 0 && l.IndexOf('\t') < 0) return p;
                }
                return DefaultColumn;
            }
        }

        public string FormatLine(string name, int number)
        {
            string head = "#define " + name;
            int pad = Math.Max(1, ValueColumn - head.Length);
            return head + new string(' ', pad) + "(" + number.ToString(CultureInfo.InvariantCulture) + ")";
        }

        /// <summary>Dopisuje stałą za ostatnią stałą AI_ w pliku (przed #endif). Zwraca dopisaną linię.</summary>
        public string Add(string name, int number)
        {
            string line = FormatLine(name, number);
            int at;
            if (Defines.Count > 0) at = Defines.Max(d => d.Line) + 1;
            else
            {
                at = Lines.FindLastIndex(l => l.TrimStart().StartsWith("#endif", StringComparison.Ordinal));
                if (at < 0) at = Lines.Count;
            }
            Lines.Insert(at, line);
            Scan();
            return line;
        }

        public static bool IsValidName(string name)
        {
            return name != null && NameRx.IsMatch(name);
        }

        /// <summary>Propozycja nazwy stałej z nazwy sekcji: "WM1 Nuke Temple Monk" daje AI_WM1_NUKE_TEMPLE_MONK.</summary>
        public static string SuggestName(string packetName)
        {
            const string pl = "ąćęłńóśźżĄĆĘŁŃÓŚŹŻ";
            const string ascii = "acelnoszzACELNOSZZ";
            var sb = new StringBuilder();
            foreach (char c0 in packetName ?? "")
            {
                int i = pl.IndexOf(c0);
                char c = char.ToUpperInvariant(i >= 0 ? ascii[i] : c0);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
            }
            string s = sb.ToString().Trim('_');
            if (s.Length == 0) s = "NEW_PACKET";
            return s.StartsWith("AI_", StringComparison.Ordinal) ? s : "AI_" + s;
        }
    }
}
