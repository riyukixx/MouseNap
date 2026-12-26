using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MouseNap
{
    /// What the battery corner shows under the level, in the order of its tabs.
    public enum View { Charge, Earlier, Games }

    /// The battery corner of the window: level and time left, then the chart, the earlier charges or what each game spends.
    public class BatteryCard
    {
        public const int TabsTop = 103;
        const int Body = 150, RowTall = 64, Rows = 3;
        readonly Rectangle area;
        readonly int x, right;
        Rectangle plot;
        double maxHours;
        int hover = -1, first; // first row of the list on show
        View view;
        public Func<string, Size, Bitmap> CoverOf;

        public BatteryCard(Rectangle area)
        {
            this.area = area;
            x = area.X + 20;
            right = area.Right - 20;
        }

        public View View { set { view = value; first = 0; hover = -1; } }

        static Cycle Current(PanelState s) { return s.Charging || s.Cycles.Count == 0 ? null : s.Cycles[s.Cycles.Count - 1]; }

        public void Draw(Graphics g, PanelState s)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawLevel(g, s);
            using (Pen line = new Pen(Look.Line)) g.DrawLine(line, x, area.Y + TabsTop + 34, right, area.Y + TabsTop + 34);
            plot = Rectangle.Empty;
            string foot = view == View.Charge ? DrawChart(g, s) : view == View.Earlier ? DrawEarlier(g, s) : DrawGames(g, s);
            if (foot == "") return;
            int top = area.Bottom - (foot.Contains("\n") ? 51 : 34);
            using (Pen line = new Pen(Look.Line)) g.DrawLine(line, x, top, right, top);
            Look.Write(g, foot, Look.Small, Look.Soft, new Rectangle(x, top + 8, right - x, 40), TextFormatFlags.Default);
        }

        void DrawLevel(Graphics g, PanelState s)
        {
            Rectangle ring = new Rectangle(x + 5, area.Y + 23, 72, 72);
            using (Pen track = new Pen(Look.Line, 8)) g.DrawEllipse(track, ring);
            Color c = s.Off ? Look.Soft : s.Percent <= 10 ? Look.Bad : s.Percent <= 20 ? Look.Warn : Look.Ink;
            if (s.Percent > 0)
                using (Pen level = new Pen(c, 8) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(level, ring, -90, Math.Min(359.9f, 3.6f * s.Percent));
            Look.Write(g, s.Percent == 0 ? "–" : s.Percent + "%", s.Percent == 100 ? Look.Pick : Look.Number, Look.Ink, ring, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            string label = Say.It("Ainda dura jogando", "Time left in games"), value, note = "";
            if (s.Percent == 0) { label = Say.It("Sem leitura da bateria", "No battery reading"); value = Say.It("Mexa o mouse", "Move the mouse"); }
            else if (s.Charging) { label = Say.It("Bateria", "Battery"); value = Say.It("Carregando", "Charging"); note = Say.It("O tempo aparece depois da carga", "Time shows after charging"); }
            else
            {
                Pace pace = History.Pace(s.Cycles);
                double? game = pace.GameLeft(s.Percent), desk = pace.DeskLeft(s.Percent);
                if (s.Percent <= 20) label = s.Percent <= 10 ? Say.It("Carregue logo. Jogando, dura", "Charge soon. In games, lasts") : Say.It("Bateria baixa. Jogando, dura", "Battery low. In games, lasts");
                value = game == null ? Say.It("Medindo", "Measuring") : "~" + Look.Hours(game.Value);
                note = s.Off ? Say.It("Última leitura às ", "Last read at ") + s.ReadAt.ToString("HH:mm") : game == null && desk == null ? Say.It("Espera a carga cair 5%", "Waits for a 5% drop")
                    : Say.It("Fora do jogo: ", "Outside games: ") + (desk == null ? Say.It("medindo", "measuring") : "~" + Look.Hours(desk.Value));
            }
            Look.Write(g, label, Look.Body, Look.Soft, x + 98, area.Y + 25);
            Look.Write(g, value, Look.Number, Look.Ink, x + 97, area.Y + 44);
            Look.Write(g, note, Look.Body, Look.Soft, x + 98, area.Y + 75);
        }

        /// This one and the next two return the text for the foot of the card.
        string DrawChart(Graphics g, PanelState s)
        {
            int y = area.Y + Body;
            Cycle c = Current(s);
            if (c == null || c.Points.Count < 2 || c.Hours < 0.05)
            {
                Empty(g, s.Charging ? Say.It("O gráfico recomeça quando a carga terminar.", "The chart restarts after charging.") : Say.It("O gráfico aparece depois de alguns minutos de uso.", "The chart appears after a few minutes of use."));
                return Facts(c);
            }
            int legend = x;
            foreach (bool max in new[] { true, false })
            {
                string t = max ? Say.It("Máximo", "Maximum") : Say.It("Economia", "Saver");
                Look.Dot(g, max ? Look.Max : Look.Eco, legend, y + 4, 8);
                Look.Write(g, t, Look.Small, Look.Soft, legend + 13, y);
                legend += Look.Wide(t, Look.Small) + 30;
            }

            plot = new Rectangle(x + 34, y + 32, right - x - 34, 126);
            maxHours = c.Hours;
            using (Pen grid = new Pen(Look.Line))
                foreach (int p in new[] { 0, 50, 100 })
                {
                    g.DrawLine(grid, plot.Left, Y(p), plot.Right, Y(p));
                    Look.Write(g, p + "%", Look.Tiny, Look.Soft, new Rectangle(x - 6, (int)Y(p) - 8, 34, 16), TextFormatFlags.Right);
                }
            double step = Step(maxHours);
            for (double h = 0; h <= maxHours + step / 100; h += step)
            {
                string t = step < 1 ? Math.Round(h * 60) + " min" : h.ToString("0.#") + " h";
                int w = Look.Wide(t, Look.Tiny);
                Look.Write(g, t, Look.Tiny, Look.Soft, Math.Max(plot.Left, Math.Min(plot.Right - w, (int)X(h) - w / 2)), plot.Bottom + 4);
            }

            foreach (bool max in new[] { false, true })
                using (Pen pen = new Pen(max ? Look.Max : Look.Eco, 3) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    for (int i = 1; i < c.Points.Count; i++)
                    {
                        Cycle.Point a = c.Points[i - 1], b = c.Points[i];
                        if (b.Hours > a.Hours && b.Game > b.Desk == max) g.DrawLine(pen, X(a.Hours), Y(a.Percent), X(b.Hours), Y(b.Percent));
                    }

            if (hover < 0 || hover >= c.Points.Count) return Facts(c);
            Cycle.Point at = c.Points[hover];
            using (Pen cross = new Pen(Look.Soft)) g.DrawLine(cross, X(at.Hours), plot.Top, X(at.Hours), plot.Bottom);
            Look.Dot(g, Look.Ink, X(at.Hours) - 4.5f, Y(at.Percent) - 4.5f, 9);
            string tip = at.Percent + Say.It("% com ", "% after ") + Look.Hours(at.Hours) + Say.It(" de uso, ", " of use, ") + Say.Day(at.When) + at.When.ToString(" HH:mm");
            int wide = Look.Wide(tip, Look.Small) + 16;
            Rectangle box = new Rectangle(Math.Max(x, Math.Min(right - wide, (int)X(at.Hours) - wide / 2)), plot.Top - 29, wide, 22);
            Look.Fill(g, box, 6, Look.Ink);
            Look.Write(g, tip, Look.Small, Look.Dark, box, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return Facts(c);
        }

        static string Facts(Cycle c)
        {
            return c == null ? "" : (c.AfterCharge ? Say.It("Carregado em ", "Charged on ") : Say.It("Medindo desde ", "Measuring since ")) + Say.Day(c.Start) + Say.It(" às ", " at ") + c.Start.ToString("HH:mm") + Say.It(", com ", ", with ") + c.StartPercent
                + Say.It("%.\nUso: ", "%.\nUse: ") + Look.Hours(c.Hours) + ", " + Look.Hours(c.GameSeconds / 3600) + Say.It(" em jogo.", " in games.");
        }

        string DrawEarlier(Graphics g, PanelState s)
        {
            List<Cycle> all = History.Earlier(s.Cycles, s.Charging);
            if (all.Count == 0) Empty(g, Say.It("Esta carga entra aqui quando você carregar o mouse.", "This charge shows here once you recharge."));
            double longest = 0;
            foreach (Cycle c in all) if (c.Measurable) longest = Math.Max(longest, c.FullHours);
            foreach (int i in Shown(g, all.Count))
            {
                Cycle c = all[i];
                string from = Say.Day(c.Start), to = Say.Day(c.End);
                Row(g, i, x, from == to ? from : from + Say.It(" a ", " to ") + to, c.Measurable ? Say.It("cheia dura ", "full lasts ") : Say.It("pouco uso para medir", "too little use to tell"), c.Measurable ? "~" + Look.Hours(c.FullHours) : "", "",
                    c.Measurable ? c.FullHours / longest : 0,
                    c.StartPercent + Say.It("% a ", "% to ") + c.EndPercent + "%, " + Look.Hours(c.Hours) + Say.It(" de uso, ", " of use, ") + Look.Hours(c.GameSeconds / 3600) + Say.It(" em jogo", " in games"));
            }
            double? average = History.Average(all);
            return average == null ? "" : Say.It("Em média, uma carga cheia dura ~", "On average, a full charge lasts ~") + Look.Hours(average.Value) + Say.It(" de uso.", " of use.");
        }

        string DrawGames(Graphics g, PanelState s)
        {
            List<Spend> all = History.ByGame(s.Cycles);
            if (all.Count == 0) Empty(g, Say.It("Jogue um pouco para ver quanto cada jogo gasta.", "Play a little to see what each game uses."));
            double most = 10; // so that a single game does not fill its bar
            foreach (Spend p in all) most = Math.Max(most, p.PerHour);
            foreach (int i in Shown(g, all.Count))
            {
                Spend p = all[i];
                Size size = new Size(38, 54);
                Bitmap cover = CoverOf == null ? null : CoverOf(p.Game, size);
                if (cover != null) Look.Picture(g, cover, new Rectangle(new Point(x, Top(i) - 2), size), 5);
                bool known = p.PerHour > 0;
                string used = Look.Hours(p.Hours) + Say.It(" de uso, caiu ", " of use, dropped ") + p.Drop + "%";
                Row(g, i, x + 50, s.NameOf(p.Game), known ? "" : p.Text, known ? p.PerHour.ToString("0.#") + "%" : "", known ? Say.It(" por hora", " per hour") : "", p.PerHour / most,
                    p.Rate == "" ? used : p.Rate + ", " + used);
            }
            return all.Exists(delegate(Spend p) { return p.Unknown; }) ? Say.It("O gasto aparece após 1 h de jogo e 5% de queda.", "Shown after 1 h of play and a 5% drop.") : "";
        }

        void Empty(Graphics g, string t) { Look.Write(g, t, Look.Small, Look.Soft, x, area.Y + Body); }
        int Top(int row) { return area.Y + Body + (row - first) * RowTall; }

        /// The rows that fit, from the first one on show; with a mark of the position when there are more.
        IEnumerable<int> Shown(Graphics g, int count)
        {
            first = Math.Max(0, Math.Min(first, count - Rows));
            if (count > Rows)
            {
                int tall = Rows * RowTall - 14, bar = Math.Max(18, tall * Rows / count);
                Look.Fill(g, new Rectangle(right + 8, area.Y + Body + (tall - bar) * first / (count - Rows), 4, bar), 2, Color.FromArgb(90, Color.White));
            }
            List<int> rows = new List<int>();
            for (int i = first; i < count && i < first + Rows; i++) rows.Add(i);
            return rows;
        }

        /// Title and value (before + number + after), a bar from 0 to 1, and the details.
        void Row(Graphics g, int row, int left, string title, string before, string number, string after, double share, string details)
        {
            int y = Top(row), at = right - Look.Wide(before, Look.Small) - Look.Wide(number, Look.PickSmall) - Look.Wide(after, Look.Small);
            Look.Write(g, title, Look.Label, Look.Ink, new Rectangle(left, y, at - left - 8, 18), TextFormatFlags.EndEllipsis);
            Look.Write(g, before, Look.Small, Look.Soft, at, y + 1);
            at += Look.Wide(before, Look.Small);
            Look.Write(g, number, Look.PickSmall, Look.Ink, at, y - 1);
            Look.Write(g, after, Look.Small, Look.Soft, at + Look.Wide(number, Look.PickSmall), y + 1);
            Look.Fill(g, new Rectangle(left, y + 22, right - left, 4), 2, Look.Line);
            int wide = (int)((right - left) * share);
            if (wide >= 4) Look.Fill(g, new Rectangle(left, y + 22, wide, 4), 2, Look.Ink);
            Look.Write(g, details, Look.Small, Look.Soft, new Rectangle(left, y + 31, right - left, 17), TextFormatFlags.EndEllipsis);
        }

        /// Moves the list by rows. Returns true if it moved.
        public bool Roll(int rows, PanelState s)
        {
            int count = view == View.Earlier ? History.Earlier(s.Cycles, s.Charging).Count : view == View.Games ? History.ByGame(s.Cycles).Count : 0;
            int to = Math.Max(0, Math.Min(first + rows, count - Rows));
            if (to == first) return false;
            first = to;
            return true;
        }

        /// Returns true if the picture changed.
        public bool Move(Point mouse, PanelState s)
        {
            int found = -1;
            Cycle c = Current(s);
            if (c != null && !plot.IsEmpty && plot.Contains(mouse))
            {
                float best = float.MaxValue;
                for (int i = 0; i < c.Points.Count; i++)
                {
                    float d = Math.Abs(X(c.Points[i].Hours) - mouse.X);
                    if (d < best) { best = d; found = i; }
                }
            }
            if (found == hover) return false;
            hover = found;
            return true;
        }

        float X(double hours) { return plot.Left + (float)(plot.Width * hours / maxHours); }
        float Y(int percent) { return plot.Bottom - plot.Height * percent / 100f; }

        static double Step(double hours)
        {
            foreach (double s in new[] { 1 / 12.0, 0.25, 0.5, 1, 2, 4, 10, 20, 50 })
                if (hours / s <= 5) return s;
            return 100;
        }
    }
}
