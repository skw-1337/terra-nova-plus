// Terra Nova Plus - https://github.com/skw-1337/terra-nova-plus - MIT license (see LICENSE)
// Thicker smoke, its colours. A pixel of smoke is a real mix of the smoke's grey and of what is behind it: the game draws
// with 256 colours, so every mix is looked up in a table made here from the colours of the mission (Make), which TN+ writes
// in a block of the game's own memory that our drawer asked for at the first grenade (tools/smoke_cloud.py: BLOCK).
// The table gives two colours for each mix, whose mean is nearer to it than any one colour, for two pixels side by side.
using System;
using System.Collections.Generic;
using System.Threading;

static class SmokeBlend
{
    // the block, from its first full page: a header, then the tables (the same numbers in tools/smoke_cloud.py)
    public const int Stamp = 4, Want = 8, Drawn = 12, Alive = 16;      // for which colours (0: none yet), infrared or not, the game's clock at its last use, and at ours
    public const int N = 0x3000, S = 0x8000, Scratch = 0xF800, T = 0x12000, Swap = 0x48000, F = 0xA2000, Size = 0xC1800;
    static readonly uint[] PALETTE = { 0x44AE90, 0x44AF40 }, CANVAS = { 0x44B1A0, 0x44B250 }, CLOCK = { 0x446AE8, 0x446B98 };          // English, French

    // --- keeping the block right. Look is called 20 times a second while the smoke is on. It costs three small reads; when the colours
    // have changed (a mission, the infrared display, a flash) and are steady again, their table is made on another thread (a tenth of
    // a second) and written in one go. Meanwhile our drawer uses the table it has, as long as it sees us alive, or its old dots.
    class Table { public byte[] Pal, Ir, Block; public bool For(byte[] pal, byte[] ir) { return Same(Pal, pal) && Same(Ir, ir); } }
    static readonly List<Table> made = new List<Table>();              // the last few: infrared on and off again costs nothing
    static byte[] lastPal, lastIr; static Table there; static uint thereAt; static int thereSince; static volatile bool busy;

    static bool Same(byte[] a, byte[] b)
    {
        if (a == null || b == null) return a == b;
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }
    static uint U(byte[] b, int at) { return BitConverter.ToUInt32(b, at); }
    static Table Find(byte[] pal, byte[] ir) { lock (made) return made.Find(t => t.For(pal, ir)); }

    static void Begin(byte[] pal, byte[] ir)
    {
        if (busy) return;
        busy = true;
        Thread th = new Thread(() =>
        {
            try
            {
                Table t = new Table { Pal = pal, Ir = ir, Block = Make(pal, ir) };
                lock (made) { made.Add(t); if (made.Count > 4) made.RemoveAt(0); }
            }
            finally { busy = false; }
        });
        th.IsBackground = true; th.Priority = ThreadPriority.BelowNormal; th.Start();
    }

    // l: 0 English, 1 French. ms: a clock of ours
    public static void Look(Func<uint, int, byte[]> read, Action<uint, byte[]> write, int l, int ms)
    {
        uint at = U(read(SmokeCloud.Blend[l], 4), 0);
        if (at < 0x100000 || at > 0x8000000) return;                   // no cloud drawn yet, or the game had no room
        at = (at + 0xFFF) & ~0xFFFu;
        byte[] head = read(at, 20), pal = read(PALETTE[l], 768), map = null;
        write(at + Alive, read(CLOCK[l], 4));
        uint canvas = U(read(CANVAS[l], 4), 0);
        if (canvas >= 0x1000 && canvas < 0x8000000)
        {
            uint m = U(read(canvas + 0x24, 4), 0);
            if (m >= 0x1000 && m < 0x8000000) map = read(m, 256);
        }
        bool steady = lastPal != null && Same(pal, lastPal) && Same(map, lastIr), want = U(head, Want) == 1;
        lastPal = pal; lastIr = map;
        if (!steady || want && map == null) return;
        byte[] ir = want ? map : null;
        uint has = U(head, Stamp), stamp = StampOf(pal, want);
        if (has != stamp || there != null && thereAt == at && !there.For(pal, ir))
        {
            Table t = Find(pal, ir);
            if (t == null) { Begin(pal, ir); return; }
            // (two views, only one in infrared: not from one to the other all the time)
            if (has != 0 && (has ^ stamp) == 0x40000000 && t != there && ms - thereSince < 300) return;
            Put(write, at, t, stamp, has == 0);
            there = t; thereAt = at; thereSince = ms;
        }
        else if (map != null && Find(pal, want ? null : map) == null) Begin(pal, want ? null : map);        // in advance
    }

    // first: the drawer has never used this block. Else its own part (Scratch) is left alone, and a picture may be drawn at this
    // very moment, some of it with the old table and some with the new: both hold colours of the palette, nothing else
    static void Put(Action<uint, byte[]> write, uint at, Table t, uint stamp, bool first)
    {
        write(at + N, Part(t.Block, N, first ? T : Scratch)); write(at + T, Part(t.Block, T, Size));
        write(at + Stamp, BitConverter.GetBytes(stamp));
    }
    static byte[] Part(byte[] b, int from, int to) { byte[] p = new byte[to - from]; Array.Copy(b, from, p, 0, p.Length); return p; }

    // another game
    public static void Forget() { lastPal = lastIr = null; there = null; thereAt = 0; }

    // --- what is in it
    const int LEVEL = 0x4000, GREY = 513, FIRST = 29;                   // in T: a sixteenth of smoke, half a grey; the greys are 29 to 44 of the palette

    // 16 x 16: rank of each, 0 to 255 (void and cluster): no pattern to see, whatever the share taken. The same as GRAIN in the tool
    static readonly byte[] G = Convert.FromBase64String("6QPNe0qRdUCnfgzX8bZYNqSOILehHc/qJ7xSjWIPiW8u2lw582Y1Vpn1H60szu7AVft0wwvdroQHXdw+d59FHoYImkmKbRrI5HCQv/4AbLPKN6vVLe+ePyqyFDFP2ZPmE2rsF1+1Tnr3WtSBqGEpRqCCS8Z/Adu+EZtD8gq7ffm53yGm/DyWJmTMcyOL0hhbBTpljzBu54OsM+CjUetCmPDQtAnWwVkN+k0EuGkvyXGMUHz0SByiQcSSeegbhbAlEKUZXpW6eO0oYNM7nP1U4b09xeUka9gVh7ESV8cGNGh2+CuIqjhTneMy9nKpgNGUr0xj3g7/wgJny0eXIkTiFg==");
    static int Noise(int x, int y) { return G[(y & 15) * 16 + (x & 15)]; }
    // the same for runs of 4 pixels, 4 x 16 of them, 0 to 63, spread by their distance in pixels: the numbers above, taken one in
    // four, fell in rows of dashes that showed as a weave
    static readonly byte[] RUNS = Convert.FromBase64String("HxYvJwE1HRc6DAI0ECo5CyEZIikxPBEbCAQwPy0lCQMcFCgVDzceNjsKMyQgKwANBRoTLDI+OBgSBiM9LiYOBw==");
    static int Runs(int x, int y) { return RUNS[(y & 15) * 4 + (x & 3)] * 16 + 8; }

    // the colours the game shows now, 70 of them the mission's own, as our drawer adds them up; ir: seen in infrared
    public static uint StampOf(byte[] pal, bool ir)
    {
        uint n = 0;
        for (int i = 162 * 3; i < 232 * 3; i++) n += pal[i];
        return n | (ir ? 0xC0000000u : 0x80000000u);
    }

    // the whole block but its header. pal: the palette (256 x 3, 8 bits a part). ir: what infrared makes of each colour, or null
    public static byte[] Make(byte[] pal, byte[] ir)
    {
        byte[] b = new byte[Size];
        Grain(b);
        float[] y = new float[256], u = new float[256], v = new float[256];
        for (int i = 0; i < 256; i++)
        {   // light, then the two parts of the hue: an error of hue shows as much as one of light
            float r = pal[3 * i], g = pal[3 * i + 1], l = pal[3 * i + 2];
            y[i] = 1.5f * (.30f * r + .59f * g + .11f * l); u[i] = .9f * (r - g); v[i] = .8f * (l - (r + g) / 2);
        }
        // the smoke's own greys, half a step of the palette apart
        float[] gy = new float[31], gu = new float[31], gv = new float[31];
        for (int k = 0; k < 31; k++)
        {
            int a = FIRST + k / 2, c = FIRST + (k + 1) / 2;
            if (ir != null) { a = ir[a]; c = ir[c]; }
            gy[k] = (y[a] + y[c]) / 2; gu[k] = (u[a] + u[c]) / 2; gv[k] = (v[a] + v[c]) / 2;
        }
        Greys(b, y, u, v, ir);
        const int NEAR = 12;
        const float OFF = .6f, APART = .05f;
        float[] off = new float[256];
        int[] best = new int[NEAR]; float[] far = new float[NEAR];
        for (int level = 0; level < 18; level++)
            for (int k = 0; k < 31; k++)
            {
                int at = T + level * LEVEL + k * GREY; float a = Math.Min(level, 16) / 16f;
                int once = -1;                          // (all smoke: the same for every colour behind)
                for (int c = 0; c < 256; c++)
                {
                    int p, q;
                    if (level == 0) p = q = c;
                    else if (once >= 0) { p = once & 255; q = once >> 8; }
                    else
                    {
                        float ty = y[c] + (gy[k] - y[c]) * a, tu = u[c] + (gu[k] - u[c]) * a, tv = v[c] + (gv[k] - v[c]) * a;
                        for (int i = 0; i < NEAR; i++) far[i] = float.MaxValue;
                        float hu = gu[k] - u[c], hv = gv[k] - v[c], hh = hu * hu + hv * hv;        // the way from the hue behind to the smoke's
                        for (int i = 1; i < 232; i++)
                        {   // (232 and up: the game's own veils, and colours that change while it runs)
                            float dy = y[i] - ty, d = dy * dy; if (d >= far[NEAR - 1]) continue;
                            float du = u[i] - tu, dv = v[i] - tv; d += du * du + dv * dv; if (d >= far[NEAR - 1]) continue;
                            // each of the two must be on that way by itself: pink beside green, or orange beside blue, has the right mean, and shows as grains of colour
                            float on = hh < 1 ? 0 : Math.Max(0, Math.Min(1, ((u[i] - u[c]) * hu + (v[i] - v[c]) * hv) / hh)), ou = u[i] - u[c] - on * hu, ov = v[i] - v[c] - on * hv;
                            off[i] = OFF * (ou * ou + ov * ov); d += off[i]; if (d >= far[NEAR - 1]) continue;
                            int j = NEAR - 1; while (j > 0 && far[j - 1] > d) { far[j] = far[j - 1]; best[j] = best[j - 1]; j--; }
                            far[j] = d; best[j] = i;
                        }
                        float least = float.MaxValue; p = q = best[0];
                        for (int i = 0; i < NEAR; i++)
                            for (int j = i; j < NEAR; j++)
                            {   // two colours whose mean is right, not too far apart: the eye must not see them one by one
                                int m = best[i], n = best[j];
                                float dy = (y[m] + y[n]) / 2 - ty, du = (u[m] + u[n]) / 2 - tu, dv = (v[m] + v[n]) / 2 - tv, ey = y[m] - y[n], eu = u[m] - u[n], ev = v[m] - v[n];
                                float d = dy * dy + du * du + dv * dv + APART * (ey * ey + eu * eu + ev * ev) + (off[m] + off[n]) / 2;
                                if (d < least) { least = d; p = m; q = n; }
                            }
                        if (level >= 16) once = p | q << 8;
                    }
                    b[at + 2 * c] = b[at + Swap + 2 * c + 1] = (byte)p; b[at + 2 * c + 1] = b[at + Swap + 2 * c] = (byte)q;
                }
            }
        return b;
    }

    // the noise that chooses between two rows of T. F: for a block of 8 x 4 pixels, by its slopes in levels (-3 to 3 down its 4 rows,
    // -4 to 4 across), by quarters of a level and halves of a grey, how far each run of 4 pixels goes from the row of the run
    // before. N: for each run of 4 pixels, what to add before the row is taken
    static void Grain(byte[] b)
    {
        for (int slope = 0; slope < 63; slope++)
            for (int ph = 0; ph < 8; ph++)
                for (int k = 0; k < 8; k++)
                {
                    int was = 0;
                    for (int s = 0; s < 8; s++)
                    {
                        int row = (ph >> 1) * 4 + (s >> 1), x = (ph & 1) * 2 + (s & 1);
                        int less = (ph >> 2) + 2 * ((ph >> 1 ^ ph) & 1);           // (what our drawer took away from this block first: SPREAD, in 1/16 of a level)
                        // in 1/1024 of a level: the middle of the run, then the noise
                        int l = (k >> 1) * 256 + 128 + less * 64 + (slope % 9 - 4) * ((s & 1) * 512 + 192) + (slope / 9 - 3) * ((s >> 1) * 256 + 64) + Runs(x, row);
                        int to = (l >> 10) * LEVEL;
                        to += (((k & 1) * 512 + 256 + less * 128 + Runs(x + 2, row + 5)) >> 10) * GREY;
                        if ((Noise(x * 5 + 1, row + 3) & 1) != 0) to += Swap;
                        BitConverter.GetBytes(to - was).CopyTo(b, F + slope * 2048 + ph * 256 + k * 32 + s * 4); was = to;
                    }
                }
        for (int row = 0; row < 16; row++)
            for (int x = 0; x < 320; x++)
                BitConverter.GetBytes(Noise(x, row) << 16 | Noise(x + 5, row + 9) * 4).CopyTo(b, N + (row >> 2) * 5120 + x * 16 + (row & 3) * 4);
    }

    // where the smoke is full: blocks of 8 x 4 pixels ready to be written, for 120 greys. Between two greys of the palette,
    // colours of the mission that are nearly grey help: the steps between the palette's own are 16
    static void Greys(byte[] b, float[] y, float[] u, float[] v, byte[] ir)
    {
        for (int k = 0; k < 120; k++)
        {
            int a = FIRST + k / 8, c = a + 1; if (ir != null) { a = ir[a]; c = ir[c]; }
            float f = (k % 8 + .5f) / 8, ty = y[a] + (y[c] - y[a]) * f, tu = u[a] + (u[c] - u[a]) * f, tv = v[a] + (v[c] - v[a]) * f;
            for (int i = 1; i < 232; i++)
            {
                float du = u[i] - tu, dv = v[i] - tv; if (du * du + dv * dv > 12) continue;
                if (y[i] <= ty && y[i] > Math.Min(y[a], y[c])) { if (y[a] < y[c]) a = i; else c = i; }
                else if (y[i] >= ty && y[i] < Math.Max(y[a], y[c])) { if (y[a] < y[c]) c = i; else a = i; }
            }
            float all = y[c] - y[a], share = Math.Abs(all) < .01f ? 0 : (ty - y[a]) / all;
            for (int ph = 0; ph < 8; ph++)
                for (int i = 0; i < 32; i++)
                    b[S + k * 256 + ph * 32 + i] = (byte)(Noise((ph & 1) * 8 + (i & 7), (ph >> 1) * 4 + (i >> 3)) < share * 256 ? c : a);
        }
    }
}
