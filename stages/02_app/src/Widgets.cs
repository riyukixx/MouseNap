using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace MouseNap
{
    /// A window with a picture behind its buttons.
    public interface IScene
    {
        /// Paints the piece of the picture that the control covers. opacity: 0 to 1.
        void Behind(Graphics g, Control c, float opacity);
    }

    /// Base of the buttons: shows the picture behind it. On = chosen.
    public abstract class SceneButton : Button
    {
        bool on;
        protected bool Hot { get; private set; }

        protected SceneButton()
        {
            BackColor = Look.Back;
            Cursor = Cursors.Hand;
        }

        public bool On { get { return on; } set { if (on != value) { on = value; Describe(); Invalidate(); } } }

        /// What a screen reader says.
        protected virtual void Describe() { AccessibleName = Text + (on ? Say.It(" (escolhido)", " (selected)") : ""); }
        protected abstract void Draw(Graphics g);

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Describe(); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { Hot = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { Hot = false; base.OnMouseLeave(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            IScene scene = Parent as IScene;
            if (scene != null) scene.Behind(g, this, 1);
            else g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Draw(g);
            if (Focused && ShowFocusCues) Look.Edge(g, new Rectangle(1, 1, Width - 3, Height - 3), 8, On ? Look.Max : Look.Ink, 2);
            if (!Enabled && scene != null) scene.Behind(g, this, 0.6f);
        }

        protected void Box(Graphics g, int radius)
        {
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            Look.Fill(g, r, radius, On ? Look.Ink : Color.FromArgb(150, Look.Back));
            if (Hot && !On) Look.Fill(g, r, radius, Look.Hot);
            if (!On) Look.Edge(g, r, radius, Look.Line, 1.5f);
        }
    }

    /// Text in a box, with an optional glyph before it.
    public class SoftButton : SceneButton
    {
        public string Glyph;

        protected override void Draw(Graphics g)
        {
            Box(g, 9);
            Color ink = On ? Look.Dark : Look.Ink;
            const TextFormatFlags centre = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            if (Glyph == null) { Look.Write(g, Text, Look.Body, ink, ClientRectangle, centre); return; }
            if (Text == "") { Look.Write(g, Glyph, Look.Glyphs, ink, ClientRectangle, centre); return; }
            int x = (Width - 24 - Look.Wide(Text, Look.Body)) / 2;
            Look.Write(g, Glyph, Look.Glyphs, ink, new Rectangle(x, 0, 20, Height), TextFormatFlags.VerticalCenter);
            Look.Write(g, Text, Look.Body, ink, new Rectangle(x + 24, 0, Width, Height), TextFormatFlags.VerticalCenter);
        }
    }

    /// Underlined text, or a tab whose line shows which one is chosen.
    public class TextButton : SceneButton
    {
        public bool Tab;

        public void Fit(int x, int y) { SetBounds(x, y, Look.Wide(Text, Tab ? Look.Label : Look.Link) + 12, Tab ? 34 : 26); }

        protected override void Draw(Graphics g)
        {
            const TextFormatFlags centre = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            if (!Tab) { Look.Write(g, Text, Look.Link, Hot ? Look.Eco : Look.Ink, ClientRectangle, centre); return; }
            Look.Write(g, Text, On ? Look.Label : Look.Body, On || Hot ? Look.Ink : Look.Soft, ClientRectangle, centre);
            if (On) using (Brush b = new SolidBrush(Look.Ink)) g.FillRectangle(b, 6, Height - 3, Width - 12, 2);
        }
    }

    /// Half of the big switch: how the mouse behaves in a game.
    public class ModeButton : SceneButton
    {
        public string Detail;
        public Sign Sign;

        protected override void Describe() { AccessibleName = Text + ". " + Detail + (On ? Say.It(" (escolhido)", " (selected)") : ""); }

        protected override void Draw(Graphics g)
        {
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (On || Hot) Look.Fill(g, r, 10, On ? Look.Ink : Look.Hot);
            bool bolt = Sign == Sign.Bolt;
            Look.Draw(g, Sign, 18, (Height - 24) / 2, 24, On ? (bolt ? Look.MaxDark : Look.EcoDark) : bolt ? Look.Max : Look.Eco);
            Look.Write(g, Text, Look.Strong, On ? Look.Dark : Look.Ink, 56, Height / 2 - 19);
            Look.Write(g, Detail, Look.Small, On ? Look.DarkSoft : Look.Soft, 56, Height / 2 + 3);
        }
    }

    /// A number over its unit.
    public class PickButton : SceneButton
    {
        public int Value;
        public string Detail = "";

        public void Show(string title, string detail, bool on)
        {
            Detail = detail;
            Text = title;
            On = on;
            Describe();
            Invalidate();
        }

        protected override void Describe() { AccessibleName = Text + " " + Detail + (On ? Say.It(" (escolhido)", " (selected)") : ""); }

        protected override void Draw(Graphics g)
        {
            Box(g, 10);
            if (Detail == "") { Look.Write(g, Text, Look.Pick, On ? Look.Dark : Look.Ink, ClientRectangle, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return; }
            int top = (Height - 38) / 2;
            Look.Write(g, Text, Width < 70 ? Look.PickSmall : Look.Pick, On ? Look.Dark : Look.Ink, new Rectangle(0, top, Width, 23), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            Look.Write(g, Detail, Look.Tiny, On ? Look.DarkSoft : Look.Soft, new Rectangle(0, top + 22, Width, 16), TextFormatFlags.HorizontalCenter);
        }
    }

    /// Something to tick, with its explanation on the same line.
    public class TickButton : SceneButton
    {
        public string Detail;

        protected override void Describe() { AccessibleName = Text + ". " + Detail + (On ? Say.It(" (ligado)", " (on)") : Say.It(" (desligado)", " (off)")); }

        protected override void Draw(Graphics g)
        {
            Rectangle box = new Rectangle(2, (Height - 22) / 2, 21, 21);
            Look.Fill(g, box, 6, On ? Look.Ink : Color.FromArgb(150, Look.Back));
            if (Hot && !On) Look.Fill(g, box, 6, Look.Hot);
            if (!On) Look.Edge(g, box, 6, Look.Soft, 1.5f);
            else Look.Write(g, Look.Tick, Look.Glyphs, Look.Dark, box, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            Look.Write(g, Text, Look.Strong, Look.Ink, new Rectangle(34, 0, Width, Height), TextFormatFlags.VerticalCenter);
            Look.Write(g, Detail, Look.Small, Look.Soft, new Rectangle(34 + Look.Wide(Text, Look.Strong) + 10, 1, Width, Height), TextFormatFlags.VerticalCenter);
        }
    }

    /// Minus, the number and plus.
    public class Stepper
    {
        readonly SoftButton less, more;
        readonly int min, max;
        readonly Rectangle place;
        readonly string unit;
        int value;

        public Stepper(Control parent, string name, int min, int max, string unit, Rectangle place, Action<int> change)
        {
            this.min = min;
            this.max = max;
            this.unit = unit;
            this.place = place;
            less = new SoftButton { Glyph = Look.Less, AccessibleName = name + Say.It(": diminuir", ": decrease") };
            more = new SoftButton { Glyph = Look.Add, AccessibleName = name + Say.It(": aumentar", ": increase") };
            less.SetBounds(place.X, place.Y, 40, place.Height);
            more.SetBounds(place.Right - 40, place.Y, 40, place.Height);
            less.Click += delegate { change(value - 1); };
            more.Click += delegate { change(value + 1); };
            parent.Controls.Add(less);
            parent.Controls.Add(more);
            Hide();
        }

        public void Hide() { less.Visible = more.Visible = false; }

        public void Show(int now)
        {
            value = now;
            less.Visible = more.Visible = true;
            less.Enabled = now > min;
            more.Enabled = now < max;
        }

        public void Draw(Graphics g)
        {
            if (!less.Visible) return;
            const TextFormatFlags centre = TextFormatFlags.HorizontalCenter;
            Look.Write(g, value.ToString(), Look.Pick, Look.Ink, new Rectangle(place.X, place.Y + 3, place.Width, 23), centre);
            Look.Write(g, unit, Look.Tiny, Look.Soft, new Rectangle(place.X, place.Y + 25, place.Width, 16), centre);
        }
    }

    /// A line of numbers to choose from. Buttons are reused, never destroyed: one of them may be the one being clicked.
    public class PickRow
    {
        const int Gap = 6, Widest = 80;
        readonly List<PickButton> buttons = new List<PickButton>();
        readonly Control parent;
        readonly string name;
        readonly Action<int> click;

        public PickRow(Control parent, string name, Action<int> click)
        {
            this.parent = parent;
            this.name = name;
            this.click = click;
        }

        public bool Enabled { set { foreach (PickButton b in buttons) b.Enabled = value; } }
        public void Hide() { foreach (PickButton b in buttons) b.Visible = false; }

        /// Width of each button when count of them share the space.
        public static int Each(int space, int count) { return Math.Min(Widest, (space - Gap * (count - 1)) / count); }
        public static int Total(int each, int count) { return count * (each + Gap) - Gap; }

        public void Show(IList<int> values, int current, Rectangle first, Func<int, string> title, Func<int, string> detail)
        {
            for (int i = 0; i < Math.Max(values.Count, buttons.Count); i++)
            {
                if (i >= values.Count) { buttons[i].Visible = false; continue; }
                if (i == buttons.Count)
                {
                    PickButton made = new PickButton();
                    made.Click += delegate { click(made.Value); };
                    made.AccessibleDescription = name;
                    buttons.Add(made);
                    parent.Controls.Add(made);
                }
                PickButton b = buttons[i];
                b.Value = values[i];
                b.SetBounds(first.X + i * (first.Width + Gap), first.Y, first.Width, first.Height);
                b.Show(title(values[i]), detail(values[i]), values[i] == current);
                b.Visible = true;
            }
        }
    }

    /// Which numbers to offer, and what a click means.
    public static class Picks
    {
        /// The usual value and the current one are always there, even if they are not among the common ones.
        public static List<int> Options(IEnumerable<int> values, params int[] also)
        {
            SortedSet<int> all = new SortedSet<int>(values);
            all.UnionWith(also);
            return new List<int>(all);
        }

        /// What was typed, rounded to what the mouse takes; 0 if it makes no sense.
        public static int Dpi(string typed)
        {
            int n;
            if (!int.TryParse(typed.Trim(), out n) || n < Frame.MinDpi || n > Frame.MaxDpi) return 0;
            return (n + Frame.DpiStep / 2) / Frame.DpiStep * Frame.DpiStep;
        }

        /// A game that picks the usual value follows it from then on: 0 in the file.
        public static int ToSave(int picked, int usual) { return picked == usual ? 0 : picked; }
    }
}
