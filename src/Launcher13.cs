// Terra Nova Plus - the launcher's window (1.2.13): the window itself, its left menu, its pages, the language, the settings
// it changes, and the game it starts. The window of 1.2 (TNPlusGui.cs) is still there: TNPlus.exe --old-window.
//
// HOW IT IS MADE, for who adds a page:
// - Pages() lists them. A page is a Surface of 610 x 500 filled by a function; everything is placed for 100 %, ScaleTree
//   brings it to the screen's scale. The whole window is built again when the language changes: keep no control in a
//   static that Build does not fill again.
// - A setting is shown by Flip / Choice / List (Launcher13Pages.cs): how to read it, how to change it. Each registers
//   itself in syncs, so Sync() brings the whole window up to the settings. After a change: Changed() (writes TNPlus.ini).
// - A text is written T("English", "French"), where it is used.
// - What a line does goes in its Tip: the page's help line shows it while the mouse is on it.
// - TNPlus.exe --selftest-pages DIR draws every page into pictures and lists the texts that are cut: run it at the end.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static partial class TNPlus
{

    static partial class L13
    {
        const int SIDE_W = 150, PAGE_W = 610, PAGE_H = 500, CARD_W = 574;

        static Form form;                           // (null while the pages are drawn without a window)
        static Surface root;
        static readonly List<Action> syncs = new List<Action>();
        static bool syncing;
        static string[] passed = new string[0];     // --pid and --conf (tests), handed on to the game's process

        // ---------------------------------------------------------------- the language
        // English only. The French texts stay beside them, for a translation one day: nothing in the window turns them on.
        static bool french = false;
        static string T(string english, string frenchText) { return french ? frenchText : english; }

        // ---------------------------------------------------------------- the pages
        class Page
        {
            public string Id, Name;                 // (Name: in the left menu; null: reached from another page)
            public Action<Surface> Fill;
            public Surface At;
            public Nav Entry;
            public Txt Help;                        // where the tips are read on this page
            public Action<Drawn> Shown;             // (Display: the pictures of the line pointed at)
            public Page(string id, string name, Action<Surface> fill) { Id = id; Name = name; Fill = fill; }
        }
        static List<Page> pages;
        static Page now, before;                    // the page shown, the one to go back to

        static List<Page> Pages()
        {
            return new List<Page> {
                new Page("play", T("Play", "Jouer"), PlayPage),
                new Page("display", T("Display", "Affichage"), DisplayPage),
                new Page("controls", T("Controls", "Commandes"), ControlsPage),
                new Page("sound", T("Sound", "Son"), SoundPage),
                new Page("settings", T("Settings", "R\u00e9glages"), SettingsPage),
                new Page("uplink", "Uplink", UplinkPage),
                new Page("saves", null, SavesPage), new Page("bug", null, BugPage), new Page("cd", null, CdPage),   // Launcher13Tools.cs
                new Page("news", null, NewsPage), new Page("help", null, HelpPage), new Page("credits", null, CreditsPage) };
        }

        static Page Find(string id) { return pages.Find(p => p.Id == id); }

        static void Go(string id)
        {
            Page p = Find(id);
            if (p == null || p == now) return;
            if (now != null && now.Id == "controls") KeysLeave();
            if (p.Name == null && now != null && now.Name != null) before = now;
            now = p;
            foreach (Page q in pages)
            {
                q.At.Visible = q == p;
                if (q.Entry != null) { q.Entry.On = q == (p.Name != null ? p : before); q.Entry.Invalidate(); }
            }
            HelpShow(null);
            if (p.Id == "saves") SavesShown();
            Sync();
        }

        static void Back() { Go(before != null ? before.Id : "play"); }

        // the help line of the page: what the control under the mouse does (null: the page's own words)
        static void HelpShow(Drawn d)
        {
            if (now == null) return;
            if (now.Help != null && d != null) now.Help.Text = d.Tip;
            if (now.Shown != null) now.Shown(d);
        }

        // ---------------------------------------------------------------- building
        static Txt verTxt;
        static Link newsLink;

        static void Build()
        {
            syncs.Clear();
            root = new Surface(0, 0, SIDE_W + PAGE_W, PAGE_H);
            root.Look = delegate(Graphics g) {
                g.Clear(CBack);
                using (Brush b = new SolidBrush(CPanel)) g.FillRectangle(b, 0, 0, SIDE_W - 1, PAGE_H);
                using (Pen p = new Pen(CLine)) g.DrawLine(p, SIDE_W - 1, 0, SIDE_W - 1, PAGE_H);
                Spaced(g, "TERRA NOVA", F17b, CYellow, 18, 15, 0.6f);
                using (Brush b = new SolidBrush(CYellow)) g.FillRectangle(b, 18, 64, 66, 2);
                using (Pen p = new Pen(CLine)) g.DrawLine(p, 10, 239, SIDE_W - 11, 239);
            };
            pages = Pages();
            root.Controls.Add(verTxt = new Txt { Text = "Plus " + VERSION, F = F11, Ink = CDim, Bounds = new Rectangle(18, 40, SIDE_W - 22, 16) });
            int y = 80;
            foreach (Page p in pages)
            {
                Page q = p;
                q.At = new Surface(SIDE_W, 0, PAGE_W, PAGE_H) { Visible = false };
                q.Fill(q.At);
                root.Controls.Add(q.At);
                if (q.Name == null) continue;
                bool up = q.Id == "uplink";
                if (up) y = 250;
                q.Entry = new Nav { Text = q.Name, Bounds = new Rectangle(10, y, SIDE_W - 21, 29) };
                if (up) { q.Entry.Accent = CBlue; q.Entry.Idle = CSky; }
                q.Entry.Click += delegate { Go(q.Id); };
                root.Controls.Add(q.Entry);
                y += 30;
            }
            newsLink = new Link { Text = T("What's new", "Nouveaut\u00e9s"), Ink = CSky, Bounds = new Rectangle(18, 444, SIDE_W - 24, 18) };
            newsLink.Click += delegate { Go("news"); };
            Link help = new Link { Text = T("Help", "Aide"), Bounds = new Rectangle(18, 466, 44, 18) }, credits = new Link { Text = T("Credits", "Cr\u00e9dits"), Bounds = new Rectangle(70, 466, 60, 18) };
            help.Click += delegate { Go("help"); };
            credits.Click += delegate { Go("credits"); };
            root.Controls.AddRange(new Control[] { newsLink, help, credits });
            ScaleTree(root);
            root.Size = new Size(S(SIDE_W + PAGE_W), S(PAGE_H));
        }

        // shown or not. A control says "not visible" too while its page is hidden: what was asked is kept beside it
        static readonly Dictionary<Control, bool> gone = new Dictionary<Control, bool>();
        static void Put(Control c, bool on) { gone[c] = !on; c.Visible = on; }
        static bool Gone(Control c) { bool g; return gone.TryGetValue(c, out g) && g; }

        static void Sync()
        {
            if (syncing) return;
            syncing = true;
            try { foreach (Action a in syncs.ToArray()) a(); } finally { syncing = false; }
        }

        // a setting was changed here: written to TNPlus.ini at once, by the program's own SaveSettings
        static bool iniRefused;
        static void Changed()
        {
            ApplyDisplay();
            SaveIni();
            Sync();
        }
        static void SaveIni() { SaveSettings(); iniRefused = IniSaveFailed; if (!IniUnread) iniSeen = IniStamp(); }

        // ---------------------------------------------------------------- TNPlus.ini changed by somebody else (a second window, the
        // player's editor) while this window is open: read again, or the next change here would put all the old lines back
        static string iniSeen, iniNext;              // the file as this window knows it; the same, a moment ago
        static bool redo, dropped;                   // (the window is to be made again with it; a list is open)
        static string IniStamp()
        {
            try { FileInfo f = new FileInfo(IniPath); return f.Exists ? f.Length + " " + f.LastWriteTimeUtc.Ticks : null; } catch { return null; }
        }

        // at once: before the settings are used. Else only once it has stopped changing (an editor writes it in several goes)
        static void IniLook(bool atOnce)
        {
            string s = IniStamp();
            if (s == null || s == iniSeen) return;
            if (!atOnce && s != iniNext) { iniNext = s; return; }
            KeyState keys = KeyState.Now();
            string dir = GameDir, set = GameDirSet;
            string[] why = GameDirWhy;
            int target = LaunchTarget, tries = IniTries;
            ResetKeys();                             // (the file only holds the keys that were changed)
            DisplayRefused = "";
            IniTries = 1;
            try { LoadSettings(); } finally { IniTries = tries; }
            if (IniUnread) { keys.Put(); return; }   // (held: the next look)
            iniSeen = s;
            if (GameDir == (set != "" ? set : dir)) { GameDir = dir; GameDirSet = set; GameDirWhy = why; }
            else { GameDirSet = ""; GameDirWhy = null; hdCheckedDir = null; names = null; installs = ResolveGameDir(); }
            if (LaunchTarget != target) startAt = LaunchTarget > 0 ? CAMPAIGN.Length + LaunchTarget : 0;
            ApplyDisplay();
            if (!KeyState.Now().Same(keys)) keyUndo.Clear();   // (an undo would put the keys of before back, all of them)
            if (KeysWaiting) KeysLeave();            // (what it would have answered was about the keys of before)
            iniRefused = false;
            redo = true;
            Sync();
        }

        // ---------------------------------------------------------------- the folder of TN+ itself
        // The game is started with a file written there. Where Windows refuses it (Program Files) the start fails, and so does
        // the log that would say why: tried beforehand
        static bool folderRefused;
        static void FolderLook()
        {
            folderRefused = false;
            string f = Path.Combine(ExeDir, "TNPlus_launch.conf");
            bool there = File.Exists(f);
            try
            {
                new FileStream(f, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete).Dispose();
                if (!there) File.Delete(f);
            }
            catch (UnauthorizedAccessException) { folderRefused = true; }
            catch { }
        }
        static string FolderSaid()
        {
            return T("Windows does not let TN+ write in its own folder, so the game can't be started from here. Move TN+ to another folder.",
            "Windows emp\u00eache TN+ d'\u00e9crire dans son dossier : le jeu ne peut pas d\u00e9marrer d'ici. D\u00e9place TN+ dans un autre dossier.");
        }

        // ---------------------------------------------------------------- the window
        // True: this command line is for here (and it is done). Called before anything is read or written
        internal static bool Early(string[] args)
        {
            int i = Array.IndexOf(args, "--selftest-pages");
            if (i < 0) return false;
            Environment.ExitCode = SelfTest(i + 1 < args.Length ? args[i + 1] : ".");
            return true;
        }

        internal static void Window(string[] args)
        {
            List<string> keep = new List<string>();
            foreach (string o in new[] { "--pid", "--conf" })
            {
                int i = Array.IndexOf(args, o);
                if (i >= 0 && i + 1 < args.Length) { keep.Add(o); keep.Add("\"" + args[i + 1] + "\""); }
            }
            passed = keep.ToArray();
            ShowWindow(GetConsoleWindow(), 0);       // the window alone: no console behind it
            try { SetProcessDPIAware(); } catch { }  // (before the first window: Windows would stretch the pictures)
            Application.EnableVisualStyles();
            installs = ResolveGameDir();
            ApplyDisplay();
            ReadScale();
            form = new Form { Text = TITLE + " " + VERSION, BackColor = CBack, ForeColor = CText, FormBorderStyle = FormBorderStyle.FixedSingle, MaximizeBox = false,
                AutoScaleMode = AutoScaleMode.None, StartPosition = FormStartPosition.CenterScreen, KeyPreview = true };
            try { form.Icon = Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location); } catch { }
            form.ClientSize = new Size(100, 100);
            Size edge = form.Size - form.ClientSize;
            K = FitScale(K, Screen.PrimaryScreen.WorkingArea.Size - edge);
            MakeFonts();
            form.Font = F13;
            DarkBar(form);
            startAt = LaunchTarget > 0 ? CAMPAIGN.Length + LaunchTarget : 0;
            iniSeen = IniUnread ? null : IniStamp();
            FolderLook();
            Rebuild("play");
            form.KeyDown += delegate(object o, KeyEventArgs e) {
                if (e.KeyCode == Keys.Escape && now != null && now.Name == null) { e.Handled = true; Back(); }
            };
            KeysFilter filter = new KeysFilter();
            Application.AddMessageFilter(filter);
            System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 400 };
            tick.Tick += delegate { GameTick(); };
            form.Shown += delegate {
                playBtn.Focus();
                GameTick();
                tick.Start();
                LookForNewer();
                CopyAtVersion();                     // (Launcher13Copies.cs: all the saves, the first time this version is opened)
            };
            Application.Run(form);
            tick.Stop();
            Application.RemoveMessageFilter(filter);
        }

        // the window's inside made (again): at the start, and when the language changes
        static void Rebuild(string page)
        {
            Surface old = root;
            gone.Clear();
            now = before = null;
            Build();
            form.ClientSize = root.Size;
            form.Controls.Add(root);
            Go(page);
            if (old != null) { form.Controls.Remove(old); old.Dispose(); }
        }

        class KeysFilter : IMessageFilter
        {
            public bool PreFilterMessage(ref Message m) { return now != null && now.Id == "controls" && (Form.ActiveForm == form || form.ContainsFocus) && KeysCatch(ref m); }   // (the second: on a hidden desktop)
        }

        // what opens in another program: the browser, the folder. (The checks replace it: nothing opens there)
        static Action<string> opener = delegate(string what) { Process.Start(what); };
        static void Open(string what) { try { opener(what); } catch { } }

        // ---------------------------------------------------------------- a newer version?
        // The two lights, STABLE and BETA, on the Play page and in Settings. What they say comes from ReadChannels
        // (TNPlusGui.cs), as in the window of 1.2
        static Channels channels;                    // null: not asked yet, or the answer has not come
        static bool looking;

        static Channels LightsNow()
        {
            if (OptUpdateCheck && channels != null) return channels;
            string t = OptUpdateCheck ? "CHECKING..." : "CHECK OFF", h = OptUpdateCheck ? "Asking GitHub for the newest version." : "Terra Nova Plus doesn't look for new versions. You can turn it back on in Settings.";
            return new Channels { StableText = "STABLE: " + t, BetaText = "BETA: " + t, StableHelp = h, BetaHelp = h };
        }

        // both lights in a row of a page
        static void Lights(Control on, int x, int y, int w, int h)
        {
            const int GAP = 10;
            Lamp s = new Lamp { Bounds = new Rectangle(x, y, (w - GAP) / 2, h) }, b = new Lamp { Bounds = new Rectangle(x + (w + GAP) / 2, y, (w - GAP) / 2, h) };
            on.Controls.Add(s);
            on.Controls.Add(b);
            syncs.Add(delegate {
                Channels c = LightsNow();
                s.Say(c.StableLight, c.StableText, c.StableUrl, c.StableHelp);
                b.Say(c.BetaLight, c.BetaText, c.BetaUrl, c.BetaHelp);
            });
        }

        static void LookForNewer()
        {
            if (!OptUpdateCheck || looking || channels != null && channels.Stable != null) return;
            channels = null;
            looking = true;
            Thread t = new Thread(delegate() {
                string all = ReleaseList() ?? ReleaseList();   // (the first request can be slow)
                try
                {
                    form.BeginInvoke((Action)delegate {
                        looking = false;
                        channels = ReadChannels(all, VERSION);
                        Sync();
                    });
                }
                catch { }                            // (the window is closed)
            });
            t.IsBackground = true;
            t.Start();
        }

        // ================================================================ the game
        // It is started by a second TNPlus.exe without a window (--play, or --attach for a game that already runs), which stays
        // beside it as TN+ always did: this window can be closed, the game goes on. The two know each other by an event with
        // a name made from the folder: it is there as long as that process, and setting it means STOP.
        static string RunName { get { return "TNPlus13_" + Sum(Encoding.UTF8.GetBytes(ExeDir.ToLowerInvariant())).Substring(0, 16); } }
        const string LOG = "TNPlus_log.txt";         // what the console showed, for the game being played

        // the game's folder, handed on by the window: TNPlus.ini holds another one when its own can't be used and a copy of
        // the game was found instead (GameDirSet), and the game would then be refused after a "Ready"
        internal static string GameArg() { return GameDir == "" ? "" : " --game \"" + GameDir.TrimEnd('\\') + "\\.\""; }   // (never a \ just before the quote: "D:\" would run on)
        internal static void TakeGame(string[] args)
        {
            int i = Array.IndexOf(args, "--game");
            if (i < 0 || i + 1 >= args.Length || !args[i + 1].EndsWith("\\.")) return;
            string dir = args[i + 1].Substring(0, args[i + 1].Length - 1);
            GameDir = dir.Length > 3 ? dir.TrimEnd('\\') : dir;
            ApplyDisplay();                          // (HD or not: it depends on the game)
        }

        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

        internal static int Child(bool attach, string[] args)
        {
            TakeGame(args);
            bool first;
            EventWaitHandle stop = new EventWaitHandle(false, EventResetMode.ManualReset, RunName, out first);
            if (!first) return 3;                    // (another one is at it)
            try { Console.SetOut(TextWriter.Synchronized(new StreamWriter(new FileStream(Path.Combine(ExeDir, LOG), FileMode.Create, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(true)) { AutoFlush = true })); }
            catch { Console.SetOut(TextWriter.Null); }
            Thread t = new Thread(delegate() {
                stop.WaitOne();
                Process p = launched;
                if (p != null)
                {
                    Console.WriteLine("Stopped from the launcher.");
                    try { if (!p.CloseMainWindow() || !p.WaitForExit(2500)) p.Kill(); } catch { }
                    Thread.Sleep(5000);              // (Run sees it closed and ends by itself, well before that)
                }
                try { Release(); } catch { }
                Environment.Exit(0);
            });
            t.IsBackground = true;
            t.Start();
            if (attach) { launched = null; Run(); return 0; }
            try { if (!Launch()) return 1; }
            catch (Exception e) { Console.WriteLine(e.Message); return 1; }   // (a file missing, a folder refused: the window says it)
            bool ours = launched != null;
            Stopwatch played = Stopwatch.StartNew();
            Run();
            GC.KeepAlive(stop);
            if (!ours || played.Elapsed.TotalSeconds >= 4) return 0;
            Console.WriteLine("DOSBox closed after " + played.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s.");
            return CLOSED_AT_ONCE;
        }
        const int CLOSED_AT_ONCE = 4;                // (no player leaves the game that soon: DOSBox could not start it)

        enum State { Idle, Starting, Running }
        static State state;
        static Process child;
        static bool joined, stopping, saidStop;      // (joined: a game that TN+ did not start)
        static bool waits;                           // (joined, and no DOSBox runs yet)
        static DateTime lastSeen;
        static string say;                           // the start screen's line when there is something to say, and its light
        static Color sayInk;

        static void Tell(string text, Color light) { say = text; sayInk = light; Sync(); }

        static bool DosBoxRuns()
        {
            Process[] l = Process.GetProcessesByName("dosbox-staging");
            foreach (Process p in l) p.Dispose();
            return l.Length > 0;
        }

        static bool ChildRuns()
        {
            if (child != null && !child.HasExited) return true;
            EventWaitHandle e;
            if (!EventWaitHandle.TryOpenExisting(RunName, out e)) return false;
            e.Dispose();
            return true;
        }

        static bool someGame;                        // a DOSBox runs that is not ours
        static void GameTick()
        {
            if (form == null || (!dropped && Application.OpenForms.Count <= 1))   // (not behind a question or an open list)
            {
                IniLook(false);
                if (redo && form != null) { redo = false; Rebuild(now.Id); }
            }
            bool runs = ChildRuns(), dos = DosBoxRuns();
            State s = !runs ? State.Idle : dos && !(stopping && !joined) ? State.Running : state == State.Running && joined ? State.Running : State.Starting;
            if (dos) lastSeen = DateTime.UtcNow;
            bool other = !runs && dos;
            if (waits && dos) waits = false;
            if (s == state && other == someGame) { if (s == State.Running && joined && (DateTime.UtcNow - lastSeen).TotalSeconds > 4) StopGame(); return; }
            State was = state;
            state = s;
            someGame = other;
            if (s == State.Running && was != s)
            {
                say = null;
                if (was == State.Starting) form.WindowState = FormWindowState.Minimized;   // (out of the game's way; back when it ends)
            }
            if (s == State.Idle && was != s)
            {
                int code = -1;
                try { if (child != null) code = child.ExitCode; } catch { }
                child = null;
                say = null;
                if (code == CLOSED_AT_ONCE && !saidStop)
                {
                    say = ClosedSaid();
                    sayInk = CRed;
                }
                else if (was == State.Running && code != 0 && code != -1 && !saidStop)
                {   // (TN+ itself fell over; -1: it was started by another window, nothing is known)
                    say = T("Terra Nova Plus stopped before the game did: its options no longer work in this game. ", "Terra Nova Plus s'est arr\u00eat\u00e9 avant le jeu : ses options ne marchent plus dans cette partie. ");
                    sayInk = CRed;
                }
                else if (code != 0 && code != -1 && code != 3 && !saidStop) { FolderLook(); say = folderRefused ? FolderSaid() : T("The game did not start. ", "Le jeu n'a pas d\u00e9marr\u00e9. ") + LastLine(); sayInk = CRed; }
                stopping = saidStop = joined = waits = false;
                if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            }
            Sync();
        }

        static string ClosedSaid()
        {
            return T("The game closed as soon as it started. Start it from Steam or GOG: if it closes there too, have its files checked there.",
                "Le jeu s'est ferm\u00e9 aussit\u00f4t. Lance-le depuis Steam ou GOG : s'il se ferme l\u00e0 aussi, fais-y v\u00e9rifier ses fichiers.");
        }

        static string LastLine()
        {
            try
            {
                using (StreamReader r = new StreamReader(new FileStream(Path.Combine(ExeDir, LOG), FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
                {
                    string[] l = r.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    return l.Length > 0 ? Middle(l[l.Length - 1], 105) : "";   // (two lines at most on the page; whole in the log)
                }
            }
            catch { return ""; }
        }

        static void StartGame(bool attach)
        {
            if (ChildRuns()) return;
            IniLook(true);
            ApplyDisplay();
            SaveIni();
            StringBuilder a = new StringBuilder(attach ? "--attach" : "--play");
            foreach (string p in passed) a.Append(' ').Append(p);
            a.Append(GameArg());
            ProcessStartInfo i = new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, a.ToString());
            i.UseShellExecute = false;
            i.CreateNoWindow = true;
            i.WorkingDirectory = ExeDir;
            AllowSetForegroundWindow(-1);            // (the game is started by the other process: Windows could leave its window behind the others)
            try { child = Process.Start(i); }
            catch (Exception e) { Tell(T("The game did not start. ", "Le jeu n'a pas d\u00e9marr\u00e9. ") + e.Message, CRed); return; }
            bool dos = DosBoxRuns();
            joined = attach || dos;
            waits = joined && !dos;
            stopping = saidStop = false;
            lastSeen = DateTime.UtcNow;
            say = null;
            state = State.Starting;
            Sync();
        }

        static void StopGame()
        {
            EventWaitHandle e;
            stopping = saidStop = true;
            if (EventWaitHandle.TryOpenExisting(RunName, out e)) { e.Set(); e.Dispose(); }
            Sync();
        }

        // PLAY's click: start, or stop what runs
        static void PlayClick()
        {
            if (state != State.Idle)
            {
                if (state == State.Starting && !joined) return;   // (a few seconds: nothing to stop yet)
                if (joined || Ask(T("Stop the game", "Arr\u00eater le jeu"), T("Close the game now? What you did since your last save is lost.",
                    "Fermer le jeu maintenant ? Ce que tu as fait depuis ta derni\u00e8re sauvegarde est perdu."), T("Stop the game", "Arr\u00eater le jeu"), T("Keep playing", "Continuer"))) StopGame();
                return;
            }
            if (someGame) { StartGame(true); return; }
            IniLook(true);
            if (GameDir == "") { GamesMenu(gameLine); return; }
            FolderLook();
            if (folderRefused) { Tell(FolderSaid(), CRed); return; }
            if (!IsInstall(GameDir)) { Tell(Refused(GameDir), CRed); return; }   // (moved, or a file taken away, since this window was opened)
            int demo = startAt - CAMPAIGN.Length;
            if (demo > 0 && !HasDemo(GameDir, demo)) { Tell(DemoMissing(demo), CRed); return; }
            CopyAtVersion();                         // (another folder of the game was picked since)
            string kept = KeepSaves(Path.Combine(GameDir, "TNOVA"));   // every save has its copy before the game can write over one
            if (kept != null && !Ask(TITLE, T("Your saves could not be copied to \"save backups\" (", "Tes sauvegardes n'ont pas pu \u00eatre copi\u00e9es dans \u00ab save backups \u00bb (") + kept +
                T("). They are still in the game as they were. Play anyway?", "). Elles sont toujours dans le jeu, intactes. Jouer quand m\u00eame ?"), T("Play", "Jouer"), T("Cancel", "Annuler"))) return;
            if (startAt > 0 && demo <= 0)
            {
                string name, why = StartAt(GameDir, startAt - 1, out name);
                if (why != null) { Tell(why, CRed); return; }
                bool fr = ExeLanguage(GameDir) == "French";
                if (!Ask("START AT", T("The mission is ready. In the game's menu, click ", "La mission est pr\u00eate. Dans le menu du jeu, clique sur ") + (fr ? "Charger le jeu" : "Load Game") +
                    T(", then \"", ", puis \u00ab ") + name + T("\".", " \u00bb."), T("Start the game", "Lancer le jeu"), T("Cancel", "Annuler"))) return;
            }
            StartGame(false);
        }

        static string DemoMissing(int n)
        {
            return T("The 1996 demo " + n + " is not in this copy of the game (folder " + TARGET_DIRS[n] + ").", "La d\u00e9mo 1996 n\u00b0 " + n + " n'est pas dans cette copie du jeu (dossier " + TARGET_DIRS[n] + ").");
        }

        // ---------------------------------------------------------------- the game's folder
        static List<string> installs = new List<string>();

        static void SetGame(string dir)
        {
            GameDir = dir; GameDirSet = ""; GameDirWhy = null; hdCheckedDir = null;
            say = null;
            names = null;
            Changed();
        }

        static void GamesMenu(Control at)
        {
            if (state != State.Idle) return;
            List<string> l = new List<string>(), dirs = new List<string>(installs);
            if (GameDir != "" && !dirs.Exists(d => string.Equals(d, GameDir, StringComparison.OrdinalIgnoreCase))) dirs.Add(GameDir);
            foreach (string d in dirs) l.Add(KindName(d) + "   " + d);
            l.Add(T("Another folder...", "Un autre dossier..."));
            l.Add(T("I have the CD...", "J'ai le CD..."));
            Popup(at, l, dirs.FindIndex(d => string.Equals(d, GameDir, StringComparison.OrdinalIgnoreCase)), 12, new[] { dirs.Count }, delegate(int i) {
                if (i < dirs.Count) SetGame(dirs[i]);
                else if (i == dirs.Count) PickGame();
                else Go("cd");
            });
        }

        static string KindName(string dir) { string k = InstallKind(dir); return k == "OTHER" ? T("OTHER", "AUTRE") : k; }

        static void PickGame()
        {
            string dir;
            using (FolderBrowserDialog d = new FolderBrowserDialog { ShowNewFolderButton = false, SelectedPath = GameDir,
                Description = T("The game's folder: the one that holds TNOVA and _DOSBOX", "Le dossier du jeu : celui qui contient TNOVA et _DOSBOX") })
            {
                if (d.ShowDialog(form) != DialogResult.OK) return;
                dir = d.SelectedPath;
            }
            string up = "";
            try { up = Path.GetDirectoryName(dir.TrimEnd('\\')) ?? ""; } catch { }
            if (!IsInstall(dir) && IsInstall(up)) dir = up;   // (TNOVA itself was picked)
            if (IsInstall(dir)) { SetGame(dir); return; }
            Ask(TITLE, Refused(dir), "OK", null);
        }

        // why a folder can't be used, in the player's words (InstallProblem says it for the console)
        static string Refused(string dir)
        {
            if (BadPath(dir)) return T("The game_dir line of TNPlus.ini holds a character that no folder can have. Click Change to show where the game is.", "La ligne game_dir de TNPlus.ini contient un caract\u00e8re qu'aucun dossier ne peut avoir. Clique sur Changer pour montrer o\u00f9 est le jeu.");
            string db = Path.Combine(dir, "_DOSBOX");
            if (!Directory.Exists(dir)) return T("This folder is not there any more. Click Change to show where the game is: ", "Ce dossier n'est plus l\u00e0. Clique sur Changer pour montrer o\u00f9 est le jeu : ") + Middle(dir, 60);
            if (File.Exists(Path.Combine(db, "TerraNova.sh")) && !File.Exists(Path.Combine(db, "dosbox-staging.exe")))
                return T("This is Steam's Linux edition. In Steam: right-click the game, Properties, Compatibility, tick \"Force the use of a specific Steam Play compatibility tool\" and pick a Proton.",
                    "C'est l'\u00e9dition Linux de Steam. Dans Steam : clic droit sur le jeu, Propri\u00e9t\u00e9s, Compatibilit\u00e9, coche \u00ab Forcer l'utilisation d'un outil de compatibilit\u00e9 \u00bb et choisis un Proton.");
            if (IsOldGog(dir)) return T("This is GOG's 1.08 build. In GOG Galaxy: the game's settings, Manage installation, Configure, Beta channel. Then come back here.",
                "C'est la version 1.08 de GOG. Dans GOG Galaxy : r\u00e9glages du jeu, G\u00e9rer l'installation, Configurer, canal Beta. Puis reviens ici.");
            if (dir.Length + 40 >= 260) return T("The path of this folder is too long for Windows. Move the game to a shorter one, C:\\Games for example.", "Le chemin de ce dossier est trop long pour Windows. D\u00e9place le jeu dans un plus court, C:\\Jeux par exemple.");
            if (File.Exists(Path.Combine(db, "dosbox_terranova_windows.conf")))
                return T("dosbox-staging.exe is missing in the game's folder _DOSBOX. Have the game's files checked in Steam or GOG Galaxy; an antivirus may have taken it.", "dosbox-staging.exe manque dans le dossier _DOSBOX du jeu. Fais v\u00e9rifier les fichiers du jeu dans Steam ou GOG Galaxy ; un antivirus l'a peut-\u00eatre pris.");
            return T("Terra Nova is not in this folder. Pick the one that holds TNOVA and _DOSBOX. The game comes from Steam or GOG; with a CD copy, see \"I have the CD\" in Settings.",
                "Terra Nova n'est pas dans ce dossier. Choisis celui qui contient TNOVA et _DOSBOX. Le jeu vient de Steam ou de GOG ; avec un CD, voir \u00ab J'ai le CD \u00bb dans R\u00e9glages.");
        }

        static string Sum(byte[] b)
        {
            using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "");
        }
    }
}
