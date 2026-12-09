using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static class SpriteTool
{
    public static List<string> Log = new List<string>();

    // ---------- pixel helpers ----------
    public static int[] Read(Bitmap b)
    {
        Bitmap c = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(c)) g.DrawImage(b, 0, 0, b.Width, b.Height);
        BitmapData d = c.LockBits(new Rectangle(0, 0, c.Width, c.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int[] p = new int[c.Width * c.Height];
        System.Runtime.InteropServices.Marshal.Copy(d.Scan0, p, 0, p.Length);
        c.UnlockBits(d); c.Dispose();
        return p;
    }
    public static Bitmap Write(int[] p, int w, int h)
    {
        Bitmap c = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        BitmapData d = c.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        System.Runtime.InteropServices.Marshal.Copy(p, 0, d.Scan0, p.Length);
        c.UnlockBits(d);
        return c;
    }

    // magenta chroma key with JPEG tolerance + despill
    public static int[] Key(int[] p)
    {
        int[] o = new int[p.Length];
        for (int i = 0; i < p.Length; i++)
        {
            int c = p[i];
            int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
            int mg = Math.Min(r, b) - g; // magenta-ness
            if (r > 100 && b > 100 && mg > 45) { o[i] = 0; continue; }
            int a = 255;
            if (mg > 15 && r > 70 && b > 70) { a = 255 - (mg - 15) * 255 / 30; if (a < 0) a = 0; }
            // despill: pull magenta out of edge pixels
            if (mg > 0) { int m = Math.Max(g, Math.Min(r, b) - mg); if (r > m + 40) r = Math.Min(r, g + 40); if (b > m + 40) b = Math.Min(b, g + 40); }
            o[i] = (a << 24) | (r << 16) | (g << 8) | b;
        }
        return o;
    }

    static bool Op(int c) { return ((c >> 24) & 255) > 100; }

    // split ranges along an axis using projection counts
    static List<int[]> Ranges(int[] counts, int minCount, int minGap, int minLen)
    {
        List<int[]> res = new List<int[]>();
        int start = -1, gap = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] >= minCount) { if (start < 0) start = i; gap = 0; }
            else if (start >= 0) { gap++; if (gap >= minGap) { int e = i - gap; if (e - start + 1 >= minLen) res.Add(new int[] { start, e }); start = -1; gap = 0; } }
        }
        if (start >= 0) { int e = counts.Length - 1 - gap; if (e - start + 1 >= minLen) res.Add(new int[] { start, e }); }
        return res;
    }

    // detect sprites: rows then columns; returns list of rows, each list of rects
    public static List<List<Rectangle>> Detect(int[] p, int w, int h)
    {
        int[] rc = new int[h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (Op(p[y * w + x])) rc[y]++;
        List<int[]> rows = Ranges(rc, 3, Math.Max(3, h / 200), h / 40);
        List<List<Rectangle>> all = new List<List<Rectangle>>();
        foreach (int[] r in rows)
        {
            int[] cc = new int[w];
            for (int y = r[0]; y <= r[1]; y++) for (int x = 0; x < w; x++) if (Op(p[y * w + x])) cc[x]++;
            List<int[]> cols = Ranges(cc, 2, Math.Max(3, w / 250), w / 80);
            List<Rectangle> rects = new List<Rectangle>();
            foreach (int[] c in cols)
            {
                int y0 = int.MaxValue, y1 = -1;
                for (int y = r[0]; y <= r[1]; y++) for (int x = c[0]; x <= c[1]; x++) if (Op(p[y * w + x])) { if (y < y0) y0 = y; if (y > y1) y1 = y; }
                if (y1 >= 0) rects.Add(new Rectangle(c[0], y0, c[1] - c[0] + 1, y1 - y0 + 1));
            }
            // drop tiny specks
            int maxA = 0; foreach (Rectangle q in rects) maxA = Math.Max(maxA, q.Width * q.Height);
            rects.RemoveAll(delegate(Rectangle q) { return q.Width * q.Height < maxA / 12; });
            if (rects.Count > 0) all.Add(rects);
        }
        // drop tiny rows
        int maxH = 0; foreach (List<Rectangle> l in all) foreach (Rectangle q in l) maxH = Math.Max(maxH, q.Height);
        all.RemoveAll(delegate(List<Rectangle> l) { int m = 0; foreach (Rectangle q in l) m = Math.Max(m, q.Height); return m < maxH / 4; });
        return all;
    }

    // conform a detected row to exactly n frames
    public static List<Rectangle> Fit(List<Rectangle> row, int n, string tag)
    {
        List<Rectangle> r = new List<Rectangle>(row);
        if (r.Count != n) Log.Add(tag + ": detected " + r.Count + " poses, expected " + n);
        while (r.Count > n)
        {   // merge the closest neighbours (likely a split pose / weapon)
            int bi = 0, bd = int.MaxValue;
            for (int i = 0; i + 1 < r.Count; i++) { int d = r[i + 1].Left - r[i].Right; if (d < bd) { bd = d; bi = i; } }
            r[bi] = Rectangle.Union(r[bi], r[bi + 1]); r.RemoveAt(bi + 1);
        }
        int k = 0; while (r.Count < n) { r.Add(r[k % Math.Max(1, row.Count)]); k++; }
        return r;
    }

    static Bitmap Crop(Bitmap src, Rectangle rc) { return src.Clone(rc, PixelFormat.Format32bppArgb); }

    // downscale with area filter, then hard alpha for crisp pixel art
    public static Bitmap Scale(Bitmap src, int w, int h, bool crisp) { return Scale(src, w, h, crisp, false); }
    public static Bitmap Scale(Bitmap src, int w0, int h0, bool crisp, bool pad)
    {
        w0 = Math.Max(1, w0); h0 = Math.Max(1, h0);
        int m = pad ? 1 : 0; int w = w0 + 2 * m, h = h0 + 2 * m;
        Bitmap o = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(o))
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(src, new Rectangle(m, m, w0, h0), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
        }
        if (crisp)
        {
            int[] p = Read(o);
            for (int i = 0; i < p.Length; i++)
            {
                int a = (p[i] >> 24) & 255;
                if (a < 110) p[i] = 0;
                else
                {   // un-premultiply-ish brighten and posterize lightly for pixel feel
                    int r = (p[i] >> 16) & 255, gg = (p[i] >> 8) & 255, b = p[i] & 255;
                    int mm = Math.Min(r, b) - gg; // kill leftover magenta fringe
                    if (mm > 20) { r = Math.Min(r, gg + 20); b = Math.Min(b, gg + 20); }
                    r = (r / 8) * 8; gg = (gg / 8) * 8; b = (b / 8) * 8;
                    p[i] = (255 << 24) | (r << 16) | (gg << 8) | b;
                }
            }
            // Terraria-style 1px dark outline around opaque silhouette
            int[] q = (int[])p.Clone();
            int ol = (255 << 24) | (18 << 16) | (12 << 8) | 20;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                if (((p[y * w + x] >> 24) & 255) != 0) continue;
                bool n = (x > 0 && p[y * w + x - 1] != 0) || (x < w - 1 && p[y * w + x + 1] != 0) || (y > 0 && p[(y - 1) * w + x] != 0) || (y < h - 1 && p[(y + 1) * w + x] != 0);
                if (n) q[y * w + x] = ol;
            }
            p = q;
            o.Dispose(); o = Write(p, w, h);
        }
        return o;
    }

    // build a sheet: rows of rects from src, cell size, uniform scale, bottom/center aligned
    public static Bitmap BuildSheet(Bitmap src, List<List<Rectangle>> rows, int cell, int cols, double fill)
    {
        int maxW = 1, maxH = 1;
        foreach (List<Rectangle> l in rows) foreach (Rectangle q in l) { maxW = Math.Max(maxW, q.Width); maxH = Math.Max(maxH, q.Height); }
        double s = Math.Min(cell * fill / maxH, cell * 0.94 / maxW);
        Bitmap sheet = new Bitmap(cols * cell, rows.Count * cell, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            for (int ri = 0; ri < rows.Count; ri++)
            {
                // per-row common baseline: align bottoms; horizontal centre on each pose's bbox centre
                for (int ci = 0; ci < rows[ri].Count; ci++)
                {
                    Rectangle q = rows[ri][ci];
                    int w = (int)Math.Round(q.Width * s), h = (int)Math.Round(q.Height * s);
                    using (Bitmap c = Crop(src, q)) using (Bitmap sc = Scale(c, w, h, true, true))
                    {
                        int x = ci * cell + (cell - w) / 2 - 1;
                        int y = ri * cell + cell - 2 - h - 1;
                        if (y < ri * cell) y = ri * cell;
                        g.DrawImageUnscaled(sc, x, y);
                    }
                }
            }
        }
        Log.Add("sheet scale=" + s.ToString("0.000") + " cell=" + cell + " rows=" + rows.Count);
        return sheet;
    }

    public static Bitmap KeyBitmap(string path, out int[] px)
    {
        using (Bitmap b = new Bitmap(path))
        {
            int[] p = Key(Read(b));
            px = p;
            return Write(p, b.Width, b.Height);
        }
    }

    // ---------- backgrounds ----------
    public static Bitmap Seamless(string path, int W, int H, int band, bool key)
    {
        using (Bitmap b0 = new Bitmap(path))
        {
            Bitmap b = key ? Write(Key(Read(b0)), b0.Width, b0.Height) : new Bitmap(b0);
            int SW = W + band;
            // cover-resize to SW x H
            double s = Math.Max((double)SW / b.Width, (double)H / b.Height);
            int rw = (int)Math.Ceiling(b.Width * s), rh = (int)Math.Ceiling(b.Height * s);
            Bitmap r = new Bitmap(SW, H, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(r))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(b, (SW - rw) / 2, H - rh, rw, rh);
            }
            b.Dispose();
            int[] p = Read(r); r.Dispose();
            int[] o = new int[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int c = p[y * SW + x];
                    if (x < band)
                    {
                        double t = (double)x / band; t = t * t * (3 - 2 * t);
                        int d = p[y * SW + x + W];
                        c = Lerp(d, c, t);
                    }
                    o[y * W + x] = c;
                }
            return Write(o, W, H);
        }
    }
    static int Lerp(int a, int b, double t)
    {
        int r = 0;
        for (int sh = 0; sh < 32; sh += 8)
        {
            int va = (a >> sh) & 255, vb = (b >> sh) & 255;
            r |= ((int)Math.Round(va + (vb - va) * t) & 255) << sh;
        }
        return r;
    }
}
