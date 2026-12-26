using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MouseNap
{
    /// Tray icon: purple = competitive mode on, grey = saving battery, orange = mouse not answering.
    class Tray : ApplicationContext, IApp
    {
        readonly LamzuMouse mouse;
        volatile Config config; // replaced when the window saves
        readonly Controller controller;
        readonly NotifyIcon icon = new NotifyIcon();
        readonly Control ui = new Control();
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Thread worker;
        readonly ToolStripMenuItem header = new ToolStripMenuItem("..."), open = new ToolStripMenuItem(), restart = new ToolStripMenuItem(), exit = new ToolStripMenuItem();
        readonly ToolStripMenuItem[] modes = new ToolStripMenuItem[3];
        readonly string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mousenap.log");
        readonly string batteryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bateria.csv");
        readonly EventWaitHandle show, quit;
        readonly LowBattery lowBattery = new LowBattery();
        bool testWarning;
        readonly BatteryRecorder battery;
        Color shown = Color.Empty;
        Icon drawing; // in every size; the tray gets the small one
        MainWindow window;
        volatile string gameName, gamePath;
        readonly object saving = new object();
        Dictionary<string, string> titles;
        DateTime titlesRead;

        [STAThread]
        static void Main(string[] args)
        {
            Say.Use(Say.Windows);
            string arg = args.Length == 0 ? "" : args[0];
            bool first;
            using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, "MouseNap.ShowWindow"))
            using (EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, "MouseNap.Quit"))
            using (new Mutex(true, "MouseNap.SingleInstance", out first))
            {
                if (arg == "--sair") { if (!first) quit.Set(); return; } // closing this way saves the history
                if (!first) { show.Set(); return; } // opening the app again shows the window
                Application.EnableVisualStyles();
                try { Application.Run(new Tray(show, quit, arg == "--testar-aviso")); }
                catch (FileNotFoundException e) { MessageBox.Show(e.Message, "MouseNap"); }
                catch (FormatException e) { MessageBox.Show(e.Message, "MouseNap"); }
            }
        }

        Tray(EventWaitHandle show, EventWaitHandle quit, bool testWarning)
        {
            this.show = show;
            this.quit = quit;
            this.testWarning = testWarning;
            battery = new BatteryRecorder(BatteryRecorder.ReadFile(batteryPath), delegate(string line) { File.AppendAllText(batteryPath, line + Environment.NewLine); });
            config = Config.Load(Config.Locate());
            Say.Use(config.Language);
            mouse = new LamzuMouse(config);
            controller = new Controller(mouse, config.OffDelaySeconds);
            lowBattery.First = config.WarnFirst;
            lowBattery.Last = config.WarnLast;
            ui.CreateControl();
            IntPtr force = ui.Handle; // BeginInvoke needs the handle to exist

            ContextMenuStrip menu = new ContextMenuStrip();
            header.Enabled = false;
            open.Click += delegate { ShowWindow(); };
            menu.Items.Add(open);
            open.Font = new Font(open.Font, FontStyle.Bold);
            menu.Items.Add(header);
            menu.Items.Add(new ToolStripSeparator());
            for (int i = 0; i < 3; i++)
            {
                Mode m = (Mode)i;
                modes[i] = new ToolStripMenuItem();
                modes[i].Checked = i == 0;
                modes[i].Click += delegate { SetMode(m); };
                menu.Items.Add(modes[i]);
            }
            menu.Items.Add(new ToolStripSeparator());
            restart.Click += delegate { Quit(true); };
            exit.Click += delegate { Quit(false); };
            menu.Items.Add(restart);
            menu.Items.Add(exit);
            SetTexts();
            icon.ContextMenuStrip = menu;
            icon.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowWindow(); };
            icon.BalloonTipShown += delegate { Log("aviso de bateria mostrado"); };
            icon.BalloonTipClicked += delegate { ShowWindow(); };
            Paint(Look.Idle, Say.It("MouseNap: iniciando", "MouseNap: starting"));
            icon.Visible = true;

            SystemEvents.SessionEnding += delegate { StopAndSave(); };
            worker = new Thread(Loop);
            worker.IsBackground = true;
            worker.Start();
        }

        void SetTexts()
        {
            open.Text = Say.It("Abrir", "Open");
            modes[0].Text = Say.It("Automático (só em jogo)", "Automatic (only in games)");
            modes[1].Text = Say.It("Sempre ligado", "Always on");
            modes[2].Text = Say.It("Sempre desligado", "Always off");
            restart.Text = Say.It("Reiniciar", "Restart");
            exit.Text = Say.It("Sair", "Exit");
        }

        /// The other language: a new window in the place of the old one, on the same page.
        void ChangeLanguage()
        {
            bool was = Say.English;
            Say.Use(config.Language);
            if (Say.English == was) return;
            SetTexts();
            wake.Set(); // the icon's text
            if (window == null || window.IsDisposed) return;
            MainWindow old = window;
            window = new MainWindow(this) { Icon = icon.Icon, StartPosition = FormStartPosition.Manual, Location = old.Location };
            window.Open(null);
            window.Show();
            old.Close();
        }

        void Loop()
        {
            GameRules rules = null;
            DateTime rulesAge = DateTime.MinValue;
            string lastOpen = null;
            WaitHandle[] waits = { stop, wake, show, quit };
            while (true)
            {
                try
                {
                    // Windows learns new games over time
                    if (!config.HasDpi)
                    {
                        MouseStatus m = mouse.Read();
                        if (m != null && m.Dpi > 0) SetValue("dpi", "padrao", m.Dpi); // new installation: keep what the owner uses
                    }
                    Config now = config;
                    if (rules == null || rules.Config != now || DateTime.UtcNow - rulesAge > TimeSpan.FromMinutes(5))
                    {
                        rules = new GameRules(now, GameRules.FromWindows());
                        rulesAge = DateTime.UtcNow;
                    }
                    List<string> programs = Windows.VisiblePrograms();
                    string open = rules.Active(programs); // calm games stay on battery saving
                    bool wasFailing = controller.Failing;
                    bool changed = controller.Tick(open != null && rules.WantsMax(open), rules.DpiFor(open), DateTime.UtcNow, rules.HzFor(open), rules.TurboFor(open));
                    string name = open == null ? null : Path.GetFileNameWithoutExtension(open);
                    if (changed)
                    {
                        Log(Describe(controller.Applied == true, controller.AppliedDpi) + (name == null ? "" : " (" + name + ")"));
                        if (mouse.Warning != null) Log(mouse.Warning);
                    }
                    else if (controller.Failing && !wasFailing) Log("o mouse nao respondeu; vou tentar de novo");
                    if (open != lastOpen) gameName = open == null ? null : Library.Name(Library.Key(open), Library.Steam());
                    lastOpen = gamePath = open;
                    bool used = Windows.CursorMoved() || (open != null && Windows.IdleSeconds() < config.IntervalSeconds + 1);
                    battery.Tick(DateTime.Now, used, controller.Applied == true, open == null ? null : Library.Key(open), mouse.CurrentHz, mouse.ReadBattery, mouse.CurrentTurbo);
                    if (lowBattery.Check(battery.Percent, battery.Charging, open != null) || (testWarning && battery.Percent != 0))
                    {
                        testWarning = false;
                        bool inGame = open != null;
                        ui.BeginInvoke((MethodInvoker)delegate { WarnBattery(inGame); });
                    }
                    Post(gameName);
                }
                catch (Exception e) { Log("erro: " + e.Message); }
                int signal = WaitHandle.WaitAny(waits, config.IntervalSeconds * 1000);
                if (signal == 0) return;
                if (signal == 2) ui.BeginInvoke((MethodInvoker)ShowWindow);
                if (signal == 3) ui.BeginInvoke((MethodInvoker)delegate { Quit(false); });
            }
        }

        void Post(string game)
        {
            bool off = battery.Off, failing = controller.Failing || off, on = controller.Applied == true;
            string text = failing ? Say.It("mouse desligado ou dormindo", "mouse off or asleep") : on ? Say.It("competitivo ligado", "competitive mode on") : Say.It("economizando bateria", "saving battery");
            if (battery.Percent != 0) text = battery.Percent + "%, " + text;
            if (game != null) text += " - " + game;
            Color c = controller.Failing && !off ? Color.Orange : on && !off ? Look.Tray : Look.Idle;
            try { ui.BeginInvoke((MethodInvoker)delegate { Paint(c, "MouseNap: " + text); header.Text = text; }); }
            catch (InvalidOperationException) { } // closing
        }

        void Paint(Color c, string text)
        {
            icon.Text = text.Length > 63 ? text.Substring(0, 63) : text;
            if (c == shown) return;
            shown = c;
            Icon was = drawing, wasSmall = icon.Icon;
            drawing = MouseIcon.Make(c);
            icon.Icon = new Icon(drawing, SystemInformation.SmallIconSize);
            if (window != null && !window.IsDisposed) window.Icon = drawing;
            if (wasSmall != null) wasSmall.Dispose();
            if (was != null) was.Dispose();
        }

        void SetMode(Mode m)
        {
            controller.Mode = m;
            controller.RetryNow();
            for (int i = 0; i < 3; i++) modes[i].Checked = i == (int)m;
            wake.Set();
        }

        void WarnBattery(bool inGame)
        {
            int percent = battery.Percent;
            double? left = History.Pace(battery.Cycles(DateTime.Now)).GameLeft(percent);
            string text = (left == null ? "" : Say.It("Dá para jogar mais ~", "You can play for ~") + Look.Hours(left.Value) + ". ") + (percent <= lowBattery.Last ? Say.It("Carregue logo.", "Charge soon.") : Say.It("Carregue quando puder.", "Charge when you can."));
            Log("aviso: bateria em " + percent + "%");
            icon.ShowBalloonTip(10000, Say.It("Bateria do mouse em ", "Mouse battery at ") + percent + "%", text, ToolTipIcon.Warning);
            if (inGame) System.Media.SystemSounds.Exclamation.Play();
        }

        void OpenConfig()
        {
            Process.Start("notepad.exe", "\"" + config.FilePath + "\"");
        }

        void ShowWindow()
        {
            if (window == null || window.IsDisposed)
            {
                window = new MainWindow(this);
                window.Icon = drawing;
                window.Show();
            }
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
        }

        Config IApp.Settings { get { return config; } }
        int[] IApp.Stages { get { return mouse.KnownStages; } }
        bool IApp.HasTurbo { get { return mouse.Firmware == 0 || Frame.HasTurbo(mouse.Firmware); } }
        Dictionary<Feature, int> IApp.ReadFeatures() { return mouse.ReadFeatures(); }
        bool IApp.SetFeature(Feature f, int value)
        {
            bool ok = mouse.SetFeature(f, value);
            Log(f.Name + ": " + value + (ok ? "" : " (o mouse nao confirmou)"));
            return ok;
        }
        bool IApp.EditStage(int[] was, int i, int dpi)
        {
            bool ok = mouse.EditStage(was, i, dpi);
            Log("niveis de DPI: " + string.Join(", ", mouse.KnownStages) + (ok ? "" : " (o mouse nao confirmou)"));
            if (ok && dpi != 0 && i < was.Length && Array.IndexOf(mouse.KnownStages, was[i]) < 0)
                lock (saving) config = Config.RenameDpi(config.FilePath, was[i], dpi);
            controller.ApplyAgain(); // the active one may have moved
            wake.Set();
            return ok;
        }
        void IApp.OpenFile() { OpenConfig(); }
        void IApp.SetMode(Mode m) { SetMode(m); }
        void IApp.Set(string section, string key, int value)
        {
            SetValue(section, key, value);
            if (section == "idioma") ui.BeginInvoke((MethodInvoker)ChangeLanguage); // the click must end before its window closes
        }
        void SetValue(string section, string key, int value)
        {
            lock (saving) config = Config.SetValue(config.FilePath, section, key, value);
            mouse.SetUsual(config);
            lowBattery.First = config.WarnFirst;
            lowBattery.Last = config.WarnLast;
            controller.ApplyAgain();
            wake.Set();
        }

        List<GameEntry> IApp.Games() { return Library.Build(config, GameRules.FromWindows(), Windows.VisiblePrograms(), Library.Steam(), File.Exists); }
        void IApp.Save(GameEntry game, Rule rule) { Change(delegate(Config c) { c.SetRule(game, rule); }); }
        void IApp.Remove(GameEntry game) { Change(delegate(Config c) { c.RemoveRule(game); }); }
        void IApp.AddProgram(string exe) { Change(delegate(Config c) { if (!c.Rules.ContainsKey(exe)) c.Rules[exe] = new Rule(); }); }
        void Change(Action<Config> change)
        {
            lock (saving) config = Config.Change(config.FilePath, change);
            controller.RetryNow();
            wake.Set();
        }

        /// Programs with a window that are not in the list yet, leaving out the ones that come with Windows.
        List<string> IApp.OpenPrograms()
        {
            GameRules rules = new GameRules(config, GameRules.FromWindows());
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
            List<string> r = Windows.VisiblePrograms();
            r.RemoveAll(delegate(string p)
            {
                return rules.IsGame(p) || !Library.IsExe(p) || p.StartsWith(windows, StringComparison.OrdinalIgnoreCase)
                    || p.Equals(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)
                    || config.Ignore.Exists(delegate(string x) { return x.Equals(Library.Exe(p), StringComparison.OrdinalIgnoreCase); });
            });
            return r;
        }

        PanelState IApp.Now()
        {
            if (DateTime.UtcNow - titlesRead > TimeSpan.FromMinutes(5)) { titles = Library.Steam(); titlesRead = DateTime.UtcNow; }
            PanelState s = new PanelState();
            s.NameOf = delegate(string key) { return Library.Name(key, titles); };
            s.Off = battery.Off;
            s.Cycles = battery.Cycles(DateTime.Now);
            s.Percent = battery.Percent;
            s.Charging = battery.Charging;
            s.ReadAt = battery.ReadAt;
            s.Playing = controller.Applied == true;
            s.Failing = controller.Failing;
            s.Game = gameName;
            s.GamePath = gamePath;
            s.GameKey = s.Game == null || s.GamePath == null ? null : Library.Key(s.GamePath);
            if (s.GameKey == null) s.Game = null;
            s.Hz = mouse.CurrentHz;
            s.Turbo = mouse.CurrentTurbo;
            s.Dpi = controller.AppliedDpi;
            s.Mode = controller.Mode;
            return s;
        }

        /// Never leaves the competitive mode draining the battery with nobody watching.
        void StopAndSave()
        {
            if (stop.WaitOne(0)) return;
            stop.Set();
            worker.Join(3000);
            try { battery.Flush(DateTime.Now); }
            catch (IOException) { }
            bool on = controller.Mode == Mode.AlwaysOn;
            if (controller.Applied == null || (controller.Applied == on && controller.AppliedDpi == config.DefaultDpi && controller.AppliedHz == 0)) return;
            if (mouse.Apply(on, config.DefaultDpi, 0)) Log(Describe(on, config.DefaultDpi) + " (encerrando)");
        }

        string Describe(bool playing, int dpi)
        {
            int hz = mouse.CurrentHz;
            return (playing ? "competitivo LIGADO" : "competitivo DESLIGADO") + (hz == 0 ? "" : ", " + hz + " Hz") + (mouse.CurrentTurbo ? ", 20K FPS" : "") + (dpi == 0 ? "" : ", " + dpi + " DPI");
        }

        void Quit(bool restart)
        {
            StopAndSave();
            icon.Visible = false;
            if (restart)
                // waits for this instance to release the mutex
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & start \"\" \"" + Application.ExecutablePath + "\"") { CreateNoWindow = true, UseShellExecute = false });
            ExitThread();
        }

        void Log(string line)
        {
            try
            {
                if (File.Exists(logPath) && new FileInfo(logPath).Length > 256 * 1024) File.Delete(logPath);
                File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + line + Environment.NewLine, Encoding.UTF8);
            }
            catch (IOException) { }
        }

    }
}
