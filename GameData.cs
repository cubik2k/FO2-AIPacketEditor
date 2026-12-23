// Fallout 2 AI Packet Editor - dane gry wokół ai.txt: teksty combatai.msg, typy komunikatów,
// nazwy PID-ów z itempid.h i postacie (proto\critters\*.pro), które używają danego pakietu.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AiPacketEditor
{
    public sealed class CritterInfo
    {
        public int Pid;
        public string File;
        public string Name;
        public int Packet;
        public int Team;
    }

    public sealed class GameData
    {
        public string DataRoot;
        public string MsgDir;
        public string ProDir;
        public int ProFiles;
        public Dictionary<int, string> CombatMsgs = new Dictionary<int, string>();
        public List<string> BodyTypes = new List<string>();
        public List<string> GeneralTypes = new List<string>();
        public Dictionary<int, string> ItemNames = new Dictionary<int, string>();
        public List<CritterInfo> Critters = new List<CritterInfo>();
        public List<string> Notes = new List<string>();

        static readonly Regex MsgRx = new Regex(@"\{(-?\d+)\}\{[^}]*\}\{([^}]*)\}", RegexOptions.Compiled);
        static readonly Regex PidRx = new Regex(@"^\s*#define\s+PID_(\w+)\s+\(?\s*(\d+)\s*\)?", RegexOptions.Compiled | RegexOptions.Multiline);
        static readonly Regex SectionRx = new Regex(@"^\s*\[([^\]]+)\]", RegexOptions.Compiled | RegexOptions.Multiline);

        /// <summary>Szuka danych względem ai.txt: [root]\data\ai.txt, [root]\text\...\game, [root]\proto\critters.</summary>
        public static GameData Load(string aiPath)
        {
            return Load(aiPath, null);
        }

        public static GameData Load(string aiPath, GamePaths paths)
        {
            var g = new GameData();
            ResolvedPaths rp = (paths ?? new GamePaths()).Resolve(aiPath);
            g.DataRoot = rp.Root;

            g.MsgDir = rp.MsgDir != null && Directory.Exists(rp.MsgDir) ? rp.MsgDir : null;
            if (g.MsgDir != null)
            {
                string cai = Path.Combine(g.MsgDir, "combatai.msg");
                if (File.Exists(cai))
                {
                    g.CombatMsgs = ParseMsg(ReadText(cai));
                    g.Notes.Add("combatai.msg: " + g.CombatMsgs.Count + " tekstów");
                }
                else g.Notes.Add("brak combatai.msg");
            }
            else g.Notes.Add("brak folderu text\\<język>\\game");

            if (rp.TypesDir != null)
            {
                string bdy = Path.Combine(rp.TypesDir, "aibdymsg.txt");
                if (File.Exists(bdy)) g.BodyTypes = ParseSections(ReadText(bdy));
                string gen = Path.Combine(rp.TypesDir, "aigenmsg.txt");
                if (File.Exists(gen)) g.GeneralTypes = ParseSections(ReadText(gen));
            }
            if (g.BodyTypes.Count == 0 || g.GeneralTypes.Count == 0)
                g.Notes.Add("typy komunikatów z listy wbudowanej (brak AIBDYMSG/AIGENMSG)");

            string pidH = rp.ItemPidH;
            if (pidH != null && File.Exists(pidH))
            {
                foreach (Match m in PidRx.Matches(ReadText(pidH)))
                {
                    int id;
                    if (int.TryParse(m.Groups[2].Value, out id) && !g.ItemNames.ContainsKey(id))
                        g.ItemNames[id] = m.Groups[1].Value;
                }
                g.Notes.Add("itempid.h: " + g.ItemNames.Count + " PID-ów");
            }

            g.ProDir = rp.ProDir;
            if (g.ProDir != null && Directory.Exists(g.ProDir))
            {
                var names = new Dictionary<int, string>();
                string pc = g.MsgDir == null ? null : Path.Combine(g.MsgDir, "pro_crit.msg");
                if (pc != null && File.Exists(pc)) names = ParseMsg(ReadText(pc));
                foreach (string f in Directory.GetFiles(g.ProDir, "*.pro"))
                {
                    byte[] b;
                    try { b = File.ReadAllBytes(f); }
                    catch (IOException) { continue; }
                    catch (UnauthorizedAccessException) { continue; }
                    if (b.Length < 0x2C) continue;
                    g.ProFiles++;
                    string nm;
                    var c = new CritterInfo
                    {
                        Pid = BE(b, 0x00) & 0xFFFFFF,
                        File = Path.GetFileName(f),
                        Packet = BE(b, 0x24),
                        Team = BE(b, 0x28),
                        Name = names.TryGetValue(BE(b, 0x04), out nm) ? nm : ""
                    };
                    g.Critters.Add(c);
                }
                g.Notes.Add("PRO postaci: " + g.ProFiles);
            }
            else g.Notes.Add("brak wypakowanych PRO postaci");
            return g;
        }

        static int BE(byte[] b, int o) { return (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]; }

        public static string FindMsgDir(string root)
        {
            if (root == null) return null;
            string text = Path.Combine(root, "text");
            if (!Directory.Exists(text)) return null;
            string en = Path.Combine(text, "english", "game");
            if (Directory.Exists(en)) return en;
            foreach (string d in Directory.GetDirectories(text))
            {
                string gd = Path.Combine(d, "game");
                if (Directory.Exists(gd)) return gd;
            }
            return null;
        }

        /// <summary>UTF-8 (z BOM albo bez), a gdy bajty nie są poprawnym UTF-8, to Windows-1250.</summary>
        public static string ReadText(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
            try { return new UTF8Encoding(false, true).GetString(b); }
            catch (DecoderFallbackException) { return Encoding.GetEncoding(1250).GetString(b); }
        }

        public static Dictionary<int, string> ParseMsg(string text)
        {
            var d = new Dictionary<int, string>();
            foreach (Match m in MsgRx.Matches(text))
            {
                int id;
                if (int.TryParse(m.Groups[1].Value, out id) && !d.ContainsKey(id))
                    d[id] = m.Groups[2].Value.Replace("\r", "").Replace("\n", " ").Trim();
            }
            return d;
        }

        public static List<string> ParseSections(string text)
        {
            var l = new List<string>();
            foreach (Match m in SectionRx.Matches(text))
            {
                string s = m.Groups[1].Value.Trim();
                if (!l.Contains(s)) l.Add(s);
            }
            return l;
        }

        public string DescribePids(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Brak wartości.";
            var parts = new List<string>();
            foreach (string t0 in value.Split(','))
            {
                string t = t0.Trim();
                if (t.Length == 0) continue;
                int n;
                if (!int.TryParse(t, out n)) parts.Add(t + ": to nie jest liczba");
                else if (n == -1) parts.Add("-1: brak preferencji");
                else
                {
                    string nm;
                    parts.Add(n + ": " + (ItemNames.TryGetValue(n, out nm) ? nm : (ItemNames.Count > 0 ? "nieznany PID" : "?")));
                }
            }
            return string.Join(", ", parts.ToArray());
        }

        public List<CritterInfo> CrittersUsing(int packet)
        {
            return Critters.Where(c => c.Packet == packet).OrderBy(c => c.Pid).ToList();
        }

        public string Summary()
        {
            return string.Join("; ", Notes.ToArray());
        }
    }
}
