using System;
using System.Collections.Generic;

namespace MouseNap
{
    /// Console companion: read the mouse, see what counts as a game, run the self-test.
    static class Cli
    {
        static int failed;

        [STAThread]
        static int Main(string[] args)
        {
            Say.Use(Say.Portuguese); // the same answers on any computer
            switch (args.Length == 0 ? "" : args[0])
            {
                case "status": return Status();
                case "jogos": return Games();
                case "ligar": return Set(true);
                case "desligar": return Set(false);
                case "dpi": return Dpi();
                case "hz": return Hz();
                case "bateria": return BatteryReport();
                case "janela":
                    if (args[args.Length - 1] == "ingles") { Say.Use(Say.EnglishOnly); Array.Resize(ref args, args.Length - 1); }
                    return DrawWindow(args[1], args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
                case "icone": MouseIcon.Save(args[1], Look.Tray); return 0;
                case "opcoes": return args.Length > 1 && args[1] == "testar" ? TryOptions() : Options();
                case "teste": return SelfTest();
                default:
                    Console.WriteLine("uso: mousenap-cli status | jogos | ligar | desligar | dpi | hz | opcoes [testar] | bateria | janela imagem.png [jogo | geral | mouse [historico.csv]] [ingles] | icone arquivo.ico | teste");
                    return 2;
            }
        }

        static int Status()
        {
            MouseStatus s = new LamzuMouse(new Config()).Read();
            if (s == null) { Console.WriteLine("o mouse nao respondeu"); return 1; }
            Console.WriteLine("conexao PID {0} | perfil {1} | bateria {2}%{3} | polling {4} Hz | DPI {6} de [{7}] | competitivo {5}{8}",
                s.Pid, s.Profile, s.Battery, s.Charging ? " (carregando)" : "", s.PollingHz, s.Competitive ? "LIGADO" : "desligado", s.Dpi, string.Join(", ", s.Stages), s.Turbo ? " | 20K FPS" : "");
            return 0;
        }

        /// The settings kept in the mouse. Only reads.
        static int Options()
        {
            LamzuMouse mouse = new LamzuMouse(new Config());
            MouseStatus s = mouse.Read();
            Dictionary<Feature, int> all = mouse.ReadFeatures();
            if (s == null || all == null) { Console.WriteLine("o mouse nao respondeu"); return 1; }
            Console.WriteLine("firmware " + mouse.Firmware + (Frame.HasTurbo(mouse.Firmware) ? ", tem 20K FPS (" + (s.Turbo ? "ligado)" : "desligado)") : ", sem 20K FPS"));
            foreach (Feature f in Feature.Fixed) Console.WriteLine(f.Name + ": " + all[f] + (Array.IndexOf(f.Values, all[f]) < 0 ? " (fora da lista do Aurora)" : ""));
            Console.WriteLine("DPI: " + string.Join(", ", mouse.KnownStages));
            return 0;
        }

        /// Changes each setting kept in the mouse, reads it back and puts the owner's value back.
        static int TryOptions()
        {
            LamzuMouse mouse = new LamzuMouse(Config.Load(Live));
            Dictionary<Feature, int> was = mouse.ReadFeatures();
            if (was == null) { Console.WriteLine("o mouse nao respondeu"); return 1; }
            bool ok = true;
            foreach (Feature f in Feature.Fixed)
            {
                if (Array.IndexOf(f.Values, was[f]) < 0) { Console.WriteLine(f.Name + ": valor atual fora da lista (" + was[f] + "); nao testei"); continue; }
                int other = f.Values[(Array.IndexOf(f.Values, was[f]) + 1) % f.Values.Length];
                bool changed = mouse.SetFeature(f, other), back = false;
                for (int i = 0; i < 3 && !back; i++) back = mouse.SetFeature(f, was[f]);
                Console.WriteLine((changed && back ? "confirmado pelo mouse: " : "o mouse nao confirmou: ") + f.Name + " " + was[f] + " > " + other + " > " + was[f]);
                ok &= changed && back;
            }
            int[] stages = mouse.KnownStages;
            string levels = string.Join(", ", stages);
            if (stages.Length < Frame.MaxStages)
            {
                bool made = mouse.EditStage(stages, stages.Length, 850), edited = made && mouse.EditStage(mouse.KnownStages, stages.Length, 900);
                string most = string.Join(", ", mouse.KnownStages);
                if (mouse.KnownStages.Length > stages.Length) mouse.EditStage(mouse.KnownStages, stages.Length, 0);
                bool same = string.Join(", ", mouse.KnownStages) == levels;
                Console.WriteLine((edited && same ? "confirmado pelo mouse: " : "o mouse nao confirmou: ") + "niveis de DPI " + levels + " > " + most + " > " + string.Join(", ", mouse.KnownStages));
                ok &= edited && same;
            }
            bool on = mouse.Apply(true, 0, 0, true);
            MouseStatus s = mouse.Read();
            if (Frame.HasTurbo(mouse.Firmware)) on &= s != null && s.Turbo && s.Competitive;
            bool off = mouse.Apply(false, 0, 0);
            s = mouse.Read();
            off &= s != null && !s.Turbo && !s.Competitive;
            Console.WriteLine((on && off ? "confirmado pelo mouse: " : "o mouse nao confirmou: ") + "20K FPS liga com o modo competitivo e desliga junto");
            return ok && on && off ? 0 : 1;
        }

        static int Games()
        {
            GameRules rules = new GameRules(Config.Load(Live), GameRules.FromWindows());
            foreach (string p in Windows.VisiblePrograms())
                Console.WriteLine((rules.IsGame(p) ? "JOGO  " : "      ") + p + (rules.IsGame(p) && !rules.WantsMax(p) ? "  (economia)" : ""));
            return 0;
        }

        static int Set(bool on)
        {
            Config c = Config.Load(Live);
            bool ok = new LamzuMouse(c).Apply(on, 0, 0);
            Console.WriteLine(ok ? "confirmado pelo mouse: ajustes de " + (on ? "jogo" : "economia") : "o mouse nao confirmou");
            return ok ? 0 : 1;
        }

        /// The installed copy's settings, or the project's if the app is not installed.
        static string Live
        {
            get
            {
                string p = System.IO.Path.Combine(Config.InstalledFolder, "config.ini");
                return System.IO.File.Exists(p) ? p : Config.Locate("config-padrao.ini");
            }
        }

        static string HistoryFile
        {
            get
            {
                string p = System.IO.Path.Combine(Config.InstalledFolder, "bateria.csv");
                return System.IO.File.Exists(p) ? p : System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bateria.csv");
            }
        }

        static PanelState StateFrom(string file)
        {
            PanelState s = new PanelState();
            List<Sample> all = new List<Sample>();
            foreach (string l in BatteryRecorder.ReadFile(file)) { Sample x = Sample.Parse(l); if (x != null) all.Add(x); }
            s.Cycles = History.Cycles(all);
            Dictionary<string, string> titles = Library.Steam();
            s.NameOf = delegate(string key) { return Library.Name(key, titles); };
            if (all.Count == 0) return s;
            Sample last = all[all.Count - 1];
            s.Percent = last.Percent;
            s.Charging = last.Charging;
            s.ReadAt = last.When;
            return s;
        }

        static string Left(string what, double? rate, double? hours)
        {
            return what + ": " + (rate == null ? "medindo" : "ainda dura ~" + Look.Hours(hours.Value) + " (" + rate.Value.ToString("0.0") + "% por hora)");
        }

        static int BatteryReport()
        {
            PanelState s = StateFrom(HistoryFile);
            foreach (Cycle c in s.Cycles)
                Console.WriteLine("{0:dd/MM HH:mm} a {1:dd/MM HH:mm} | {2}% a {3}% | uso {4} (em jogo {5}){6}", c.Start, c.End, c.StartPercent, c.EndPercent,
                    Look.Hours(c.Hours), Look.Hours(c.GameSeconds / 3600), c.Measurable ? " | carga cheia: ~" + Look.Hours(c.FullHours) : "");
            Pace pace = History.Pace(s.Cycles);
            Console.WriteLine(Left("jogando", pace.Game, pace.GameLeft(s.Percent)));
            foreach (Spend g in History.ByGame(s.Cycles)) Console.WriteLine("{0} em {1} Hz: {2} ({3}, caiu {4}%)", g.Game, g.Hz, g.Text, Look.Hours(g.Hours), g.Drop);
            Console.WriteLine(Left("fora do jogo", pace.Desk, pace.DeskLeft(s.Percent)));
            return 0;
        }

        /// Draws the window to an image without showing it. A history file given shows other states, with no game open.
        static int DrawWindow(string image, string game, string history)
        {
            using (MainWindow w = new MainWindow(new Preview(history)))
            {
                if (game != null) w.Open(game);
                for (int i = 0; i < 500 && w.Busy; i++) { System.Threading.Thread.Sleep(20); System.Windows.Forms.Application.DoEvents(); }
                return Draw(w, image);
            }
        }
        static void EarlierTest()
        {
            DateTime d = new DateTime(2026, 1, 1);
            List<Cycle> all = History.Cycles(new[] {
                At(d, 0, 100, false, 0, 0), At(d, 600, 50, false, 0, 10),    // 10 h, 50%: a full one gives 20 h
                At(d, 700, 60, true, 0, 0), At(d, 800, 100, false, 0, 0),       // unplugged and plugged again, unused
                At(d, 810, 100, true, 0, 0), At(d, 900, 100, false, 0, 0), At(d, 1500, 75, false, 10, 0), // 10 h, 25%: 40 h
                At(d, 1600, 100, true, 0, 0), At(d, 1700, 100, false, 0, 0), At(d, 1800, 98, false, 0, 1) });
            List<Cycle> before = History.Earlier(all, false);
            Check("cargas anteriores: a mais nova primeiro, sem a atual e sem as nao usadas", before.Count == 2 && before[0].EndPercent == 75 && before[1].EndPercent == 50);
            Check("carregando: a ultima carga ja e anterior", History.Earlier(all, true).Count == 3);
            Check("media das cargas: horas somadas sobre queda somada", Math.Abs(History.Average(before).Value - 20 / 0.75) < 0.01);
            Check("uma carga so: sem media", History.Average(before.GetRange(0, 1)) == null && History.Earlier(new List<Cycle>(), false).Count == 0);
        }

        static PanelState WithGame(PanelState s)
        {
            Config c = Config.Load(Live);
            GameRules rules = new GameRules(c, GameRules.FromWindows());
            List<string> open = Windows.VisiblePrograms();
            s.GamePath = rules.Active(open);
            s.Hz = c.IdleHz;
            s.Dpi = c.DefaultDpi;
            if (s.GamePath == null) return s;
            s.GameKey = Library.Key(s.GamePath);
            s.Game = Library.Name(s.GameKey, Library.Steam());
            s.Playing = rules.WantsMax(s.GamePath);
            s.Hz = rules.HzFor(s.GamePath);
            if (s.Hz == 0) s.Hz = s.Playing ? c.GameHz : c.IdleHz;
            s.Dpi = rules.DpiFor(s.GamePath);
            return s;
        }

        /// The buttons only draw themselves in a window that was shown, so it is shown outside the screen.
        static int Draw(System.Windows.Forms.Form w, string image)
        {
            w.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            w.Location = new System.Drawing.Point(-20000, -20000);
            w.ShowInTaskbar = false;
            w.Show();
            System.Windows.Forms.Application.DoEvents();
            using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(w.Width, w.Height))
            {
                w.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, w.Width, w.Height));
                b.Save(image, System.Drawing.Imaging.ImageFormat.Png);
            }
            return 0;
        }

        /// The real games and settings, without saving anything.
        class Preview : IApp
        {
            readonly Config config = Config.Load(Live);
            readonly int[] stages = ReadStages();
            readonly string history;
            public Preview(string history) { this.history = history; }
            static int[] ReadStages() { MouseStatus m = new LamzuMouse(new Config()).Read(); return m == null ? new int[0] : m.Stages; }
            public Config Settings { get { return config; } }
            public int[] Stages { get { return stages; } }
            public PanelState Now() { return history == null ? WithGame(StateFrom(HistoryFile)) : StateFrom(history); }
            public List<GameEntry> Games() { return Library.Build(config, GameRules.FromWindows(), Windows.VisiblePrograms(), Library.Steam(), System.IO.File.Exists); }
            public List<string> OpenPrograms() { return new List<string>(); }
            public void SetMode(Mode m) { }
            public void Save(GameEntry g, Rule r) { }
            public void AddProgram(string exe) { }
            public void Remove(GameEntry g) { }
            public void Set(string section, string key, int value) { }
            public void OpenFile() { }
            public bool HasTurbo { get { return true; } }
            public Dictionary<Feature, int> ReadFeatures() { return new LamzuMouse(config).ReadFeatures(); }
            public bool SetFeature(Feature f, int value) { return true; }
            public bool EditStage(int[] was, int i, int dpi) { return true; }
        }
        /// Goes through every DPI in the configuration and ends on the default.
        static int Dpi()
        {
            Config c = Config.Load(Live);
            LamzuMouse mouse = new LamzuMouse(c);
            List<int> all = new List<int>();
            foreach (Rule r in c.Rules.Values) if (!all.Contains(r.Dpi)) all.Add(r.Dpi);
            all.Remove(c.DefaultDpi);
            all.Add(c.DefaultDpi);
            bool ok = true;
            foreach (int dpi in all)
            {
                if (dpi == 0) continue;
                bool done = mouse.SetDpi(dpi) && mouse.Warning == null;
                Console.WriteLine(done ? "confirmado pelo mouse: DPI " + dpi : mouse.Warning ?? "o mouse nao confirmou o DPI " + dpi);
                ok &= done;
            }
            return ok ? 0 : 1;
        }

        /// Goes through every polling rate the window offers and ends on the one used outside games.
        static int Hz()
        {
            LamzuMouse mouse = new LamzuMouse(Config.Load(Live));
            bool ok = true;
            foreach (int hz in new List<int>(Frame.Fast) { 0 })
            {
                bool done = mouse.Apply(false, 0, hz);
                MouseStatus m = done ? mouse.Read() : null;
                done = m != null && m.PollingHz == mouse.CurrentHz && (hz == 0 || m.PollingHz == Frame.Supported(m.Pid, hz));
                Console.WriteLine((done ? "confirmado pelo mouse: " : "o mouse nao confirmou: ") + (hz == 0 ? "de volta ao normal" : hz + " Hz") + (m == null ? "" : " (leu " + m.PollingHz + " Hz)"));
                ok &= done;
            }
            return ok ? 0 : 1;
        }

        class FakeMouse : IMouse
        {
            public bool Awake = true;
            public readonly List<bool> Calls = new List<bool>();
            public int Dpi, Hz;
            public bool Turbo;
            public bool Apply(bool playing, int dpi, int hz, bool turbo = false) { Calls.Add(playing); if (Awake) { Dpi = dpi; Hz = hz; Turbo = turbo; } return Awake; }
        }

        static void Check(string what, bool ok)
        {
            if (!ok) failed++;
            Console.WriteLine((ok ? "ok    " : "FALHA ") + what);
        }

        static Sample At(DateTime t, int hours, int percent, bool charging, int game, int desk)
        {
            Sample s = new Sample();
            s.When = t.AddHours(hours); s.Percent = percent; s.Charging = charging; s.GameSeconds = game * 3600; s.DeskSeconds = desk * 3600;
            return s;
        }

        static void BatteryTest()
        {
            DateTime t = new DateTime(2026, 1, 1);
            Sample one = At(t, 1, 87, false, 1, 2);
            Check("linha do historico vai e volta", Sample.Parse(one.ToString()).ToString() == one.ToString() && Sample.Parse("lixo;1") == null);

            List<Sample> h = new List<Sample> { At(t, 0, 100, false, 0, 0), At(t, 5, 95, false, 1, 3), At(t, 9, 96, false, 0, 1), At(t, 20, 90, false, 2, 3) };
            List<Cycle> c = History.Cycles(h);
            Check("oscilacao de 1% nao conta como carga", c.Count == 1 && c[0].Hours == 10 && c[0].Drop == 10 && !c[0].AfterCharge);
            Check("oscilacao de 1% nao e gasta duas vezes", c[0].Points[1].Drop + c[0].Points[2].Drop + c[0].Points[3].Drop == 10);
            h.Add(At(t, 21, 92, true, 0, 0)); h.Add(At(t, 22, 100, true, 0, 0)); h.Add(At(t, 23, 100, false, 0, 1)); h.Add(At(t, 25, 98, false, 0, 1));
            c = History.Cycles(h);
            Check("carregou: comeca novo periodo", c.Count == 2 && c[1].AfterCharge && c[1].Hours == 1);
            h.Add(At(t, 40, 60, false, 0, 3)); h.Add(At(t, 90, 100, false, 0, 0));
            Check("carregou com o app fechado: percebe pelo salto", History.Cycles(h).Count == 3);
            Pace none = History.Pace(History.Cycles(new[] { At(t, 0, 100, false, 0, 0) }));
            Check("sem dados: nao inventa estimativa", none.Game == null && none.Desk == null && none.GameLeft(100) == null);

            // 7% por hora em jogo, 1% fora, com trechos misturados
            h = new List<Sample> { At(t, 0, 100, false, 0, 0), At(t, 2, 86, false, 2, 0), At(t, 12, 76, false, 0, 10), At(t, 16, 60, false, 2, 2), At(t, 17, 53, false, 1, 0) };
            Pace pace = History.Pace(History.Cycles(h));
            Check("separa o gasto: 7%/h em jogo, 1%/h fora", Math.Abs(pace.Game.Value - 7) < 0.01 && Math.Abs(pace.Desk.Value - 1) < 0.01);
            Check("53%: ~7,6 h jogando, 53 h fora", Math.Abs(pace.GameLeft(53).Value - 53 / 7.0) < 0.02 && Math.Abs(pace.DeskLeft(53).Value - 53) < 0.6);
            h.Add(At(t, 18, 100, true, 0, 0)); h.Add(At(t, 19, 100, false, 0, 0)); h.Add(At(t, 20, 98, false, 0, 2));
            Check("carga nova sem dados: usa o ritmo das anteriores", Math.Abs(History.Pace(History.Cycles(h)).Game.Value - 7) < 0.05);
            pace = History.Pace(History.Cycles(new[] { At(t, 0, 100, false, 0, 0), At(t, 2, 86, false, 2, 0), At(t, 5, 85, false, 0, 3) }));
            Check("fora do jogo caiu so 1%: continua medindo", pace.Game != null && pace.Desk == null);

            LowBattery w = new LowBattery();
            Check("21%: sem aviso; 20%: avisa uma vez", !w.Check(21, false, false) && w.Check(20, false, false) && !w.Check(19, false, false));
            Check("oscilou para 21% e voltou: nao repete", !w.Check(21, false, false) && !w.Check(20, false, false));
            Check("10% em jogo: avisa, e de novo quando o jogo fecha", w.Check(10, false, true) && !w.Check(9, false, true) && w.Check(9, false, false) && !w.Check(9, false, false));
            Check("depois de carregar: volta a avisar", !w.Check(30, true, false) && !w.Check(100, false, false) && w.Check(20, false, false));
            Check("sem leitura: nao avisa", !new LowBattery().Check(0, false, false));

            List<string> written = new List<string>();
            int reads = 0, level = 100;
            BatteryRecorder r = new BatteryRecorder(new string[0], written.Add);
            Func<int[]> read = delegate { reads++; return new[] { level, 0 }; };
            for (int s = 0; s <= 300; s += 3) r.Tick(t.AddSeconds(s), true, false, null, 0, read);
            Check("5 min mexendo: 5 min de uso, 1 leitura por minuto", Math.Abs(r.Cycles(t.AddSeconds(300))[0].Hours * 60 - 5) < 0.1 && reads == 6);
            for (int s = 303; s <= 3900; s += 3) r.Tick(t.AddSeconds(s), false, false, null, 0, read);
            Check("mouse parado 1 h: so conta o 1o minuto e quase nao le (" + reads + " leituras)", Math.Abs(r.Cycles(t.AddSeconds(3900))[0].Hours * 60 - 6) < 0.1 && reads <= 13);
            r.Tick(t.AddHours(9), true, true, null, 0, read);
            Check("PC dormiu: o tempo nao entra", Math.Abs(r.Cycles(t.AddHours(9))[0].Hours * 60 - 6) < 0.1);
            level = 99;
            r.Tick(t.AddHours(9).AddSeconds(61), true, true, null, 0, read);
            Check("bateria caiu: grava na hora", written.Count >= 2 && written[written.Count - 1].Contains(";99;0;"));
            double before = r.Cycles(t.AddHours(10))[0].Hours;
            BatteryRecorder again = new BatteryRecorder(written, written.Add);
            SpendTest();
            SettingsTest();
            Check("reabrir o app mantem o historico", Math.Abs(again.Cycles(t.AddHours(10))[0].Hours - before) < 0.001);
        }

        static int DpiOf(GameRules r, params string[] programs) { return r.DpiFor(r.Active(programs)); }

        static void HzTest()
        {
            Check("dongle 8K: aceita ate 8000; 125 vira 500", Frame.Supported("001E", 8000) == 8000 && Frame.Supported("001E", 2000) == 2000 && Frame.Supported("001E", 125) == 500);
            Check("cabo e dongle 1K: passam no maximo 1000", Frame.Supported("001C", 8000) == 1000 && Frame.Supported("001D", 2000) == 1000 && Frame.Supported("001C", 250) == 250);
            Rule a = Rule.Parse("maximo, 400, 4000 Hz"), b = Rule.Parse("economia, 500hz");
            Check("Hz do jogo e lido e escrito", a.Dpi == 400 && a.Hz == 4000 && a.ToString() == "maximo, 400, 4000 Hz" && b.Economy && b.Dpi == 0 && b.Hz == 500 && b.ToString() == "economia, 500 Hz");
            Check("Hz que nao existe e recusado", Rule.Parse("maximo, 3000 Hz") == null);
            Check("escolha antiga, sem Hz, continua normal", Rule.Parse("maximo, 400").Hz == 0 && !b.IsDefault);

            GameRules r = new GameRules(Config.Parse(new[] { "[jogos]", "tiro.exe", "calmo.exe", "[ajustes]", "tiro.exe = maximo, 4000 Hz", "calmo.exe = economia, 400, 500 Hz" }), new string[0]);
            string both = r.Active(new[] { @"C:\calmo.exe", @"C:\tiro.exe" });
            Check("dois jogos abertos: vale o de desempenho, sem misturar", r.HzFor(both) == 4000 && r.DpiFor(both) == 0);
            Check("so o calmo aberto: vale o dele", r.HzFor(r.Active(new[] { @"C:\calmo.exe" })) == 500);
            Check("sem jogo: Hz normal", r.HzFor(r.Active(new[] { @"C:\x.exe" })) == 0);

            DateTime t = new DateTime(2026, 1, 1);
            FakeMouse m = new FakeMouse();
            Controller c = new Controller(m, 20);
            c.Tick(true, 0, t, 8000);
            Check("jogo abriu: usa o Hz dele", m.Hz == 8000);
            c.Tick(false, 0, t.AddSeconds(3), 0);
            Check("fechou: nao troca durante a espera", m.Hz == 8000 && m.Calls.Count == 1);
            c.Tick(false, 0, t.AddSeconds(21), 0);
            Check("acabou a espera: volta ao normal numa troca so", m.Hz == 0 && c.Applied == false && m.Calls.Count == 2);
            c.Tick(true, 0, t.AddSeconds(30), 1000);
            c.Tick(true, 0, t.AddSeconds(33), 4000);
            Check("mudou o Hz com o jogo aberto: aplica na hora", m.Hz == 4000);
            c.Mode = Mode.AlwaysOff; c.Tick(true, 0, t.AddSeconds(36), 4000);
            Check("sempre desligado: usa o Hz normal", m.Hz == 0 && c.Applied == false);
        }

        static Rule NewRule(bool economy, int dpi) { Rule r = new Rule(); r.Economy = economy; r.Dpi = dpi; return r; }

        static void RulesTest()
        {
            const string steam = @"D:\S\steamapps\common\";
            string[] file = { "# topo", "[pastas]", @"\steamapps\common\", "[dpi]", "padrao = 1600", "", "[ignorar]", "launcher.exe", "", "# notas", "[ajustes]", "# aviso", "fm.exe = economia", "lixo", "A=B = maximo, 400", "ruim = maximo, x" };
            Config c = Config.Parse(file);
            Check("ajustes sao lidos; linha estragada e pulada", c.Rules.Count == 2 && c.Rules["FM.exe"].Economy && c.Rules["a=b"].Dpi == 400);
            GameRules r = new GameRules(c, new string[0]);
            Check("jogo na economia: conta como jogo, sem o modo", r.IsGame(steam + @"FM27\fm.exe") && !r.WantsMax(steam + @"FM27\fm.exe"));

            c.Rules["Calmo"] = NewRule(true, 400);
            Check("escolha vale para todos os programas da pasta", !r.WantsMax(steam + @"Calmo\bin\x.exe") && !r.WantsMax(steam + @"Calmo\y.exe") && DpiOf(r, steam + @"Calmo\y.exe") == 400);
            Check("lancador na pasta do jogo continua fora", !r.IsGame(steam + @"Calmo\launcher.exe") && DpiOf(r, steam + @"Calmo\launcher.exe") == 1600);
            c.Rules["novo.exe"] = NewRule(false, 0);
            Check("programa adicionado vira jogo", r.WantsMax(@"C:\qualquer\Novo.exe") && !r.IsGame(@"C:\qualquer\outro.exe"));

            string text = string.Join("\r\n", file) + "\r\n";
            string saved = Config.WithRules(text, c.Rules);
            Config back = Config.Parse(saved.Replace("\r\n", "\n").Split((char)10));
            Check("salvar e ler de volta da o mesmo", back.Rules.Count == 4 && back.Rules["Calmo"].ToString() == "economia, 400" && Config.WithRules(saved, back.Rules) == saved);
            Check("salvar nao mexe no resto do arquivo", saved.StartsWith(string.Join("\r\n", file, 0, 11) + "\r\n") && saved.Contains("# aviso"));
            Check("arquivo antigo sem [ajustes]: cria a secao", Config.Parse(Config.WithRules("[dpi]\npadrao = 800\n", c.Rules).Split((char)10)).Rules.Count == 4);

            Dictionary<string, string> titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            titles["CSGO"] = "Counter-Strike 2"; titles["Steamworks Shared"] = "Redist"; titles["FM27"] = "Football Manager 27";
            c = Config.Parse(new[] { "[pastas]", @"\steamapps\common\", @"\Epic Games\Fortnite\", "[ajustes]", "fm.exe = economia", "cs2.exe = maximo, 400", "extra.exe = maximo" });
            string[] windows = { steam + @"CSGO\cs2.exe", steam + @"FM27\fm.exe", steam + @"Velho\velho.exe", @"C:\Epic Games\Fortnite\F-Win64-Shipping.exe" };
            List<GameEntry> all = Library.Build(c, windows, new[] { @"C:\Epic Games\Fortnite\F-Win64-Shipping_EAC.exe", @"C:\w\nada.exe" }, titles, delegate(string p) { return !p.Contains("Velho"); });
            List<string> names = new List<string>();
            foreach (GameEntry g in all) names.Add(g.Name);
            Check("lista: aberto primeiro, sem repetir, sem desinstalados: " + string.Join(", ", names), string.Join("|", names) == "Fortnite|Counter-Strike 2|extra|Football Manager 27");
            Check("lista mostra a escolha de cada um", all[0].Open && all[1].Rule.Dpi == 400 && all[3].Rule.Economy && !all[2].Known && all[1].Known);

            c.SetRule(all[1], NewRule(true, 0));
            r = new GameRules(c, windows);
            Check("CS mudado na tela: a escolha antiga nao volta", !r.WantsMax(windows[0]) && DpiOf(r, windows) == 0);
            c.SetRule(all[1], NewRule(false, 0));
            c.SetRule(all[0], NewRule(true, 0));
            Check("voltar ao normal; Fortnite na economia com e sem EAC", r.WantsMax(windows[0]) && !r.WantsMax(windows[3]) && !r.WantsMax(@"C:\Epic Games\Fortnite\F-Win64-Shipping_EAC.exe"));
            c.RemoveRule(all[2]);
            Check("removido da lista: deixa de ser jogo", !r.IsGame(@"C:\x\extra.exe"));
        }

        static void SpendTest()
        {
            DateTime t = new DateTime(2026, 1, 1);
            Sample g = At(t, 1, 80, false, 1, 0); g.Game = "CSGO"; g.Hz = 4000;
            Sample back = Sample.Parse(g.ToString());
            Check("jogo e Hz vao e voltam no historico; linha antiga ainda serve", back.Game == "CSGO" && back.Hz == 4000 && Sample.Parse("2026-01-01 00:00:00;90;0;1;2").Game == null);

            List<string> lines = new List<string>();
            double level = 100;
            BatteryRecorder r = new BatteryRecorder(new string[0], lines.Add);
            Func<int[]> read = delegate { return new[] { (int)Math.Ceiling(level), 0 }; };
            DateTime now = t;
            // 2 h a 8%/h em 4000 Hz, 2 h a 6%/h em 2000 Hz, 3 h de um jogo calmo a 0,4%/h
            foreach (double[] part in new[] { new[] { 2, 8, 4000.0 }, new[] { 2, 6, 2000.0 }, new[] { 3, 0.4, 1000.0 } })
                for (int i = 0; i < part[0] * 1200; i++)
                {
                    now = now.AddSeconds(3);
                    level -= part[1] / 1200;
                    r.Tick(now, true, part[2] > 1000, part[2] > 1000 ? "CSGO" : "Calmo", (int)part[2], read);
                }
            List<Spend> all = History.ByGame(r.Cycles(now));
            Spend fast = all.Find(delegate(Spend x) { return x.Hz == 4000; }), usual = all.Find(delegate(Spend x) { return x.Hz == 2000; }), calm = all.Find(delegate(Spend x) { return x.Game == "Calmo"; });
            Check("separa o gasto por jogo e Hz: " + fast.Text + " / " + usual.Text, all.Count == 3 && Math.Abs(fast.Drop / fast.Hours - 8) < 0.6 && Math.Abs(usual.Drop / usual.Hours - 6) < 0.6);
            Check("jogo que gasta pouco: da um teto, nao um chute: " + calm.Text, calm.Text == "menos de 2% por hora" || calm.Text == "menos de 1% por hora");
            Check("pouco tempo: medindo", new Spend { Hours = 0.5, Drop = 4 }.Text == "medindo");
            EarlierTest();
            Check("reabrir mantem o gasto por jogo", History.ByGame(new BatteryRecorder(lines, lines.Add).Cycles(now)).Count == 3);

            r = new BatteryRecorder(new string[0], delegate { });
            bool on = true;
            int reads = 0;
            read = delegate { reads++; return on ? new[] { 50, 0 } : null; };
            for (int i = 0; i <= 60; i += 3) r.Tick(t.AddSeconds(i), true, false, null, 0, read);
            on = false;
            int noticed = 0;
            for (int i = 63; i <= 200; i += 3) { r.Tick(t.AddSeconds(i), false, false, null, 0, read); if (r.Off && noticed == 0) noticed = i - 60; }
            Check("mouse desligado: percebe em " + noticed + " s", noticed > 0 && noticed <= 80);
            double before = r.Cycles(t.AddSeconds(200))[0].Hours;
            for (int i = 203; i <= 500; i += 3) r.Tick(t.AddSeconds(i), true, true, "CSGO", 2000, read);
            Check("desligado, jogando so no teclado: nao conta como uso", r.Off && Math.Abs(r.Cycles(t.AddSeconds(500))[0].Hours - before) < 0.001);
            on = true;
            for (int i = 503; i <= 520; i += 3) r.Tick(t.AddSeconds(i), true, true, "CSGO", 2000, read);
            Check("ligou de novo: percebe em ate 15 s", !r.Off);
        }

        static void SettingsTest()
        {
            string text = "# topo\r\n[polling]\r\nem_jogo = 2000\r\nfora_do_jogo = 1000\r\n\r\n[dpi]\r\n# nota\r\n\r\n[ajustes]\r\na.exe = economia\r\n";
            string a = Config.WithValue(text, "polling", "em_jogo", 4000);
            Check("ajuste gravado sem mexer no resto", a == text.Replace("em_jogo = 2000", "em_jogo = 4000"));
            a = Config.WithValue(Config.WithValue(a, "dpi", "padrao", 800), "aviso", "primeiro", 30);
            Config c = Config.Parse(a.Split((char)10));
            Check("linha e secao que faltam sao criadas", c.GameHz == 4000 && c.IdleHz == 1000 && c.DefaultDpi == 800 && c.HasDpi && c.WarnFirst == 30 && c.WarnLast == 10 && c.Rules.Count == 1);
            Check("instalacao nova: DPI ainda por descobrir", !Config.Parse(text.Split((char)10)).HasDpi);

            LowBattery w = new LowBattery { First = 30, Last = 0 };
            Check("aviso em 30% e nenhum ultimo", w.Check(30, false, false) && !w.Check(5, false, false));
            w = new LowBattery { First = 0, Last = 5 };
            Check("so o ultimo aviso, em 5%", !w.Check(12, false, false) && w.Check(5, false, false));

            w = new LowBattery { First = 10, Last = 10 };
            Check("os dois avisos em 10%: avisa uma vez so", !w.Check(11, false, false) && w.Check(10, false, false) && !w.Check(9, false, false));
            w = new LowBattery { First = 10, Last = 3 };
            Check("avisos em 10% e 3%", w.Check(10, false, false) && !w.Check(4, false, false) && w.Check(3, false, false));

            string file = System.IO.Path.GetTempFileName();
            try
            {
                System.IO.File.WriteAllText(file, "[dpi]\npadrao = 1600\n[ajustes]\na.exe = maximo, 1600, 20K\nb.exe = maximo, 400\n");
                c = Config.RenameDpi(file, 1600, 800);
                Config d = Config.RenameDpi(file, 400, 450);
                Check("nivel de DPI mudou: padrao e jogos que o usavam vao junto", c.DefaultDpi == 800 && c.Rules["a.exe"].Dpi == 800 && c.Rules["a.exe"].Turbo && c.Rules["b.exe"].Dpi == 400 && d.DefaultDpi == 800 && d.Rules["b.exe"].Dpi == 450);
            }
            finally { System.IO.File.Delete(file); }

            FakeMouse m = new FakeMouse();
            Controller k = new Controller(m, 20);
            DateTime t = new DateTime(2026, 1, 1);
            k.Tick(false, 1600, t); k.Tick(false, 1600, t.AddSeconds(3));
            k.ApplyAgain(); k.Tick(false, 1600, t.AddSeconds(6)); k.Tick(false, 1600, t.AddSeconds(9));
            Check("mudou o Hz geral: aplica uma vez", m.Calls.Count == 2);
        }

        static void PicksTest()
        {
            Check("escolher o valor padrao: o jogo passa a seguir o padrao", Picks.ToSave(2000, 2000) == 0 && Picks.ToSave(4000, 2000) == 4000);
            Check("opcoes em ordem, sem repetir", string.Join(",", Picks.Options(Frame.Fast, 2000, 4000)) == "500,1000,2000,4000,8000");
            Check("valor posto a mao no arquivo continua aparecendo", string.Join(",", Picks.Options(new[] { 0, 10, 20 }, 30)) == "0,10,20,30" && Picks.Options(Frame.Fast, 250, 250)[0] == 250);
        }

        static string Hex(byte[] frame) { return BitConverter.ToString(frame, 3, 7); }

        static void LanguageTest()
        {
            Spend a = new Spend { Hours = 2, Drop = 15 }, b = new Spend { Hours = 0.5, Drop = 4 };
            DateTime d = new DateTime(2026, 12, 24);
            string pt = a.Text + " / " + b.Text + " / " + Say.Day(d);
            Say.Use(Say.EnglishOnly);
            string en = a.Text + " / " + b.Text + " / " + Say.Day(d);
            string saved = Sample.Parse("2026-12-24 20:17:00;80;0;5;0;CS;2000").ToString(), rule = Rule.Parse("economia, 400").ToString();
            Say.Use(Say.Portuguese);
            Check("portugues e ingles: " + pt + " > " + en, pt == "7,5% por hora / medindo / 24/12" && en == "7.5% per hour / measuring / Dec 24");
            Check("em ingles, os arquivos continuam iguais", saved == "2026-12-24 20:17:00;80;0;5;0;CS;2000" && rule == "economia, 400");
            Config none = Config.Parse(new[] { "[polling]", "em_jogo = 2000" }), bad = Config.Parse(new[] { "[idioma]", "janela = 9" });
            Config chosen = Config.Parse(Config.WithValue("[polling]\nem_jogo = 2000\n", "idioma", "janela", Say.EnglishOnly).Split('\n'));
            Check("idioma: sem escolha segue o Windows; a escolha e salva", none.Language == Say.Windows && bad.Language == Say.Windows && chosen.Language == Say.EnglishOnly && chosen.GameHz == 2000);
        }

        static void FeatureTest()
        {
            // the bytes Aurora sends, from index-BYu7rQ3i.js
            Check("quadros dos ajustes do mouse iguais aos do Aurora",
                Hex(Feature.MotionSync.Order(1, 1)) == "02-02-01-09-01-01-00" && Hex(Feature.Ripple.Order(1, 1)) == "02-02-01-0A-01-01-00" && Hex(Feature.AngleSnap.Order(1, 1)) == "02-02-01-04-01-01-00"
                && Hex(Feature.Lod.Order(1, 7)) == "02-02-01-08-01-87-00" && Hex(Feature.Lod.Order(1, 20)) == "02-02-01-08-01-02-00" && Hex(Feature.Sleep.Order(1, 300)) == "02-03-00-07-01-01-2C"
                && Hex(Feature.Debounce.Order(1, 4)) == "02-02-00-08-01-04-00" && Hex(Feature.AngleTune.Order(1, -5)) == "02-02-01-14-01-FB-00" && Hex(Feature.Turbo.Order(1, 1)) == "02-02-01-13-01-01-00"
                && Hex(Feature.Sleep.Question(1)) == "02-03-00-87-01-00-00" && Hex(Feature.Turbo.Question(1)) == "02-02-01-93-01-00-00");
            bool all = true;
            foreach (Feature f in new List<Feature>(Feature.Fixed) { Feature.Turbo })
                foreach (int v in f.Values)
                {
                    byte[] order = f.Order(1, v), answer = new byte[65];
                    Array.Copy(order, 7, answer, 7, 4);
                    all &= f.Value(answer) == v;
                }
            Check("cada valor vai e volta igual", all);
            bool refused = false;
            try { Feature.Lod.Order(1, 15); } catch (ArgumentException) { refused = true; }
            Check("valor que o Aurora nao oferece e recusado", refused);
            byte[] fw = new byte[65]; fw[10] = 15;
            bool old = Frame.HasTurbo(Frame.Firmware(fw)); fw[10] = 19;
            Check("20K FPS so com firmware 16 ou mais novo", !old && Frame.HasTurbo(Frame.Firmware(fw)));

            byte[] t = new byte[65]; t[8] = 2; t[9] = t[11] = 0x06; t[10] = t[12] = 0x40; t[13] = t[15] = 0x01; t[14] = t[16] = 0x90; // 1600, 400
            Check("niveis de DPI: mudar, criar e apagar", BitConverter.ToString(Frame.EditStages(t, 0, 800)) == "03-20-03-20-01-90-01-90"
                && BitConverter.ToString(Frame.EditStages(t, 2, 800)) == "06-40-06-40-01-90-01-90-03-20-03-20" && BitConverter.ToString(Frame.EditStages(t, 0, 0)) == "01-90-01-90");
            t[12] = 0x41;
            Check("nivel com Y separado no Aurora: Y fica como esta", BitConverter.ToString(Frame.EditStages(t, 0, 800), 0, 4) == "03-20-06-41");
            Check("DPI digitado: arredonda; recusa bobagem", Picks.Dpi(" 830 ") == 850 && Picks.Dpi("800") == 800 && Picks.Dpi("30000") == 30000 && Picks.Dpi("0") == 0 && Picks.Dpi("99999") == 0 && Picks.Dpi("abc") == 0);

            Rule a = Rule.Parse("maximo, 400, 4000 Hz, 20K"), b = Rule.Parse("economia, 20k");
            Check("20K na escolha do jogo vai e volta", a.Turbo && a.Dpi == 400 && a.Hz == 4000 && a.ToString() == "maximo, 400, 4000 Hz, 20K" && !a.IsDefault && !Rule.Parse("maximo, 400").Turbo);
            GameRules r = new GameRules(Config.Parse(new[] { "[ajustes]", "tiro.exe = maximo, 20K", "calmo.exe = economia, 20K" }), new string[0]);
            Check("20K nunca vale na economia nem sem jogo", b.Turbo && r.TurboFor(@"C:\tiro.exe") && !r.TurboFor(@"C:\calmo.exe") && !r.TurboFor(null));

            DateTime now = new DateTime(2026, 1, 1);
            FakeMouse m = new FakeMouse();
            Controller c = new Controller(m, 20);
            c.Tick(true, 0, now, 0, true);
            bool on = m.Turbo;
            c.Tick(false, 0, now.AddSeconds(3));
            bool waits = m.Turbo && m.Calls.Count == 1;
            c.Tick(false, 0, now.AddSeconds(21));
            Check("20K: liga com o jogo, espera e desliga junto com o modo", on && waits && !m.Turbo && m.Calls.Count == 2);
            c.Tick(true, 0, now.AddSeconds(30), 0, false); c.Tick(true, 0, now.AddSeconds(33), 0, true);
            Check("marcou 20K com o jogo aberto: aplica na hora", m.Turbo && m.Calls.Count == 4);
            c.Mode = Mode.AlwaysOn; c.Tick(true, 0, now.AddSeconds(36), 0, true);
            Check("sempre ligado: sem 20K", !m.Turbo && c.Applied == true);

            Sample s = At(now, 1, 80, false, 1, 0); s.Game = "CSGO"; s.Hz = 2000; s.Turbo = true;
            Sample back = Sample.Parse(s.ToString());
            List<Spend> spent = History.ByGame(History.Cycles(new[] { At(now, 0, 100, false, 0, 0), s, new Sample { When = now.AddHours(2), Percent = 73, GameSeconds = 3600, Game = "CSGO", Hz = 2000 } }));
            Check("gasto com 20K e medido a parte: " + spent[0].Rate + " / " + spent[1].Rate, back.Turbo && back.Hz == 2000 && spent.Count == 2 && spent[0].Turbo != spent[1].Turbo && Math.Abs(spent[0].Drop - spent[1].Drop) == 13);
        }

        static int SelfTest()
        {
            DateTime t = new DateTime(2026, 1, 1);

            byte[] f = Frame.Build(2, 1, Frame.SetCompetitive, 1, 1);
            Check("quadro de gravacao igual ao do Aurora", f.Length == 65 && BitConverter.ToString(f, 0, 9) == "00-00-00-02-02-01-0B-01-01");
            byte[] a = new byte[65]; a[1] = 0xA1; a[6] = 0x0B;
            Check("resposta certa e aceita", Frame.IsAnswerTo(f, a));
            a[6] = 0x8B;
            Check("resposta de outro comando e recusada", !Frame.IsAnswerTo(f, a));
            Check("polling: 1=1000, 32=2000, 64=4000, 128=8000 Hz",
                Frame.PollingHz(1) == 1000 && Frame.PollingHz(32) == 2000 && Frame.PollingHz(64) == 4000 && Frame.PollingHz(128) == 8000);

            byte[] p2 = Frame.Build(2, 1, Frame.SetPolling, 1, Frame.PollingCode(2000));
            Check("quadro de polling igual ao do Aurora", BitConverter.ToString(p2, 0, 9) == "00-00-00-02-02-01-00-01-20");
            Config pc = Config.Parse(new[] { "[polling]", "em_jogo = 2000", "fora_do_jogo = 1000" });
            Check("configuracao de polling e lida", pc.GameHz == 2000 && pc.IdleHz == 1000);
            pc = Config.Parse(new string[0]);
            Check("sem [polling]: nao mexe no polling", pc.GameHz == 0 && pc.IdleHz == 0);
            bool refused = false;
            try { Config.Parse(new[] { "[polling]", "em_jogo = 3000" }); } catch (FormatException) { refused = true; }
            Check("polling que nao existe e recusado", refused);

            byte[] st = new byte[65]; st[8] = 2; st[9] = 0x06; st[10] = 0x40; st[13] = 0x01; st[14] = 0x90;
            Check("estagios de DPI sao lidos", string.Join(",", Frame.Stages(st)) == "1600,400");
            GameRules dr = new GameRules(Config.Parse(new[] { "[dpi]", "padrao = 1600", "cs2.exe = 400" }), new string[0]);
            Check("CS aberto: DPI 400", DpiOf(dr, @"C:\a\fm.exe", @"E:\b\CS2.exe") == 400);
            Check("outro jogo ou area de trabalho: DPI 1600", DpiOf(dr, @"E:\b\RainbowSix.exe") == 1600 && DpiOf(dr) == 1600);
            RulesTest();
            HzTest();
            PicksTest();
            FeatureTest();
            LanguageTest();

            FakeMouse d = new FakeMouse();
            Controller dc = new Controller(d, 20);
            dc.Tick(true, 400, t);
            dc.Tick(false, 1600, t.AddSeconds(3));
            Check("CS fechou: DPI volta na hora, modo espera", d.Dpi == 1600 && dc.Applied == true);

            BatteryTest();

            FakeMouse m = new FakeMouse();
            Controller c = new Controller(m, 20);
            c.Tick(false, 1600, t);
            Check("sem jogo ao iniciar: desliga", c.Applied == false && m.Calls.Count == 1);
            c.Tick(true, 1600, t.AddSeconds(3));
            Check("jogo abriu: liga na hora", c.Applied == true);
            c.Tick(true, 1600, t.AddSeconds(6));
            Check("jogo continua: nao repete comando", m.Calls.Count == 2);
            c.Tick(false, 1600, t.AddSeconds(15));
            c.Tick(true, 1600, t.AddSeconds(18));
            Check("jogo reiniciou dentro da espera: nao pisca", c.Applied == true && m.Calls.Count == 2);
            c.Tick(false, 1600, t.AddSeconds(37));
            Check("19 s depois de fechar: ainda ligado", c.Applied == true);
            c.Tick(false, 1600, t.AddSeconds(38));
            Check("20 s depois de fechar: desliga", c.Applied == false && m.Calls.Count == 3);

            m = new FakeMouse(); m.Awake = false;
            c = new Controller(m, 20);
            c.Tick(true, 1600, t); c.Tick(true, 1600, t.AddSeconds(1));
            Check("mouse dormindo: espera antes de insistir", c.Failing && m.Calls.Count == 1);
            m.Awake = true;
            c.Tick(true, 1600, t.AddSeconds(3));
            Check("mouse acordou: aplica", c.Applied == true && !c.Failing);

            c.Mode = Mode.AlwaysOff; c.Tick(true, 1600, t.AddSeconds(4));
            Check("sempre desligado vence o jogo", c.Applied == false);
            c.Mode = Mode.AlwaysOn; c.Tick(false, 1600, t.AddSeconds(5));
            Check("sempre ligado sem jogo", c.Applied == true);

            Config cfg = Config.Load(Config.Locate("config-padrao.ini"));
            Check("configuracao de fabrica: nenhuma escolha do dono", cfg.Rules.Count == 0 && !cfg.HasDpi);
            Check("configuracao de fabrica: 2000 Hz em jogo, 1000 fora, avisos em 20% e 10%", cfg.GameHz == 2000 && cfg.IdleHz == 1000 && cfg.WarnFirst == 20 && cfg.WarnLast == 10 && cfg.Language == Say.Windows);
            cfg.Rules.Clear();
            cfg.DefaultDpi = 1600;
            cfg.Rules["cs2.exe"] = NewRule(false, 400);
            cfg.Rules["fm.exe"] = NewRule(true, 0);
            GameRules r = new GameRules(cfg, new[] { @"D:\x\Conhecido.exe", @"E:\jogos\Riot Games\League of Legends\LeagueClientUx.exe" });
            foreach (string p in new[] {
                @"E:\jogos\steamapps\common\Tom Clancy's Rainbow Six Siege\RainbowSix.exe",
                @"E:\jogos\steamapps\common\Counter-Strike Global Offensive\game\bin\win64\cs2.exe",
                @"E:\jogos\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe",
                @"E:\jogos\Riot Games\League of Legends\Game\League of Legends.exe",
                @"d:\X\conhecido.exe" })
                Check("e jogo: " + p, r.WantsMax(p));
            foreach (string p in new[] {
                @"C:\Program Files (x86)\Steam\steamapps\common\wallpaper_engine\wallpaper64.exe",
                @"E:\jogos\Riot Games\Riot Client\RiotClientServices.exe",
                @"E:\jogos\Riot Games\League of Legends\LeagueClientUx.exe",
                @"C:\Program Files (x86)\Steam\steamapps\common\Football Manager 27\fm.exe",
                @"C:\Program Files (x86)\Steam\steam.exe",
                @"C:\Users\x\AppData\Local\Discord\app-1\Discord.exe",
                null })
                Check("nao liga o modo: " + (p ?? "(caminho desconhecido)"), !r.WantsMax(p));
            Check("CS em 400, FM na economia com 1600",
                DpiOf(r, @"E:\jogos\steamapps\common\Counter-Strike Global Offensive\game\bin\win64\cs2.exe") == 400
                && r.IsGame(@"C:\s\steamapps\common\Football Manager 27\fm.exe") && DpiOf(r, @"C:\s\steamapps\common\Football Manager 27\fm.exe") == 1600);

            Console.WriteLine(failed == 0 ? "TUDO OK" : failed + " FALHA(S)");
            return failed == 0 ? 0 : 1;
        }
    }
}
