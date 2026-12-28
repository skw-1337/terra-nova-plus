// Terra Nova Plus - the launcher's window (1.2.13), its own check: TNPlus.exe --selftest-pages DIR draws every page into
// DIR (one picture each, at 100, 125 and 150 %, in English and French) without showing a window, and looks at every
// text while it is drawn: one that is longer than its place is listed ("CUT"), and so are two controls that cover each
// other. Nothing is written but those pictures: no setting, no save. Exit code: 1 when something is listed.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

static partial class TNPlus
{
    static partial class L13
    {
        static List<string> audit;                   // what is wrong; null: nobody looks
        static string auditAt = "";

        static void AuditSay(string what)
        {
            string l = auditAt + ": " + what;
            if (!audit.Contains(l)) audit.Add(l);
        }

        // a text drawn in a box (in pixels)
        static void AuditIn(Graphics g, string s, Font f, Rectangle box, TextFormatFlags tf)
        {
            if (string.IsNullOrEmpty(s)) return;
            if ((tf & TextFormatFlags.WordBreak) != 0)
            {
                Size m = TextRenderer.MeasureText(g, s, f, new Size(box.Width, 9000), TFWrap);
                if (m.Height > box.Height + 1 || m.Width > box.Width + 1) AuditSay("CUT \"" + s + "\" needs " + m.Width + " x " + m.Height + ", has " + box.Width + " x " + box.Height);
                return;
            }
            Size one = TextRenderer.MeasureText(g, s, f, new Size(9000, 9000), TF);
            if ((tf & TextFormatFlags.PathEllipsis) == 0 && one.Width > box.Width) AuditSay("CUT \"" + s + "\" needs " + one.Width + ", has " + box.Width);
            if (one.Height > box.Height + 3) AuditSay("CUT in height \"" + s + "\" needs " + one.Height + ", has " + box.Height);
        }

        // a text drawn at a point: where it ends, in 100 % units
        static void AuditAt(Graphics g, string s, float right)
        {
            if (right > g.VisibleClipBounds.Right + 0.5f) AuditSay("CUT \"" + s + "\" ends at " + right.ToString("0") + " of " + g.VisibleClipBounds.Right.ToString("0"));
        }

        static void AuditPlaces(Control on)
        {
            for (int i = 0; i < on.Controls.Count; i++)
            {
                Control a = on.Controls[i];
                if (Gone(a)) continue;
                if (!on.ClientRectangle.Contains(a.Bounds)) AuditSay("outside: " + a.GetType().Name + " \"" + a.Text + "\"");
                for (int j = i + 1; j < on.Controls.Count; j++)
                    if (!Gone(on.Controls[j]) && a.Bounds.IntersectsWith(on.Controls[j].Bounds)) AuditSay("one over the other: \"" + a.Text + "\", \"" + on.Controls[j].Text + "\"");
                if (a is Surface) AuditPlaces(a);
            }
        }

        // what the screen would show of a control and of those on it
        static void DrawTree(Control c, Graphics to, int x, int y)
        {
            Surface s = c as Surface;
            Drawn d = c as Drawn;
            if (s != null) to.DrawImageUnscaled(s.Bmp, x, y);
            else if (d != null) using (Bitmap b = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height), PixelFormat.Format32bppRgb)) { d.DrawAlone(b); to.DrawImageUnscaled(b, x, y); }
            for (int i = c.Controls.Count - 1; i >= 0; i--)
                if (!Gone(c.Controls[i]) && !IsPage(c.Controls[i])) DrawTree(c.Controls[i], to, x + c.Controls[i].Left, y + c.Controls[i].Top);
        }

        static bool IsPage(Control c) { return pages.Exists(p => p.At == c); }

        // the whole window with this page
        static Bitmap Shot(string page)
        {
            Page p = Find(page);
            if (p.Name == null && p != now) Go(page == "bug" || page == "cd" ? "settings" : "play");   // (the menu shows where the player came from)
            Go(page);
            Bitmap b = new Bitmap(root.Width, root.Height, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b)) { DrawTree(root, g, 0, 0); DrawTree(p.At, g, p.At.Left, p.At.Top); }
            return b;
        }

        static IEnumerable<Drawn> All(Control c)
        {
            foreach (Control k in c.Controls)
            {
                Drawn d = k as Drawn;
                if (d != null) yield return d;
                foreach (Drawn e in All(k)) yield return e;
            }
        }

        static void DrawOnly(Drawn d) { using (Bitmap b = new Bitmap(Math.Max(1, d.Width), Math.Max(1, d.Height), PixelFormat.Format32bppRgb)) d.DrawAlone(b); }

        // everything that can be written on a page: the tips, each line of the lists
        static void AuditPage(Page p)
        {
            AuditPlaces(p.At);
            foreach (Drawn d in All(p.At))
            {
                Drop l = d as Drop;
                if (l != null)
                {
                    int was = l.Selected;
                    for (int i = 0; i < l.Items.Count; i++) { l.Peek(i); DrawOnly(l); }
                    l.Peek(was);
                }
                if (d.Tip == null) continue;
                if (p.Id == "play") { p.Shown(d); foreach (Drawn l2 in All(p.At)) if (l2 is LedLine) DrawOnly(l2); p.Shown(null); continue; }   // (its line of words is a LedLine)
                if (p.Help == null) { AuditSay("a tip and no line to show it: \"" + d.Text + "\""); continue; }
                string own = p.Help.Text;
                p.Help.Text = d.Tip;
                DrawOnly(p.Help);
                p.Help.Text = own;
            }
        }

        // the lights: the picture's name, the version in use, GitHub's answer (made up; the longest numbers last)
        static string Answer(string tag, bool pre) { return "{\"tag_name\":\"v" + tag + "\",\"prerelease\":" + (pre ? "true" : "false") + "}"; }
        static readonly string[][] LIGHTS = {
            new[] { "beta_out", "1.2.10", Answer("1.2.13-beta.2", true) + Answer("1.2.10", false) }, new[] { "behind", "1.2.10", Answer("1.2.13", false) + Answer("1.2.13-beta.2", true) },
            new[] { "in_the_beta", "1.2.13-beta.2", Answer("1.2.13-beta.2", true) + Answer("1.2.10", false) }, new[] { "no_answer", "1.2.13-beta.2", null },
            new[] { null, "1.2.13-beta.2", Answer("1.10.14-beta.12", true) + Answer("1.10.13", false) }, new[] { null, "1.10.14-beta.11", Answer("1.10.14-beta.12", true) + Answer("1.10.13", false) } };

        // the start screen in every state, and the button with it
        static void AuditPlay()
        {
            string dir = GameDir, set = GameDirSet;
            int target = LaunchTarget, music = OptMusic, at = startAt, size = SizeNow(), fov = OptFov;
            Action look = delegate { Sync(); foreach (Drawn d in All(Find("play").At)) DrawOnly(d); };
            state = State.Starting; look(); joined = true; look(); waits = true; look(); joined = waits = false;
            state = State.Running; look(); stopping = true; state = State.Starting; look(); stopping = false; state = State.Idle;
            someGame = true; look(); someGame = false;
            iniRefused = true; look(); iniRefused = false;
            folderRefused = true; look(); folderRefused = false;
            IniUnread = true; look(); IniUnread = false;
            for (int i = 0; i < 8; i++) { SetSize(i); look(); OptFov = 1; look(); OptFov = 0; }
            foreach (int[] p in PRESETS) { SetSize(p[0]); OptDetail = p[1]; OptDistance = p[2]; OptObjDist = p[3]; OptFreelook = p[4] == 1; look(); }
            OptDetail = 2; OptDistance = 1; OptObjDist = 2; OptFreelook = true; SetSize(size); OptFov = fov;
            OptMusic = 3; look(); OptMusic = music;
            LaunchTarget = 1; look(); LaunchTarget = target;
            say = DemoMissing(2); look(); say = null;
            foreach (string s in new[] { ClosedSaid(), Refused("C:\\Games<"), Refused("C:\\" + new string('g', 80) + "\\" + new string('m', 80)), T("The game did not start. ", "Le jeu n'a pas d\u00e9marr\u00e9. ") + "Game folder not found. Set game_dir in TNPlus.ini.",
                T("Terra Nova Plus stopped before the game did: its options no longer work in this game. ", "Terra Nova Plus s'est arr\u00eat\u00e9 avant le jeu : ses options ne marchent plus dans cette partie. "),
                T("START AT needs one save of yours: play the first mission and save once.", "COMMENCER \u00c0 a besoin d'une sauvegarde \u00e0 toi : joue la premi\u00e8re mission et sauvegarde une fois."),
                T("The game's 9 save slots are all used. Empty one with Saves, next to START AT.", "Les 9 emplacements de sauvegarde sont pris. Lib\u00e8res-en un avec Sauvegardes, \u00e0 c\u00f4t\u00e9.") }) { say = s; look(); }
            say = null;
            GameDirSet = ExeDir; look();
            GameDir = ""; hdCheckedDir = null; look();
            GameDirSet = ""; look();
            GameDir = dir; GameDirSet = set; hdCheckedDir = null; names = null; startAt = at;
            foreach (string[] s in LIGHTS)
            {
                channels = ReadChannels(s[2], s[1]); Sync();
                foreach (string page in new[] { "play", "settings" }) AuditPage(Find(page));
                foreach (string page in new[] { "play", "settings" }) foreach (Drawn d in All(Find(page).At)) DrawOnly(d);
            }
            channels = null; OptUpdateCheck = false; look(); foreach (Drawn d in All(Find("settings").At)) DrawOnly(d); OptUpdateCheck = true;
            Sync();
        }

        internal static int SelfTest(string dir, params float[] scales)
        {
            if (scales.Length == 0) scales = new[] { 1f, 1.25f, 1.5f };
            HdPayload.Use(false, false);
            Directory.CreateDirectory(dir);
            installs = ResolveGameDir();
            if (GameDir == "") GameDir = @"C:\Program Files (x86)\Steam\steamapps\common\Terra Nova Strike Force Centauri";
            ApplyDisplay();
            ReadScale();
            audit = new List<string>();
            int n = 0;
            foreach (float k in scales)
                foreach (string lang in new[] { "EN" })
                    foreach (bool plain in new[] { false, true })   // (plain: the letters of a PC without Bahnschrift, looked at and not kept)
                    {
                        K = k; segoe = plain; names = null;
                        MakeFonts();
                        gone.Clear();
                        now = before = null;
                        auditAt = lang + " " + (int)(k * 100) + " %" + (plain ? " Segoe" : "");
                        string head = auditAt;
                        Build();
                        auditAt = head + ", menu";
                        foreach (Control c in root.Controls) if (!IsPage(c) && !root.ClientRectangle.Contains(c.Bounds)) AuditSay("outside: " + c.Text);
                        foreach (Page p in pages)
                        {
                            auditAt = head + ", " + p.Id;
                            using (Bitmap b = Shot(p.Id))
                                if (!plain) { b.Save(Path.Combine(dir, p.Id + "_" + lang.ToLowerInvariant() + "_" + (int)(k * 100) + ".png"), ImageFormat.Png); n++; }
                            AuditPage(p);
                        }
                        auditAt = head + ", states";
                        AuditPlay();
                        auditAt = head + ", keys";
                        n += KeysStates(plain ? null : dir, lang.ToLowerInvariant() + "_" + (int)(k * 100));
                        auditAt = head + ", states";
                        n += AuditTools(plain ? null : dir, "_" + lang.ToLowerInvariant() + "_" + (int)(k * 100) + ".png");   // (Launcher13Tools.cs)
                        if (!plain)
                        {
                            state = State.Running;
                            using (Bitmap b = Shot("play")) b.Save(Path.Combine(dir, "play_running_" + lang.ToLowerInvariant() + "_" + (int)(k * 100) + ".png"), ImageFormat.Png);
                            state = State.Idle; n++;
                            foreach (string[] s in LIGHTS)
                            {
                                if (s[0] == null) continue;
                                channels = ReadChannels(s[2], s[1]); verTxt.Text = "Plus " + s[1];
                                Sync();
                                using (Bitmap b = Shot("play")) b.Save(Path.Combine(dir, "play_lights_" + s[0] + "_" + (int)(k * 100) + ".png"), ImageFormat.Png);
                                n++;
                            }
                            channels = null; verTxt.Text = "Plus " + VERSION; Sync();
                        }
                        auditAt = head + ", question";
                        foreach (string[] q in new[] {
                            new[] { T("Close the game now? What you did since your last save is lost.", "Fermer le jeu maintenant ? Ce que tu as fait depuis ta derni\u00e8re sauvegarde est perdu."), T("Stop the game", "Arr\u00eater le jeu"), T("Keep playing", "Continuer") },
                            new[] { Refused(dir), "OK", null } })
                            using (Surface s = AskFace(q[0], q[1], q[2], delegate { }))
                            using (Bitmap b = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppRgb))
                            {
                                AuditPlaces(s);
                                using (Graphics g = Graphics.FromImage(b)) DrawTree(s, g, 0, 0);
                                if (!plain) { b.Save(Path.Combine(dir, "question" + (q[2] == null ? "2" : "1") + "_" + lang.ToLowerInvariant() + "_" + (int)(k * 100) + ".png"), ImageFormat.Png); n++; }
                            }
                        root.Dispose();
                    }
            Console.WriteLine(n + " pictures in " + dir);
            foreach (string l in audit) Console.WriteLine(l);
            Console.WriteLine(audit.Count == 0 ? "No text is cut, nothing covers anything." : audit.Count + " thing(s) to look at.");
            return audit.Count == 0 ? 0 : 1;
        }
    }
}
