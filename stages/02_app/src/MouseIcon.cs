using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace MouseNap
{
    /// The program's drawing: a Maya X seen from above. For the tray, the windows and the .ico file.
    /// The shape was traced by eye; no picture from LAMZU is used.
    /// Units of the drawing: x from -100 to 100 with 0 in the middle, y from 0 (front) to Tall (back).
    public static class MouseIcon
    {
        const float Tall = 392;
        static readonly Color Black = Color.FromArgb(0x12, 0x12, 0x16), Seam = Color.FromArgb(230, 8, 8, 12);
        // right half, front to back; the left one is its mirror
        static readonly float[] Body = { 0, 0, 7, 0, 14, 0, 18, 1.5f, 38, 8, 58, 14, 72, 21, 88, 29, 95, 40, 97, 60, 100, 100, 98, 150, 97, 190, 96, 235, 101, 262, 100, 296, 98, 350, 48, 392, 0, 392 },
            Keys = { 0, 0, 7, 0, 14, 0, 18, 1.5f, 38, 8, 58, 14, 72, 21, 84, 28, 89, 38, 90, 60, 92, 100, 92, 130, 90, 157, 62, 174, 32, 182, 0, 182 };

        /// The colour says the state; the back is always dark.
        public static Bitmap Draw(int size, Color color)
        {
            int big = size * (size >= 128 ? 3 : 8); // drawn large and reduced: cleaner than drawing in small
            float wide = size < 28 ? 1.28f : size < 40 ? 1.12f : 1.04f; // the real one is too thin for the tray
            using (Bitmap b = new Bitmap(big, big, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float scale = big * 0.95f / Tall;
                    g.TranslateTransform(big / 2f, big * 0.025f);
                    g.ScaleTransform(scale * wide, scale);
                    if (size < 40) Simple(g, color, Tall / 0.95f / size);
                    else Detailed(g, color);
                }
                Bitmap result = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(result))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(b, new Rectangle(0, 0, size, size));
                }
                return result;
            }
        }

        static void Detailed(Graphics g, Color c)
        {
            using (Brush b = new SolidBrush(Mix(Black, Color.White, 0.22f)))
            using (GraphicsPath forward = Box(-106, 122, 16, 54, 6))
            using (GraphicsPath back = Box(-105, 186, 16, 52, 6)) { g.FillPath(b, forward); g.FillPath(b, back); }

            using (GraphicsPath body = Outline(Body))
            {
                using (Brush b = Down(new[] { 0, 0.2f, 0.42f, 0.56f, 1 }, Mix(c, Color.White, 0.22f), c, Mix(c, Black, 0.62f), Mix(c, Black, 0.9f), Black)) g.FillPath(b, body);
                GraphicsState whole = g.Save();
                g.SetClip(body, CombineMode.Intersect);
                using (Brush light = new LinearGradientBrush(new RectangleF(-104, -5, 42, 400), Color.FromArgb(80, Color.White), Color.FromArgb(0, Color.White), 0f)) g.FillRectangle(light, -103, 0, 40, Tall);
                using (Brush light = new LinearGradientBrush(new RectangleF(62, -5, 42, 400), Color.FromArgb(0, Color.White), Color.FromArgb(55, Color.White), 0f)) g.FillRectangle(light, 63, 0, 40, Tall);
                g.Restore(whole);
            }

            using (Pen seam = new Pen(Seam, 4))
            using (GraphicsPath keys = Outline(Keys))
            {
                GraphicsState whole = g.Save();
                g.SetClip(new RectangleF(-120, 30, 240, 400), CombineMode.Intersect); // open at the front
                g.DrawPath(seam, keys);
                g.Restore(whole);
                g.DrawLine(seam, 0, 92, 0, 182);
                using (Brush shade = new SolidBrush(Color.FromArgb(70, Color.Black))) g.FillRectangle(shade, -16, 1, 32, 40);
                g.DrawLine(seam, -16, 3, -16, 96);
            }

            using (GraphicsPath wheel = Box(-17, 37, 34, 60, 9))
            using (Brush b = new LinearGradientBrush(new RectangleF(-18, 30, 36, 74), Color.FromArgb(0x3A, 0x3A, 0x42), Color.FromArgb(0x08, 0x08, 0x0B), 90f)) g.FillPath(b, wheel);
            using (Pen ridge = new Pen(Color.FromArgb(120, 150, 150, 160), 3) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                for (int y = 48; y <= 88; y += 10) g.DrawLine(ridge, -8, y, 8, y);

            // keeps the dark back visible on a dark taskbar
            using (GraphicsPath body = Outline(Body))
            using (Brush b = Down(new[] { 0, 0.4f, 1 }, Mix(c, Color.White, 0.5f), Mix(c, Color.White, 0.1f), Mix(c, Black, 0.45f)))
            using (Pen rim = new Pen(b, 2.6f)) g.DrawPath(rim, body);
        }

        /// For a few pixels: only the front, the wheel, the seams and the back. pixel: one of them, in units of the drawing.
        static void Simple(Graphics g, Color c, float pixel)
        {
            using (GraphicsPath body = Outline(Body))
            using (Brush b = Down(new[] { 0, 0.4f, 0.52f, 1 }, Mix(c, Color.White, 0.12f), c, Mix(c, Black, 0.5f), Mix(c, Black, 0.82f)))
            using (Pen rim = new Pen(c, pixel) { Alignment = PenAlignment.Inset })
            {
                g.FillPath(b, body);
                g.DrawPath(rim, body);
            }
            using (Pen seam = new Pen(Black, pixel * 0.8f))
            {
                g.DrawLine(seam, 0, 60, 0, 176);
                g.DrawBezier(seam, -84, 160, -40, 180, 40, 180, 84, 160);
            }
            using (GraphicsPath wheel = Box(-pixel, 34, pixel * 2, 74, pixel * 0.7f))
            using (Brush b = new SolidBrush(Black)) g.FillPath(b, wheel);
        }

        static GraphicsPath Outline(float[] half)
        {
            int n = half.Length / 2;
            PointF[] right = new PointF[n], left = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                right[i] = new PointF(half[2 * i], half[2 * i + 1]);
                left[n - 1 - i] = new PointF(-half[2 * i], half[2 * i + 1]);
            }
            GraphicsPath p = new GraphicsPath();
            p.AddBeziers(right);
            p.AddBeziers(left);
            p.CloseFigure();
            return p;
        }

        static GraphicsPath Box(float x, float y, float w, float h, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static Brush Down(float[] at, params Color[] colors)
        {
            LinearGradientBrush b = new LinearGradientBrush(new RectangleF(-130, -10, 260, Tall + 20), Color.Black, Color.Black, 90f);
            b.InterpolationColors = new ColorBlend { Colors = colors, Positions = at };
            return b;
        }

        static Color Mix(Color a, Color b, float k)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        }

        /// The drawing in the sizes Windows asks for in the tray, in a window and in the taskbar.
        public static Icon Make(Color color)
        {
            using (MemoryStream m = new MemoryStream())
            {
                Write(m, color, 16, 20, 24, 32, 40, 48, 64);
                m.Position = 0;
                return new Icon(m);
            }
        }

        public static void Save(string path, Color color)
        {
            using (FileStream f = File.Create(path)) Write(f, color, 16, 20, 24, 32, 40, 48, 64, 256);
        }

        static void Write(Stream to, Color color, params int[] sizes)
        {
            BinaryWriter w = new BinaryWriter(to);
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            List<byte[]> images = new List<byte[]>();
            int offset = 6 + 16 * sizes.Length;
            foreach (int size in sizes)
            {
                byte[] image;
                using (Bitmap b = Draw(size, color)) image = size < 256 ? Plain(b) : Png(b);
                images.Add(image);
                w.Write((byte)size); w.Write((byte)size); w.Write((short)0); // 256 is written as 0
                w.Write((short)1); w.Write((short)32); w.Write(image.Length); w.Write(offset);
                offset += image.Length;
            }
            foreach (byte[] image in images) w.Write(image);
            w.Flush();
        }

        static byte[] Png(Bitmap b)
        {
            using (MemoryStream m = new MemoryStream()) { b.Save(m, ImageFormat.Png); return m.ToArray(); }
        }

        /// The old format, without compression: .NET turns small PNG icons into noise.
        static byte[] Plain(Bitmap b)
        {
            int size = b.Width, mask = (size + 31) / 32 * 4 * size;
            using (MemoryStream m = new MemoryStream())
            {
                BinaryWriter w = new BinaryWriter(m);
                w.Write(40); w.Write(size); w.Write(size * 2); // twice the height: colours and mask
                w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(size * size * 4 + mask);
                w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                for (int y = size - 1; y >= 0; y--)
                    for (int x = 0; x < size; x++) w.Write(b.GetPixel(x, y).ToArgb());
                w.Write(new byte[mask]); // the transparency is in the colours
                return m.ToArray();
            }
        }
    }
}
