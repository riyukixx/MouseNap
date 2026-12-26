using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace MouseNap
{
    /// One line of bateria.csv. The seconds are the mouse use since the previous line.
    public class Sample
    {
        const string Format = "yyyy-MM-dd HH:mm:ss";
        public DateTime When;
        public int Percent, GameSeconds, DeskSeconds;
        public bool Charging;
        public string Game; // Library.Key of the game open during these seconds; null = none, or written before this existed
        public int Hz;
        public bool Turbo; // 20K FPS

        public override string ToString()
        {
            string basic = string.Join(";", When.ToString(Format, CultureInfo.InvariantCulture), Percent, Charging ? 1 : 0, GameSeconds, DeskSeconds);
            return Game == null ? basic : basic + ";" + Game + ";" + Hz + (Turbo ? ";20K" : "");
        }

        public static Sample Parse(string line)
        {
            string[] f = line.Split(';');
            Sample s = new Sample();
            int charging;
            if ((f.Length != 5 && f.Length != 7 && f.Length != 8) || !DateTime.TryParseExact(f[0], Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out s.When)
                || !int.TryParse(f[1], out s.Percent) || !int.TryParse(f[2], out charging)
                || !int.TryParse(f[3], out s.GameSeconds) || !int.TryParse(f[4], out s.DeskSeconds)) return null;
            s.Charging = charging == 1;
            if (f.Length >= 7)
            {
                if (!int.TryParse(f[6], out s.Hz)) return null;
                s.Turbo = f.Length == 8 && f[7] == "20K";
                s.Game = f[5];
            }
            return s;
        }
    }

    /// What one game spent at one polling rate.
    public class Spend
    {
        public string Game;
        public int Hz, Drop;
        public bool Turbo;
        public double Hours;

        /// "2000 Hz + 20K", or "" when not known.
        public string Rate { get { return (Hz == 0 ? "" : Hz + " Hz") + (Turbo ? " + 20K" : ""); } }

        /// % per hour; 0 while there is too little use to tell.
        public double PerHour { get { return Drop >= 5 && Hours >= 1 ? Drop / Hours : 0; } }

        public bool Unknown { get { return PerHour == 0 && Hours < 2; } }

        /// The battery is read in steps of 1%, so little use gives a ceiling or nothing, never a guess.
        public string Text
        {
            get
            {
                if (PerHour > 0) return PerHour.ToString("0.#") + Say.It("% por hora", "% per hour");
                if (Hours >= 2) return Say.It("menos de ", "less than ") + Math.Ceiling((Drop + 2) / Hours) + Say.It("% por hora", "% per hour");
                return Say.It("medindo", "measuring");
            }
        }
    }

    /// From one charge to the next.
    public class Cycle
    {
        public class Point
        {
            public double Hours;      // of use since the charge
            public int Percent;
            public DateTime When;
            public double Game, Desk; // hours since the previous point
            public string GameKey;
            public int Hz;
            public bool Turbo;
            public int Drop;          // below the lowest level so far, so a 1% wobble is not counted twice
        }

        public DateTime Start, End;
        public int StartPercent, EndPercent;
        public double GameSeconds, DeskSeconds;
        public bool AfterCharge; // false only for the first one, when recording began mid-charge
        public readonly List<Point> Points = new List<Point>();

        public double Hours { get { return (GameSeconds + DeskSeconds) / 3600; } }
        public int Drop { get { return Math.Max(0, StartPercent - EndPercent); } }
        /// Too small a drop would turn the 1% steps of the reading into a wild guess.
        public bool Measurable { get { return Drop >= 5 && Hours >= 1; } }
        /// Hours of use a full charge would give at this cycle's pace.
        public double FullHours { get { return Hours / Drop * 100; } }
    }

    public static class History
    {
        const int ChargeJump = 5; // smaller rises are the battery's voltage recovering at rest

        public static List<Cycle> Cycles(IEnumerable<Sample> samples)
        {
            List<Cycle> all = new List<Cycle>();
            Cycle c = null;
            int lowest = 0;
            bool afterCharge = false;
            foreach (Sample s in samples)
            {
                if (s.Charging) { c = null; afterCharge = true; continue; }
                bool charged = c != null && s.Percent - c.EndPercent >= ChargeJump; // charged with the app closed
                Cycle.Point p = new Cycle.Point();
                if (c == null || charged)
                {
                    lowest = s.Percent;
                    c = new Cycle();
                    c.Start = s.When;
                    c.StartPercent = s.Percent;
                    c.AfterCharge = afterCharge || charged;
                    all.Add(c);
                }
                else
                {
                    c.GameSeconds += s.GameSeconds;
                    c.DeskSeconds += s.DeskSeconds;
                    p.Game = s.GameSeconds / 3600.0;
                    p.Desk = s.DeskSeconds / 3600.0;
                    p.Drop = Math.Max(0, lowest - s.Percent);
                    lowest = Math.Min(lowest, s.Percent);
                }
                c.End = s.When;
                c.EndPercent = s.Percent;
                p.Hours = c.Hours;
                p.Percent = s.Percent;
                p.When = s.When;
                p.GameKey = s.Game;
                p.Hz = s.Hz;
                p.Turbo = s.Turbo;
                c.Points.Add(p);
            }
            return all;
        }

        /// The charges before the current one, newest first. Plugging in and out without using the mouse is not one.
        public static List<Cycle> Earlier(List<Cycle> cycles, bool charging)
        {
            List<Cycle> list = cycles.GetRange(0, Math.Max(0, cycles.Count - (charging ? 0 : 1)));
            list.RemoveAll(delegate(Cycle c) { return c.Hours < 0.1; });
            list.Reverse();
            return list;
        }

        /// Hours of a full charge over all of them, or null with fewer than two that can be measured.
        public static double? Average(List<Cycle> cycles)
        {
            List<Cycle> good = cycles.FindAll(delegate(Cycle c) { return c.Measurable; });
            if (good.Count < 2) return null;
            double hours = 0, drop = 0;
            foreach (Cycle c in good) { hours += c.Hours; drop += c.Drop; }
            return hours / drop * 100;
        }

        /// Per game and polling rate, the most played first.
        public static List<Spend> ByGame(List<Cycle> cycles)
        {
            Dictionary<string, Spend> all = new Dictionary<string, Spend>(StringComparer.OrdinalIgnoreCase);
            foreach (Cycle c in cycles)
                foreach (Cycle.Point p in c.Points)
                {
                    if (p.GameKey == null) continue;
                    string id = p.GameKey + ";" + p.Hz + ";" + p.Turbo;
                    Spend s;
                    if (!all.TryGetValue(id, out s)) { s = all[id] = new Spend(); s.Game = p.GameKey; s.Hz = p.Hz; s.Turbo = p.Turbo; }
                    s.Hours += p.Game + p.Desk;
                    s.Drop += p.Drop;
                }
            List<Spend> list = new List<Spend>(all.Values);
            list.RemoveAll(delegate(Spend s) { return s.Hours < 1 / 60.0; });
            list.Sort(delegate(Spend a, Spend b) { return b.Hours.CompareTo(a.Hours); });
            return list;
        }

        /// Prefers the current cycle, so a changed setting shows up; falls back on the whole history.
        public static Pace Pace(List<Cycle> cycles)
        {
            Pace p = new Pace();
            if (cycles.Count == 0) return p;
            p = Fit(cycles.GetRange(cycles.Count - 1, 1));
            if (p.Game != null && p.Desk != null) return p;
            Pace all = Fit(cycles);
            p.Game = p.Game ?? all.Game;
            p.Desk = p.Desk ?? all.Desk;
            return p;
        }

        // Splits every drop between game and desk use in proportion to what each one is expected to
        // spend, and repeats until the two rates settle (EM for a sum of two Poisson rates).
        static Pace Fit(List<Cycle> cycles)
        {
            double game = 0, desk = 0, drop = 0;
            foreach (Cycle c in cycles)
                foreach (Cycle.Point p in c.Points)
                {
                    game += p.Game;
                    desk += p.Desk;
                    if (p.Game + p.Desk > 0) drop += p.Drop;
                }
            Pace r = new Pace();
            if (drop == 0) return r;
            double a = drop / (game + desk), b = a, inGame = 0, onDesk = 0;
            for (int i = 0; i < 50; i++)
            {
                inGame = onDesk = 0;
                foreach (Cycle c in cycles)
                    foreach (Cycle.Point p in c.Points)
                    {
                        double expected = a * p.Game + b * p.Desk;
                        if (p.Drop == 0 || expected <= 0) continue;
                        inGame += p.Drop * a * p.Game / expected;
                        onDesk += p.Drop * b * p.Desk / expected;
                    }
                a = game > 0 ? inGame / game : 0;
                b = desk > 0 ? onDesk / desk : 0;
            }
            if (inGame >= 5 && game >= 1) r.Game = a;
            if (onDesk >= 5 && desk >= 1) r.Desk = b;
            return r;
        }
    }

    /// Battery spent per hour of use, in %. Null while there is not enough data.
    public class Pace
    {
        public double? Game, Desk;
        public double? GameLeft(int percent) { return percent / Game; }
        public double? DeskLeft(int percent) { return percent / Desk; }
    }

    /// Decides when to warn: once at each of the two levels per charge. 0 = no warning.
    public class LowBattery
    {
        const int None = 101;
        public volatile int First = 20, Last = 10;
        int warned = None;
        bool repeat;

        /// Windows hides notifications during full-screen games, so one given in game comes again after it.
        public bool Check(int percent, bool charging, bool inGame)
        {
            if (percent == 0) return false;
            if (charging || percent >= Math.Max(First, Last) + 5) { warned = None; repeat = false; return false; }
            int level = percent <= Last ? Last : percent <= First ? First : None;
            if (level < warned) { warned = level; repeat = inGame; return true; }
            if (!repeat || inGame) return false;
            repeat = false;
            return true;
        }
    }

    /// Counts mouse use and writes the battery level down as it changes.
    public class BatteryRecorder
    {
        const int ActiveSeconds = 60, ReadEverySeconds = 60, WriteEveryMinutes = 10;
        // with the mouse still: once to see if it was switched off, once after it should be asleep, then rarely
        const int FirstProbe = 75, SecondProbe = 420, LaterProbes = 900;
        readonly object gate = new object();
        readonly List<Sample> samples = new List<Sample>();
        readonly Action<string> append;
        DateTime lastTick, lastActive, nextRead, nextProbe, lastWrite;
        double game, desk;
        string openGame;
        int hz, misses;
        bool wasPlaying, turbo;

        public BatteryRecorder(IEnumerable<string> lines, Action<string> append)
        {
            this.append = append;
            foreach (string l in lines)
            {
                Sample s = Sample.Parse(l);
                if (s != null) samples.Add(s);
            }
        }

        public int Percent { get; private set; }
        public bool Charging { get; private set; }
        public DateTime ReadAt { get; private set; }
        /// The mouse stopped answering: switched off or asleep. The two look the same from here.
        public bool Off { get; private set; }

        /// used: the mouse moved, or there was input inside a game. read: {percent, charging} or null.
        /// game and hz: what is open now and the polling rate in use, or null and 0.
        public void Tick(DateTime now, bool used, bool playing, string game, int hz, Func<int[]> read, bool turbo = false)
        {
            if (game != null) game = game.Replace(';', ',');
            if (game != openGame || playing != wasPlaying || (game != null && (hz != this.hz || turbo != this.turbo)))
            {
                Flush(now); // each line belongs to one game at one rate
                openGame = game;
                wasPlaying = playing;
            }
            this.hz = hz;
            this.turbo = turbo;
            if (used)
            {
                if (Off && (now - lastActive).TotalSeconds > ActiveSeconds) nextRead = now; // it may have just come back
                lastActive = now;
                nextProbe = now.AddSeconds(FirstProbe);
            }
            double elapsed = (now - lastTick).TotalSeconds;
            lastTick = now;
            bool active = (now - lastActive).TotalSeconds <= ActiveSeconds;
            // a long gap means the PC was asleep
            if (active && !Off && elapsed > 0 && elapsed < 30)
                lock (gate) { if (playing) this.game += elapsed; else desk += elapsed; }

            // asking mostly while the mouse is awake: the reading must not cost battery
            if (now < (active || Percent == 0 ? nextRead : nextProbe)) return;
            nextRead = now.AddSeconds(ReadEverySeconds);
            if (!active) nextProbe = now < lastActive.AddSeconds(SecondProbe) ? lastActive.AddSeconds(SecondProbe) : now.AddSeconds(LaterProbes);
            int[] r = read();
            if (r == null || r[0] < 1 || r[0] > 100)
            {
                if (++misses >= 2 || !active) Off = true;
                if (active) nextRead = now.AddSeconds(15);
                return;
            }
            misses = 0;
            Off = false;
            lock (gate)
            {
                bool changed = r[0] != Percent || (r[1] == 1) != Charging;
                Percent = r[0];
                Charging = r[1] == 1;
                ReadAt = now;
                if (changed || (now - lastWrite).TotalMinutes >= WriteEveryMinutes) Write(now);
            }
        }

        public void Flush(DateTime now)
        {
            lock (gate) { if (Percent != 0 && game + desk >= 1) Write(now); }
        }

        void Write(DateTime now)
        {
            Sample s = Pending(now);
            append(s.ToString()); // if the disk refuses, the seconds stay for the next attempt
            samples.Add(s);
            game -= s.GameSeconds;
            desk -= s.DeskSeconds;
            lastWrite = now;
        }

        Sample Pending(DateTime now)
        {
            Sample s = new Sample();
            s.When = now;
            s.Percent = Percent;
            s.Charging = Charging;
            s.GameSeconds = (int)game;
            s.DeskSeconds = (int)desk;
            s.Game = openGame;
            s.Hz = openGame == null ? 0 : hz;
            s.Turbo = openGame != null && turbo;
            return s;
        }

        /// Everything recorded, plus the use not yet written.
        public List<Cycle> Cycles(DateTime now)
        {
            List<Sample> copy;
            lock (gate)
            {
                copy = new List<Sample>(samples);
                if (Percent != 0) copy.Add(Pending(now));
            }
            return History.Cycles(copy);
        }

        public static IEnumerable<string> ReadFile(string path)
        {
            return File.Exists(path) ? File.ReadAllLines(path) : new string[0];
        }
    }
}
