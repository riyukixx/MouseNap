using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MouseNap
{
    /// The row of covers. A null entry is the tile with the values that apply to everything; Mouse is the one with the mouse's own settings.
    public class Shelf : Control
    {
        public static readonly GameEntry Mouse = new GameEntry { Name = "mouse" };
        const int Pad = 32, Step = 100, Floor = 160;
        static readonly Size Normal = new Size(88, 130), Large = new Size(98, 144);
        readonly System.Windows.Forms.Timer glide = new System.Windows.Forms.Timer();
        readonly ToolTip tip = new ToolTip();
        List<GameEntry> items = new List<GameEntry>();
        int chosen = -1, hover = -1, offset, target;

        public event Action<GameEntry> Picked;

        public Shelf()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            BackColor = Look.Back;
            AccessibleRole = AccessibleRole.List;
            glide.Interval = 15;
            glide.Tick += delegate
            {
                int left = target - offset;
                offset += Math.Abs(left) < 4 ? left : left / 4;
                if (offset == target) glide.Stop();
                Invalidate();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { glide.Dispose(); tip.Dispose(); }
            base.Dispose(disposing);
        }

        /// index: the chosen one, or -1 when it is not in the list.
        public void Show(List<GameEntry> list, int index)
        {
            bool moved = index != chosen || list.Count != items.Count;
            items = list;
            chosen = index;
            hover = -1;
            AccessibleName = Say.It("Jogos", "Games") + (index < 0 ? "" : Say.It(". Escolhido: ", ". Selected: ") + NameOf(index));
            target = Clamp(target);
            offset = Clamp(offset);
            if (moved && index >= 0) Reveal(index);
            Invalidate();
        }

        static string Describe(GameEntry g)
        {
            return g.Name + (g.Rule.Economy ? Say.It(": economia", ": battery saver") : Say.It(": desempenho máximo", ": maximum performance")) + (g.Rule.Hz == 0 ? "" : ", " + g.Rule.Hz + " Hz") + (g.Rule.Dpi == 0 ? "" : ", " + g.Rule.Dpi + " DPI") + (g.Rule.Turbo && !g.Rule.Economy ? ", 20K FPS" : "");
        }
        string NameOf(int i) { return items[i] == null ? Say.It("Padrão para tudo", "Default for everything") : items[i] == Mouse ? Say.It("Ajustes do mouse", "Mouse settings") : Describe(items[i]); }

        int Clamp(int x) { return Math.Max(0, Math.Min(x, 2 * Pad + items.Count * Step - (Step - Large.Width) - Width)); }
        int X(int i) { return Pad + i * Step + (chosen >= 0 && i > chosen ? Large.Width - Normal.Width : 0) - offset; }

        Rectangle Place(int i)
        {
            Size s = i == chosen ? Large : Normal;
            return new Rectangle(X(i), Floor - s.Height, s.Width, s.Height);
        }

        public void Roll(int pixels)
        {
            target = Clamp(target + pixels);
            glide.Start();
        }

        void Reveal(int i)
        {
            int left = X(i) + offset - Pad, right = left + Large.Width + 2 * Pad - Width;
            int now = target > left ? left : target < right ? right : target;
            if (now == target) return;
            target = Clamp(now);
            if (Visible && IsHandleCreated) glide.Start();
            else offset = target;
        }

        int At(Point p)
        {
            for (int i = 0; i < items.Count; i++) if (Place(i).Contains(p)) return i;
            return -1;
        }

        void Pick(int i)
        {
            if (i < 0 || i >= items.Count || i == chosen || Picked == null) return;
            Picked(items[i]);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button == MouseButtons.Left) Pick(At(e.Location));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = At(e.Location);
            if (i == hover) return;
            hover = i;
            Cursor = i < 0 ? Cursors.Default : Cursors.Hand;
            tip.SetToolTip(this, i < 0 ? null : NameOf(i));
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Home || k == Keys.End || base.IsInputKey(k); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (items.Count == 0) return;
            if (e.KeyCode == Keys.Left) Pick(Math.Max(0, chosen - 1));
            else if (e.KeyCode == Keys.Right) Pick(chosen + 1);
            else if (e.KeyCode == Keys.Home) Pick(0);
            else if (e.KeyCode == Keys.End) Pick(items.Count - 1);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Look.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (items.Count == 0)
            {
                Look.Write(g, Say.It("Nenhum jogo com esse nome. Abra o jogo e use \"Adicionar outro jogo\".", "No game with that name. Open the game and use \"Add another game\"."), Look.Body, Look.Soft, Pad, Floor / 2);
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                Rectangle r = Place(i);
                if (r.Right < 0 || r.X > Width) continue;
                GameEntry game = items[i];
                if (game == null) DrawTile(g, r, Sign.Sliders, Say.It("Padrão\npara tudo", "Default for\neverything"));
                else if (game == Mouse) DrawTile(g, r, Sign.Mouse, Say.It("Ajustes\ndo mouse", "Mouse\nsettings"));
                else DrawGame(g, r, game);
                if (i == hover && i != chosen) Look.Fill(g, r, 9, Look.Hot);
                if (i == chosen)
                {
                    r.Inflate(2, 2);
                    Look.Edge(g, r, 11, Focused && ShowFocusCues ? Look.Eco : Look.Ink, 3);
                }
            }
        }

        static void DrawTile(Graphics g, Rectangle r, Sign sign, string text)
        {
            Look.Fill(g, r, 9, Look.Raised);
            Look.Draw(g, sign, r.X + 11, r.Y + 12, 22, Look.Ink);
            Look.Write(g, text, Look.Label, Look.Ink, new Rectangle(r.X + 11, r.Bottom - 48, r.Width - 14, 40), TextFormatFlags.Default);
        }

        static void DrawGame(Graphics g, Rectangle r, GameEntry game)
        {
            Look.Picture(g, Art.Cover(game.Key, game.Path, game.Name, r.Size), r, 9);
            Look.Fill(g, new Rectangle(r.X + 6, r.Bottom - 30, 24, 24), 7, Color.FromArgb(230, Look.Back));
            Look.Draw(g, game.Rule.Economy ? Sign.Battery : Sign.Bolt, r.X + 11, r.Bottom - 25, 14, game.Rule.Economy ? Look.Eco : Look.Max);
            if (!game.Open) return;
            Rectangle tag = new Rectangle(r.X + 6, r.Y + 6, Look.Wide(Say.It("aberto", "open"), Look.Tiny) + 12, 18);
            Look.Fill(g, tag, 6, Look.Ink);
            Look.Write(g, Say.It("aberto", "open"), Look.Tiny, Look.Dark, tag, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
