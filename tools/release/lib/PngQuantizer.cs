// Palette PNG encoder used by Optimize-PackageImages.ps1 (compiled on the fly with Add-Type).
// Median-cut quantization of RGBA pixels (palette sorted by luminance), optional blur and Floyd-Steinberg dithering, PNG written by hand
// (PLTE + tRNS, adaptive row filters, zlib). The pixel size is never changed.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;

public static class XrPngQuantizer
{
    // Returns the bytes of a palette PNG (at most <colors> entries, index 0 reserved for full transparency when used).
    // ditherStrength: 0 = none, 1 = full Floyd-Steinberg error diffusion.
    // smooth: sigma (in pixels) of an alpha-weighted Gaussian blur applied to the color channels only (alpha is kept).
    // It removes the fine texture noise that makes palette PNGs large; 0 = off.
    public static byte[] Encode(string path, int colors, float ditherStrength, float smooth)
    {
        int w, h;
        byte[] px = ReadBgra(path, out w, out h);
        if (smooth > 0f) Smooth(px, w, h, smooth);
        bool hasTransparent = false;
        for (int i = 3; i < px.Length; i += 4) { if (px[i] == 0) { hasTransparent = true; break; } }

        int opaqueSlots = hasTransparent ? colors - 1 : colors;
        List<int[]> palette = BuildPalette(px, opaqueSlots); // each entry: R, G, B, A
        // Sorted by luminance: neighbouring pixels then get close indices, which the PNG row filters compress much better.
        palette.Sort((p, q) => (p[0] * 299 + p[1] * 587 + p[2] * 114).CompareTo(q[0] * 299 + q[1] * 587 + q[2] * 114));
        if (hasTransparent) palette.Insert(0, new[] { 0, 0, 0, 0 });
        int first = hasTransparent ? 1 : 0;

        byte[] idx = new byte[w * h];
        int n = palette.Count;
        int[] pr = new int[n], pg = new int[n], pb = new int[n], pa = new int[n];
        for (int i = 0; i < n; i++) { pr[i] = palette[i][0]; pg[i] = palette[i][1]; pb[i] = palette[i][2]; pa[i] = palette[i][3]; }

        float[] errCur = new float[(w + 2) * 4], errNext = new float[(w + 2) * 4];
        for (int y = 0; y < h; y++)
        {
            Array.Clear(errNext, 0, errNext.Length);
            for (int x = 0; x < w; x++)
            {
                int p = (y * w + x) * 4;
                int a0 = px[p + 3];
                if (a0 == 0) { idx[y * w + x] = 0; continue; }
                float r = px[p + 2], g = px[p + 1], b = px[p], a = a0;
                if (ditherStrength > 0f)
                {
                    int e = (x + 1) * 4;
                    r += errCur[e]; g += errCur[e + 1]; b += errCur[e + 2]; a += errCur[e + 3];
                }
                int ri = Clamp(r), gi = Clamp(g), bi = Clamp(b), ai = Clamp(a);
                int best = first, bestD = int.MaxValue;
                for (int k = first; k < n; k++)
                {
                    int dr = ri - pr[k], dg = gi - pg[k], db = bi - pb[k], da = ai - pa[k];
                    int d = dr * dr + dg * dg + db * db + da * da * 2;
                    if (d < bestD) { bestD = d; best = k; if (d == 0) break; }
                }
                idx[y * w + x] = (byte)best;
                if (ditherStrength > 0f)
                {
                    float er = (r - pr[best]) * ditherStrength, eg = (g - pg[best]) * ditherStrength, eb = (b - pb[best]) * ditherStrength, ea = (a - pa[best]) * ditherStrength;
                    Spread(errCur, (x + 2) * 4, er, eg, eb, ea, 7f / 16f);
                    Spread(errNext, x * 4, er, eg, eb, ea, 3f / 16f);
                    Spread(errNext, (x + 1) * 4, er, eg, eb, ea, 5f / 16f);
                    Spread(errNext, (x + 2) * 4, er, eg, eb, ea, 1f / 16f);
                }
            }
            float[] t = errCur; errCur = errNext; errNext = t;
        }
        return WritePng(w, h, idx, palette);
    }

    // Separable Gaussian blur of the color channels, weighted by alpha so that transparent pixels do not bleed in.
    static void Smooth(byte[] px, int w, int h, float sigma)
    {
        int rad = (int)Math.Ceiling(sigma * 3);
        float[] k = new float[rad + 1];
        for (int i = 0; i <= rad; i++) k[i] = (float)Math.Exp(-(i * i) / (2.0 * sigma * sigma));
        float[] tmp = new float[w * h * 4]; // horizontal pass result (B, G, R) and original alpha
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sr = 0, sg = 0, sb = 0, sw = 0;
                for (int d = -rad; d <= rad; d++)
                {
                    int xx = x + d;
                    if (xx < 0 || xx >= w) continue;
                    int q = (y * w + xx) * 4;
                    float wt = k[Math.Abs(d)] * px[q + 3];
                    if (wt <= 0) continue;
                    sr += px[q + 2] * wt; sg += px[q + 1] * wt; sb += px[q] * wt; sw += wt;
                }
                int o = (y * w + x) * 4;
                tmp[o + 3] = px[o + 3];
                if (sw > 0) { tmp[o + 2] = sr / sw; tmp[o + 1] = sg / sw; tmp[o] = sb / sw; }
                else { tmp[o + 2] = px[o + 2]; tmp[o + 1] = px[o + 1]; tmp[o] = px[o]; }
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sr = 0, sg = 0, sb = 0, sw = 0;
                for (int d = -rad; d <= rad; d++)
                {
                    int yy = y + d;
                    if (yy < 0 || yy >= h) continue;
                    int q = (yy * w + x) * 4;
                    float wt = k[Math.Abs(d)] * tmp[q + 3];
                    if (wt <= 0) continue;
                    sr += tmp[q + 2] * wt; sg += tmp[q + 1] * wt; sb += tmp[q] * wt; sw += wt;
                }
                int o = (y * w + x) * 4;
                if (sw > 0) { px[o + 2] = (byte)(sr / sw + 0.5f); px[o + 1] = (byte)(sg / sw + 0.5f); px[o] = (byte)(sb / sw + 0.5f); }
            }
    }

    static void Spread(float[] buf, int o, float r, float g, float b, float a, float f)
    {
        buf[o] += r * f; buf[o + 1] += g * f; buf[o + 2] += b * f; buf[o + 3] += a * f;
    }

    static int Clamp(float v) { return v < 0 ? 0 : (v > 255 ? 255 : (int)(v + 0.5f)); }

    static byte[] ReadBgra(string path, out int w, out int h)
    {
        using (Bitmap src = new Bitmap(path))
        using (Bitmap bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(bmp)) { g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height)); }
            w = bmp.Width; h = bmp.Height;
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] buf = new byte[w * h * 4];
                for (int y = 0; y < h; y++)
                    System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(d.Scan0, y * d.Stride), buf, y * w * 4, w * 4);
                return buf;
            }
            finally { bmp.UnlockBits(d); }
        }
    }

    // ---- median cut over a histogram of 5-5-5-4 bit RGBA keys ----
    sealed class Box
    {
        public List<int> Keys;
        public long Count;
        public int[] Min = new int[4], Max = new int[4];
    }

    static int KeyOf(byte r, byte g, byte b, byte a) { return ((a >> 4) << 15) | ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3); }
    static int Chan(int key, int c) { return c == 0 ? (key >> 10) & 31 : c == 1 ? (key >> 5) & 31 : c == 2 ? key & 31 : ((key >> 15) & 15) * 2; }

    static List<int[]> BuildPalette(byte[] px, int slots)
    {
        int size = 1 << 19;
        long[] cnt = new long[size], sr = new long[size], sg = new long[size], sb = new long[size], sa = new long[size];
        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i + 3] == 0) continue;
            int k = KeyOf(px[i + 2], px[i + 1], px[i], px[i + 3]);
            cnt[k]++; sr[k] += px[i + 2]; sg[k] += px[i + 1]; sb[k] += px[i]; sa[k] += px[i + 3];
        }
        List<int> keys = new List<int>();
        for (int k = 0; k < size; k++) if (cnt[k] > 0) keys.Add(k);
        List<Box> boxes = new List<Box>();
        boxes.Add(MakeBox(keys, cnt));
        while (boxes.Count < slots)
        {
            Box pick = null; double bestScore = 0; int bestChan = 0;
            foreach (Box bx in boxes)
            {
                if (bx.Keys.Count < 2) continue;
                for (int c = 0; c < 4; c++)
                {
                    double range = bx.Max[c] - bx.Min[c];
                    double score = range * Math.Sqrt(bx.Count);
                    if (score > bestScore) { bestScore = score; pick = bx; bestChan = c; }
                }
            }
            if (pick == null) break;
            int ch = bestChan;
            pick.Keys.Sort((x, y) => Chan(x, ch).CompareTo(Chan(y, ch)));
            long half = pick.Count / 2, acc = 0; int cut = 0;
            for (int i = 0; i < pick.Keys.Count - 1; i++) { acc += cnt[pick.Keys[i]]; cut = i + 1; if (acc >= half) break; }
            List<int> left = pick.Keys.GetRange(0, cut), right = pick.Keys.GetRange(cut, pick.Keys.Count - cut);
            boxes.Remove(pick);
            boxes.Add(MakeBox(left, cnt));
            boxes.Add(MakeBox(right, cnt));
        }
        List<int[]> pal = new List<int[]>();
        foreach (Box bx in boxes)
        {
            long c = 0, r = 0, g = 0, b = 0, a = 0;
            foreach (int k in bx.Keys) { c += cnt[k]; r += sr[k]; g += sg[k]; b += sb[k]; a += sa[k]; }
            pal.Add(new[] { (int)(r / c), (int)(g / c), (int)(b / c), (int)(a / c) });
        }
        return pal;
    }

    static Box MakeBox(List<int> keys, long[] cnt)
    {
        Box bx = new Box { Keys = keys };
        for (int c = 0; c < 4; c++) { bx.Min[c] = int.MaxValue; bx.Max[c] = int.MinValue; }
        foreach (int k in keys)
        {
            bx.Count += cnt[k];
            for (int c = 0; c < 4; c++) { int v = Chan(k, c); if (v < bx.Min[c]) bx.Min[c] = v; if (v > bx.Max[c]) bx.Max[c] = v; }
        }
        return bx;
    }

    // ---- PNG writer ----
    static byte[] WritePng(int w, int h, byte[] idx, List<int[]> pal)
    {
        using (MemoryStream ms = new MemoryStream())
        {
            ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            byte[] ihdr = new byte[13];
            WriteBE(ihdr, 0, w); WriteBE(ihdr, 4, h); ihdr[8] = 8; ihdr[9] = 3; // 8-bit, palette
            Chunk(ms, "IHDR", ihdr);
            byte[] plte = new byte[pal.Count * 3];
            for (int i = 0; i < pal.Count; i++) { plte[i * 3] = (byte)pal[i][0]; plte[i * 3 + 1] = (byte)pal[i][1]; plte[i * 3 + 2] = (byte)pal[i][2]; }
            Chunk(ms, "PLTE", plte);
            int lastAlpha = -1;
            for (int i = 0; i < pal.Count; i++) if (pal[i][3] < 255) lastAlpha = i;
            if (lastAlpha >= 0)
            {
                byte[] trns = new byte[lastAlpha + 1];
                for (int i = 0; i <= lastAlpha; i++) trns[i] = (byte)pal[i][3];
                Chunk(ms, "tRNS", trns);
            }
            Chunk(ms, "IDAT", Deflate(Filter(idx, w, h)));
            Chunk(ms, "IEND", new byte[0]);
            return ms.ToArray();
        }
    }

    static byte[] Filter(byte[] idx, int w, int h)
    {
        byte[] outp = new byte[(w + 1) * h];
        byte[][] cand = new byte[5][];
        for (int t = 0; t < 5; t++) cand[t] = new byte[w];
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            long bestSum = long.MaxValue; int bestT = 0;
            for (int t = 0; t < 5; t++)
            {
                long sum = 0;
                for (int x = 0; x < w; x++)
                {
                    int cur = idx[row + x];
                    int left = x > 0 ? idx[row + x - 1] : 0;
                    int up = y > 0 ? idx[row - w + x] : 0;
                    int ul = (x > 0 && y > 0) ? idx[row - w + x - 1] : 0;
                    int v;
                    switch (t)
                    {
                        case 0: v = cur; break;
                        case 1: v = cur - left; break;
                        case 2: v = cur - up; break;
                        case 3: v = cur - ((left + up) >> 1); break;
                        default: v = cur - Paeth(left, up, ul); break;
                    }
                    byte b = (byte)v; cand[t][x] = b;
                    sum += b < 128 ? b : 256 - b;
                }
                if (sum < bestSum) { bestSum = sum; bestT = t; }
            }
            outp[y * (w + 1)] = (byte)bestT;
            Buffer.BlockCopy(cand[bestT], 0, outp, y * (w + 1) + 1, w);
        }
        return outp;
    }

    static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return (pa <= pb && pa <= pc) ? a : (pb <= pc ? b : c);
    }

    static byte[] Deflate(byte[] data)
    {
        using (MemoryStream ms = new MemoryStream())
        {
            using (ZLibStream z = new ZLibStream(ms, CompressionLevel.SmallestSize, true)) { z.Write(data, 0, data.Length); }
            return ms.ToArray();
        }
    }

    static void WriteBE(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    static uint[] crcTable;
    static uint Crc(byte[] type, byte[] data)
    {
        if (crcTable == null)
        {
            crcTable = new uint[256];
            for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; crcTable[n] = c; }
        }
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in type) crc = crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        foreach (byte b in data) crc = crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    static void Chunk(Stream s, string name, byte[] data)
    {
        byte[] type = System.Text.Encoding.ASCII.GetBytes(name);
        byte[] len = new byte[4]; WriteBE(len, 0, data.Length);
        s.Write(len, 0, 4); s.Write(type, 0, 4); s.Write(data, 0, data.Length);
        uint crc = Crc(type, data);
        byte[] c = new byte[4]; WriteBE(c, 0, (int)crc);
        s.Write(c, 0, 4);
    }
}
