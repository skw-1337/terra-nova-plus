// Terra Nova Plus - the launcher window (WinForms, .NET Framework 4, nothing to install), in the colours of
// the game's cockpit: dark teal panels with bevelled edges, blue tabs, amber text, LED-style switches and the
// orange buttons of the loadout screens. Same settings and same flow as the console menu in TNPlus.cs:
// GuiMenu() returns true to run the tool (game launched or attach mode) and false to quit. --console keeps
// the old text menu.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static partial class TNPlus
{
    // cockpit palette (from the game's HUD)
    static readonly Color TBack = Color.FromArgb(9, 17, 16), TPanel = Color.FromArgb(22, 41, 38), TPanelHi = Color.FromArgb(78, 134, 120), TPanelLo = Color.FromArgb(4, 10, 9);
    static readonly Color TText = Color.FromArgb(214, 226, 220), TDim = Color.FromArgb(122, 150, 142), TAmber = Color.FromArgb(240, 178, 48);
    static readonly Color TTab = Color.FromArgb(38, 76, 178), TLed = Color.FromArgb(56, 214, 92), TLedOff = Color.FromArgb(40, 58, 54), TRed = Color.FromArgb(236, 72, 60);
    static readonly Color TOrange = Color.FromArgb(214, 122, 28), TField = Color.FromArgb(12, 26, 24);
    static Font TFont, TSmall, TBold, TTitle, TTitle2, TMono, TKey, THead;

    static Label guiHelp, guiWarn, guiPreset, guiKeys, lastBadge;
    static Panel guiBody;                           // the page above the readout and the buttons: it scrolls when the screen is too small for the window
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string ids);
    static Rectangle guiTestArea;                   // tests: this working area instead of the screen's
    static readonly List<KeyValuePair<Label, int>> keyBadges = new List<KeyValuePair<Label, int>>();
    static int rebindKey = -1;                      // KEY_WHAT index waiting for its new key, -1 none
    static GameKey rebindGame = null;               // game command waiting for its new key
    static GameKey mouseGame = null;                // game command waiting for its mouse bind
    static int mouseTool = -1;                      // tool action waiting for its mouse bind
    static readonly List<KeyValuePair<Label, GameKey>> mouseBadges = new List<KeyValuePair<Label, GameKey>>();
    static readonly List<KeyValuePair<Label, int>> mouseToolBadges = new List<KeyValuePair<Label, int>>();
    static readonly List<KeyValuePair<Label, GameKey>> gameBadges = new List<KeyValuePair<Label, GameKey>>();
    static readonly List<Control> setPage = new List<Control>();
    static Panel kbPage;
    static Sel cbLayout;
    static Label tabSet, tabKeys;
    [DllImport("user32.dll")] static extern short GetKeyState(int vk);
    static Func<int, bool> ModDown = delegate(int vk) { return GetKeyState(vk) < 0; };   // (Shift, Ctrl or Alt held; the tests answer for the keyboard)

    // a purple key badge: a click waits for the next key pressed (Esc cancels), stored as its scancode
    static void KeyBadge(Label b, int key)
    {
        keyBadges.Add(new KeyValuePair<Label, int>(b, key));
        b.Cursor = Cursors.Hand;
        b.MouseEnter += delegate { if (rebindKey < 0) guiHelp.Text = "> click to change the " + KEY_WHAT[key] + " key"; };
        b.Click += delegate
        {
            rebindGame = null; mouseGame = null; mouseTool = -1;
            rebindKey = rebindKey == key ? -1 : key;
            GuiRefresh();
            guiHelp.Text = rebindKey < 0 ? "> unchanged" : "> press the new " + KEY_WHAT[key] + " key (Esc cancels)";
        };
    }

    const string BIND_HELP = "a mouse button (middle, side), the wheel, PgUp / PgDn, Home / End or Ins / Del";

    class KeyCatcher : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            if (mouseGame != null || mouseTool >= 0) return MouseCatch(ref m);
            if (m.Msg == 0x20A && guiBody != null && guiBody.AutoScroll && Form.ActiveForm == guiBody.FindForm())
            {   // WM_MOUSEWHEEL: the page scrolls wherever the focus is (it is on the buttons under it at first)
                Point at = guiBody.AutoScrollPosition;
                guiBody.AutoScrollPosition = new Point(-at.X, -at.Y - (short)((m.WParam.ToInt64() >> 16) & 0xFFFF) / 2);
                return true;
            }
            if ((rebindKey < 0 && rebindGame == null) || (m.Msg != 0x100 && m.Msg != 0x104)) return false;   // WM_(SYS)KEYDOWN
            long lp = m.LParam.ToInt64();
            int vk = (int)m.WParam.ToInt64(), scan = (int)((lp >> 16) & 0xFF);
            bool ext = ((lp >> 24) & 1) != 0;
            if (vk == 0x10 || vk == 0x11 || vk == 0x12 || (vk >= 0xA0 && vk <= 0xA5))
            {
                // a modifier: wait for the key. Shift pressed for the bound: its own key, the bound goes back on it
                if (rebindGame == null || rebindGame.Id != "bound" || !(vk == 0x10 || vk == 0xA0 || vk == 0xA1)) return true;
                scan = 0x2A; ext = false;
            }
            string msg;
            if (vk == 0x1B) msg = "unchanged";
            else if (rebindGame != null)
            {
                int mods = 0, n = 0;
                if (ModDown(0x10)) { mods = 1; n++; }
                if (ModDown(0x11)) { mods = 2; n++; }
                if (ModDown(0x12)) { mods = 3; n++; }
                msg = n > 1 ? "one modifier at most (Alt, Ctrl or Shift): try again" : AssignGameKey(rebindGame, scan, mods, ext);
            }
            else msg = AssignToolKey(rebindKey, scan, ext);
            rebindKey = -1; rebindGame = null;
            SaveSettings();
            GuiRefresh();
            guiHelp.Text = "> " + msg;
            return true;
        }
    }

    // waiting for a second bind: middle click, side buttons, wheel or a free extended key (PgUp...); Backspace
    // removes, Esc cancels (left / right clicks go on)
    static bool MouseCatch(ref Message m)
    {
        int b = -1;
        long wp = m.WParam.ToInt64();
        if (m.Msg == 0x207) b = 1;                                          // WM_MBUTTONDOWN
        else if (m.Msg == 0x20B) b = ((wp >> 16) & 0xFFFF) == 1 ? 2 : 3;    // WM_XBUTTONDOWN
        else if (m.Msg == 0x20A) b = (short)((wp >> 16) & 0xFFFF) > 0 ? 4 : 5;   // WM_MOUSEWHEEL
        else if (m.Msg == 0x208 || m.Msg == 0x20C) return true;           // their button up
        else if (m.Msg == 0x100 || m.Msg == 0x104)
        {
            int vk = (int)wp;
            bool ext = ((m.LParam.ToInt64() >> 24) & 1) != 0;
            int k = ext ? Array.IndexOf(BIND_VK, vk, BIND_KEYS) : -1;      // the keypad's keys (not extended) don't count
            if (k >= BIND_KEYS) b = k;
            else if (ext && vk >= 0x25 && vk <= 0x28) { guiHelp.Text = "> the arrows are the game's own (forward, back, turn): pick another one"; return true; }
            else if (vk == 0x08) b = 0;                                     // Backspace
            else if (vk == 0x1B) { mouseGame = null; mouseTool = -1; GuiRefresh(); guiHelp.Text = "> unchanged"; return true; }
            else if (vk == 0x10 || vk == 0x11 || vk == 0x12) return true;   // left modifiers: wait
            else { guiHelp.Text = "> " + BIND_HELP + "; Backspace removes, Esc cancels"; return true; }
        }
        if (b < 0) return false;
        string msg = AssignMouse(mouseGame, mouseTool, b);
        mouseGame = null; mouseTool = -1;
        SaveSettings(); GuiRefresh();
        guiHelp.Text = "> " + msg;
        return true;
    }

    static Label MouseBadge(Panel p, int y, GameKey g, int tool)
    {
        Label b = new Label(); b.AutoSize = false; b.TextAlign = ContentAlignment.MiddleCenter; b.Font = TKey; b.Cursor = Cursors.Hand;
        b.Size = new Size(30, 17); b.Location = new Point(p.Width - 40, y); p.Controls.Add(b); b.BringToFront();
        if (g != null) mouseBadges.Add(new KeyValuePair<Label, GameKey>(b, g)); else mouseToolBadges.Add(new KeyValuePair<Label, int>(b, tool));
        b.MouseEnter += delegate
        {
            if (rebindKey >= 0 || rebindGame != null || mouseGame != null || mouseTool >= 0) return;
            int mb = g != null ? g.Mouse : ToolMouse[tool];
            guiHelp.Text = "> " + (g != null ? g.Name.ToLowerInvariant() : KEY_WHAT[tool]) + (mb > 0 ? ": " + MOUSE_LONG[mb] + " too" : ": no second bind") +
                ". Click, then " + BIND_HELP + " (Backspace removes)";
        };
        b.Click += delegate
        {
            bool same = g != null ? mouseGame == g : mouseTool == tool;
            rebindKey = -1; rebindGame = null;
            mouseGame = same ? null : g; mouseTool = same || g != null ? -1 : tool;
            GuiRefresh();
            guiHelp.Text = mouseGame == null && mouseTool < 0 ? "> unchanged" : "> " + BIND_HELP + " for " +
                (g != null ? g.Name.ToLowerInvariant() : KEY_WHAT[tool]) + " (Backspace removes, Esc cancels)";
        };
        return b;
    }

    // a key of the game's commands on the KEYBOARD page
    static void GameBadge(Label b, GameKey g)
    {
        gameBadges.Add(new KeyValuePair<Label, GameKey>(b, g));
        b.Cursor = g.Fixed ? Cursors.Default : Cursors.Hand;
        b.MouseEnter += delegate
        {
            if (rebindKey >= 0 || rebindGame != null) return;
            guiHelp.Text = "> " + g.Name.ToLowerInvariant() + ": " + (g.Sc == 0 ? "no key" : ChordName(g.Sc, g.Mod)) +
                (g.Moved ? " (the game: " + ChordName(g.OwnSc, g.OwnMod) + ")" : "") + (g.Fixed ? ", can't be changed" : g.Sc == 0 ? ", click to give it one" : ", click to change it");
        };
        b.Click += delegate
        {
            if (g.Fixed) return;
            rebindKey = -1; mouseGame = null; mouseTool = -1;
            rebindGame = rebindGame == g ? null : g;
            GuiRefresh();
            guiHelp.Text = rebindGame == null ? "> unchanged" : g.Id == "bound" ? "> press the key to hold for bounding, a key alone; Shift puts it back on Shift (Esc cancels)"
                : "> press the new key for " + g.Name.ToLowerInvariant() + ", alone or with Alt, Ctrl or Shift (Esc cancels)";
        };
    }

    static Label KeyRow(Panel p, string name, int y)
    {
        Lbl(p, char.ToUpperInvariant(name[0]) + name.Substring(1), 10, y + 1, TSmall, TAmber);
        Label b = new Label(); b.AutoSize = false; b.TextAlign = ContentAlignment.MiddleCenter; b.Font = TKey;
        b.Size = new Size(30, 17); b.Location = new Point(p.Width - 74, y); p.Controls.Add(b);
        b.BringToFront();                           // over the end of a long name, never under it
        return b;
    }

    // KEYBOARD page: the game's commands in 4 columns, the tool's keys, reset
    static void BuildKeysPage(Panel page)
    {
        int[] cw = { 166, 188, 206, page.Width - 3 * 8 - 166 - 188 - 206 };   // SQUAD: long names with ALT+, a mouse column
        string[][] cols = { new[] { "MOVEMENT", "WEAPONS" }, new[] { "VIEW", "MAP" }, new[] { "SQUAD" }, new[] { "DRONE", "SYSTEM", "TOOL" } };
        for (int c = 0; c < 4; c++)
        {
            int x = 0, y = 0;
            for (int k = 0; k < c; k++) x += cw[k] + 8;
            foreach (string grp in cols[c])
            {
                bool tool = grp == "TOOL";
                List<GameKey> keys = GameKeys.FindAll(g => g.Group == grp);
                int rows = tool ? KEY_WHAT.Length : keys.Count;
                Panel p = Pane(page, tool ? "TERRA NOVA PLUS" : grp, x, y, cw[c], 48 + rows * 18 + 6);
                // over the two columns of badges, under the pane's name: which is the keyboard's key, which the mouse's second bind
                Label hk = Lbl(p, "KEY", 0, 0, THead, TDim), hm = Lbl(p, "MOUSE", 0, 0, THead, TDim);
                hk.AutoSize = hm.AutoSize = false; hk.Size = hm.Size = new Size(42, 12);
                hk.TextAlign = ContentAlignment.MiddleRight; hk.Location = new Point(p.Width - 44 - 42, 34);
                hm.TextAlign = ContentAlignment.MiddleCenter; hm.Location = new Point(p.Width - 46, 34);
                int ry = 48;
                if (tool) for (int i = 0; i < KEY_WHAT.Length; i++) { KeyBadge(KeyRow(p, KEY_WHAT[i], ry), i); MouseBadge(p, ry, null, i); ry += 18; }
                else foreach (GameKey g in keys)
                {
                    GameBadge(KeyRow(p, g.Name, ry), g);
                    if (!g.Fixed) MouseBadge(p, ry, g, -1);
                    ry += 18;
                }
                y += p.Height + 8;
            }
            if (c == 2)                             // under SQUAD, the shortest column
            {
                int ly = page.Height - 64;
                Lbl(page, "LAYOUT", x + 2, ly + 6, TSmall, TAmber);
                cbLayout = new Sel(); cbLayout.Items = LAYOUT_NAMES; cbLayout.CycleMax = LAYOUT_COUNT - 1;
                cbLayout.Location = new Point(x + 64, ly); cbLayout.Size = new Size(cw[c] - 64, CTL_H); page.Controls.Add(cbLayout);
                cbLayout.MouseEnter += delegate
                {
                    guiHelp.Text = "> GAME: the game's own keys. The others: move on WASD / ZQSD (S back, X stop), letter shortcuts (M map, P pause, ALT+A attack...) follow your keyboard's letters. Yours: " + LAYOUT_NAMES[DetectLayout()];
                };
                cbLayout.Changed += delegate
                {
                    if (guiBusy || cbLayout.Index >= LAYOUT_COUNT) return;
                    int l = cbLayout.Index;
                    ApplyLayout(l); rebindKey = -1; rebindGame = null; SaveSettings(); GuiRefresh();
                    List<string> moved = new List<string>();
                    foreach (GameKey g in GameKeys) if (g.Changed) moved.Add(g.Name.ToLowerInvariant() + " " + ChordName(g.Sc, g.Mod));
                    guiHelp.Text = "> " + LAYOUT_NAMES[l] + ": " + (moved.Count == 0 ? "the game's own keys" : string.Join(", ", moved.ToArray()));
                };
                Button r = Btn(page, "RESET ALL KEYS", x, page.Height - 30, cw[c], 28, false);
                r.Click += delegate
                {
                    ResetKeys(); rebindKey = -1; rebindGame = null; mouseGame = null; mouseTool = -1; SaveSettings(); GuiRefresh();
                    guiHelp.Text = "> every key back to its default (the tool's: " + KeyName(ScanFreelook) + " " + KeyName(ScanNoclip) + " " +
                        KeyName(ScanDistance) + " " + KeyName(ScanStereo) + ")";
                };
            }
        }
    }

    static void PaintMouseBadge(Label b, int m, bool wait)
    {
        b.Text = wait ? "?" : m > 0 ? MOUSE_NAMES[m] : "+";
        b.BackColor = wait ? TAmber : m > 0 ? Color.FromArgb(20, 80, 74) : Color.FromArgb(28, 50, 46);
        b.ForeColor = wait ? Color.FromArgb(40, 30, 0) : m > 0 ? Color.FromArgb(159, 225, 203) : Color.FromArgb(78, 134, 120);
    }

    static void ShowPage(bool keys)
    {
        foreach (Control c in setPage) c.Visible = !keys;
        kbPage.Visible = keys;
        tabSet.BackColor = keys ? TPanel : TTab; tabSet.ForeColor = keys ? TDim : Color.White;
        tabKeys.BackColor = keys ? TTab : TPanel; tabKeys.ForeColor = keys ? Color.White : TDim;
        rebindKey = -1; rebindGame = null; mouseGame = null; mouseTool = -1; GuiRefresh();
        guiHelp.Text = keys ? "> purple: click, then the new key (alone or with Alt, Ctrl, Shift). Green: a mouse button, the wheel, PgUp, Home, Ins... as well. Missions only."
                            : "> point at a setting to read what it does";
    }
    static readonly string[] SPEED_NAMES = { "500000", "700000", "1000000", "1400000", "1800000", "2200000", "GAME'S OWN" };
    static Sel cbDisplay, cbDetail, cbDist, cbMusic, cbTarget, cbPreset, cbSpeed, cbObj, cbFov, cbWide, cbScale;
    const int ROW0 = 46, ROWH = 32, CTL_H = 26, COL_CTL = 170, COL_W = 150, COL_BADGE = 330, GUI_W = 840;
    static int PaneH(int rows) { return ROW0 + rows * ROWH - (ROWH - CTL_H) + 14; }

    // a value selector in the style of the game's option screens: click cycles the choices, right-click goes
    // back; the choice is centred, small arrows at both ends
    class Sel : Button
    {
        public string[] Items = new string[0];
        public int Index;
        public int CycleMax = -1;                   // choices beyond this index are shown but never cycled to
        public event Action Changed;
        public Sel()
        {
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; BackColor = TField; ForeColor = TText; Font = TBold;
            TextAlign = ContentAlignment.MiddleCenter; Cursor = Cursors.Hand; FlatAppearance.MouseOverBackColor = Color.FromArgb(20, 40, 37);
            SetStyle(ControlStyles.Selectable, true);
        }
        public void Set(int i) { Index = Math.Max(0, Math.Min(i, Items.Length - 1)); Text = Items.Length > 0 ? Items[Index] : ""; Invalidate(); }
        void Step(int d)
        {
            int n = CycleMax >= 0 ? Math.Min(CycleMax + 1, Items.Length) : Items.Length;
            if (n == 0) return;
            int i = Index >= n ? (d > 0 ? 0 : n - 1) : (Index + d + n) % n;
            Set(i); if (Changed != null) Changed();
        }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); Step(e.Button == MouseButtons.Right ? -1 : 1); }
        protected override void OnClick(EventArgs e) { }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Left) { Step(-1); return true; }
            if (k == Keys.Right || k == Keys.Space || k == Keys.Return) { Step(1); return true; }
            return base.ProcessCmdKey(ref m, k);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Bevel(e.Graphics, Size, true);
            using (Brush b = new SolidBrush(Focused ? TAmber : TDim))
            {
                int x = Width - 12, y = Height / 2;
                e.Graphics.FillPolygon(b, new[] { new Point(x, y - 4), new Point(x + 5, y), new Point(x, y + 4) });
                e.Graphics.FillPolygon(b, new[] { new Point(12, y - 4), new Point(7, y), new Point(12, y + 4) });
            }
        }
    }
    static CheckBox ckFree, ckClip, ckStereo, ckHit, ckPhys, ckSmoke, ckRun;
    static bool guiBusy;                            // refreshing the controls: ignore their events
    static Action guiRedrawGame;

    // The window is laid out in pixels for 96 dpi, which is what Windows gives a program that does not scale itself.
    // Where the program is given the screen's real dpi (Wine at 150 %), fonts grew 1.5 x in a layout that did not and
    // the texts ran into each other: their size is brought back to the layout's.
    static float fontScale = 0;
    static Font Pick(string[] names, float size, FontStyle style)
    {
        if (fontScale == 0)
        {
            fontScale = 1;
            try { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) if (g.DpiY > 96) fontScale = 96f / g.DpiY; } catch { }
        }
        size *= fontScale;
        foreach (string n in names)
        {
            Font f = new Font(n, size, style);
            if (f.Name == n) return f;
        }
        return new Font(FontFamily.GenericSansSerif, size, style);
    }

    static bool GuiMenu()
    {
        List<string> installs = ResolveGameDir();
        Application.EnableVisualStyles();
        TFont = Pick(new[] { "Bahnschrift", "Segoe UI" }, 10.5f, FontStyle.Regular);
        TSmall = Pick(new[] { "Bahnschrift Light", "Bahnschrift", "Segoe UI" }, 9f, FontStyle.Regular);
        TBold = Pick(new[] { "Bahnschrift SemiBold", "Bahnschrift", "Segoe UI" }, 10.5f, FontStyle.Bold);
        TKey = Pick(new[] { "Bahnschrift SemiBold", "Bahnschrift", "Segoe UI" }, 9f, FontStyle.Bold);
        THead = Pick(new[] { "Bahnschrift SemiBold", "Bahnschrift", "Segoe UI" }, 6.5f, FontStyle.Bold);
        TTitle = Pick(new[] { "Bahnschrift SemiBold Condensed", "Bahnschrift SemiBold", "Impact", "Segoe UI" }, 30f, FontStyle.Bold);
        TTitle2 = Pick(new[] { "Bahnschrift SemiBold Condensed", "Bahnschrift SemiBold", "Segoe UI" }, 12f, FontStyle.Bold);
        TMono = Pick(new[] { "Consolas", "Courier New" }, 9.5f, FontStyle.Regular);
        bool result = false;
        IntPtr console = GetConsoleWindow();
        ShowWindow(console, 0);                     // the window replaces the console until the game runs

        Form f = new Form();
        f.Text = TITLE + " " + VERSION;
        f.BackColor = TBack; f.ForeColor = TText; f.Font = TFont;
        f.FormBorderStyle = FormBorderStyle.FixedSingle; f.MaximizeBox = false;
        f.ClientSize = new Size(GUI_W, 596); f.StartPosition = FormStartPosition.CenterScreen;
        try { f.Icon = Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location); } catch { }
        // two panels: the page, and under it the readout strip and the row of buttons, which stay in place when the
        // page has to scroll
        Panel body = new Panel(), bar = new Panel();
        body.BackColor = bar.BackColor = TBack; f.Controls.Add(body); f.Controls.Add(bar); guiBody = body;
        body.Paint += delegate(object s, PaintEventArgs e)
        {
            e.Graphics.TranslateTransform(body.AutoScrollPosition.X, body.AutoScrollPosition.Y);
            PaintHeader(e.Graphics, GUI_W);
        };

        // two lights on the row of the tabs: the stable version and the beta, filled in by a background check (update_check = 0: none)
        Label upS = Light(body, 420, 124, "STABLE"), upB = Light(body, 624, 124, "BETA");
        if (!OptUpdateCheck) { SetLight(upS, 0, "STABLE: CHECK OFF", null, "update_check = 0 in TNPlus.ini: the launcher doesn't look for new versions."); SetLight(upB, 0, "BETA: CHECK OFF", null, "update_check = 0 in TNPlus.ini: the launcher doesn't look for new versions."); }
        else
        {
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                string all = ReleaseList() ?? ReleaseList();   // the first request can be slow (proxy detection)
                try
                {
                    f.BeginInvoke((Action)delegate
                    {
                        Channels c = ReadChannels(all, VERSION);
                        SetLight(upS, c.StableLight, c.StableText, c.StableUrl, c.StableHelp); SetLight(upB, c.BetaLight, c.BetaText, c.BetaUrl, c.BetaHelp);
                    });
                }
                catch { }                           // window already closed
            });
            t.IsBackground = true; f.Shown += delegate { t.Start(); };   // not before: an answer needs the window
        }

        // header: game line under the title band
        Panel gameRow = new Panel(); gameRow.Location = new Point(20, 86); gameRow.Size = new Size(GUI_W - 40, 36); gameRow.BackColor = TBack; body.Controls.Add(gameRow);
        Action drawGame = delegate
        {
            gameRow.Controls.Clear();
            if (GameDir == "" && GameDirSet != "")
            {   // game_dir of the ini is not a game the tool can launch: the file that is missing and its folder, then what to do
                string full = "game_dir refused: " + GameDirWhy[0] + ". " + GameDirWhy[1] + WhyMore(GameDirWhy) + ". It is kept in TNPlus.ini.";
                foreach (Label l in new[] { Lbl(gameRow, "GAME_DIR REFUSED: " + Middle(GameDirWhy[0], 112), 0, 0, TSmall, TAmber),
                                            Lbl(gameRow, Middle(GameDirWhy[1], 130), 0, 17, TSmall, TText) })
                {
                    l.AutoSize = false; l.Size = new Size(gameRow.Width, 17); l.AutoEllipsis = true;
                    l.MouseEnter += delegate { guiHelp.Text = "> " + full; };
                }
                return;
            }
            if (GameDir == "")
            {
                Lbl(gameRow, oldGogDir != "" ? OLD_GOG : "GAME NOT FOUND: start the game yourself and ATTACH, or set game_dir in TNPlus.ini",
                    0, 6, TSmall, TAmber);
                return;
            }
            string kind = InstallKind(GameDir), lang = ExeLanguage(GameDir);
            Label badge = Tab(gameRow, kind, 0, 2);
            int x = badge.Right + 10;
            if (lang != "") { Label l = Lbl(gameRow, lang.ToUpperInvariant(), x, 6, TBold, TAmber); x = l.Right + 10; }
            Lbl(gameRow, Shorten(GameDir, 78), x, 7, TSmall, TDim);
            if (installs.Count > 1)
            {
                Button sw = Btn(gameRow, "SWITCH", GUI_W - 130, 0, 90, 26, false);
                sw.Click += delegate { GameDir = installs[(installs.IndexOf(GameDir) + 1) % installs.Count]; GameDirSet = ""; hdCheckedDir = null; GuiRefresh(); };
            }
        };

        // panels: picture / sound / controls on the left, fixes / cheats / launch on the right
        tabSet = Tab(body, "SETTINGS", 20, 124); tabKeys = Tab(body, "KEYBOARD", tabSet.Right + 6, 124);
        tabSet.Cursor = Cursors.Hand; tabKeys.Cursor = Cursors.Hand;
        tabSet.Click += delegate { ShowPage(false); }; tabKeys.Click += delegate { ShowPage(true); };
        int y0 = 156, lx = 20, pw = (GUI_W - 60) / 2, rx = lx + pw + 20;
        Panel pPic = Pane(body, "PICTURE", lx, y0, pw, PaneH(7));
        cbDisplay = Combo(pPic, "Display", 0, GUI_DISPLAY, "BETA", "");
        cbWide = Combo(pPic, "Widescreen 16:9", 1, WIDE_NAMES, null, "STRETCHED: DOSBox stretches the picture to 16:9, the camera is corrected. TRUE (HD): the 3D drawn in real 16:9 (848 columns, sharper), cockpit and HUD stretched to the full width, mouse captured on click. TRUE 720: the same in 1280x720 (1280 columns, 1.5 x the lines), needs a fast PC. Needs the game launched from here.");
        cbDetail = Combo(pPic, "Terrain detail", 2, DETAIL_NAMES, null, "Smoother ground: polygons instead of stair steps up to 32 (SHARP) or 48 cells (SHARPER, the game: 12), and more detail far away. SHARPER is dynamic in HD: it draws them less far (down to 24 cells) when the frame rate falls under 60 and goes back to 48 when it can.");
        cbDist = Combo(pPic, "View distance", 3, DIST_NAMES, KeyName(ScanDistance), ""); KeyBadge(lastBadge, 2);
        cbFov = Combo(pPic, "Field of view", 5, FOV_NAMES, null, "Horizontal field of view of the 3D view in degrees, at every zoom level. GAME: 84.5, or 100.9 in 16:9. The small cockpit cameras keep theirs.");
        cbObj = Combo(pPic, "Object distance", 4, OBJDIST_NAMES, null, "How far bushes, trees, units and buildings are drawn. GAME: scenery 20 cells. FAR: 30, unit ranges x2. MAX: 40, x3. About 4 % fps at MAX.");
        cbScale = Combo(pPic, "Scaling", 6, SCALING_NAMES, null, "How DOSBox scales the picture to your screen. SHARP: every pixel the same size, edges still sharp (OpenGL, sharp shader): much less shimmer when the view moves. GAME'S OWN: the edition's setting (Direct3D, nearest pixels of uneven sizes). Needs the game launched from here.");
        Panel pSnd = Pane(body, "SOUND", lx, pPic.Bottom + 10, pw, PaneH(1));
        cbMusic = Combo(pSnd, "Music", 0, MUSIC_NAMES, "BETA", "");   // AWE32 always offered: found or not is shown below
        Panel pCtl = Pane(body, "CONTROLS", lx, pSnd.Bottom + 10, pw, PaneH(2));
        ckFree = Switch(pCtl, "Mouse freelook", 0, KeyName(ScanFreelook), ""); KeyBadge(lastBadge, 0);
        ckRun = Switch(pCtl, "Run on Shift", 1, null, "Shift + a move key is the game's Bound: a leap every four strides, its only fast pace. ON: a run at about the same pace, without the leap. OFF: the game's own.");
        Panel pFix = Pane(body, "FIXES", rx, y0, pw, PaneH(4));
        ckStereo = Switch(pFix, "Reversed stereo", 0, KeyName(ScanStereo), ""); KeyBadge(lastBadge, 3);
        ckHit = Switch(pFix, "Projectile hits", 1, null, "Above ~30 fps the game cannot hit moving targets (multipulsar, drones): fixed at any speed, for you and the enemies.");
        ckPhys = Switch(pFix, "Physics speed", 2, null, "The game walks faster the higher the frame rate (+65 % at 76 fps), jumps and falls too. Fixed: same speed at any frame rate.");
        ckSmoke = Switch(pFix, "Reactive smoke", 3, null, "Smoke grenades: a wide, thick cloud in place of the game's thin column. It hides whoever is behind or inside it. Shots go through and open holes in it, explosions blow it away, then it closes again.");
        Panel pCheat = Pane(body, "CHEATS", rx, pFix.Bottom + 10, pw, PaneH(1));
        ckClip = Switch(pCheat, "Noclip", 0, KeyName(ScanNoclip), ""); KeyBadge(lastBadge, 1);
        Panel pLaunch = Pane(body, "LAUNCH", rx, pCheat.Bottom + 10, pw, PaneH(3) + 24);
        cbTarget = Combo(pLaunch, "Run", 0, new[] { "FULL GAME", "DEMO 1", "DEMO 2" }, null, "The two 1996 demos shipped with GOG and Steam have missions the full game hasn't. No HD there yet.");
        cbPreset = Combo(pLaunch, "Preset", 1, new[] { "ORIGINAL", "CLASSIC+", "BEST", "CUSTOM" }, null, "Presets set picture and controls at once. Fixes, cheats and music are yours to choose.");
        cbSpeed = Combo(pLaunch, "CPU speed", 2, SPEED_NAMES, null,
            "DOSBox CPU cycles: the game runs as fast as they allow. True 16:9 HD: 700000 ~40 fps, 1000000 ~57. 1280x720: 1800000 ~60-90 (one full CPU core). DOSBox lowers them by itself when your PC cannot keep up.");
        guiPreset = Lbl(pLaunch, "", 14, PaneH(3) - 4, TSmall, TDim); guiPreset.AutoSize = false; guiPreset.Size = new Size(pw - 28, 20);

        // help and warnings: a readout strip like the cockpit's message line
        int yb = Math.Max(pCtl.Bottom, pLaunch.Bottom) + 14;
        setPage.Clear(); setPage.AddRange(new Control[] { pPic, pSnd, pCtl, pFix, pCheat, pLaunch });
        kbPage = new Panel(); kbPage.Location = new Point(20, y0); kbPage.Size = new Size(GUI_W - 40, yb - 10 - y0); kbPage.BackColor = TBack;
        kbPage.Visible = false; body.Controls.Add(kbPage);
        Panel strip = new Panel(); strip.Location = new Point(20, 0); strip.Size = new Size(GUI_W - 40, 56); strip.BackColor = TField; bar.Controls.Add(strip);
        strip.Paint += delegate(object s, PaintEventArgs e) { Bevel(e.Graphics, strip.Size, true); };
        guiHelp = Lbl(strip, "> point at a setting to read what it does", 12, 8, TMono, TLed); guiHelp.AutoSize = false; guiHelp.Size = new Size(GUI_W - 64, 30);
        guiWarn = Lbl(strip, "", 12, 36, TMono, TAmber); guiWarn.AutoSize = false; guiWarn.Size = new Size(GUI_W - 64, 16);
        guiKeys = Lbl(bar, "", 20, 64, TSmall, TDim);
        guiWarn.MouseEnter += delegate
        {
            if (GameDirSet != "" && GameDir != "") guiHelp.Text = "> game_dir refused: " + GameDirWhy[0] + ". " + GameDirWhy[1] + WhyMore(GameDirWhy) + ". It is kept in TNPlus.ini.";
        };

        // buttons, orange like the loadout screen's
        Button bLaunch = Btn(bar, "LAUNCH", 20, 88, 170, 32, true);
        Button bAttach = Btn(bar, "ATTACH TO A RUNNING GAME", 202, 88, 250, 32, false);
        Button bSaves = Btn(bar, "SAVES", 464, 88, 110, 32, false);
        bSaves.MouseEnter += delegate { guiHelp.Text = "> The game's 9 save slots: delete one to free it (a copy is kept in the save backups folder next to TNPlus.exe)."; };
        bSaves.Click += delegate { SavesDialog(f); };
        Button bQuit = Btn(bar, "QUIT", GUI_W - 110, 88, 90, 32, false);
        // The window is 812 pixels high: on a screen whose working area is lower (1280x800, or 1920x1080 at 150 %) its
        // bottom row was out of reach. There it takes the room there is, the page scrolls, the readout and the buttons stay.
        Size page = new Size(GUI_W, yb);
        const int BAR_H = 88 + 32 + 20;
        f.ClientSize = new Size(page.Width, page.Height + BAR_H);
        Rectangle area = guiTestArea.IsEmpty ? Screen.FromPoint(Cursor.Position).WorkingArea : guiTestArea;
        Size frame = f.Size - f.ClientSize;
        Size fit = GuiFit(f.ClientSize, area.Size - frame, SystemInformation.VerticalScrollBarWidth, SystemInformation.HorizontalScrollBarHeight);
        if (fit != f.ClientSize)
        {
            f.ClientSize = fit;
            body.AutoScroll = true; body.AutoScrollMinSize = page;
            f.HandleCreated += delegate { try { SetWindowTheme(body.Handle, "DarkMode_Explorer", null); } catch { } };   // dark scroll bars where Windows has them
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(area.X + Math.Max(0, (area.Width - f.Width) / 2), area.Y + Math.Max(0, (area.Height - f.Height) / 2));
            bQuit.Left = Math.Max(bSaves.Right + 12, Math.Min(GUI_W, fit.Width) - 110);
        }
        Action place = delegate
        {
            body.Bounds = new Rectangle(0, 0, f.ClientSize.Width, f.ClientSize.Height - BAR_H);
            bar.Bounds = new Rectangle(0, body.Bottom, f.ClientSize.Width, BAR_H);
        };
        place();
        f.Shown += delegate
        {   // a frame taller than it was announced (Wine: 9 pixels) still leaves the bottom under the screen: taken off
            int over = f.RectangleToScreen(f.ClientRectangle).Bottom - area.Bottom;
            if (over <= 0 || over > 200) return;
            int w = f.ClientSize.Width + (body.AutoScroll ? 0 : Math.Min(SystemInformation.VerticalScrollBarWidth, Math.Max(0, area.Right - f.Bounds.Right)));
            f.ClientSize = new Size(w, f.ClientSize.Height - over);
            body.AutoScroll = true; body.AutoScrollMinSize = page;
            place();
        };
        bLaunch.Click += delegate
        {
            ApplyDisplay(); SaveSettings();
            ShowWindow(console, 5);
            if (Launch()) { result = true; f.Close(); }
            else
            {
                ShowWindow(console, 0);
                guiWarn.Text = "COULD NOT LAUNCH: " + (IsInstall(GameDir) ? "see README (demos)"
                    : GameDir == "" && GameDirSet != "" ? Middle(GameDirWhy[0], 88).ToUpperInvariant() : "game folder not found");
            }
        };
        bAttach.Click += delegate { ApplyDisplay(); SaveSettings(); ShowWindow(console, 5); result = true; f.Close(); };
        bQuit.Click += delegate { if (KeysOnly) SaveSettings(); f.Close(); };
        if (KeysOnly)
        {   // the launchers' "Game keys...": the game's keys only, saved when done (the launcher starts the game itself)
            bLaunch.Visible = bAttach.Visible = bSaves.Visible = tabSet.Visible = false;
            bQuit.Text = "DONE";
            f.Shown += delegate { ShowPage(true); };
        }
        f.AcceptButton = bLaunch; f.ActiveControl = bLaunch;
        f.FormClosed += delegate { SaveSettings(); };

        // events
        cbDisplay.Changed += delegate { if (!guiBusy) { SetGuiDisplay(cbDisplay.Index); GuiRefresh(); } };
        cbWide.Changed += delegate { if (!guiBusy) { SetWideMode(cbWide.Index); if (cbWide.Index >= 2) Display = 2; GuiRefresh(); } };
        cbDetail.Changed += delegate { if (!guiBusy) { OptDetail = cbDetail.Index; GuiRefresh(); } };
        cbDist.Changed += delegate { if (!guiBusy) { OptDistance = cbDist.Index; GuiRefresh(); } };
        cbObj.Changed += delegate { if (!guiBusy) { OptObjDist = cbObj.Index; GuiRefresh(); } };
        cbScale.Changed += delegate { if (!guiBusy) { OptScaling = cbScale.Index; GuiRefresh(); } };
        cbFov.Changed += delegate { if (!guiBusy) { OptFov = cbFov.Index; GuiRefresh(); } };
        ckFree.CheckedChanged += delegate { if (!guiBusy) { OptFreelook = ckFree.Checked; GuiRefresh(); } };
        ckRun.CheckedChanged += delegate { if (!guiBusy) { OptRun = ckRun.Checked; GuiRefresh(); } };
        ckClip.CheckedChanged += delegate { if (!guiBusy) { OptNoclip = ckClip.Checked; GuiRefresh(); } };
        ckStereo.CheckedChanged += delegate { if (!guiBusy) { OptStereoFix = ckStereo.Checked; GuiRefresh(); } };
        cbMusic.Changed += delegate { if (!guiBusy) { OptMusic = cbMusic.Index; GuiRefresh(); } };
        ckHit.CheckedChanged += delegate { if (!guiBusy) { OptHitFix = ckHit.Checked; GuiRefresh(); } };
        ckPhys.CheckedChanged += delegate { if (!guiBusy) { OptPhysFix = ckPhys.Checked; GuiRefresh(); } };
        ckSmoke.CheckedChanged += delegate { if (!guiBusy) { OptThickSmoke = ckSmoke.Checked; GuiRefresh(); } };
        cbSpeed.Changed += delegate { if (!guiBusy) { CpuCycles = CYCLE_CHOICES[cbSpeed.Index]; GuiRefresh(); } };
        cbTarget.Changed += delegate { if (!guiBusy) { LaunchTarget = cbTarget.Index; GuiRefresh(); } };
        cbPreset.CycleMax = 2;
        cbPreset.Changed += delegate { if (!guiBusy && cbPreset.Index < 3) { ApplyPreset(cbPreset.Index); GuiRefresh(); } };
        guiRedrawGame = drawGame;
        BuildKeysPage(kbPage);
        ShowPage(false);
        GuiRefresh();
        KeyCatcher catcher = new KeyCatcher();
        Application.AddMessageFilter(catcher);
        Application.Run(f);
        Application.RemoveMessageFilter(catcher);
        rebindKey = -1; rebindGame = null; mouseGame = null; mouseTool = -1;
        keyBadges.Clear(); gameBadges.Clear(); mouseBadges.Clear(); mouseToolBadges.Clear();
        guiRedrawGame = null; guiBody = null;
        return result;
    }

    // The window's client size on a screen that leaves `room` for it: its own size when it fits, else no more than the
    // room. A page that scrolls down gets the width of its scroll bar when there is room for it, so that it only
    // scrolls one way; if the room is narrower than the page too, it scrolls both ways.
    static Size GuiFit(Size want, Size room, int barW, int barH)
    {
        if (want.Width <= room.Width && want.Height <= room.Height) return want;
        bool down = want.Height > room.Height || (want.Width > room.Width && want.Height + barH > room.Height);
        int w = Math.Min(want.Width + (down ? barW : 0), room.Width);
        int h = Math.Min(want.Height + (w < want.Width + (down ? barW : 0) ? barH : 0), room.Height);
        return new Size(Math.Max(w, 200), Math.Max(h, 200));
    }

    // a long line cut in its middle: its start (what) and its end (the last folders of a path) both stay. "X is
    // missing in <folder>": the folder is what gets shortened.
    static string Middle(string s, int n)
    {
        if (s.Length <= n) return s;
        int at = Math.Max(s.LastIndexOf(" in ") + 4, s.LastIndexOf(": ") + 2);
        if (at > 4 && at <= n - 16) return s.Substring(0, at) + Shorten(s.Substring(at), n - at);
        return s.Substring(0, n / 2 - 2) + "..." + s.Substring(s.Length - (n - n / 2 - 1));
    }

    // Display with every resolution in one list: the three HD ones are display HD + a widescreen mode (TRUE / TRUE 720
    // for 848x480 / 1280x720), the same settings as the Widescreen selector, which still offers STRETCHED and OFF
    static readonly string[] GUI_DISPLAY = { "Original", "Sharp 320x400", "HD 640x400", "HD 848x480", "HD 1280x720" };
    static int GuiDisplay() { return Display < 2 ? Display : WideMode() == 3 ? 4 : WideMode() == 2 ? 3 : 2; }
    static void SetGuiDisplay(int i)
    {
        Display = Math.Min(i, 2); DisplayRefused = "";
        if (i == 3) SetWideMode(2);
        else if (i == 4) SetWideMode(3);
        else if (WideMode() >= 2) SetWideMode(0);                   // 640x400 / 320x400 have no true 16:9
    }

    // the controls follow the settings (and the preset follows the controls)
    static void GuiRefresh()
    {
        guiBusy = true;
        if (guiRedrawGame != null) guiRedrawGame();
        string why; bool hdOk = HdAvailable(out why);
        cbDisplay.Tag = (Display == 2 ? HdHelp() : "ORIGINAL: the game as it was. SHARP 320x400: the engine's best resolution in every mission") +
            ". HD 848x480 and 1280x720 are true 16:9 (Widescreen TRUE / TRUE 720).";
        cbDist.Tag = "View distance at mission start. " + KeyName(ScanDistance) + " cycles it in game (click the purple key to change it).";
        ckFree.Tag = "Look around with the mouse, " + KeyName(ScanFreelook) + " in game (click the purple key to change it). Sensitivity and inverted look in TNPlus.ini.";
        ckStereo.Tag = "Only if your sound is mirrored: under DOSBox the game's SB16 driver swaps left and right. " + KeyName(ScanStereo) + " swaps the sound effects in game, to compare.";
        ckClip.Tag = "Fly through everything, " + KeyName(ScanNoclip) + " in game (click the purple key to change it). Speed in TNPlus.ini.";
        guiKeys.Text = "IN GAME   " + KeyName(ScanFreelook) + " freelook   " + KeyName(ScanNoclip) + " noclip   " + KeyName(ScanDistance) + " view distance   " +
            KeyName(ScanStereo) + " stereo swap";
        foreach (KeyValuePair<Label, int> kb in keyBadges)
        {
            bool wait = kb.Value == rebindKey;
            kb.Key.Text = wait ? "?" : KeyName(GetKey(kb.Value));
            kb.Key.BackColor = wait ? TAmber : Color.FromArgb(118, 48, 160); kb.Key.ForeColor = wait ? Color.FromArgb(40, 30, 0) : Color.White;
            kb.Key.Width = Math.Max(TextRenderer.MeasureText(kb.Key.Text, kb.Key.Font).Width + 12, 26);
            if (kb.Key.Parent != null && kb.Key.Parent.Parent == kbPage) kb.Key.Left = kb.Key.Parent.Width - 44 - kb.Key.Width;
        }
        if (cbLayout != null) cbLayout.Set(CurrentLayout());
        foreach (KeyValuePair<Label, GameKey> gb in gameBadges)
        {
            GameKey g = gb.Value; Label b = gb.Key; bool wait = g == rebindGame;
            b.Text = wait ? "?" : ChordName(g.Sc, g.Mod);
            b.BackColor = wait ? TAmber : g.Fixed ? Color.FromArgb(40, 64, 58) : Color.FromArgb(118, 48, 160);
            b.ForeColor = wait ? Color.FromArgb(40, 30, 0) : g.Fixed ? TDim : g.Changed ? TAmber : g.Sc == 0 ? Color.FromArgb(190, 160, 210) : Color.White;
            b.Width = Math.Max(TextRenderer.MeasureText(b.Text, b.Font).Width + 10, 26);
            b.Left = b.Parent.Width - 44 - b.Width;
        }
        foreach (KeyValuePair<Label, GameKey> mb in mouseBadges) PaintMouseBadge(mb.Key, mb.Value.Mouse, mouseGame == mb.Value);
        foreach (KeyValuePair<Label, int> mb in mouseToolBadges) PaintMouseBadge(mb.Key, ToolMouse[mb.Value], mouseTool == mb.Value);
        cbDisplay.Set(GuiDisplay()); cbWide.Set(WideMode()); cbDetail.Set(OptDetail); cbDist.Set(OptDistance); cbObj.Set(OptObjDist); cbFov.Set(OptFov); cbScale.Set(OptScaling);
        ckFree.Checked = OptFreelook; ckClip.Checked = OptNoclip; ckStereo.Checked = OptStereoFix; ckRun.Checked = OptRun;
        bool aweRom = AweRom() != null;
        cbMusic.Set(OptMusic);
        cbMusic.Tag = MUSIC_INFO[OptMusic] + (OptMusic == 3
            ? (aweRom ? ". awe32.raw found. Experimental: checked against the game's own driver, not on a real card."
                      : ". awe32.raw (AWE32 ROM, 1 MB, not included) not found next to TNPlus.exe: ROLAND is played instead, see README.")
            : aweRom ? "." : ". Optional AWE32 music: put awe32.raw (AWE32 ROM, 1 MB, not included) next to TNPlus.exe, see README.");
        ckHit.Checked = OptHitFix; ckPhys.Checked = OptPhysFix; ckSmoke.Checked = OptThickSmoke; cbTarget.Set(LaunchTarget);
        int sp = Array.IndexOf(CYCLE_CHOICES, CpuCycles);
        if (sp < 0) { var it = new List<string>(SPEED_NAMES); it.Add(CpuCycles.ToString()); cbSpeed.Items = it.ToArray(); sp = SPEED_NAMES.Length; }
        cbSpeed.CycleMax = SPEED_NAMES.Length - 1; cbSpeed.Set(sp);
        foreach (CheckBox c in new[] { ckFree, ckClip, ckStereo, ckHit, ckPhys, ckSmoke, ckRun }) Led(c);
        int p = CurrentPreset(); cbPreset.Set(p < 0 ? 3 : p);
        guiPreset.Text = p < 0 ? "Your own settings. A preset starts again from a known mix." : PRESET_INFO[p];
        string warn = "";
        if (Display == 2 && !hdOk) warn = HdName() + " " + why + ": 320x400 is used.";
        if (LaunchTarget > 0 && !HasDemo(GameDir, LaunchTarget)) warn += (warn == "" ? "" : "  ") + "Demo " + LaunchTarget + " not found in the game folder, see README.";
        if (OptMusic == 3) warn += (warn == "" ? "" : "  ") + (aweRom ? "AWE32 ROM found: AWE32 music on." : "AWE32 ROM not found (awe32.raw next to TNPlus.exe): ROLAND is used.");
        if (DisplayRefused != "") warn = DisplayWarning() + "." + (warn == "" ? "" : "  " + warn);
        // the ini's game_dir refused while another game was found: said here (the game line shows the game in use)
        if (GameDirSet != "" && GameDir != "") warn = "game_dir refused: " + Middle(GameDirWhy[0], 78) + (warn == "" ? "" : "  " + warn);
        guiWarn.Text = warn.ToUpperInvariant();
        guiBusy = false;
    }

    // ---- drawing
    // update check: the list of the releases on GitHub, nothing else is sent
    const string RELEASES_URL = "https://github.com/skw-1337/terra-nova-plus/releases";
    static string ReleaseList()
    {
        try
        {
            System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072;   // TLS 1.2
            System.Net.HttpWebRequest req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(
                "https://api.github.com/repos/skw-1337/terra-nova-plus/releases?per_page=30");
            req.UserAgent = "TerraNovaPlus/" + VERSION; req.Accept = "application/vnd.github+json";
            req.Timeout = 10000; req.ReadWriteTimeout = 10000;
            using (System.Net.WebResponse r = req.GetResponse())
            using (StreamReader sr = new StreamReader(r.GetResponseStream()))
                return sr.ReadToEnd();
        }
        catch { return null; }
    }

    // What the two lights say. Light: 0 off, 1 green, 2 amber (something newer to get: the click opens Url)
    internal class Channels
    {
        public int StableLight, BetaLight;
        public string StableText = "STABLE: CHECK FAILED", BetaText = "BETA: CHECK FAILED", StableUrl, BetaUrl;
        public string StableHelp = "GitHub didn't answer. The game works all the same.", BetaHelp = "GitHub didn't answer. The game works all the same.";
        public string Stable, Beta;                  // the newest of each, null: none
    }

    // "1.2.13-beta.2" -> 1.2.13.2, "1.2.13" -> 1.2.13.(a lot): a release comes after its betas. Null: not one of our numbers
    static Version Rank(string v)
    {
        System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(v ?? "", "^v?([0-9]{1,5})\\.([0-9]{1,5})(?:\\.([0-9]{1,5}))?(?:-beta[.-]?([0-9]{0,4}))?$");
        if (!m.Success) return null;
        int beta = v.Contains("-beta") ? (m.Groups[4].Value == "" ? 0 : int.Parse(m.Groups[4].Value)) : 99999;
        return new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0, beta);
    }

    static string BetaName(string v) { return v.Replace("-beta.", " BETA ").Replace("-beta", " BETA "); }

    // GitHub's list of the releases and the version in use -> the two lights. A beta is only offered when it is newer than the stable version
    static Channels ReadChannels(string json, string current)
    {
        Channels c = new Channels();
        Version stable = null, beta = null; string betaTag = null;
        System.Text.RegularExpressions.MatchCollection tags = System.Text.RegularExpressions.Regex.Matches(json ?? "", "\"tag_name\"\\s*:\\s*\"([^\"\\\\]*)\"");
        for (int i = 0; i < tags.Count; i++)
        {
            int from = tags[i].Index, to = i + 1 < tags.Count ? tags[i + 1].Index : json.Length;
            System.Text.RegularExpressions.Match pre = new System.Text.RegularExpressions.Regex("\"prerelease\"\\s*:\\s*(true|false)").Match(json, from, to - from);
            string tag = tags[i].Groups[1].Value, v = tag.TrimStart('v'); Version r = Rank(tag);
            if (r == null || !pre.Success) continue;
            if (pre.Groups[1].Value == "false" && r.Revision == 99999) { if (stable == null || r > stable) { stable = r; c.Stable = v; } }
            else if (pre.Groups[1].Value == "true" && r.Revision != 99999) { if (beta == null || r > beta) { beta = r; c.Beta = v; betaTag = tag; } }
        }
        if (stable == null) return c;
        Version cur = Rank(current) ?? Rank(current.Split('-')[0]) ?? new Version(0, 0, 0, 0); bool inBeta = cur.Revision != 99999;

        if (stable > cur)
        {
            c.StableLight = 2; c.StableText = "\u25B2 STABLE " + c.Stable + ": GET IT"; c.StableUrl = RELEASES_URL + "/latest";
            c.StableHelp = "Terra Nova Plus " + c.Stable + " is out, you have " + current + ": click to open its download page.";
        }
        else if (inBeta)
        {
            c.StableText = "\u25C4 BACK TO STABLE " + c.Stable; c.StableUrl = RELEASES_URL + "/latest";
            c.StableHelp = "A problem with the beta? Click to open the page of " + c.Stable + " and put its TNPlus.exe over this one. Saves and most settings stay.";
        }
        else { c.StableLight = 1; c.StableText = "\u2713 STABLE: UP TO DATE"; c.StableHelp = "You have the newest stable version, " + current + "."; }

        if (beta != null && beta > stable && beta > cur)
        {
            c.BetaLight = 2; c.BetaText = "\u25B2 " + BetaName(c.Beta) + ": TRY IT"; c.BetaUrl = RELEASES_URL + "/tag/" + betaTag;
            c.BetaHelp = "A beta is out: new things first, with a few rough edges. Click to open its download page.";
        }
        else if (inBeta && cur > stable) { c.BetaLight = 1; c.BetaText = "\u2713 BETA: UP TO DATE"; c.BetaHelp = "You have the newest beta, " + current + "."; }
        else { c.BetaText = "BETA: NONE"; c.BetaHelp = "There is no beta newer than the stable version right now."; }
        return c;
    }

    // the version number in GitHub's answer: tag "v1.2.3" -> "1.2.3", null when there is none
    static string ReleaseTag(string json)
    {
        System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9][0-9.]*)");
        return m.Success ? m.Groups[1].Value.TrimEnd('.') : null;
    }

    static bool NewerVersion(string latest, string current)
    {
        try
        {
            string cur = current.Split('-')[0];
            Version a = new Version(latest), b = new Version(cur);
            return a > b || a == b && current.StartsWith(cur + "-beta");   // a beta is older than the release of the same number
        }
        catch { return false; }
    }

    static void PaintHeader(Graphics g, int width)
    {
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        // title band: a dark plate with a thin amber rule, scanlines like the cockpit screens
        using (Brush b = new SolidBrush(TPanel)) g.FillRectangle(b, 0, 0, width, 76);
        using (Pen p = new Pen(Color.FromArgb(30, 0, 0, 0))) for (int y = 1; y < 76; y += 3) g.DrawLine(p, 0, y, width, y);
        using (Pen p = new Pen(TPanelHi)) g.DrawLine(p, 0, 76, width, 76);
        using (Pen p = new Pen(TAmber, 2)) g.DrawLine(p, 20, 70, 200, 70);
        using (Brush b = new SolidBrush(TText)) g.DrawString("TERRA NOVA", TTitle, b, 16, 10);
        SizeF w = g.MeasureString("TERRA NOVA", TTitle);
        using (Brush b = new SolidBrush(TAmber)) g.DrawString("PLUS", TTitle, b, 16 + w.Width - 6, 10);
        using (Brush b = new SolidBrush(TDim)) g.DrawString("STRIKE FORCE CENTAURI  ·  QUALITY-OF-LIFE PACK  ·  " + VERSION.ToUpperInvariant(), TTitle2, b, width - 380, 30);
        using (Brush b = new SolidBrush(TDim)) g.DrawString("made by skw-1337  ·  github.com/skw-1337/terra-nova-plus", TSmall, b, width - 380, 50);
    }

    static void Bevel(Graphics g, Size s, bool sunken)
    {
        Color hi = sunken ? TPanelLo : TPanelHi, lo = sunken ? TPanelHi : TPanelLo;
        using (Pen p = new Pen(hi)) { g.DrawLine(p, 0, 0, s.Width - 1, 0); g.DrawLine(p, 0, 0, 0, s.Height - 1); }
        using (Pen p = new Pen(lo)) { g.DrawLine(p, 0, s.Height - 1, s.Width - 1, s.Height - 1); g.DrawLine(p, s.Width - 1, 0, s.Width - 1, s.Height - 1); }
    }

    // ---- the two lights of the versions: a box with a lamp and its words, clickable when there is something to get
    static Label Light(Control parent, int x, int y, string name)
    {
        Label l = new Label(); l.AutoSize = false; l.Size = new Size(196, 24); l.Location = new Point(x, y); l.Font = TKey; l.TextAlign = ContentAlignment.MiddleCenter;
        l.Paint += delegate(object s, PaintEventArgs e) { Bevel(e.Graphics, l.Size, l.Cursor != Cursors.Hand); };
        l.MouseEnter += delegate { guiHelp.Text = "> " + (string)l.Tag; };
        l.Click += delegate { if (l.AccessibleDescription != null) try { System.Diagnostics.Process.Start(l.AccessibleDescription); } catch { } };
        parent.Controls.Add(l); SetLight(l, 0, name + ": CHECKING...", null, "Asking GitHub for the newest version."); return l;
    }

    static void SetLight(Label l, int light, string text, string url, string help)
    {
        l.Text = text; l.Tag = help; l.AccessibleDescription = url; l.Cursor = url != null ? Cursors.Hand : Cursors.Default;
        l.BackColor = light == 2 ? TAmber : light == 1 ? TLed : TLedOff; l.ForeColor = light == 2 ? Color.FromArgb(40, 30, 0) : light == 1 ? Color.FromArgb(6, 40, 14) : TText;
        l.Invalidate();
    }

    // ---- widgets
    static Label Lbl(Control parent, string text, int x, int y, Font font, Color color)
    {
        Label l = new Label(); l.Text = text; l.Location = new Point(x, y); l.Font = font; l.ForeColor = color; l.AutoSize = true; l.BackColor = Color.Transparent;
        parent.Controls.Add(l); return l;
    }

    // blue tab with white text, like COMM / STAT on the cockpit: fixed box, text centred both ways
    static Label Tab(Control parent, string text, int x, int y)
    {
        Label l = new Label(); l.Text = text; l.AutoSize = false; l.TextAlign = ContentAlignment.MiddleCenter;
        l.Font = TBold; l.ForeColor = Color.White; l.BackColor = TTab;
        l.Size = new Size(TextRenderer.MeasureText(text, TBold).Width + 18, 22); l.Location = new Point(x, y);
        parent.Controls.Add(l); return l;
    }

    static Panel Pane(Control f, string name, int x, int y, int w, int h)
    {
        Panel p = new Panel(); p.Location = new Point(x, y); p.Size = new Size(w, h); p.BackColor = TPanel; f.Controls.Add(p);
        Tab(p, name, 10, 6);
        p.Paint += delegate(object s, PaintEventArgs e)
        {
            Bevel(e.Graphics, p.Size, false);
            using (Pen pen = new Pen(TPanelLo)) e.Graphics.DrawLine(pen, 8, 30, w - 9, 30);
            using (Pen pen = new Pen(Color.FromArgb(60, TPanelHi))) e.Graphics.DrawLine(pen, 8, 31, w - 9, 31);
        };
        return p;
    }

    // badge: BETA in amber, or an in-game key in purple; fixed box, text centred both ways
    static void Badge(Control parent, string tag, int x, int y)
    {
        if (tag == null) return;
        bool beta = tag == "BETA";
        Label b = new Label(); b.Text = tag; b.AutoSize = false; b.TextAlign = ContentAlignment.MiddleCenter;
        b.Font = beta ? TSmall : TBold; b.ForeColor = beta ? Color.FromArgb(40, 30, 0) : Color.White;
        b.BackColor = beta ? TAmber : Color.FromArgb(118, 48, 160);
        int w = TextRenderer.MeasureText(tag, b.Font).Width + 12;
        b.Size = new Size(Math.Max(w, 26), 20); b.Location = new Point(x, y + (CTL_H - 20) / 2);
        parent.Controls.Add(b);
        lastBadge = b;
    }

    static Sel Combo(Panel p, string label, int row, string[] items, string tag, string help)
    {
        int yy = ROW0 + row * ROWH;
        Lbl(p, label.ToUpperInvariant(), 14, yy + (CTL_H - 15) / 2, TSmall, TAmber);
        Sel c = new Sel(); c.Items = items; c.Location = new Point(COL_CTL, yy); c.Size = new Size(COL_W, CTL_H); c.Tag = help; c.Set(0);
        p.Controls.Add(c);
        Badge(p, tag, COL_BADGE, yy);
        c.Enter += delegate { guiHelp.Text = "> " + (string)c.Tag; };
        c.MouseEnter += delegate { guiHelp.Text = "> " + (string)c.Tag; };
        return c;
    }

    // ON / OFF switch drawn as a LED button
    static CheckBox Switch(Panel p, string label, int row, string tag, string help)
    {
        int yy = ROW0 + row * ROWH;
        Lbl(p, label.ToUpperInvariant(), 14, yy + (CTL_H - 15) / 2, TSmall, TAmber);
        CheckBox c = new CheckBox(); c.Appearance = Appearance.Button; c.FlatStyle = FlatStyle.Flat; c.Location = new Point(COL_CTL, yy); c.Size = new Size(COL_W, CTL_H);
        c.TextAlign = ContentAlignment.MiddleCenter; c.Font = TBold; c.Tag = help; c.Cursor = Cursors.Hand;
        c.FlatAppearance.BorderColor = TPanelLo; c.FlatAppearance.BorderSize = 1; c.FlatAppearance.CheckedBackColor = TLed; c.FlatAppearance.MouseOverBackColor = Color.Empty;
        p.Controls.Add(c);
        Badge(p, tag, COL_BADGE, yy);
        c.CheckedChanged += delegate { Led(c); };
        c.Enter += delegate { guiHelp.Text = "> " + (string)c.Tag; };
        c.MouseEnter += delegate { guiHelp.Text = "> " + (string)c.Tag; };
        Led(c);
        return c;
    }

    static void Led(CheckBox c)
    {
        c.Text = c.Checked ? "ON" : "OFF";
        c.BackColor = c.Checked ? TLed : TLedOff; c.ForeColor = c.Checked ? Color.FromArgb(6, 40, 14) : TDim;
        c.FlatAppearance.MouseOverBackColor = c.Checked ? Color.FromArgb(90, 230, 120) : Color.FromArgb(58, 82, 76);
    }

    class TBtn : Button
    {
        public bool Accent;
        public TBtn() { FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); }
        bool over;
        protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Color bg = Accent ? (over ? Color.FromArgb(236, 146, 44) : TOrange) : (over ? Color.FromArgb(34, 62, 57) : TPanel);
            using (Brush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, ClientRectangle);
            Bevel(e.Graphics, Size, false);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Accent ? Color.FromArgb(30, 14, 0) : TText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues) using (Pen p = new Pen(TAmber)) e.Graphics.DrawRectangle(p, 2, 2, Width - 5, Height - 5);
        }
    }

    static Button Btn(Control parent, string text, int x, int y, int w, int h, bool accent)
    {
        TBtn b = new TBtn(); b.Text = text; b.Location = new Point(x, y); b.Size = new Size(w, h); b.Font = TBold; b.Accent = accent;
        parent.Controls.Add(b); return b;
    }

    // ---- saves: the game's 9 slots (TNOVA\SAVE01-09.RES), one can be deleted to free it, as the Uplink and Coop
    // launchers do (their mission selector needs a free slot). The file goes to "save backups" next to TNPlus.exe.
    static void SavesDialog(Form owner)
    {
        string dir = Path.Combine(GameDir, "TNOVA");
        if (GameDir == "" || !Directory.Exists(dir)) { guiWarn.Text = "GAME FOLDER NOT FOUND: no saves to show"; return; }
        Form d = new Form(); d.Text = "Saves"; d.ClientSize = new Size(480, 320); d.FormBorderStyle = FormBorderStyle.FixedDialog;
        d.MaximizeBox = d.MinimizeBox = false; d.StartPosition = FormStartPosition.CenterParent; d.BackColor = TBack; d.ForeColor = TText;
        d.ShowInTaskbar = false; d.Icon = owner.Icon;
        ListBox list = new ListBox(); list.Location = new Point(14, 14); list.Size = new Size(452, 230); list.BackColor = TField; list.ForeColor = TText;
        list.BorderStyle = BorderStyle.None; list.Font = TMono;
        d.Controls.Add(list);
        Action fill = delegate
        {
            list.Items.Clear();
            foreach (string s in SaveSlots(dir)) list.Items.Add(s);
        };
        fill();
        Button del = Btn(d, "DELETE", 14, 266, 130, 34, true);
        del.Click += delegate
        {
            int slot = list.SelectedIndex + 1;
            string f = SaveFile(dir, slot);
            if (slot < 1 || !File.Exists(f)) return;
            if (MessageBox.Show(d, "Delete save " + list.SelectedItem + "?\nA copy is kept in the save backups folder next to TNPlus.exe.", "Saves",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                BackupSave(f, slot);
                guiWarn.Text = "SAVE " + slot + " DELETED: THE SLOT IS FREE";
            }
            catch (Exception e) { MessageBox.Show(d, e.Message, "Saves"); }
            fill();
        };
        Button close = Btn(d, "CLOSE", 336, 266, 130, 34, false);
        close.Click += delegate { d.Close(); };
        d.ShowDialog(owner);
        d.Dispose();
    }

    static string SaveFile(string dir, int slot) { return Path.Combine(dir, "SAVE" + slot.ToString("00") + ".RES"); }

    // the list's 9 lines: slot, then the save's name and mission, "(empty)" or "(unreadable)"
    static List<string> SaveSlots(string dir)
    {
        List<string> lines = new List<string>();
        for (int slot = 1; slot <= 9; slot++)
        {
            string f = SaveFile(dir, slot);
            string what = "(empty)";
            if (File.Exists(f))
            {
                byte[] name = ResBlock(f, 1775), head = ResBlock(f, 1776);
                what = name == null ? "(unreadable)" : Encoding.ASCII.GetString(name).TrimEnd('\0');
                if (head != null && head.Length >= 12 && BitConverter.ToInt32(head, 0) == 0x06EF0018)
                    what += "  (mission " + (BitConverter.ToInt32(head, 8) - 2).ToString("00") + ")";
            }
            lines.Add(slot + "  " + what);
        }
        return lines;
    }

    // a deleted save goes to "save backups" next to TNPlus.exe, named after its slot and the time; returns that file
    static string BackupSave(string f, int slot)
    {
        string bk = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "save backups");
        Directory.CreateDirectory(bk);
        string to = Path.Combine(bk, "SAVE" + slot.ToString("00") + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".RES");
        File.Move(f, to);
        return to;
    }

    // one block of a Looking Glass "LG Res File v2" (a save): directory offset at 0x7C, there u16 count, u32 first data
    // offset, then per block u16 id, u32 size | flags << 24, u32 packed size | type << 24 (blocks 4-aligned). Null if
    // not there or packed.
    static byte[] ResBlock(string path, int id)
    {
        try
        {
            byte[] d = File.ReadAllBytes(path);
            if (d.Length < 0x80 || Encoding.ASCII.GetString(d, 0, 14) != "LG Res File v2") return null;
            int diro = BitConverter.ToInt32(d, 0x7C);
            int n = BitConverter.ToUInt16(d, diro), off = BitConverter.ToInt32(d, diro + 2), p = diro + 6;
            for (int i = 0; i < n; i++, p += 10)
            {
                uint a = BitConverter.ToUInt32(d, p + 2), b = BitConverter.ToUInt32(d, p + 6);
                bool packed = ((a >> 24) & 1) != 0;
                int len = (int)(packed ? b & 0xFFFFFF : a & 0xFFFFFF);
                if (BitConverter.ToUInt16(d, p) == id)
                {
                    if (packed) return null;
                    byte[] r = new byte[len];
                    Array.Copy(d, off, r, 0, len);
                    return r;
                }
                off += (len + 3) & ~3;
            }
        }
        catch { }
        return null;
    }
}
