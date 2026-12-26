using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MouseNap
{
    /// What the mouse is doing. Built by the tray app, or from a file by mousenap-cli.
    public class PanelState
    {
        public List<Cycle> Cycles = new List<Cycle>();
        public int Percent;
        public bool Charging, Playing, Failing, Off, Turbo;
        public DateTime ReadAt;
        public string Game, GameKey, GamePath; // null when no game is open
        public int Hz, Dpi;
        public Mode Mode;
        public Func<string, string> NameOf = delegate(string key) { return key; };
    }

    /// What the window needs from the app.
    public interface IApp
    {
        Config Settings { get; }
        int[] Stages { get; } // DPI values saved in the mouse
        PanelState Now();
        List<GameEntry> Games();
        List<string> OpenPrograms();
        void SetMode(Mode mode);
        void Save(GameEntry game, Rule rule);
        void AddProgram(string exe);
        void Remove(GameEntry game);
        void Set(string section, string key, int value);
        void OpenFile();
        bool HasTurbo { get; } // the mouse knows 20K FPS
        // these talk to the mouse and may take a while: never call them from the window's own thread
        Dictionary<Feature, int> ReadFeatures(); // null = no answer
        bool SetFeature(Feature f, int value);
        bool EditStage(int[] was, int i, int dpi); // see LamzuMouse.EditStage
    }

    /// The only window: covers below, the chosen game on the left, the battery on the right. Every click is saved.
    public partial class MainWindow : Form, IScene
    {
        const int Wide = 1120, Tall = 690, Pad = 32, HeroTall = 466, FieldsWide = 671, Column = 350, HeaderTop = 466, FileTop = 411;
        static readonly Rectangle CardArea = new Rectangle(744, 64, 344, 394), Switch = new Rectangle(Pad, 158, FieldsWide, 87);
        static readonly int[] FirstWarnings = { 0, 10, 15, 20, 25 }, LastWarnings = { 0, 3, 5, 10 };

        /// One of the values that apply to everything.
        class General
        {
            public string Title, Note, Section, Key;
            public int X, Y;
            public int[] Values;
            public string Unit;
            public Func<Config, int> Value;
            public PickRow Row;
        }

        readonly IApp app;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly BatteryCard battery = new BatteryCard(CardArea);
        readonly Shelf shelf = new Shelf();
        readonly TextBox search = new TextBox();
        readonly TextButton[] modes = new TextButton[3], views = new TextButton[3];
        readonly ModeButton max, economy;
        readonly TextButton remove, backToAuto;
        readonly SoftButton file;
        readonly TickButton turbo;
        readonly PickRow hz, dpi;
        readonly List<General> general = new List<General>();
        Bitmap scene;
        PanelState now;
        List<GameEntry> games;
        GameEntry game; // null = the values that apply to everything
        string note = "", sceneOf, stagesShown;
        int dpiX;

        public MainWindow(IApp app)
        {
            this.app = app;
            Text = "MouseNap";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Wide, Tall);
            BackColor = Look.Back;
            DoubleBuffered = true;

            string[] names = { Say.It("Automático", "Automatic"), Say.It("Sempre ligado", "Always on"), Say.It("Sempre desligado", "Always off") };
            int x = Wide - Pad + 6;
            for (int i = 2; i >= 0; i--)
            {
                Mode m = (Mode)i;
                modes[i] = new TextButton { Text = names[i], Tab = true };
                modes[i].Fit(0, 8);
                x -= modes[i].Width;
                modes[i].Left = x;
                x -= 10;
                modes[i].Click += delegate { app.SetMode(m); Reload(); };
            }
            for (int i = 0; i < 3; i++) Controls.Add(modes[i]); // in reading order, for the Tab key
            AddViews();

            max = new ModeButton { Detail = Say.It("Para tiro e competitivos", "For shooters and competitive"), Sign = Sign.Bolt, Text = Say.It("Desempenho máximo", "Maximum performance") };
            max.SetBounds(Switch.X + 4, Switch.Y + 4, (Switch.Width - 8) / 2, Switch.Height - 8);
            max.Click += delegate { Save(delegate(Rule r) { r.Economy = false; }); };
            economy = new ModeButton { Detail = Say.It("Para história e estratégia", "For story and strategy"), Sign = Sign.Battery, Text = Say.It("Economia de bateria", "Battery saver") };
            economy.SetBounds(max.Right, max.Top, max.Width, max.Height);
            economy.Click += delegate { Save(delegate(Rule r) { r.Economy = true; }); };
            remove = new TextButton { Text = Say.It("Remover da lista", "Remove from list") };
            remove.Fit(Pad + 220, 114);
            remove.Click += delegate { Do(delegate { app.Remove(game); }, null); };
            backToAuto = new TextButton { Text = Say.It("Voltar ao automático", "Back to automatic") };
            backToAuto.Fit(0, 427);
            backToAuto.Click += delegate { app.SetMode(Mode.Auto); Reload(); };
            Controls.AddRange(new Control[] { remove, max, economy });
            hz = new PickRow(this, Say.It("Velocidade de resposta", "Response speed"), delegate(int v) { Save(delegate(Rule r) { r.Hz = Picks.ToSave(v, UsualHz); }); });
            dpi = new PickRow(this, Say.It("Velocidade da mira", "Aim speed"), delegate(int v) { Save(delegate(Rule r) { r.Dpi = Picks.ToSave(v, app.Settings.DefaultDpi); }); });
            turbo = new TickButton { Text = "20K FPS", Detail = Say.It("Sensor no limite. Segundo a LAMZU, gasta ainda mais bateria.", "Sensor at its limit. LAMZU says it uses even more battery.") };
            turbo.SetBounds(Pad, 383, 560, 34);
            turbo.Click += delegate { Save(delegate(Rule r) { r.Turbo = !r.Turbo; }); };
            Controls.Add(turbo);

            int idle = app.Settings.IdleHz; // changed only in the file: more than this makes no sense while saving battery
            AddGeneral(0, 0, Say.It("Velocidade de resposta", "Response speed"), idle == 0 ? Say.It("Só no desempenho máximo.", "Maximum performance only.") : Say.It("Só no desempenho máximo. Na economia, ", "Maximum performance only. On saver, ") + idle + " Hz.", "polling", "em_jogo", Frame.Fast, "Hz", delegate(Config c) { return c.GameHz; });
            AddGeneral(1, 0, Say.It("Velocidade da mira", "Aim speed"), Say.It("Número menor, mira mais lenta.", "Lower number, slower aim."), "dpi", "padrao", null, "DPI", delegate(Config c) { return c.DefaultDpi; });
            AddGeneral(0, 1, Say.It("Primeiro aviso de bateria", "First battery warning"), Say.It("Hora de carregar.", "Time to charge."), "aviso", "primeiro", FirstWarnings, "%", delegate(Config c) { return c.WarnFirst; });
            AddGeneral(1, 1, Say.It("Último aviso de bateria", "Last battery warning"), Say.It("Bateria quase no fim.", "Battery almost empty."), "aviso", "ultimo", LastWarnings, "%", delegate(Config c) { return c.WarnLast; });
            AddGeneral(1, 2, "Idioma (Language)", Say.It("Vale para a janela e os avisos.", "For the window and the warnings."), "idioma", "janela", new[] { Say.Portuguese, Say.EnglishOnly }, "", delegate { return Say.English ? Say.EnglishOnly : Say.Portuguese; });
            file = new SoftButton { Text = Say.It("Abrir arquivo avançado", "Open advanced file") };
            file.SetBounds(Pad, FileTop, 180, 40);
            file.Click += delegate { app.OpenFile(); };
            Controls.AddRange(new Control[] { file, backToAuto });

            BuildMouse();

            search.SetBounds(146, HeaderTop + 7, 180, 20);
            search.Font = Look.Body;
            search.BorderStyle = BorderStyle.None;
            search.BackColor = Look.Back;
            search.ForeColor = Look.Ink;
            search.AccessibleName = Say.It("Procurar jogo", "Search games");
            search.TextChanged += delegate { FillShelf(); };
            search.GotFocus += delegate { Invalidate(); }; // its line lights up
            search.LostFocus += delegate { Invalidate(); };
            Controls.Add(search);
            SoftButton add = new SoftButton { Text = Say.It("Adicionar outro jogo", "Add another game"), Glyph = Look.Add };
            add.SetBounds(Wide - Pad - 34 - 8 - 34 - 8 - 176, HeaderTop, 176, 34);
            add.Click += delegate { ShowAddMenu(add); };
            Controls.Add(add);
            AddArrow(Look.Previous, Say.It("Jogos anteriores", "Previous games"), Wide - Pad - 34 - 8 - 34, -700);
            AddArrow(Look.Next, Say.It("Próximos jogos", "Next games"), Wide - Pad - 34, 700);
            shelf.SetBounds(0, 504, Wide, 172);
            shelf.Picked += Pick;
            Controls.Add(shelf);

            now = app.Now();
            games = app.Games();
            game = First();
            Fill();
            timer.Interval = 3000;
            timer.Tick += delegate { Reload(); };
            timer.Start();
        }

        void AddGeneral(int column, int row, string title, string text, string section, string key, int[] values, string unit, Func<Config, int> value)
        {
            General s = new General { Title = title, Note = text, Section = section, Key = key, Values = values, Unit = unit, Value = value, X = Pad + column * Column, Y = 148 + row * 109 };
            s.Row = new PickRow(this, title, delegate(int v) { Do(delegate { app.Set(s.Section, s.Key, v); }, null); });
            general.Add(s);
        }

        /// The tabs of the battery corner, spread over its width.
        void AddViews()
        {
            string[] names = { Say.It("Esta carga", "This charge"), Say.It("Cargas anteriores", "Past charges"), Say.It("Gasto em jogos", "Use in games") };
            int free = CardArea.Width - 40 + 12;
            for (int i = 0; i < 3; i++)
            {
                View v = (View)i;
                views[i] = new TextButton { Text = names[i], Tab = true, On = i == 0 };
                views[i].Fit(0, CardArea.Y + BatteryCard.TabsTop);
                free -= views[i].Width;
                views[i].Click += delegate { Show(v); };
                Controls.Add(views[i]);
            }
            views[0].Left = CardArea.X + 20 - 6;
            views[1].Left = views[0].Right + free / 2;
            views[2].Left = CardArea.Right - 20 + 6 - views[2].Width;
            battery.CoverOf = delegate(string key, Size size)
            {
                GameEntry g = Find(key);
                return Art.Cover(g == null ? key : g.Key, g == null ? null : g.Path, now.NameOf(key), size);
            };
        }

        public void Show(View v)
        {
            battery.View = v;
            for (int i = 0; i < 3; i++) views[i].On = (int)v == i;
            Invalidate(CardArea);
        }

        void AddArrow(string glyph, string name, int x, int pixels)
        {
            SoftButton b = new SoftButton { Glyph = glyph, AccessibleName = name };
            b.SetBounds(x, HeaderTop, 34, 34);
            b.Click += delegate { shelf.Roll(pixels); };
            Controls.Add(b);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); send.Dispose(); if (scene != null) scene.Dispose(); }
            base.Dispose(disposing);
        }

        int UsualHz { get { return game.Rule.Economy ? app.Settings.IdleHz : app.Settings.GameHz; } }

        /// The open game; or the one played most; or the general values.
        GameEntry First()
        {
            foreach (GameEntry g in games) if (g.Open) return g;
            foreach (Spend s in History.ByGame(now.Cycles)) { GameEntry g = Find(s.Game); if (g != null) return g; }
            return null;
        }

        GameEntry Find(string key)
        {
            return key == null ? null : games.Find(delegate(GameEntry g) { return g.Key.Equals(key, StringComparison.OrdinalIgnoreCase) || g.Exes.Contains(key); });
        }

        /// Shows a game by name or key, or "mouse"; anything else shows the general values.
        public void Open(string name)
        {
            if (name == "mouse") { Pick(Shelf.Mouse); return; }
            Pick(games.Find(delegate(GameEntry g) { return g.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase); }) ?? Find(name));
        }

        void Pick(GameEntry g)
        {
            mousePage = g == Shelf.Mouse;
            game = mousePage ? null : g;
            note = "";
            if (mousePage && !busy) Talk(null);
            Fill();
        }

        /// Runs every 3 seconds: the state changes on its own.
        void Reload()
        {
            string was = now.GameKey;
            Mode mode = now.Mode;
            now = app.Now();
            if (now.GameKey != was) ReloadGames(game == null ? null : game.Key);
            if (now.GameKey != was || now.Mode != mode || stagesShown != string.Join(",", app.Stages)) Fill();
            else Invalidate(); // the texts; the buttons did not change
            if (mousePage && features.Count == 0 && !busy) Talk(null); // it was asleep: try again
        }

        void ReloadGames(string key)
        {
            games = app.Games();
            game = Find(key);
        }

        /// Puts everything on the window in agreement with the choice.
        void Fill()
        {
            stagesShown = string.Join(",", app.Stages);
            for (int i = 0; i < 3; i++) modes[i].On = (int)now.Mode == i;
            BuildScene();
            bool one = game != null, free = now.Mode == Mode.Auto;
            max.Visible = economy.Visible = one;
            file.Visible = !one && !mousePage;
            turbo.Visible = one && !game.Rule.Economy && app.HasTurbo;
            remove.Visible = one && !game.Known;
            backToAuto.Visible = one && !free;
            if (!mousePage || features.Count == 0) HideMouse(); // hiding what stays would make it blink
            if (one) FillGame(free);
            else if (mousePage) FillMouse();
            else FillGeneral();
            FillShelf();
            Invalidate(true);
        }

        void FillGame(bool free)
        {
            foreach (General s in general) s.Row.Hide();
            Config c = app.Settings;
            max.On = !game.Rule.Economy;
            economy.On = game.Rule.Economy;
            max.Enabled = economy.Enabled = turbo.Enabled = free;
            turbo.On = game.Rule.Turbo;
            int usual = UsualHz, usualDpi = c.DefaultDpi, hzNow = game.Rule.Hz == 0 ? usual : game.Rule.Hz, dpiNow = game.Rule.Dpi == 0 ? usualDpi : game.Rule.Dpi;
            List<int> rates = Picks.Options(Frame.Fast, usual, hzNow), levels = HasDpi ? Picks.Options(app.Stages, usualDpi, dpiNow) : new List<int>();
            int each = PickRow.Each(FieldsWide - 42, rates.Count + levels.Count);
            dpiX = Pad + PickRow.Total(each, rates.Count) + 42;
            hz.Show(rates, hzNow, new Rectangle(Pad, 320, each, 52), Title, delegate(int v) { return Detail(v, usual, "Hz"); });
            dpi.Show(levels, dpiNow, new Rectangle(dpiX, 320, each, 52), Title, delegate(int v) { return Detail(v, usualDpi, "DPI"); });
            hz.Enabled = free;
        }

        /// False on a new installation, until the mouse answers for the first time.
        bool HasDpi { get { return app.Stages.Length > 0 || app.Settings.DefaultDpi != 0; } }

        static string Title(int v) { return v == 0 ? "Normal" : v.ToString(); }
        static string Detail(int v, int usual, string unit) { return v == 0 ? Say.It("não mexer", "don't change") : v == usual ? Say.It("padrão", "default") : unit; }

        void FillGeneral()
        {
            hz.Hide();
            dpi.Hide();
            foreach (General s in general)
            {
                General one = s;
                if (s.Values == null && !HasDpi) { s.Row.Hide(); continue; }
                int value = s.Value(app.Settings);
                List<int> all = Picks.Options(s.Values ?? app.Stages, value);
                bool language = s.Section == "idioma";
                s.Row.Show(all, value, new Rectangle(s.X, s.Y + 43, language ? 120 : PickRow.Each(Column - 28, all.Count), 44),
                    delegate(int v) { return language ? (v == Say.Portuguese ? "Português" : "English") : v == 0 ? Say.It("Não", "No") : v.ToString(); }, delegate(int v) { return v != 0 ? one.Unit : one.Section == "aviso" ? Say.It("avisar", "warning") : Say.It("mexer", "change"); });
            }
        }

        void FillShelf()
        {
            string text = search.Text.Trim();
            List<GameEntry> list = games.FindAll(delegate(GameEntry g) { return g.Name.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0; });
            if (text == "") list.InsertRange(0, new[] { null, Shelf.Mouse });
            shelf.Show(list, list.IndexOf(mousePage ? Shelf.Mouse : game));
        }

        void Save(Action<Rule> change)
        {
            Rule r = game.Rule.Copy();
            change(r);
            Do(delegate { app.Save(game, r); }, game.Key);
        }

        void Do(Action change, string key)
        {
            try { change(); }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is FormatException)) throw;
                MessageBox.Show(this, Say.It("Não consegui salvar: ", "Could not save: ") + e.Message, "MouseNap", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ReloadGames(key);
            note = game == null ? Say.It("Salvo. Já está valendo.", "Saved. Already in effect.") : game.Open ? Say.It("Salvo. O mouse muda em alguns segundos.", "Saved. The mouse changes in a few seconds.") : Say.It("Salvo. Vale quando você abrir o jogo.", "Saved. Takes effect when you open the game.");
            Fill();
        }

        void ShowAddMenu(Control at)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripItem title = menu.Items.Add(Say.It("Abra o jogo e escolha aqui:", "Open the game and pick it here:"));
            title.Enabled = false;
            foreach (string p in app.OpenPrograms())
            {
                string exe = Library.Exe(p);
                menu.Items.Add(exe.Substring(0, exe.Length - 4), null, delegate { AddProgram(exe); });
            }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Say.It("Procurar no computador...", "Browse this computer..."), null, delegate
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Title = Say.It("Escolha o programa do jogo", "Choose the game's program");
                    d.Filter = Say.It("Programas|*.exe", "Programs|*.exe");
                    if (d.ShowDialog(this) == DialogResult.OK) AddProgram(Library.Exe(d.FileName));
                }
            });
            menu.Show(at, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        }

        void AddProgram(string exe)
        {
            search.Text = "";
            Do(delegate { app.AddProgram(exe); }, exe);
        }

        /// Everything that stays still behind the buttons: the game's picture, the shades and the boxes.
        void BuildScene()
        {
            string id = game == null ? "" : game.Key;
            if (id == sceneOf) return;
            sceneOf = id;
            Bitmap b = new Bitmap(Wide, Tall);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Look.Back);
                Rectangle hero = new Rectangle(0, 0, Wide, HeroTall);
                using (Bitmap picture = game == null ? null : Art.Hero(game.Key, hero.Size))
                {
                    if (picture != null) g.DrawImage(picture, hero);
                    else Shade(g, hero, 0f, new[] { Color.FromArgb(0x1A, 0x1D, 0x22), Color.FromArgb(0x1A, 0x1D, 0x22), Color.FromArgb(0x66, 0x73, 0x8A) }, new[] { 0f, 0.35f, 1f });
                }
                Shade(g, hero, 0f, new[] { Dim(242), Dim(217), Dim(89), Dim(64) }, new[] { 0f, 0.45f, 0.75f, 1f }); // keeps the text readable over any picture
                Shade(g, hero, 90f, new[] { Dim(176), Dim(0), Dim(0), Dim(255), Dim(255) }, new[] { 0f, 0.22f, 0.52f, 0.97f, 1f });
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Look.Fill(g, CardArea, 16, Color.FromArgb(224, Look.Back));
                if (game != null)
                {
                    Look.Fill(g, Switch, 14, Dim(150));
                    Look.Edge(g, Switch, 14, Look.Line, 1.5f);
                }
            }
            if (scene != null) scene.Dispose();
            scene = b;
        }

        static Color Dim(int alpha) { return Color.FromArgb(alpha, Look.Back); }

        static void Shade(Graphics g, Rectangle r, float angle, Color[] colors, float[] at)
        {
            Rectangle wider = Rectangle.Inflate(r, 1, 1); // the brush repeats at its edge
            using (LinearGradientBrush b = new LinearGradientBrush(wider, Color.Black, Color.Black, angle))
            {
                b.InterpolationColors = new ColorBlend { Colors = colors, Positions = at };
                g.FillRectangle(b, r);
            }
        }

        public void Behind(Graphics g, Control c, float opacity)
        {
            using (ImageAttributes a = new ImageAttributes())
            {
                a.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
                g.DrawImage(scene, new Rectangle(0, 0, c.Width, c.Height), c.Left, c.Top, c.Width, c.Height, GraphicsUnit.Pixel, a);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(scene, 0, 0);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawNow(g);
            battery.Draw(g, now);
            if (game != null) DrawGame(g);
            else if (mousePage) DrawMouse(g);
            else DrawGeneral(g);
            Look.Write(g, Say.It("Seus jogos", "Your games"), Look.Strong, Look.Ink, Pad, HeaderTop + 7);
            Look.Write(g, Look.Search, Look.Glyphs, Look.Soft, 122, HeaderTop + 10);
            using (Pen line = new Pen(search.Focused ? Look.Ink : Look.Line, 1.5f)) g.DrawLine(line, 120, HeaderTop + 32, 330, HeaderTop + 32);
        }

        void DrawNow(Graphics g)
        {
            bool silent = now.Failing || now.Off;
            string state = silent ? Say.It("Mouse desligado ou dormindo", "Mouse off or asleep") : now.Playing ? Say.It("Desempenho máximo", "Maximum performance") : Say.It("Economizando bateria", "Saving battery");
            List<string> more = new List<string>();
            if (!silent && now.Hz != 0) more.Add(now.Hz + " Hz");
            if (!silent && now.Turbo) more.Add("20K FPS");
            if (!silent && now.Dpi != 0) more.Add(now.Dpi + " DPI");
            more.Add(now.Game == null ? Say.It("nenhum jogo aberto", "no game open") : now.Game + Say.It(" aberto", " open"));
            Look.Dot(g, silent ? Look.Warn : now.Playing ? Look.Max : Look.Eco, Pad, 21, 9);
            Look.Write(g, state, Look.Label, Look.Ink, Pad + 19, 16);
            int x = Pad + 19 + Look.Wide(state, Look.Label) + 10;
            Look.Write(g, string.Join(", ", more), Look.Body, Look.Soft, new Rectangle(x, 16, modes[0].Left - x - 16, 20), TextFormatFlags.EndEllipsis);
        }

        static void Heading(Graphics g, string title, string text, int x, int y)
        {
            Look.Write(g, title, Look.Strong, Look.Ink, x, y);
            Look.Write(g, text, Look.Small, Look.Soft, x, y + 20);
        }

        void DrawGame(Graphics g)
        {
            Font f = Look.Wide(game.Name, Look.Huge) > FieldsWide ? Look.Big : Look.Huge;
            Look.Write(g, game.Name, f, Look.Ink, new Rectangle(Pad - 1, 56, FieldsWide, 56), TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            Look.Write(g, Say.It("Como o mouse deve ficar neste jogo", "How the mouse should be in this game"), Look.Body, Look.Soft, Pad, 118);
            Heading(g, Say.It("Velocidade de resposta", "Response speed"), Say.It("Mais Hz gasta mais bateria. No cabo, até 1000.", "More Hz uses more battery. On cable, up to 1000."), Pad, 273);
            Heading(g, Say.It("Velocidade da mira", "Aim speed"), HasDpi ? Say.It("Menor, mais lenta.", "Lower is slower.") : Say.It("Mexa o mouse para ver as opções.", "Move the mouse to see the options."), dpiX, 273);

            const int y = 432;
            if (now.Mode != Mode.Auto)
            {
                string t = "\"" + (now.Mode == Mode.AlwaysOn ? Say.It("Sempre ligado", "Always on") : Say.It("Sempre desligado", "Always off")) + Say.It("\" vence as escolhas de desempenho, Hz e 20K.", "\" overrides the performance, Hz and 20K choices.");
                Look.Write(g, Look.Alert, Look.Glyphs, Look.Warn, Pad, y + 1);
                Look.Write(g, t, Look.Body, Look.Ink, Pad + 24, y);
                backToAuto.Left = Pad + 24 + Look.Wide(t, Look.Body) + 4;
            }
            else if (note != "") DrawNote(g, Pad, y);
            else Look.Write(g, Spent() ?? Say.It("Ao fechar o jogo, o mouse volta sozinho ao padrão.", "When you close the game, the mouse goes back to the default."), Look.Body, Look.Soft, new Rectangle(Pad, y, FieldsWide, 20), TextFormatFlags.EndEllipsis);
        }

        void DrawNote(Graphics g, int x, int y)
        {
            Look.Write(g, Look.Tick, Look.Glyphs, Look.Ink, x, y + 1);
            Look.Write(g, note, Look.Body, Look.Ink, x + 24, y);
        }

        /// "Gasto medido neste jogo: 7% por hora em 2000 Hz; 9% por hora em 4000 Hz", or null.
        string Spent()
        {
            List<string> parts = new List<string>();
            foreach (Spend x in History.ByGame(now.Cycles))
                if (!x.Unknown && (x.Game.Equals(game.Key, StringComparison.OrdinalIgnoreCase) || game.Exes.Contains(x.Game)))
                    parts.Add(x.Text + (x.Rate == "" ? "" : Say.It(" em ", " at ") + x.Rate));
            return parts.Count == 0 ? null : Say.It("Gasto medido neste jogo: ", "Measured in this game: ") + string.Join("; ", parts) + ".";
        }

        void DrawGeneral(Graphics g)
        {
            Look.Write(g, Say.It("Padrão para tudo", "Default for everything"), Look.Big, Look.Ink, Pad - 1, 62);
            if (note != "") DrawNote(g, Pad, 106);
            else Look.Write(g, Say.It("Vale fora dos jogos e em todo jogo sem escolha própria.", "Applies outside games and to every game without its own choice."), Look.Body, Look.Soft, Pad, 106);
            foreach (General s in general) Heading(g, s.Title, s.Values == null && !HasDpi ? Say.It("Mexa o mouse para ver as opções.", "Move the mouse to see the options.") : s.Note, s.X, s.Y);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (battery.Move(e.Location, now)) Invalidate(CardArea);
        }

        /// The wheel rolls the list under the pointer, or else the covers.
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!CardArea.Contains(e.Location)) shelf.Roll(-e.Delta * 2);
            else if (battery.Roll(e.Delta < 0 ? 1 : -1, now)) Invalidate(CardArea);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Look.DarkTitle(Handle);
            SendMessage(search.Handle, 0x1501, new IntPtr(1), Say.It("Procurar jogo", "Search games")); // placeholder
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
        static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, string l);
    }
}
