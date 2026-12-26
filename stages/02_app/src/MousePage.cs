using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace MouseNap
{
    /// The Say.It("Ajustes do mouse", "Mouse settings") page: what is kept in the mouse itself and holds in every game.
    public partial class MainWindow
    {
        const int Third = 224;
        static readonly int[] CommonDpi = { 400, 800, 1200, 1600, 2000, 2400, 3200 };

        class Setting
        {
            public Feature Feature;
            public string Title, Note;
            public int X, Y, Width;
            public PickRow Row;     // one of these two
            public Stepper Stepper;
        }

        readonly List<Setting> settings = new List<Setting>();
        readonly System.Windows.Forms.Timer send = new System.Windows.Forms.Timer();
        readonly Dictionary<Feature, int> features = new Dictionary<Feature, int>(); // as shown; empty until the mouse answers
        readonly Dictionary<Feature, int> waiting = new Dictionary<Feature, int>();  // chosen, not sent yet
        PickRow stages;
        bool mousePage, busy, refused;

        /// True while the window waits for the mouse.
        public bool Busy { get { return busy; } }

        void BuildMouse()
        {
            AddSetting(Feature.MotionSync, "Motion Sync", Say.It("Cursor em sincronia com o PC.", "Cursor in step with the PC."), 0, 0, Third);
            AddSetting(Feature.Ripple, "Ripple Control", Say.It("Tira o tremido em DPI alto.", "Smooths jitter at high DPI."), Third, 0, Third);
            AddSetting(Feature.AngleSnap, "Angle Snap", Say.It("Endireita a linha. Evite em tiro.", "Straightens lines. Avoid in shooters."), 2 * Third, 0, Third);
            AddSetting(Feature.Lod, Say.It("Altura de leitura (LOD)", "Lift-off distance (LOD)"), Say.It("Acima disso, ele para de ler.", "Above this, it stops reading."), 0, 1, Third);
            AddSetting(Feature.Sleep, Say.It("Tempo para dormir", "Time to sleep"), Say.It("Parado por esse tempo, ele dorme e poupa bateria.", "Idle this long, it sleeps and saves battery."), Third, 1, FieldsWide - Third);
            AddSetting(Feature.Debounce, "Debounce", Say.It("Evita clique duplo.", "Stops double clicks."), 0, 2, 168);
            AddSetting(Feature.AngleTune, "Angle Tune", Say.It("Gira o rumo do cursor.", "Rotates the cursor's path."), 168, 2, 168);
            stages = new PickRow(this, Say.It("Níveis de DPI", "DPI levels"), StageMenu);
            send.Tick += delegate { send.Stop(); Send(); };
        }

        void AddSetting(Feature f, string title, string text, int x, int row, int width)
        {
            Setting s = new Setting { Feature = f, Title = title, Note = text, X = Pad + x, Y = 148 + row * 109, Width = width };
            bool steps = f == Feature.Debounce || f == Feature.AngleTune;
            if (steps)
                s.Stepper = new Stepper(this, title, f.Values[0], f.Values[f.Values.Length - 1], f == Feature.Debounce ? "ms" : Say.It("graus", "degrees"),
                    new Rectangle(s.X, s.Y + 43, 144, 44), delegate(int v) { Choose(f, v, 600); }); // clicked several times in a row: one write
            else s.Row = new PickRow(this, title, delegate(int v) { Choose(f, v, 1); });
            settings.Add(s);
        }

        void HideMouse()
        {
            foreach (Setting s in settings) if (s.Row != null) s.Row.Hide(); else s.Stepper.Hide();
            stages.Hide();
        }

        void FillMouse()
        {
            foreach (General s in general) s.Row.Hide();
            hz.Hide();
            dpi.Hide();
            if (features.Count == 0) return;
            foreach (Setting s in settings)
            {
                int value = features[s.Feature];
                if (s.Stepper != null) { s.Stepper.Show(value); continue; }
                Feature f = s.Feature;
                bool yesNo = f.Values.Length == 2;
                int count = f.Values.Length, each = yesNo ? 80 : PickRow.Each(s.Width - 28, count);
                s.Row.Show(f.Values, value, new Rectangle(s.X, s.Y + 43, each, 44),
                    delegate(int v) { return yesNo ? (v == 0 ? Say.It("Não", "No") : Say.It("Sim", "Yes")) : f == Feature.Lod ? (v / 10.0).ToString("0.#") : (v < 60 ? v : v / 60).ToString(); },
                    delegate(int v) { return yesNo ? "" : f == Feature.Lod ? "mm" : v < 60 ? "s" : "min"; });
            }
            int[] levels = app.Stages;
            List<int> places = new List<int>();
            for (int i = 0; i < levels.Length || (i == levels.Length && i < Frame.MaxStages); i++) places.Add(i);
            int x = StagesX;
            stages.Show(places, -1, new Rectangle(x, settings[6].Y + 43, PickRow.Each(Pad + FieldsWide - x, places.Count), 44),
                delegate(int i) { return i == levels.Length ? "+" : levels[i].ToString(); }, delegate(int i) { return i == levels.Length ? Say.It("novo", "new") : "DPI"; });
        }

        static int StagesX { get { return Pad + 336; } }

        void DrawMouse(Graphics g)
        {
            Look.Write(g, Say.It("Ajustes do mouse", "Mouse settings"), Look.Big, Look.Ink, Pad - 1, 62);
            if (features.Count == 0)
            {
                Look.Write(g, refused ? Say.It("O mouse não respondeu. Mexa nele para ver os ajustes.", "The mouse did not answer. Move it to see the settings.") : Say.It("Lendo o mouse...", "Reading the mouse..."), Look.Body, Look.Soft, Pad, 106);
                return;
            }
            if (refused)
            {
                Look.Write(g, Look.Alert, Look.Glyphs, Look.Warn, Pad, 107);
                Look.Write(g, Say.It("O mouse não confirmou. Mexa nele e tente de novo.", "The mouse did not confirm. Move it and try again."), Look.Body, Look.Ink, Pad + 24, 106);
            }
            else if (note != "") DrawNote(g, Pad, 106);
            else Look.Write(g, Say.It("Ficam gravados no mouse e valem sempre, com ou sem jogo.", "Stored in the mouse and always in effect, in games or not."), Look.Body, Look.Soft, Pad, 106);
            foreach (Setting s in settings)
            {
                Heading(g, s.Title, s.Note, s.X, s.Y);
                if (s.Stepper != null) s.Stepper.Draw(g);
            }
            Heading(g, Say.It("Níveis de DPI", "DPI levels"), Say.It("Clique num nível para mudar.", "Click a level to change it."), StagesX, settings[6].Y);
        }

        void Choose(Feature f, int value, int delay)
        {
            features[f] = waiting[f] = value;
            note = "";
            send.Stop();
            send.Interval = delay;
            send.Start();
            Fill();
        }

        void Send()
        {
            if (busy || waiting.Count == 0) return; // Finish comes back here
            Dictionary<Feature, int> batch = new Dictionary<Feature, int>(waiting);
            waiting.Clear();
            Talk(delegate
            {
                bool ok = true;
                foreach (KeyValuePair<Feature, int> x in batch) ok &= app.SetFeature(x.Key, x.Value);
                return ok;
            });
        }

        /// Does the work away from the window's thread and then shows what the mouse really has. null = only read.
        void Talk(Func<bool> work)
        {
            busy = true;
            IntPtr force = Handle; // BeginInvoke needs it
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                string error = null;
                Dictionary<Feature, int> real = null;
                try
                {
                    ok = work == null || work();
                    real = app.ReadFeatures();
                }
                catch (Exception e) { error = e.Message; } // nothing may escape from this thread
                try { BeginInvoke((MethodInvoker)delegate { Finish(ok && real != null, work != null, real, error); }); }
                catch (InvalidOperationException) { } // closed meanwhile
            });
        }

        void Finish(bool ok, bool wrote, Dictionary<Feature, int> real, string error)
        {
            busy = false;
            if (IsDisposed) return;
            refused = !ok;
            if (real != null)
                foreach (KeyValuePair<Feature, int> x in real) if (!waiting.ContainsKey(x.Key)) features[x.Key] = x.Value;
            if (wrote && mousePage) note = Say.It("Salvo no mouse.", "Saved to the mouse.");
            if (wrote) ReloadGames(game == null ? null : game.Key); // a changed DPI level changes the games that used it
            Fill();
            if (error != null) MessageBox.Show(this, Say.It("Não consegui salvar: ", "Could not save: ") + error, "MouseNap", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (waiting.Count > 0 && !send.Enabled) Send();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            foreach (KeyValuePair<Feature, int> x in waiting) app.SetFeature(x.Key, x.Value); // closed right after a click
            waiting.Clear();
        }

        void StageMenu(int i)
        {
            if (busy) return;
            int[] was = app.Stages;
            bool add = i == was.Length;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(add ? Say.It("Novo nível de DPI:", "New DPI level:") : Say.It("Mudar ", "Change ") + was[i] + Say.It(" DPI para:", " DPI to:")).Enabled = false;
            foreach (int v in CommonDpi)
            {
                int value = v;
                if (Array.IndexOf(was, v) < 0) menu.Items.Add(v.ToString(), null, delegate { EditStage(was, i, value); });
            }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Say.It("Ou digite e aperte Enter:", "Or type it and press Enter:")).Enabled = false;
            ToolStripTextBox box = new ToolStripTextBox { AccessibleName = "DPI", BorderStyle = BorderStyle.FixedSingle };
            box.KeyDown += delegate(object o, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                int typed = Picks.Dpi(box.Text);
                if (typed == 0 || Array.IndexOf(was, typed) >= 0) { System.Media.SystemSounds.Beep.Play(); box.SelectAll(); return; }
                menu.Close();
                EditStage(was, i, typed);
            };
            menu.Items.Add(box);
            if (!add)
            {
                string user = UserOf(was[i]);
                menu.Items.Add(new ToolStripSeparator());
                ToolStripItem remove = menu.Items.Add(user != null ? Say.It("Não dá para apagar: em uso (", "Cannot delete: in use (") + user + ")" : was.Length < 2 ? Say.It("É o único nível", "It is the only level") : Say.It("Apagar este nível", "Delete this level"), null, delegate { EditStage(was, i, 0); });
                remove.Enabled = user == null && was.Length > 1;
            }
            int each = PickRow.Each(Pad + FieldsWide - StagesX, Math.Min(was.Length + 1, Frame.MaxStages));
            menu.Show(this, new Point(StagesX + PickRow.Total(each, i) + (i == 0 ? 0 : 6), settings[6].Y + 43), ToolStripDropDownDirection.AboveRight);
        }

        /// Who depends on this DPI, or null.
        string UserOf(int value)
        {
            if (app.Settings.DefaultDpi == value) return Say.It("padrão", "default");
            foreach (GameEntry g in games) if (g.Rule.Dpi == value) return g.Name;
            foreach (KeyValuePair<string, Rule> r in app.Settings.Rules) if (r.Value.Dpi == value) return r.Key;
            return null;
        }

        void EditStage(int[] was, int i, int value)
        {
            note = "";
            Talk(delegate { return app.EditStage(was, i, value); });
        }
    }
}