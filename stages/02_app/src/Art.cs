using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MouseNap
{
    /// Pictures of the games, from files already on this PC: Steam's cache and the icon inside the executable.
    /// Nothing is downloaded. Used only by the windows' thread.
    public static class Art
    {
        const int MaxCached = 200;
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        static Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static DateTime idsRead = DateTime.MinValue;

        /// The portrait cover; or the icon, or the initial, on a tile.
        public static Bitmap Cover(string key, string path, string name, Size size)
        {
            return Cached("cover", key, size, delegate
            {
                using (Image i = Steam(key, "library_600x900.jpg", "library_capsule.jpg", "library_hero.jpg", "header.jpg"))
                    if (i != null) return Fill(i, size);
                Bitmap b = new Bitmap(size.Width, size.Height);
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.Clear(Look.Raised);
                    int side = Math.Min(size.Width, size.Height) - 6;
                    if (!DrawIcon(g, path, new Rectangle((size.Width - side) / 2, (size.Height - side) / 2, side, side)))
                        using (Brush ink = new SolidBrush(Look.Soft))
                        using (StringFormat center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString(name.Substring(0, 1).ToUpper(), Look.Big, ink, new RectangleF(0, 0, size.Width, size.Height), center);
                }
                return b;
            });
        }

        /// The wide picture behind the window, or null. Not cached: it is large and only one is shown at a time.
        public static Bitmap Hero(string key, Size size)
        {
            using (Image i = Steam(key, "library_hero.jpg")) return i == null ? null : Fill(i, size);
        }
        static Bitmap Cached(string kind, string key, Size size, Func<Bitmap> make)
        {
            string id = kind + "|" + key.ToLowerInvariant() + "|" + size;
            Bitmap b;
            if (cache.TryGetValue(id, out b)) return b;
            if (cache.Count >= MaxCached)
            {
                foreach (Bitmap old in cache.Values) if (old != null) old.Dispose();
                cache.Clear();
            }
            return cache[id] = make();
        }

        /// Scales to cover the whole size, cutting what is left over evenly.
        static Bitmap Fill(Image i, Size size)
        {
            Bitmap b = new Bitmap(size.Width, size.Height);
            double k = Math.Max((double)size.Width / i.Width, (double)size.Height / i.Height);
            float w = (float)(size.Width / k), h = (float)(size.Height / k);
            using (Graphics g = Graphics.FromImage(b))
            using (System.Drawing.Imaging.ImageAttributes edge = new System.Drawing.Imaging.ImageAttributes())
            {
                edge.SetWrapMode(WrapMode.TileFlipXY); // no dark line around the scaled picture
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(i, new Rectangle(Point.Empty, size), (i.Width - w) / 2, (i.Height - h) / 2, w, h, GraphicsUnit.Pixel, edge);
            }
            return b;
        }

        static Image Steam(string key, params string[] names)
        {
            if (!ids.ContainsKey(key) && (DateTime.UtcNow - idsRead).TotalSeconds > 60)
            {
                Dictionary<string, string> fresh = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Library.Steam(fresh);
                ids = fresh;
                idsRead = DateTime.UtcNow;
            }
            string id;
            if (!ids.TryGetValue(key, out id)) return null;
            try
            {
                string root;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                    root = k == null ? null : k.GetValue("SteamPath") as string;
                if (root == null) return null;
                string folder = Path.Combine(root, "appcache", "librarycache", id);
                if (!Directory.Exists(folder)) return null;
                foreach (string name in names)
                    foreach (string file in Directory.GetFiles(folder, name, SearchOption.AllDirectories))
                        // from memory, so Steam can still replace the file
                        using (Image i = Image.FromStream(new MemoryStream(File.ReadAllBytes(file)))) return new Bitmap(i);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { } // not a picture
            return null;
        }

        /// Reads the icon from the file on disk, as Explorer does. The running game is not touched.
        static bool DrawIcon(Graphics g, string path, Rectangle r)
        {
            IntPtr[] icon = new IntPtr[1];
            int[] unused = new int[1];
            if (path == null || !File.Exists(path) || PrivateExtractIcons(path, 0, 128, 128, icon, unused, 1, 0) < 1 || icon[0] == IntPtr.Zero) return false;
            try
            {
                using (Icon i = Icon.FromHandle(icon[0]))
                using (Bitmap b = i.ToBitmap())
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(b, r);
                }
                return true;
            }
            finally { DestroyIcon(icon[0]); }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "PrivateExtractIconsW")]
        static extern int PrivateExtractIcons(string file, int index, int width, int height, [Out] IntPtr[] icons, [Out] int[] ids, int count, int flags);
        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr h);
    }
}
