using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MouseNap
{
    /// What the owner chose for one game.
    public class Rule
    {
        public bool Economy; // false = competitive mode and the game polling rate
        public int Dpi;      // 0 = the default one
        public int Hz;       // 0 = the usual one for the choice above
        public bool Turbo;   // 20K FPS; only counts without Economy

        public bool IsDefault { get { return !Economy && Dpi == 0 && Hz == 0 && !Turbo; } }
        public Rule Copy() { return (Rule)MemberwiseClone(); }

        public override string ToString() { return (Economy ? "economia" : "maximo") + (Dpi == 0 ? "" : ", " + Dpi) + (Hz == 0 ? "" : ", " + Hz + " Hz") + (Turbo ? ", 20K" : ""); }

        public static Rule Parse(string text)
        {
            string[] f = text.Split(',');
            string mode = f[0].Trim().ToLowerInvariant();
            Rule r = new Rule();
            r.Economy = mode == "economia";
            if (!r.Economy && mode != "maximo") return null;
            for (int i = 1; i < f.Length; i++)
            {
                string t = f[i].Trim();
                if (t.Equals("20K", StringComparison.OrdinalIgnoreCase)) { r.Turbo = true; continue; }
                bool hz = t.EndsWith("hz", StringComparison.OrdinalIgnoreCase);
                int n;
                if (!int.TryParse(hz ? t.Substring(0, t.Length - 2).Trim() : t, out n)) return null;
                if (hz ? n != 0 && Frame.PollingCode(n) == 0 : n < 0 || n > 30000) return null;
                if (hz) r.Hz = n; else r.Dpi = n;
            }
            return r;
        }
    }

    /// One line of the games window.
    public class GameEntry
    {
        public string Key, Name;
        public string Path; // of one of its programs, for the icon; may be null
        public readonly HashSet<string> Exes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public Rule Rule;
        public bool Open;
        public bool Known; // recognised without the owner's help, so it cannot be removed from the list
    }

    public static class Library
    {
        // The folder right after these is the game: it survives updates and covers games with several executables.
        static readonly string[] Stores = { "\\steamapps\\common\\", "\\XboxGames\\", "\\Riot Games\\", "\\Epic Games\\" };
        static readonly string[] NotGames = { "Steamworks Shared", "wallpaper_engine", "SteamVR" };

        public static string Exe(string path) { return path.Substring(path.LastIndexOf('\\') + 1); }
        public static bool IsExe(string key) { return key.EndsWith(".exe", StringComparison.OrdinalIgnoreCase); }

        /// The name a rule is saved under: the game's folder in a known store, or the executable.
        public static string Key(string path)
        {
            foreach (string s in Stores)
            {
                int start = path.IndexOf(s, StringComparison.OrdinalIgnoreCase);
                if (start < 0) continue;
                start += s.Length;
                int end = path.IndexOf('\\', start);
                if (end > start) return path.Substring(start, end - start);
            }
            return Exe(path);
        }

        public static string Name(string key, IDictionary<string, string> steam)
        {
            string name;
            if (steam.TryGetValue(key, out name)) return name;
            if (!IsExe(key)) return key;
            if (key.Equals("RobloxPlayerBeta.exe", StringComparison.OrdinalIgnoreCase)) return "Roblox";
            if (key.Equals("javaw.exe", StringComparison.OrdinalIgnoreCase)) return "Minecraft (Java)";
            return Regex.Replace(key, @"(-Win64-Shipping.*)?\.exe$", "", RegexOptions.IgnoreCase);
        }

        /// Every game worth showing: installed on Steam, known to Windows, open now or added by the owner.
        public static List<GameEntry> Build(Config c, IEnumerable<string> windows, IEnumerable<string> open, IDictionary<string, string> steam, Func<string, bool> exists)
        {
            Dictionary<string, GameEntry> all = new Dictionary<string, GameEntry>(StringComparer.OrdinalIgnoreCase);
            GameRules rules = new GameRules(c, windows);
            foreach (string folder in steam.Keys)
                if (!Array.Exists(NotGames, delegate(string x) { return x.Equals(folder, StringComparison.OrdinalIgnoreCase); }))
                    Entry(all, folder, steam).Known = true;
            foreach (string p in windows)
                if (rules.IsGame(p) && (exists(p) || rules.RuleFor(p) != null)) Add(all, p, rules, steam);
            foreach (string p in open)
                if (rules.IsGame(p)) Add(all, p, rules, steam).Open = true;
            foreach (string exe in c.Games)
                if (!Covered(all, exe)) Entry(all, exe, steam).Known = true;
            foreach (string key in c.Rules.Keys)
                if (IsExe(key) && !Covered(all, key)) Entry(all, key, steam);

            List<GameEntry> list = new List<GameEntry>(all.Values);
            foreach (GameEntry g in list)
            {
                if (!c.Rules.TryGetValue(g.Key, out g.Rule))
                    foreach (string exe in g.Exes)
                        if (c.Rules.TryGetValue(exe, out g.Rule)) break;
                if (g.Rule == null) g.Rule = new Rule();
            }
            list.Sort(delegate(GameEntry a, GameEntry b)
            {
                return a.Open != b.Open ? (a.Open ? -1 : 1) : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            });
            return list;
        }

        static GameEntry Add(Dictionary<string, GameEntry> all, string path, GameRules rules, IDictionary<string, string> steam)
        {
            GameEntry g = Entry(all, Key(path), steam);
            g.Exes.Add(Exe(path));
            g.Path = g.Path ?? path;
            g.Known |= rules.IsKnown(path);
            return g;
        }

        static GameEntry Entry(Dictionary<string, GameEntry> all, string key, IDictionary<string, string> steam)
        {
            GameEntry g;
            if (all.TryGetValue(key, out g)) return g;
            g = new GameEntry();
            g.Key = key;
            g.Name = Name(key, steam);
            if (IsExe(key)) g.Exes.Add(key);
            return all[key] = g;
        }

        static bool Covered(Dictionary<string, GameEntry> all, string exe)
        {
            foreach (GameEntry g in all.Values) if (g.Exes.Contains(exe)) return true;
            return false;
        }

        /// Folder -> title of every game installed on Steam, from Steam's own text files. ids receives folder -> number.
        public static Dictionary<string, string> Steam(IDictionary<string, string> ids = null)
        {
            Dictionary<string, string> r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string root;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                    root = k == null ? null : k.GetValue("SteamPath") as string;
                if (root == null) return r;
                HashSet<string> libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                libraries.Add(Path.GetFullPath(root));
                string list = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                if (File.Exists(list))
                    foreach (Match m in Regex.Matches(File.ReadAllText(list, Encoding.UTF8), "\"path\"\\s+\"([^\"]+)\""))
                        libraries.Add(Path.GetFullPath(m.Groups[1].Value.Replace("\\\\", "\\")));
                foreach (string lib in libraries)
                {
                    string apps = Path.Combine(lib, "steamapps");
                    if (!Directory.Exists(apps)) continue;
                    foreach (string f in Directory.GetFiles(apps, "appmanifest_*.acf"))
                    {
                        string t = File.ReadAllText(f, Encoding.UTF8);
                        Match name = Regex.Match(t, "\"name\"\\s+\"([^\"]+)\""), dir = Regex.Match(t, "\"installdir\"\\s+\"([^\"]+)\"");
                        if (!name.Success || !dir.Success) continue;
                        r[dir.Groups[1].Value] = name.Groups[1].Value;
                        if (ids != null) ids[dir.Groups[1].Value] = Path.GetFileNameWithoutExtension(f).Substring("appmanifest_".Length);
                    }
                }
            }
            catch (IOException) { } // Steam is rewriting its files: folder names will do
            catch (UnauthorizedAccessException) { }
            return r;
        }
    }
}
