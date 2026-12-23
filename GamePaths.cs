// Fallout 2 AI Packet Editor - ścieżki do plików gry i plik ustawień INI.
// Puste pole oznacza ścieżkę wyliczaną automatycznie względem ai.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AiPacketEditor
{
    public sealed class ResolvedPaths
    {
        public string AiDir, Root, MsgDir, TypesDir, ItemPidH, AiPacketH, ProDir;
    }

    public sealed class GamePaths
    {
        public string DataRoot;     // folder data gry albo moda (z podfolderami text, proto, scripts, data)
        public string Language;     // podfolder text\<język>, np. english
        public string TypesDir;     // folder z AIBDYMSG.TXT i AIGENMSG.TXT
        public string ItemPidH;     // plik itempid.h
        public string AiPacketH;    // plik aipacket.h
        public string ProDir;       // folder proto\critters

        public GamePaths Clone() { return (GamePaths)MemberwiseClone(); }

        static string N(string s) { return string.IsNullOrWhiteSpace(s) ? null : s.Trim(); }

        public bool IsEmpty
        {
            get { return N(DataRoot) == null && N(Language) == null && N(TypesDir) == null && N(ItemPidH) == null && N(AiPacketH) == null && N(ProDir) == null; }
        }

        public ResolvedPaths Resolve(string aiPath)
        {
            var r = new ResolvedPaths();
            string aiDir = aiPath == null ? null : Path.GetDirectoryName(Path.GetFullPath(aiPath));
            r.AiDir = aiDir;
            if (N(DataRoot) != null) r.Root = Path.GetFullPath(N(DataRoot));
            else if (aiDir != null)
            {
                DirectoryInfo p = Directory.GetParent(aiDir);
                r.Root = p != null ? p.FullName : aiDir;
            }
            if (N(Language) != null && r.Root != null) r.MsgDir = Path.Combine(r.Root, "text", N(Language), "game");
            else r.MsgDir = GameData.FindMsgDir(r.Root);
            r.TypesDir = N(TypesDir) ?? aiDir;
            r.ItemPidH = N(ItemPidH) ?? (r.Root == null ? null : Path.Combine(r.Root, "scripts", "headers", "itempid.h"));
            r.AiPacketH = N(AiPacketH) ?? (r.Root == null ? null : Path.Combine(r.Root, "scripts", "headers", "aipacket.h"));
            r.ProDir = N(ProDir) ?? (r.Root == null ? null : Path.Combine(r.Root, "proto", "critters"));
            return r;
        }

        public static GamePaths FromIni(IniFile ini, string section)
        {
            return new GamePaths
            {
                DataRoot = ini.Get(section, "DataRoot"),
                Language = ini.Get(section, "Language"),
                TypesDir = ini.Get(section, "TypesDir"),
                ItemPidH = ini.Get(section, "ItemPidH"),
                AiPacketH = ini.Get(section, "AiPacketH"),
                ProDir = ini.Get(section, "ProDir")
            };
        }

        public void ToIni(IniFile ini, string section)
        {
            ini.RemoveSection(section);
            if (IsEmpty) return;
            ini.Set(section, "DataRoot", N(DataRoot));
            ini.Set(section, "Language", N(Language));
            ini.Set(section, "TypesDir", N(TypesDir));
            ini.Set(section, "ItemPidH", N(ItemPidH));
            ini.Set(section, "AiPacketH", N(AiPacketH));
            ini.Set(section, "ProDir", N(ProDir));
        }

        /// <summary>Gdy wskazano folder gry zamiast jej folderu data, zwraca podfolder data.</summary>
        public static string FixRoot(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return folder;
            if (LooksLikeData(folder)) return folder;
            string sub = Path.Combine(folder, "data");
            return Directory.Exists(sub) && LooksLikeData(sub) ? sub : folder;
        }

        static bool LooksLikeData(string dir)
        {
            return Directory.Exists(Path.Combine(dir, "text")) || Directory.Exists(Path.Combine(dir, "proto")) ||
                   Directory.Exists(Path.Combine(dir, "scripts")) || File.Exists(Path.Combine(dir, "data", "ai.txt"));
        }
    }

    /// <summary>Prosty plik INI w UTF-8: [sekcja] i klucz=wartość.</summary>
    public sealed class IniFile
    {
        readonly List<string> order = new List<string>();
        readonly Dictionary<string, Dictionary<string, string>> data =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        public static IniFile Load(string path)
        {
            var ini = new IniFile();
            if (!File.Exists(path)) return ini;
            string section = "";
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string l = raw.Trim();
                if (l.Length == 0 || l[0] == ';' || l[0] == '#') continue;
                if (l[0] == '[' && l.EndsWith("]")) { section = l.Substring(1, l.Length - 2); continue; }
                int eq = l.IndexOf('=');
                if (eq > 0) ini.Set(section, l.Substring(0, eq).Trim(), l.Substring(eq + 1).Trim());
            }
            return ini;
        }

        public string Get(string section, string key)
        {
            Dictionary<string, string> s;
            string v;
            if (data.TryGetValue(section, out s) && s.TryGetValue(key, out v)) return v;
            return null;
        }

        public bool HasSection(string section) { return data.ContainsKey(section); }

        public void Set(string section, string key, string value)
        {
            Dictionary<string, string> s;
            if (!data.TryGetValue(section, out s))
            {
                if (string.IsNullOrEmpty(value)) return;
                data[section] = s = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                order.Add(section);
            }
            if (string.IsNullOrEmpty(value)) s.Remove(key); else s[key] = value;
        }

        public void RemoveSection(string section)
        {
            if (!data.Remove(section)) return;
            order.RemoveAll(x => string.Equals(x, section, StringComparison.OrdinalIgnoreCase));
        }

        public void Save(string path)
        {
            var sb = new StringBuilder();
            foreach (string sec in order)
            {
                Dictionary<string, string> s = data[sec];
                if (s.Count == 0) continue;
                sb.Append('[').Append(sec).Append(']').Append("\r\n");
                foreach (var kv in s) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
                sb.Append("\r\n");
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
    }
}
