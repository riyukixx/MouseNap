using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace MouseNap
{
    public class Config
    {
        public readonly List<string> Folders = new List<string>();
        public readonly List<string> Games = new List<string>();
        public readonly List<string> Ignore = new List<string>();
        public int IntervalSeconds = 3, OffDelaySeconds = 20;
        public int GameHz, IdleHz; // 0 = leave the polling rate alone
        public int DefaultDpi;     // 0 = leave the DPI alone
        public bool HasDpi;        // false on a new installation: the app then adopts the one in use
        public int WarnFirst = 20, WarnLast = 10; // battery warnings, in %; 0 = none
        /// The owner's choices, by game folder or executable (see Library.Key).
        public readonly Dictionary<string, Rule> Rules = new Dictionary<string, Rule>(StringComparer.OrdinalIgnoreCase);
        public int Language; // see Say
        public string FilePath;

        public static string InstalledFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "MouseNap"); }
        }

        /// config.ini beside the executable (installed), or _shared\config.ini from its folder upwards (project).
        public static string Locate(string name = "config.ini")
        {
            string beside = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
            if (File.Exists(beside)) return beside;
            for (DirectoryInfo d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "_shared", name);
                if (File.Exists(p)) return p;
            }
            throw new FileNotFoundException(name + Say.It(" nao encontrado", " not found"));
        }

        public static Config Load(string path)
        {
            Config c = Parse(File.ReadAllLines(path, Encoding.UTF8));
            c.FilePath = path;
            return c;
        }

        public static Config Parse(IEnumerable<string> lines)
        {
            Config c = new Config();
            string section = "";
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                if (line[0] == '[') { section = line.Trim('[', ']').ToLowerInvariant(); continue; }
                if (section == "pastas") c.Folders.Add(line);
                else if (section == "jogos") c.Games.Add(line);
                else if (section == "ignorar") c.Ignore.Add(line);
                else if (section == "polling")
                {
                    string[] kv = line.Split('=');
                    int hz;
                    if (kv.Length != 2 || !int.TryParse(kv[1].Trim(), out hz) || (hz != 0 && Frame.PollingCode(hz) == 0))
                        throw new FormatException(Say.It("config.ini, [polling]: valor invalido em \"", "config.ini, [polling]: invalid value in \"") + line + Say.It("\". Use 0, 125, 250, 500, 1000, 2000, 4000 ou 8000.", "\". Use 0, 125, 250, 500, 1000, 2000, 4000 or 8000."));
                    if (kv[0].Trim() == "em_jogo") c.GameHz = hz;
                    if (kv[0].Trim() == "fora_do_jogo") c.IdleHz = hz;
                }
                else if (section == "dpi")
                {
                    string[] kv = line.Split('=');
                    int dpi;
                    if (kv.Length != 2 || !int.TryParse(kv[1].Trim(), out dpi) || dpi < 0 || dpi > 30000)
                        throw new FormatException(Say.It("config.ini, [dpi]: valor invalido em \"", "config.ini, [dpi]: invalid value in \"") + line + "\".");
                    if (kv[0].Trim() == "padrao") { c.DefaultDpi = dpi; c.HasDpi = true; }
                    else if (!c.Rules.ContainsKey(kv[0].Trim())) { Rule r = new Rule(); r.Dpi = dpi; c.Rules[kv[0].Trim()] = r; } // older files
                }
                else if (section == "ajustes")
                {
                    int eq = line.LastIndexOf('='); // a folder name may contain one
                    Rule r = eq < 1 ? null : Rule.Parse(line.Substring(eq + 1));
                    if (r != null) c.Rules[line.Substring(0, eq).Trim()] = r;
                }
                else if (section == "aviso")
                {
                    string[] kv = line.Split('=');
                    int n;
                    if (kv.Length != 2 || !int.TryParse(kv[1].Trim(), out n) || n < 0 || n > 90) continue;
                    if (kv[0].Trim() == "primeiro") c.WarnFirst = n;
                    if (kv[0].Trim() == "ultimo") c.WarnLast = n;
                }
                else if (section == "idioma")
                {
                    string[] kv = line.Split('=');
                    int n;
                    if (kv.Length == 2 && kv[0].Trim() == "janela" && int.TryParse(kv[1].Trim(), out n) && n >= 0 && n <= 2) c.Language = n;
                }
                else if (section == "tempo")
                {
                    string[] kv = line.Split('=');
                    int n;
                    if (kv.Length != 2 || !int.TryParse(kv[1].Trim(), out n)) continue;
                    if (kv[0].Trim() == "intervalo_segundos") c.IntervalSeconds = Math.Max(1, n);
                    if (kv[0].Trim() == "espera_para_desligar_segundos") c.OffDelaySeconds = Math.Max(0, n);
                }
            }
            return c;
        }

        public void SetRule(GameEntry g, Rule rule)
        {
            foreach (string exe in g.Exes)
                if (Rules.ContainsKey(exe)) Rules[exe] = rule;
            if (rule.IsDefault && g.Known) { if (!Library.IsExe(g.Key)) Rules.Remove(g.Key); }
            else Rules[g.Key] = rule;
        }

        public void RemoveRule(GameEntry g)
        {
            Rules.Remove(g.Key);
            foreach (string exe in g.Exes) Rules.Remove(exe);
        }

        /// The file's text with [ajustes] rewritten and every other line untouched.
        public static string WithRules(string text, IDictionary<string, Rule> rules)
        {
            string end = text.Contains("\r\n") ? "\r\n" : "\n";
            List<string> lines = new List<string>(text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n'));
            int start = lines.FindIndex(delegate(string l) { return l.Trim().Equals("[ajustes]", StringComparison.OrdinalIgnoreCase); });
            if (start < 0) { lines.Add(""); lines.Add("[ajustes]"); start = lines.Count - 1; }
            int i = start + 1;
            while (i < lines.Count && !lines[i].TrimStart().StartsWith("["))
            {
                string l = lines[i].Trim();
                if (l.Length > 0 && l[0] != '#' && l[0] != ';') lines.RemoveAt(i);
                else i++;
            }
            List<string> written = new List<string>();
            foreach (KeyValuePair<string, Rule> r in rules) written.Add(r.Key + " = " + r.Value);
            written.Sort(StringComparer.OrdinalIgnoreCase);
            lines.InsertRange(start + 1, written);
            return string.Join(end, lines) + end;
        }

        /// A DPI value stored in the mouse was changed: everything that used it goes along.
        public static Config RenameDpi(string path, int from, int to)
        {
            Config c = Change(path, delegate(Config x) { foreach (Rule r in x.Rules.Values) if (r.Dpi == from) r.Dpi = to; });
            return c.DefaultDpi == from ? SetValue(path, "dpi", "padrao", to) : c;
        }

        /// Starts from what is on disk, so edits made by hand are kept. Returns the new configuration.
        public static Config Change(string path, Action<Config> change)
        {
            Config c = Load(path);
            change(c);
            return Write(path, WithRules(File.ReadAllText(path, Encoding.UTF8), c.Rules));
        }

        /// The file's text with one value changed, adding the line or the section if missing.
        public static string WithValue(string text, string section, string key, int value)
        {
            string end = text.Contains("\r\n") ? "\r\n" : "\n";
            List<string> lines = new List<string>(text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n'));
            string line = key + " = " + value;
            int start = lines.FindIndex(delegate(string l) { return l.Trim().Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase); });
            if (start < 0) { lines.Add(""); lines.Add("[" + section + "]"); lines.Add(line); return string.Join(end, lines) + end; }
            for (int i = start + 1; i < lines.Count && !lines[i].TrimStart().StartsWith("["); i++)
                if (lines[i].Split('=')[0].Trim() == key) { lines[i] = line; return string.Join(end, lines) + end; }
            lines.Insert(start + 1, line);
            return string.Join(end, lines) + end;
        }

        public static Config SetValue(string path, string section, string key, int value)
        {
            return Write(path, WithValue(File.ReadAllText(path, Encoding.UTF8), section, key, value));
        }

        static Config Write(string path, string text)
        {
            Parse(text.Split('\n')); // refuses to save what could not be read back
            string temp = path + ".novo";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            File.Replace(temp, path, null); // never leaves half a file
            return Load(path);
        }
    }

    /// Decides from the path alone. Never opens a game process, so anti-cheats have nothing to see.
    public class GameRules
    {
        public readonly Config Config;
        readonly HashSet<string> knownToWindows;

        public GameRules(Config config, IEnumerable<string> knownToWindows)
        {
            Config = config;
            this.knownToWindows = new HashSet<string>(knownToWindows, StringComparer.OrdinalIgnoreCase);
        }

        public bool IsGame(string path)
        {
            if (string.IsNullOrEmpty(path) || Has(Config.Ignore, Library.Exe(path))) return false;
            return IsKnown(path) || Config.Rules.ContainsKey(Library.Exe(path));
        }

        /// The owner's choice for this program, or null.
        public Rule RuleFor(string path)
        {
            Rule r;
            return Config.Rules.TryGetValue(Library.Key(path), out r) || Config.Rules.TryGetValue(Library.Exe(path), out r) ? r : null;
        }

        /// A game that should get the competitive mode.
        public bool WantsMax(string path)
        {
            if (!IsGame(path)) return false;
            Rule r = RuleFor(path);
            return r == null || !r.Economy;
        }

        /// The game that decides the settings: with several open, one that wants the competitive mode goes first.
        public string Active(IEnumerable<string> programs)
        {
            string calm = null;
            foreach (string p in programs)
            {
                if (WantsMax(p)) return p;
                if (calm == null && IsGame(p)) calm = p;
            }
            return calm;
        }

        public int DpiFor(string game)
        {
            Rule r = game == null ? null : RuleFor(game);
            return r == null || r.Dpi == 0 ? Config.DefaultDpi : r.Dpi;
        }

        /// 0 = the usual rate.
        public int HzFor(string game)
        {
            Rule r = game == null ? null : RuleFor(game);
            return r == null ? 0 : r.Hz;
        }

        public bool TurboFor(string game)
        {
            Rule r = game == null ? null : RuleFor(game);
            return r != null && r.Turbo && !r.Economy;
        }

        /// A game even without a choice made by the owner.
        public bool IsKnown(string path)
        {
            if (Has(Config.Games, Library.Exe(path)) || knownToWindows.Contains(path)) return true;
            foreach (string f in Config.Folders)
                if (path.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        static bool Has(List<string> list, string name)
        {
            return list.Exists(delegate(string x) { return x.Equals(name, StringComparison.OrdinalIgnoreCase); });
        }

        /// Executables that the Xbox Game Bar has already recognised as games.
        public static List<string> FromWindows()
        {
            List<string> r = new List<string>();
            using (RegistryKey root = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"))
            {
                if (root == null) return r;
                foreach (string n in root.GetSubKeyNames())
                    using (RegistryKey k = root.OpenSubKey(n))
                    {
                        string p = k == null ? null : k.GetValue("MatchedExeFullPath") as string;
                        if (!string.IsNullOrEmpty(p)) r.Add(p);
                    }
            }
            return r;
        }
    }

    public static class Windows
    {
        /// Executable paths of every process that has a visible window.
        public static List<string> VisiblePrograms()
        {
            HashSet<uint> pids = new HashSet<uint>();
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                Rect r;
                if (IsWindowVisible(h) && GetWindowRect(h, out r) && r.Right > r.Left && r.Bottom > r.Top)
                {
                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    pids.Add(pid);
                }
                return true;
            }, IntPtr.Zero);

            Dictionary<string, string> drives = Drives();
            List<string> paths = new List<string>();
            foreach (uint pid in pids)
            {
                string p = ToDosPath(ImageName(pid), drives);
                if (p != null) paths.Add(p);
            }
            return paths;
        }

        static Point lastCursor;

        /// True if the cursor moved since the last call.
        public static bool CursorMoved()
        {
            Point p;
            if (!GetCursorPos(out p)) return false; // the lock screen refuses
            bool moved = p.X != lastCursor.X || p.Y != lastCursor.Y;
            lastCursor = p;
            return moved;
        }

        /// Seconds since any key, click or movement. Says when, never what.
        public static double IdleSeconds()
        {
            LastInput l = new LastInput();
            l.Size = 8;
            return GetLastInputInfo(ref l) ? unchecked((uint)Environment.TickCount - l.Tick) / 1000.0 : double.MaxValue;
        }

        // SystemProcessIdInformation answers by PID without opening the process, so it also works
        // for games whose anti-cheat hides their path.
        static string ImageName(uint pid)
        {
            const int max = 2048;
            IntPtr text = Marshal.AllocHGlobal(max);
            try
            {
                ProcessIdInfo info = new ProcessIdInfo();
                info.ProcessId = new IntPtr(pid);
                info.MaximumLength = max;
                info.Buffer = text;
                if (NtQuerySystemInformation(88, ref info, Marshal.SizeOf(info), IntPtr.Zero) != 0) return null;
                return Marshal.PtrToStringUni(text, info.Length / 2);
            }
            finally { Marshal.FreeHGlobal(text); }
        }

        static Dictionary<string, string> Drives()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            foreach (string root in Environment.GetLogicalDrives())
            {
                StringBuilder sb = new StringBuilder(260);
                string letter = root.Substring(0, 2);
                if (QueryDosDevice(letter, sb, sb.Capacity) != 0) d[sb + "\\"] = letter + "\\";
            }
            return d;
        }

        public static string ToDosPath(string nt, Dictionary<string, string> drives)
        {
            if (string.IsNullOrEmpty(nt)) return null;
            foreach (KeyValuePair<string, string> d in drives)
                if (nt.StartsWith(d.Key, StringComparison.OrdinalIgnoreCase)) return d.Value + nt.Substring(d.Key.Length);
            return nt;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ProcessIdInfo { public IntPtr ProcessId; public ushort Length, MaximumLength; public IntPtr Buffer; }
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct Point { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        struct LastInput { public int Size; public uint Tick; }
        delegate bool EnumProc(IntPtr h, IntPtr l);

        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out Point p);
        [DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LastInput l);

        [DllImport("ntdll.dll")]
        static extern int NtQuerySystemInformation(int cls, ref ProcessIdInfo info, int size, IntPtr needed);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryDosDeviceW")]
        static extern int QueryDosDevice(string name, StringBuilder target, int max);
        [DllImport("user32.dll")]
        static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr h, out Rect r);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    }
}
