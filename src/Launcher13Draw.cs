// Terra Nova Plus - the launcher's window (1.2.13), what it is drawn with: colours, letters, the screen's scale, the
// controls. The family of Terra Nova Uplink's launcher (its ways of drawing are taken from there), with yellow where
// that one has orange. Everything is placed for 100 % (a page is 610 x 500) and brought to the screen's scale once
// built (ScaleTree); a drawing counts in those units too (Str, StrIn, Spaced).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static partial class TNPlus
{
    static partial class L13
    {
        // the cockpit's colours: dark green-black, teal panels; yellow for what is on or picked, blue for Uplink and links
        static readonly Color CBack = Color.FromArgb(8, 17, 16), CPanel = Color.FromArgb(13, 26, 24), CCard = Color.FromArgb(11, 23, 21), CLine = Color.FromArgb(29, 53, 49);
        static readonly Color CButton = Color.FromArgb(17, 34, 31), CButtonLine = Color.FromArgb(42, 74, 68);
        static readonly Color CText = Color.FromArgb(214, 226, 220), CSoft = Color.FromArgb(157, 176, 169), CDim = Color.FromArgb(122, 150, 142);
        static readonly Color CYellow = Color.FromArgb(240, 178, 48), CInk = Color.FromArgb(30, 14, 0), CNew = Color.FromArgb(242, 194, 26);
        static readonly Color CGreen = Color.FromArgb(56, 214, 92), CRed = Color.FromArgb(236, 72, 60), CBlue = Color.FromArgb(61, 139, 240), CSky = Color.FromArgb(125, 180, 255);
        static readonly Color COff = Color.FromArgb(34, 51, 47), CKnob = Color.FromArgb(108, 133, 125), CLedOff = Color.FromArgb(40, 64, 58);

        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int what);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        // ---------------------------------------------------------------- the screen's scale and the letters
        static float K = 1f;                                      // 1 at 100 %, 1.25, 1.5...
        static int DpiGdi = 96;                                   // the screen's DPI as GDI gives it (what draws the text)
        static bool segoe;                                        // (checks: the letters of a PC without Bahnschrift)
        static Font F10, F10b, F11, F12, F13, F15b, F17b, F20b, F25b, F29b;

        static void ReadScale()
        {
            try
            {
                IntPtr dc = GetDC(IntPtr.Zero);
                if (dc != IntPtr.Zero) { int d = GetDeviceCaps(dc, 88); ReleaseDC(IntPtr.Zero, dc); if (d >= 48 && d <= 960) DpiGdi = d; }   // LOGPIXELSX
            }
            catch { }
            K = DpiGdi / 96f;
        }

        // the scale at which the window still fits a screen that has this much room (1280 x 720 at 150 %: a smaller one)
        static float FitScale(float k, Size room) { return Math.Max(1f, Math.Min(k, Math.Min(room.Width / (float)(SIDE_W + PAGE_W), room.Height / (float)PAGE_H))); }

        static int S(float v) { return (int)Math.Round(v * K); }

        // A font of so many pixels at this scale, in points from GDI's own DPI: drawn by GDI it is exactly that many pixels.
        // Bahnschrift (Windows 10 and 11), near the letters of the game's cockpit; Segoe UI where it is missing
        static Font Px(float px, bool bold)
        {
            float size = (float)Math.Max(7, Math.Round(px * K)) * 72f / DpiGdi;
            foreach (string name in new[] { segoe ? null : bold ? "Bahnschrift SemiBold" : "Bahnschrift", bold ? "Segoe UI Semibold" : "Segoe UI" })
            {
                if (name == null) continue;
                Font f = new Font(name, size, FontStyle.Regular, GraphicsUnit.Point);
                if (f.Name == name) return f;
                f.Dispose();
            }
            return new Font(FontFamily.GenericSansSerif, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }

        static void MakeFonts()
        {
            F10 = Px(10, false); F10b = Px(10, true); F11 = Px(11, false); F12 = Px(12, false); F13 = Px(13, false);
            F15b = Px(15, true); F17b = Px(17, true); F20b = Px(20, true); F25b = Px(25, true); F29b = Px(29, true);
        }

        // what was built for 100 %, at the screen's scale
        static void ScaleTree(Control c)
        {
            if (K == 1f) return;
            foreach (Control k in c.Controls)
            {
                int x0 = S(k.Left), y0 = S(k.Top), x1 = S(k.Right), y1 = S(k.Bottom);
                ScaleTree(k);
                k.Bounds = new Rectangle(x0, y0, x1 - x0, y1 - y0);
            }
        }

        // ---------------------------------------------------------------- text, drawn by GDI, in 100 % units
        const TextFormatFlags TF = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        const TextFormatFlags TFLeft = TF | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis, TFMid = TFLeft | TextFormatFlags.HorizontalCenter,
            TFRight = TFLeft | TextFormatFlags.Right, TFPath = TF | TextFormatFlags.VerticalCenter | TextFormatFlags.PathEllipsis,
            TFWrap = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;

        static void Str(Graphics g, string s, Font f, Color c, float x, float y)
        {
            if (audit != null) AuditAt(g, s, x + StrW(g, s, f));
            TextRenderer.DrawText(g, s, f, new Point(S(x), S(y)), c, TF);
        }
        static float StrW(Graphics g, string s, Font f) { return TextRenderer.MeasureText(g, s, f, new Size(8000, 200), TF).Width / K; }
        static float WrapH(Graphics g, string s, Font f, float w) { return TextRenderer.MeasureText(g, s, f, new Size(S(w), 8000), TFWrap).Height / K; }
        static void StrIn(Graphics g, string s, Font f, Color c, RectangleF r, TextFormatFlags tf)
        {
            Rectangle px = Rectangle.FromLTRB(S(r.Left), S(r.Top), S(r.Right), S(r.Bottom));
            if (audit != null) AuditIn(g, s, f, px, tf);
            TextRenderer.DrawText(g, s, f, px, c, tf);
        }

        // letters set apart (the titles): each on a whole pixel, the same gap between all. Its width; Color.Empty draws nothing
        static float Spaced(Graphics g, string s, Font f, Color c, float x, float y, float gap)
        {
            int px = S(x), x0 = px, py = S(y), gi = Math.Max(1, S(gap));
            foreach (char ch in s)
            {
                string t = ch.ToString();
                if (c != Color.Empty && ch != ' ') TextRenderer.DrawText(g, t, f, new Point(px, py), c, TF);
                px += TextRenderer.MeasureText(g, t, f, new Size(800, 200), TF).Width + gi;
            }
            float w = (px - x0 - gi) / K;
            if (audit != null && c != Color.Empty) AuditAt(g, s, x + w);
            return w;
        }

        // ---------------------------------------------------------------- shapes
        static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static void Plate(Graphics g, RectangleF r, float rad, Color fill, Color line, float pen = 1f)
        {
            using (GraphicsPath p = Round(r, rad))
            {
                using (Brush b = new SolidBrush(fill)) g.FillPath(b, p);
                if (line != Color.Empty) using (Pen l = new Pen(line, pen)) g.DrawPath(l, p);
            }
        }

        static Color Mix(Color a, Color b, float k)
        {
            return Color.FromArgb((int)(a.A + (b.A - a.A) * k), (int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        }

        // the light a big button throws under itself
        static void Glow(Graphics g, RectangleF r, Color c)
        {
            r.Offset(0, 5);
            for (int i = 9; i >= 1; i--) Plate(g, RectangleF.Inflate(r, i * 2, i * 2), 7 + i * 2, Color.FromArgb(8, c), Color.Empty);
        }

        // a picture built into the exe (src\pics, build.bat), null without it: the page is then plain
        static readonly Dictionary<string, Bitmap> pictures = new Dictionary<string, Bitmap>();
        static Bitmap Picture(string name)
        {
            Bitmap b;
            if (pictures.TryGetValue(name, out b)) return b;
            try
            {
                using (Stream s = typeof(TNPlus).Assembly.GetManifestResourceStream(name))
                    if (s != null) using (Image i = Image.FromStream(s)) b = new Bitmap(i);
            }
            catch { b = null; }
            pictures[name] = b;
            return b;
        }

        // the picture over the whole of r, cut where it is too long
        static void Cover(Graphics g, Bitmap img, RectangleF r)
        {
            if (img == null) { using (Brush b = new SolidBrush(CPanel)) g.FillRectangle(b, r); return; }
            float k = Math.Max(r.Width / img.Width, r.Height / img.Height), w = r.Width / k, h = r.Height / k;
            GraphicsState st = g.Save();
            g.SetClip(r, CombineMode.Intersect);
            g.SmoothingMode = SmoothingMode.None;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);              // (no pale line where the picture ends)
                PointF[] to = { new PointF(r.X, r.Y), new PointF(r.Right, r.Y), new PointF(r.X, r.Bottom) };
                g.DrawImage(img, to, new RectangleF((img.Width - w) / 2, (img.Height - h) / 2, w, h), GraphicsUnit.Pixel, ia);
            }
            g.Restore(st);
        }

        // what lies under a control: the nearest surface above it, at the control's place
        static void PaintBack(Control c, Graphics g)
        {
            int x = c.Left, y = c.Top;
            for (Control p = c.Parent; p != null; x += p.Left, y += p.Top, p = p.Parent)
            {
                Surface s = p as Surface;
                if (s == null) continue;
                g.DrawImageUnscaled(s.Bmp, -x, -y);
                return;
            }
            g.Clear(CBack);
        }

        static Graphics Ready(Graphics g)
        {
            g.ScaleTransform(K, K);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            return g;
        }

        // Drawn through a buffer of Windows' own, then copied: written straight into a bitmap, GDI's letters are blended with
        // black and get a dark edge on anything bright
        static void Onto(Bitmap to, Action<Graphics> draw)
        {
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
            using (BufferedGraphicsContext c = new BufferedGraphicsContext())
            {
                c.MaximumBuffer = new Size(to.Width + 1, to.Height + 1);
                using (BufferedGraphics b = c.Allocate(screen, new Rectangle(Point.Empty, to.Size)))
                {
                    draw(b.Graphics);
                    using (Graphics g = Graphics.FromImage(to)) b.Render(g);
                }
            }
        }

        // ================================================================ the controls
        // a panel drawn once into a picture of its own (Look), which the controls on it take as their background
        class Surface : Panel
        {
            public Action<Graphics> Look;
            Bitmap bmp;
            public Surface() { BackColor = CBack; DoubleBuffered = true; ResizeRedraw = true; }
            public Surface(int x, int y, int w, int h) : this() { Bounds = new Rectangle(x, y, w, h); }
            public Bitmap Bmp
            {
                get
                {
                    if (bmp != null && bmp.Size == ClientSize) return bmp;
                    if (bmp != null) bmp.Dispose();
                    bmp = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height), PixelFormat.Format32bppRgb);
                    Onto(bmp, delegate(Graphics g) {
                        PaintBack(this, g);
                        Ready(g);
                        if (Look != null) Look(g);
                    });
                    return bmp;
                }
            }
            public void Dirty()
            {
                if (bmp != null) bmp.Dispose();
                bmp = null;
                foreach (Control c in Controls) { Surface s = c as Surface; if (s != null) s.Dirty(); }
                Invalidate(true);
            }
            protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.DrawImageUnscaled(Bmp, 0, 0); }
            protected override void Dispose(bool all) { if (all && bmp != null) { bmp.Dispose(); bmp = null; } base.Dispose(all); }
        }

        // a control drawn here. One that acts takes the keyboard too: Tab reaches it, Space or Enter is its click.
        // Tip, Shows: what the page says and which pictures it shows while this one is pointed at (HelpShow)
        abstract class Drawn : Control
        {
            protected bool over, acts;
            public Font F = F13;
            public string Tip, Shows;
            protected Drawn(bool acts)
            {
                this.acts = acts;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, acts);
                TabStop = acts;
                if (acts) Cursor = Cursors.Hand;
            }
            // two quick clicks count for two (a switch, Undo). Not elsewhere: people double-click a button that opens a page
            public void EachClick() { SetStyle(ControlStyles.StandardDoubleClick, false); }
            protected override void WndProc(ref Message m)
            {   // the right and middle buttons press nothing (Windows Forms makes a Click of them too)
                bool other = m.Msg == 0x205 || m.Msg == 0x208 || m.Msg == 0x20C;
                if (other) SetStyle(ControlStyles.StandardClick, false);
                base.WndProc(ref m);
                if (other) SetStyle(ControlStyles.StandardClick, true);
            }
            protected bool Cue { get { return Focused && ShowFocusCues; } }
            protected float W { get { return Width / K; } }       // (its size as at 100 %)
            protected float H { get { return Height / K; } }
            protected abstract void Draw(Graphics g);
            protected override void OnPaint(PaintEventArgs e) { PaintBack(this, e.Graphics); Draw(Ready(e.Graphics)); }
            public void DrawAlone(Bitmap to) { Onto(to, delegate(Graphics g) { PaintBack(this, g); Draw(Ready(g)); }); }   // (the pictures: no window)
            protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); if (Tip != null) HelpShow(this); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
            protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); if (Tip != null && Cue) HelpShow(this); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
            protected override void OnMouseDown(MouseEventArgs e) { if (acts && CanFocus) Focus(); base.OnMouseDown(e); }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (acts && !e.Handled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && e.Modifiers == Keys.None) { e.Handled = true; OnClick(EventArgs.Empty); }
            }
            protected void Ring(Graphics g, RectangleF r, float rad)
            {
                if (Cue) using (GraphicsPath p = Round(r, rad)) using (Pen l = new Pen(Color.FromArgb(200, 255, 255, 255))) g.DrawPath(l, p);
            }
        }

        // a line of text, or several (Wrap); Up: against the bottom of its place
        class Txt : Drawn
        {
            public Color Ink = CText;
            public bool Wrap;
            public Txt() : base(false) { }
            protected override void Draw(Graphics g) { StrIn(g, Text, F, Ink, new RectangleF(0, 0, W, H), Wrap ? TFWrap : TFLeft); }
        }

        // a word that is clicked
        class Link : Drawn
        {
            public Color Ink = CDim;
            public Link() : base(true) { F = F11; }
            protected override void Draw(Graphics g)
            {
                Color c = over ? Mix(Ink, Color.White, 0.45f) : Ink;
                StrIn(g, Text, F, c, new RectangleF(2, 0, W - 2, H), TFLeft);
                if (Cue) using (Pen p = new Pen(c)) g.DrawLine(p, 2, H - 2, 2 + StrW(g, Text, F), H - 2);
            }
        }

        // a page's entry in the left menu
        class Nav : Drawn
        {
            public bool On;
            public Color Accent = CYellow, Idle = Color.FromArgb(142, 166, 158);
            public Nav() : base(true) { }
            protected override void Draw(Graphics g)
            {
                if (On || over || Cue) Plate(g, new RectangleF(0, 0, W - 1, H - 1), 5, On ? Color.FromArgb(18, 38, 31) : Color.FromArgb(17, 34, 31), Color.Empty);
                if (On) Plate(g, new RectangleF(12, (H - 13) / 2f, 4, 13), 2, Accent, Color.Empty);
                StrIn(g, Text, F, On ? Color.White : over || Cue ? CText : Idle, new RectangleF(25, 0, W - 27, H - 1), TFLeft);
            }
        }

        class Btn : Drawn
        {
            public Color Fill = CButton, Line = CButtonLine, Ink = CText;
            public float Radius = 4;
            public Btn() : base(true) { F = F12; }
            protected override void Draw(Graphics g)
            {
                RectangleF r = new RectangleF(0.5f, 0.5f, W - 1, H - 1);
                Plate(g, r, Radius, Enabled ? Fill : Mix(Fill, CBack, 0.5f), Cue ? Color.FromArgb(200, 255, 255, 255) : over && Enabled ? CYellow : Line);
                if (over && Enabled) Plate(g, r, Radius, Color.FromArgb(16, 255, 255, 255), Color.Empty);
                StrIn(g, Text, F, Enabled ? Ink : Mix(Ink, CBack, 0.55f), new RectangleF(3, 0, W - 6, H - 1), TFMid);
            }
        }

        // PLAY; STARTING while the game gets ready, STOP once it runs. A label that is too long takes smaller letters
        class Big : Drawn
        {
            public Color Fill = CYellow, Inks = CInk;
            public bool Arrow, Stop, Busy;
            public string StopText = "", BusyText = "";
            public Big() : base(true) { F = F25b; }
            protected override void Draw(Graphics g)
            {
                bool prep = Busy && !Stop;
                Color f = Stop ? Color.FromArgb(14, 26, 24) : prep ? Mix(Fill, CBack, 0.45f) : Fill, ink = Stop ? Color.White : prep ? CText : Inks;
                if (over) f = Mix(f, Color.White, Stop || prep ? 0.06f : 0.12f);
                Plate(g, new RectangleF(0.5f, 0.5f, W - 1, H - 1), 6, f, Stop || prep ? Fill : Cue ? Color.White : Color.Empty, 1.5f);
                if (Cue && (Stop || prep)) Ring(g, new RectangleF(3, 3, W - 6, H - 6), 4);
                string t = Stop ? StopText : prep ? BusyText : Text;
                float icon = Stop || (Arrow && !prep) ? 34 : 0, tw = 0;
                Font fn = F;
                foreach (Font o in new[] { F, F20b, F17b, F15b, F13 })
                {
                    if (o != F && o.Height > F.Height) continue;
                    fn = o; tw = Spaced(g, t, fn, Color.Empty, 0, 0, 1f);
                    if (tw + icon <= W - 16) break;
                }
                float x = (W - tw - icon) / 2f, cy = H / 2f;
                using (Brush b = new SolidBrush(Stop ? Fill : ink))
                    if (Stop) g.FillRectangle(b, x + 2, cy - 7, 14, 14);
                    else if (icon > 0) g.FillPolygon(b, new[] { new PointF(x + 2, cy - 9), new PointF(x + 17, cy), new PointF(x + 2, cy + 9) });
                Spaced(g, t, fn, ink, x + icon, cy - fn.Height / K / 2f, 1f);
            }
        }

        // a preset: its name and a line under it
        class PresetTile : Drawn
        {
            public string Line;
            public bool On;
            public PresetTile() : base(true) { }
            protected override void Draw(Graphics g)
            {
                RectangleF r = new RectangleF(0.5f, 0.5f, W - 1, H - 1);
                Plate(g, r, 5, On ? COff : over ? Color.FromArgb(20, 38, 34) : CCard, Color.Empty);
                using (GraphicsPath p = Round(r, 5))
                {
                    GraphicsState st = g.Save();
                    g.SetClip(p);
                    using (Brush b = new SolidBrush(On ? CYellow : CLine)) g.FillRectangle(b, 0, 0, 4, H);
                    g.Restore(st);
                    using (Pen l = new Pen(Cue ? Color.White : On ? CYellow : over ? Mix(CLine, Color.White, 0.25f) : CLine)) g.DrawPath(l, p);
                }
                StrIn(g, Text, F15b, On || over ? Color.White : CText, new RectangleF(11, 7, W - 13, 20), TFLeft);
                StrIn(g, Line, F11, CSoft, new RectangleF(11, 28, W - 14, H - 29), TFWrap);
            }
        }

        // a switch: its name on the left (Em: a dim word after it, New: a badge), the pill on the right
        class Switch : Drawn
        {
            bool on;
            public string Em, New;
            public event EventHandler Changed;
            public Switch() : base(true) { EachClick(); }
            public bool Checked
            {
                get { return on; }
                set { if (on == value) return; on = value; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
            }
            protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
            protected override void Draw(Graphics g)
            {
                StrIn(g, Text, F, Enabled ? CText : Mix(CText, CBack, 0.55f), new RectangleF(0, 0, W - 36, H), TFLeft);
                float x = StrW(g, Text, F) + 8;
                if (Em != null) StrIn(g, Em, F11, CDim, new RectangleF(x, 1, Math.Max(0, W - 36 - x), H), TFLeft);
                if (New != null)
                {
                    float w = StrW(g, New, F10b) + 10;
                    if (audit != null && x + w > W - 34) AuditSay("badge over the pill: " + Text);
                    Plate(g, new RectangleF(x, (H - 14) / 2f, w, 14), 3, CNew, Color.Empty);
                    StrIn(g, New, F10b, Color.FromArgb(21, 20, 15), new RectangleF(x, (H - 14) / 2f, w, 14), TFMid);
                }
                RectangleF r = new RectangleF(W - 32, (H - 16) / 2f, 30, 16);
                Color fill = on ? CYellow : over ? Mix(COff, CKnob, 0.25f) : COff, knob = on ? Color.White : CKnob;
                if (!Enabled) { fill = Mix(fill, CBack, 0.6f); knob = Mix(knob, CBack, 0.55f); }
                Plate(g, r, 8, fill, Color.Empty);
                using (Brush b = new SolidBrush(knob)) g.FillEllipse(b, r.X + (on ? 16 : 2), r.Y + 2, 12, 12);
                Ring(g, RectangleF.Inflate(r, 1.5f, 1.5f), 9.5f);
            }
        }

        // one of a few, side by side, each as wide as its word. Fit gives it its width and keeps its right edge
        class Seg : Drawn
        {
            public string[] Items = new string[0];
            int sel;
            float[] at = { 0 };
            public event EventHandler Changed;
            public Seg() : base(true) { F = F11; }
            public int Selected
            {
                get { return sel; }
                set { value = Math.Max(0, Math.Min(Items.Length - 1, value)); if (sel == value) return; sel = value; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
            }
            public void Fit(int right)
            {
                at = new float[Items.Length + 1];
                using (Bitmap b = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(b))
                    for (int i = 0; i < Items.Length; i++) at[i + 1] = at[i] + (float)Math.Ceiling(StrW(g, Items[i], F)) + 18;
                Width = (int)Math.Ceiling(at[Items.Length]) + 1;
                Left = right - Width;
            }
            protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Left) Selected = sel - 1;
                else if (e.KeyCode == Keys.Right) Selected = sel + 1;
            }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left) for (int i = Items.Length - 1; i >= 0; i--) if (e.X / K >= at[i]) { Selected = i; break; }
            }
            protected override void Draw(Graphics g)
            {
                RectangleF r = new RectangleF(0.5f, 0.5f, W - 1, H - 1);
                using (GraphicsPath p = Round(r, 4))
                {
                    GraphicsState st = g.Save();
                    g.SetClip(p);
                    using (Brush b = new SolidBrush(CButton)) g.FillRectangle(b, r);
                    if (sel < Items.Length) using (Brush b = new SolidBrush(CYellow)) g.FillRectangle(b, at[sel], 0, at[sel + 1] - at[sel] + 1, H);
                    g.Restore(st);
                    using (Pen l = new Pen(Cue ? Color.FromArgb(200, 255, 255, 255) : CButtonLine)) g.DrawPath(l, p);
                }
                for (int i = 0; i < Items.Length; i++)
                    StrIn(g, Items[i], F, i == sel ? CInk : CSoft, new RectangleF(at[i], 0, at[i + 1] - at[i], H - 1), TFMid);
            }
        }

        // a slider: the mouse, or the arrow keys
        class Slide : Drawn
        {
            public int Minimum, Maximum = 10;
            int val;
            public event EventHandler Changed;
            public Slide() : base(true) { }
            public int Value
            {
                get { return val; }
                set { value = Math.Max(Minimum, Math.Min(Maximum, value)); if (val == value) return; val = value; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
            }
            void At(int x) { Value = Minimum + (int)Math.Round((x / K - 6) * (Maximum - Minimum) / (double)Math.Max(1, W - 12)); }
            protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Left) Value = val - 1;
                else if (e.KeyCode == Keys.Right) Value = val + 1;
                else if (e.KeyCode == Keys.Home) Value = Minimum;
                else if (e.KeyCode == Keys.End) Value = Maximum;
            }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) At(e.X); }
            protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (e.Button == MouseButtons.Left) At(e.X); }
            protected override void Draw(Graphics g)
            {
                float cy = H / 2f, x = 6 + (W - 12) * (val - Minimum) / (float)Math.Max(1, Maximum - Minimum);
                Plate(g, new RectangleF(6, cy - 2, W - 12, 4), 2, COff, Color.Empty);
                if (x > 10) Plate(g, new RectangleF(6, cy - 2, x - 6, 4), 2, CYellow, Color.Empty);
                using (Brush b = new SolidBrush(Color.White)) g.FillEllipse(b, x - 6, cy - 6, 12, 12);
                if (Cue) using (Pen l = new Pen(CYellow, 1.5f)) g.DrawEllipse(l, x - 8, cy - 8, 16, 16);
            }
        }

        // a list that drops down (Caption: the big one of the Play page, its name over its value)
        class Drop : Drawn
        {
            public List<string> Items = new List<string>();
            public string Caption;
            public int Rows = 12;
            public int[] Gaps = new int[0];                       // (the lines that begin a new group: a thin rule over them)
            int sel;
            public event EventHandler Changed;
            public Drop() : base(true) { F = F12; }
            public int Selected
            {
                get { return sel; }
                set { value = Math.Max(0, Math.Min(Items.Count - 1, value)); if (sel == value) { Invalidate(); return; } sel = value; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
            }
            public void Peek(int i) { sel = i; }                  // (the audit: another line shown, nothing changed)
            protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Up && !e.Alt) Selected = sel - 1;
                else if (e.KeyCode == Keys.Down && !e.Alt) Selected = sel + 1;
                else if (e.KeyCode == Keys.F4 || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Down) { e.Handled = true; OnClick(EventArgs.Empty); }
            }
            protected override void OnClick(EventArgs e)
            {
                base.OnClick(e);
                Popup(this, Items, sel, Rows, Gaps, delegate(int i) { Selected = i; });
            }
            protected override void Draw(Graphics g)
            {
                string t = sel < Items.Count ? Items[sel] : "";
                bool big = Caption != null;
                Plate(g, new RectangleF(0.5f, 0.5f, W - 1, H - 1), big ? 6 : 4, big ? CCard : CButton, Cue ? Color.FromArgb(200, 255, 255, 255) : over ? CYellow : CButtonLine);
                if (big)
                {
                    Spaced(g, Caption, F10, CSoft, 11, 7, 1f);
                    StrIn(g, t, F13, Enabled ? CText : CDim, new RectangleF(11, 22, W - 34, 22), TFLeft);
                }
                else StrIn(g, t, F, Enabled ? CText : CDim, new RectangleF(8, 0, W - 26, H - 1), TFLeft);
                float x = W - (big ? 16 : 12), y = big ? 33 : H / 2f;
                using (Pen p = new Pen(CText, 1.6f)) g.DrawLines(p, new[] { new PointF(x - 4, y - 2), new PointF(x, y + 2), new PointF(x + 4, y - 2) });
            }
        }

        // the list under a control: the mouse, or the arrows and Enter; Esc or a click elsewhere closes it
        static void Popup(Control anchor, IList<string> items, int selected, int rows, int[] gaps, Action<int> picked)
        {
            int rowH = S(24), width = anchor.Width;
            foreach (string s in items) width = Math.Max(width, TextRenderer.MeasureText(s, F13, new Size(8000, 200), TF).Width + S(18 + (items.Count > rows ? 18 : 0)));
            width = Math.Min(width, Screen.FromControl(anchor).WorkingArea.Width - S(8));
            ListBox lb = new ListBox { DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = rowH, BorderStyle = BorderStyle.None, BackColor = CButton, ForeColor = CText,
                IntegralHeight = false, Font = F13, Size = new Size(width - 2, Math.Min(items.Count, rows) * rowH), Cursor = Cursors.Hand };
            foreach (string s in items) lb.Items.Add(s);
            if (selected >= 0 && selected < items.Count) lb.SelectedIndex = selected;
            lb.DrawItem += delegate(object o, DrawItemEventArgs e) {
                bool on = (e.State & DrawItemState.Selected) != 0;
                using (Brush b = new SolidBrush(on ? Color.FromArgb(30, 62, 56) : CButton)) e.Graphics.FillRectangle(b, e.Bounds);
                if (e.Index < 0) return;
                if (Array.IndexOf(gaps, e.Index) >= 0) using (Pen p = new Pen(CButtonLine)) e.Graphics.DrawLine(p, e.Bounds.X, e.Bounds.Y, e.Bounds.Right, e.Bounds.Y);
                e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                TextRenderer.DrawText(e.Graphics, (string)lb.Items[e.Index], F13, new Rectangle(e.Bounds.X + S(8), e.Bounds.Y, e.Bounds.Width - S(10), e.Bounds.Height), on ? Color.White : CText, TFLeft);
            };
            ToolStripControlHost host = new ToolStripControlHost(lb) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = lb.Size };
            ToolStripDropDown dd = new ToolStripDropDown { Padding = new Padding(1), Margin = Padding.Empty, BackColor = CButtonLine, DropShadowEnabled = false };
            dd.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
            dd.Items.Add(host);
            bool done = false;
            Action<int> pick = delegate(int i) { if (done || i < 0) return; done = true; dd.Close(); picked(i); };
            lb.MouseMove += delegate(object o, MouseEventArgs e) { int i = lb.IndexFromPoint(e.Location); if (i >= 0 && i != lb.SelectedIndex) lb.SelectedIndex = i; };
            lb.MouseUp += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) pick(lb.IndexFromPoint(e.Location)); };
            lb.PreviewKeyDown += delegate(object o, PreviewKeyDownEventArgs e) { if (e.KeyCode == Keys.Enter) e.IsInputKey = true; };
            lb.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = e.SuppressKeyPress = true; pick(lb.SelectedIndex); } };
            dd.Opened += delegate { DarkScroll(lb); lb.Focus(); };
            dropped = true;
            dd.Closed += delegate { dropped = false; if (anchor.CanFocus) anchor.Focus(); };
            dd.Show(anchor, new Point(0, anchor.Height + S(2)));
        }

        static void DarkScroll(Control c) { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } }

        class DarkColors : ProfessionalColorTable
        {
            public override Color MenuBorder { get { return CButtonLine; } }
            public override Color ToolStripDropDownBackground { get { return CButton; } }
        }

        // a status light and its words, on one line or two, against the bottom of its place
        class LedLine : Drawn
        {
            public Color On = CLedOff;
            public LedLine() : base(false) { }
            protected override void Draw(Graphics g)
            {
                float h = Math.Min(H, WrapH(g, Text, F, W - 18)), line = F.Height / K, top = H - h;
                using (Brush b = new SolidBrush(On)) g.FillEllipse(b, 1, top + line / 2 - 4, 8, 8);
                StrIn(g, Text, F, CText, new RectangleF(18, top, W - 18, H - top), TFWrap);
            }
        }

        // the light of the stable version, or of the beta: yellow all over when there is something newer to get, green when
        // up to date, dark when there is nothing to say. With an address, the click opens it (the way back from a beta too)
        class Lamp : Drawn
        {
            public int Light;                       // 0 off, 1 green, 2 yellow (Channels)
            public string Url;
            public Lamp() : base(true) { F = F13; }
            public void Say(int light, string text, string url, string help)
            {
                Light = light; Url = url; Tip = help; Text = text;
                Cursor = url != null ? Cursors.Hand : Cursors.Default;
                TabStop = url != null;
                Invalidate();
                if (over) HelpShow(this);           // (the answer came while the mouse was on it)
            }
            protected override void OnClick(EventArgs e) { base.OnClick(e); if (Url != null) Open(Url); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); HelpShow(null); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); HelpShow(null); }
            protected override void Draw(Graphics g)
            {
                bool lit = Light == 2, act = Url != null;
                Color fill = lit ? CNew : Light == 1 ? Color.FromArgb(14, 46, 26) : act ? CButton : CPanel, edge = lit ? CNew : Light == 1 ? CGreen : act ? CDim : CButtonLine;
                if (over && act) fill = Mix(fill, Color.White, lit ? 0.25f : 0.10f);
                Plate(g, new RectangleF(0.5f, 0.5f, W - 1, H - 1), 5, fill, Cue || over && act ? Color.White : edge);
                using (Brush b = new SolidBrush(lit ? CInk : Light == 1 ? CGreen : CKnob)) g.FillEllipse(b, 12, H / 2 - 5, 10, 10);
                StrIn(g, Text, F, lit ? CInk : Light == 1 || act ? Color.White : CSoft, new RectangleF(30, 0, W - 34, H - 1), TFLeft);
            }
        }

        // the game's folder: STEAM, GOG or OTHER and its language, then where it is
        class GameLine : Drawn
        {
            public string Kind = "", Dir = "";
            public bool Bad;
            public GameLine() : base(true) { F = F12; }
            protected override void Draw(Graphics g)
            {
                float x = 0;
                if (Kind != "")
                {
                    float w = Spaced(g, Kind, F10b, Color.Empty, 0, 0, 1f) + 14;
                    Plate(g, new RectangleF(0.5f, H / 2 - 9, w, 18), 3, Bad ? Color.FromArgb(70, 24, 20) : Color.FromArgb(58, 42, 8), Bad ? CRed : Color.FromArgb(109, 82, 21));
                    Spaced(g, Kind, F10b, Bad ? Color.White : CYellow, 7.5f, H / 2 - F10b.Height / K / 2, 1f);
                    x = w + 11;
                }
                StrIn(g, Dir, F, over || Cue ? Color.White : CText, new RectangleF(x, 0, W - x, H - 1), Bad ? TFLeft : TFPath);
            }
        }

        // the four small pictures of the Uplink page
        class Thumb : Drawn
        {
            public Bitmap Img;
            public bool On;
            public Thumb() : base(true) { }
            protected override void Draw(Graphics g)
            {
                Cover(g, Img, new RectangleF(0, 0, W, H));
                using (Pen p = new Pen(On || Cue ? Color.White : over ? CYellow : CButtonLine, On ? 2f : 1f)) g.DrawRectangle(p, 0.5f, 0.5f, W - 1.5f, H - 1.5f);
            }
        }

        // ---------------------------------------------------------------- small builders
        // a card: its title, and a dim word after it (hint: asked for at each drawing)
        static Surface Card(Control on, string title, Func<string> hint, int y, int h)
        {
            Surface c = new Surface(18, y, CARD_W, h);
            c.Look = delegate(Graphics g) {
                Plate(g, new RectangleF(0.5f, 0.5f, CARD_W - 1, h - 1), 7, CCard, CLine);
                float tw = Spaced(g, title, F10b, CYellow, 13, 11, 1.2f);
                string s = hint != null ? hint() : null;
                if (s != null) StrIn(g, s, F11, CDim, new RectangleF(13 + tw + 10, 9, CARD_W - 13 - 13 - tw - 10, 16), TFLeft);
            };
            on.Controls.Add(c);
            return c;
        }

        static Btn Button(Control on, string text, int x, int y, int w, int h, Action click)
        {
            Btn b = new Btn { Text = text, Bounds = new Rectangle(x, y, w, h) };
            if (click != null) b.Click += delegate { click(); };
            on.Controls.Add(b);
            return b;
        }

        // as wide as its words need: the width of a button that says this
        static int WidthOf(string text, Font f, int around)
        {
            using (Bitmap b = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(b)) return (int)Math.Ceiling(StrW(g, text, f)) + around;
        }

        // buttons one after the other, each as wide as its words; returns them
        static List<Btn> ButtonRow(Control on, int x, int y, int h, params object[] textAndClick)
        {
            List<Btn> l = new List<Btn>();
            for (int i = 0; i < textAndClick.Length; i += 2)
            {
                string t = (string)textAndClick[i];
                Btn b = Button(on, t, x, y, WidthOf(t, F12, 26), h, (Action)textAndClick[i + 1]);
                if (audit != null && b.Right > on.Width - 8) AuditSay("button past the edge: " + t);
                x = b.Right + 9;
                l.Add(b);
            }
            return l;
        }

        // a window's title bar in our colours (Windows 10 and 11; elsewhere nothing happens)
        static void DarkBar(Form f)
        {
            EventHandler set = delegate {
                try
                {
                    int on = 1, back = CBack.R | CBack.G << 8 | CBack.B << 16, ink = CText.R | CText.G << 8 | CText.B << 16, edge = CLine.R | CLine.G << 8 | CLine.B << 16;
                    if (DwmSetWindowAttribute(f.Handle, 20, ref on, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref on, 4);
                    DwmSetWindowAttribute(f.Handle, 35, ref back, 4);
                    DwmSetWindowAttribute(f.Handle, 36, ref ink, 4);
                    DwmSetWindowAttribute(f.Handle, 34, ref edge, 4);
                }
                catch { }
            };
            f.HandleCreated += set;
        }

        // ---------------------------------------------------------------- a question or a word to read, in our colours. True:
        // the first button. no = null: that one alone. Esc and the cross are the last button
        static bool Ask(string title, string text, string yes, string no)
        {
            using (Form d = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                BackColor = CBack, Font = F13, StartPosition = form != null && form.Visible ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen })
            {
                Surface p = AskFace(text, yes, no, delegate(bool r) { d.DialogResult = r ? DialogResult.Yes : DialogResult.No; });
                d.ClientSize = p.Size;
                d.Controls.Add(p);
                DarkBar(d);
                try { if (form != null) d.Icon = form.Icon; } catch { }
                d.KeyPreview = true;
                d.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) d.DialogResult = no == null ? DialogResult.Yes : DialogResult.No; };
                d.Shown += delegate { foreach (Control c in p.Controls) if (c is Btn) { c.Focus(); break; } };
                DialogResult said = form != null && form.Visible ? d.ShowDialog(form) : d.ShowDialog();
                return said == DialogResult.Yes;
            }
        }

        // the inside of it, at the screen's scale already
        static Surface AskFace(string text, string yes, string no, Action<bool> answer)
        {
            const int W = 420, PAD = 22;
            int h;
            using (Bitmap b = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(b)) h = (int)Math.Ceiling(WrapH(g, text, F13, W - 2 * PAD)) + 2;
            Surface p = new Surface(0, 0, W, PAD + h + 18 + 30 + 16);
            p.Look = delegate(Graphics g) { g.Clear(CPanel); };
            p.Controls.Add(new Txt { Text = text, Wrap = true, Bounds = new Rectangle(PAD, PAD, W - 2 * PAD, h) });
            int wn = no == null ? 0 : Math.Max(90, WidthOf(no, F12, 26)), wy = Math.Max(90, WidthOf(yes, F12, 26)), x = W - PAD - wn - (wn > 0 ? 9 : 0) - wy;
            Btn y = Button(p, yes, x, PAD + h + 18, wy, 30, delegate { answer(true); });
            y.Fill = CYellow; y.Line = CYellow; y.Ink = CInk;
            if (no != null) Button(p, no, W - PAD - wn, PAD + h + 18, wn, 30, delegate { answer(false); });
            ScaleTree(p);
            p.Size = new Size(S(W), S(p.Height));
            return p;
        }
    }
}
