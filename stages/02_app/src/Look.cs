using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MouseNap
{
    /// Small drawings used on buttons and covers.
    public enum Sign { Bolt, Battery, Sliders, Mouse }

    /// Colours, fonts and drawing helpers shared by every window.
    public static class Look
    {
        public static readonly Color Back = Hex(0x0B0D10), Raised = Hex(0x22262D), Ink = Hex(0xF7F6F2), Soft = Hex(0xB4B7BD),
            Dark = Hex(0x111418), DarkSoft = Hex(0x4A4E55), // over the light buttons
            Max = Hex(0xFF9552), Eco = Hex(0x6FC6FF), MaxDark = Hex(0xB8500C), EcoDark = Hex(0x0C69A6),
            Warn = Hex(0xFFD166), Bad = Hex(0xFF6B6B), Tray = Hex(0xAE66E2), Idle = Hex(0x9AA0A8),
            Line = Color.FromArgb(46, Color.White), Hot = Color.FromArgb(28, Color.White);
        public static readonly Font Body = F("Segoe UI", 13), Small = F("Segoe UI", 12), Tiny = F("Segoe UI", 11),
            Strong = F("Segoe UI Semibold", 14), Label = F("Segoe UI Semibold", 13), Link = new Font("Segoe UI", 13, FontStyle.Underline, GraphicsUnit.Pixel),
            Huge = F("Bahnschrift SemiBold", 44), Big = F("Bahnschrift SemiBold", 32), Number = F("Bahnschrift SemiBold", 24),
            Pick = F("Bahnschrift SemiBold", 18), PickSmall = F("Bahnschrift SemiBold", 15),
            Glyphs = F("Segoe MDL2 Assets", 14);
        // characters of Segoe MDL2 Assets
        public const string Search = "\uE721", Add = "\uE710", Less = "\uE738", Previous = "\uE76B", Next = "\uE76C", Tick = "\uE73E", Alert = "\uE7BA";
        public const TextFormatFlags Plain = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        static Color Hex(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }

        static Font F(string name, int px)
        {
            Font f = new Font(name, px, GraphicsUnit.Pixel);
            if (f.Name == name) return f;
            f.Dispose(); // not on this Windows
            return new Font("Segoe UI", px, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        public static void Write(Graphics g, string t, Font f, Color c, int x, int y) { TextRenderer.DrawText(g, t, f, new Point(x, y), c, Plain); }
        public static void Write(Graphics g, string t, Font f, Color c, Rectangle r, TextFormatFlags flags) { TextRenderer.DrawText(g, t, f, r, c, Plain | flags); }
        static readonly Graphics ruler = Graphics.FromImage(new Bitmap(1, 1)); // measured as it is drawn
        public static int Wide(string t, Font f) { return TextRenderer.MeasureText(ruler, t, f, Size.Empty, Plain).Width; }

        public static void Fill(Graphics g, Rectangle r, int radius, Color c)
        {
            using (GraphicsPath p = Round(r, radius))
            using (Brush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Edge(Graphics g, Rectangle r, int radius, Color c, float width)
        {
            using (GraphicsPath p = Round(r, radius))
            using (Pen pen = new Pen(c, width)) g.DrawPath(pen, p);
        }

        public static void Dot(Graphics g, Color c, float x, float y, float size)
        {
            using (Brush b = new SolidBrush(c)) g.FillEllipse(b, x, y, size, size);
        }

        public static void Picture(Graphics g, Bitmap b, Rectangle r, int radius)
        {
            using (GraphicsPath p = Round(r, radius))
            using (TextureBrush t = new TextureBrush(b)) // smooth corners, unlike clipping
            {
                t.TranslateTransform(r.X, r.Y);
                g.FillPath(t, p);
            }
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Draw(Graphics g, Sign sign, int x, int y, int size, Color c)
        {
            GraphicsState before = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(x, y);
            g.ScaleTransform(size / 16f, size / 16f);
            using (Pen p = new Pen(c, 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (sign == Sign.Bolt)
                    g.DrawPolygon(p, new[] { new PointF(9, 1.5f), new PointF(3.5f, 9), new PointF(8, 9), new PointF(7, 14.5f), new PointF(12.5f, 7), new PointF(8, 7) });
                else if (sign == Sign.Battery)
                {
                    g.DrawRectangle(p, 1.5f, 4.5f, 11, 7);
                    g.DrawLine(p, 14.5f, 7, 14.5f, 9);
                    g.DrawLine(p, 4, 7, 4, 9);
                    g.DrawLine(p, 6.5f, 7, 6.5f, 9);
                }
                else if (sign == Sign.Mouse)
                {
                    using (GraphicsPath body = Round(new Rectangle(4, 1, 8, 14), 4)) g.DrawPath(p, body);
                    g.DrawLine(p, 8, 4, 8, 6);
                }
                else
                {
                    g.DrawLine(p, 2, 5, 7, 5); g.DrawLine(p, 11, 5, 14, 5); g.DrawEllipse(p, 7, 3, 4, 4);
                    g.DrawLine(p, 2, 11, 5, 11); g.DrawLine(p, 9, 11, 14, 11); g.DrawEllipse(p, 5, 9, 4, 4);
                }
            }
            g.Restore(before);
        }

        public static string Hours(double hours)
        {
            int min = (int)Math.Round(hours * 60);
            if (min < 60) return min + " min";
            return min >= 600 || min % 60 == 0 ? Math.Round(min / 60.0) + " h" : min / 60 + " h " + min % 60 + " min";
        }

        /// Dark title bar, in the window's own colour where Windows allows it.
        public static void DarkTitle(IntPtr handle)
        {
            int on = 1, colour = ColorTranslator.ToWin32(Back);
            DwmSetWindowAttribute(handle, 20, ref on, 4);
            DwmSetWindowAttribute(handle, 35, ref colour, 4);
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
    }
}
