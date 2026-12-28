// Terra Nova Plus - the launcher's window (1.2.13), its pages: Play, Display, Controls (the keys have their own file),
// Sound, Settings, Uplink, and the small text pages. How a page is made: see the top of Launcher13.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

static partial class TNPlus
{
    static partial class L13
    {
        // ---------------------------------------------------------------- a setting on a card: its name, how to read and change it
        static Switch Flip(Control on, string text, int x, int y, int w, Func<bool> get, Action<bool> set, string tip, string shows = null)
        {
            Switch s = new Switch { Text = text, Tip = tip, Shows = shows, Bounds = new Rectangle(x, y, w, 22) };
            s.Changed += delegate { if (!syncing) { set(s.Checked); Changed(); } };
            syncs.Add(delegate { s.Checked = get(); });
            on.Controls.Add(s);
            return s;
        }

        static void Label(Control on, string text, int x, int y, int w, string tip, string shows)
        {
            on.Controls.Add(new Txt { Text = text, Tip = tip, Shows = shows, Bounds = new Rectangle(x, y, w, 22) });
        }

        static Seg Choice(Control on, string text, int x, int y, int w, string[] items, Func<int> get, Action<int> set, string tip, string shows = null)
        {
            Seg s = new Seg { Items = items, Tip = tip, Shows = shows, Bounds = new Rectangle(x, y, 10, 22) };
            s.Fit(x + w);
            Label(on, text, x, y, s.Left - x - 6, tip, shows);
            s.Changed += delegate { if (!syncing) { set(s.Selected); Changed(); } };
            syncs.Add(delegate { s.Selected = get(); });
            on.Controls.Add(s);
            return s;
        }

        // (extra: a line added to the list while the setting has a value of its own that none of the others says)
        static Drop List(Control on, string text, int x, int y, int w, int listW, string[] items, Func<int> get, Action<int> set, string tip, string shows = null, Func<string> extra = null)
        {
            Drop s = new Drop { Items = new List<string>(items), Tip = tip, Shows = shows, Bounds = new Rectangle(x + w - listW, y, listW, 22) };
            Label(on, text, x, y, w - listW - 6, tip, shows);
            s.Changed += delegate { if (!syncing && s.Selected < items.Length) { set(s.Selected); Changed(); } };
            syncs.Add(delegate {
                string more = extra != null ? extra() : null;
                while (s.Items.Count > items.Length) s.Items.RemoveAt(s.Items.Count - 1);
                if (more != null) s.Items.Add(more);
                s.Selected = more != null ? items.Length : get();
            });
            on.Controls.Add(s);
            return s;
        }

        // the help line of a page: idle, its own words; else the tip of what the mouse is on
        static Txt HelpLine(Control on, string idle, int x, int y, int w, int h)
        {
            Txt t = new Txt { Text = idle, F = F11, Ink = CSoft, Wrap = true, Bounds = new Rectangle(x, y, w, h) };
            on.Controls.Add(t);
            return t;
        }

        static Txt Words(Control on, string text, Font f, Color ink, int x, int y, int w, int h, bool wrap = false)
        {
            Txt t = new Txt { Text = text, F = f, Ink = ink, Wrap = wrap, Bounds = new Rectangle(x, y, w, h) };
            on.Controls.Add(t);
            return t;
        }

        static void Shade(Graphics g, RectangleF r, Color from, Color to, float angle)
        {
            SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;    // (whole pixels: two shades side by side leave no line between them)
            using (LinearGradientBrush b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), from, to, angle)) g.FillRectangle(b, r);
            g.SmoothingMode = was;
        }

        // ================================================================ PLAY
        static Big playBtn;
        static GameLine gameLine;
        static Drop startDrop;
        static int startAt;                          // 0 the game's menus, 1 to 37 a mission, then the two demos
        static string[] names;                       // the missions' own names, from the game's files (null: not read yet)

        static void PlayPage(Surface p)
        {
            Surface at = p;
            p.Look = delegate(Graphics g) {
                Cover(g, Picture("l13_play.jpg"), new RectangleF(0, 0, PAGE_W, PAGE_H));
                Shade(g, new RectangleF(0, 0, PAGE_W, 120), Color.FromArgb(225, CBack), Color.FromArgb(0, CBack), 90);
                Shade(g, new RectangleF(0, 300, PAGE_W, 110), Color.FromArgb(0, CBack), Color.FromArgb(205, CBack), 90);
                Shade(g, new RectangleF(0, 410, PAGE_W, PAGE_H - 410), Color.FromArgb(205, CBack), Color.FromArgb(205, CBack), 90);
                if (state == State.Idle) Glow(g, new RectangleF(18, 422, 187, 62), CYellow);
            };
            string change = T("Change", "Changer");
            int cw = Math.Max(84, WidthOf(change, F12, 26));
            Btn ch = null;
            ch = Button(p, change, PAGE_W - 18 - cw, 15, cw, 28, delegate { GamesMenu(ch); });
            gameLine = new GameLine { Bounds = new Rectangle(18, 14, PAGE_W - 18 - cw - 12 - 18, 30) };
            gameLine.Click += delegate { GamesMenu(gameLine); };
            p.Controls.Add(gameLine);

            Lights(p, 18, 52, CARD_W, 34);
            LedLine led = new LedLine { Bounds = new Rectangle(18, 372, CARD_W, 38) };
            p.Controls.Add(led);
            Drawn told = null;                       // (the light under the mouse: the line below says what it means)
            Action line = delegate {
                Color ink;
                string text = StatusText(out ink);
                led.On = told == null ? ink : CLedOff;
                led.Text = told == null ? text : told.Tip;
                led.Invalidate();
            };
            Find2(p).Shown = delegate(Drawn d) { if (d == told && d == null) return; told = d; line(); };
            playBtn = new Big { Text = T("PLAY", "JOUER"), StopText = T("STOP", "ARR\u00caTER"), Arrow = true, Bounds = new Rectangle(18, 422, 187, 62) };
            playBtn.Click += delegate { PlayClick(); };
            p.Controls.Add(playBtn);
            startDrop = new Drop { Caption = T("START AT", "COMMENCER \u00c0"), Rows = 14, F = F13, Bounds = new Rectangle(219, 433, 250, 51), Gaps = new[] { 1, CAMPAIGN.Length + 1 } };
            startDrop.Changed += delegate {
                if (syncing) return;
                startAt = startDrop.Selected;
                say = null;
                LaunchTarget = Math.Max(0, startAt - CAMPAIGN.Length);
                Changed();
            };
            p.Controls.Add(startDrop);
            string saves = T("Saves", "Sauvegardes");
            Btn beside = Button(p, saves, 479, 446, WidthOf(saves, F12, 24), 26, delegate { Go("saves"); });
            Btn alone = Button(p, saves, 219, 446, WidthOf(saves, F12, 24), 26, delegate { Go("saves"); });   // (its place without START AT)

            State drawn = State.Idle;
            syncs.Add(delegate {
                bool none = GameDir == "";
                string lang = none ? "" : ExeLanguage(GameDir);
                gameLine.Bad = none;
                gameLine.Kind = none ? "" : KindName(GameDir);
                gameLine.Dir = none ? GameDirSet != "" ? T("The folder in TNPlus.ini can't be used. Click Change.", "Le dossier de TNPlus.ini ne convient pas. Clique sur Changer.")
                    : oldGogDir != "" ? T("GOG's old 1.08: pick the Beta channel in GOG Galaxy.", "Vieille version 1.08 de GOG. Dans GOG Galaxy, choisis le canal Beta.")
                    : T("Game not found. Click Change to show where it is.", "Jeu introuvable. Clique sur Changer pour montrer o\u00f9 il est.") : GameDir;
                gameLine.Tip = none && GameDirSet == "" && oldGogDir != "" ? Refused(oldGogDir) : null;
                gameLine.Invalidate();
                if (names == null)
                {
                    names = none ? new string[0] : MissionNames(GameDir);
                    startDrop.Items = StartItems();
                }
                // START AT is a cheat, hidden until it is turned on in Settings. A demo picked before (launch = in TNPlus.ini) still shows it
                if (!OptStartAt && startAt <= CAMPAIGN.Length) startAt = 0;
                bool shown = OptStartAt || startAt > 0;
                Put(startDrop, shown); Put(beside, shown); Put(alone, !shown);
                startDrop.Selected = startAt;
                startDrop.Enabled = state == State.Idle && !someGame;
                playBtn.Stop = state == State.Running;
                playBtn.Busy = state == State.Starting;
                playBtn.BusyText = stopping ? T("STOPPING", "ARR\u00caT...") : waits ? T("WAITING", "ATTENTE") : T("STARTING", "LANCEMENT");
                playBtn.Invalidate();
                line();
                if (drawn != state) { drawn = state; at.Dirty(); }
            });
        }

        static List<string> StartItems()
        {
            List<string> l = new List<string> { T("From the game's menus", "Depuis les menus du jeu") };
            for (int i = 0; i < CAMPAIGN.Length; i++)
            {
                int n = CAMPAIGN[i] - 1;
                string own = names != null && n < names.Length ? names[n].Trim() : "";
                l.Add(own == "" ? "Mission " + (i + 1).ToString("00") : (i + 1).ToString("00") + "  " + Titled(own));
            }
            l.Add(T("1996 demo 1", "D\u00e9mo 1996 n\u00b0 1"));
            l.Add(T("1996 demo 2", "D\u00e9mo 1996 n\u00b0 2"));
            return l;
        }

        // the start screen's line: what runs, what is wrong, or what PLAY will start
        static string StatusText(out Color ink)
        {
            ink = CYellow;
            if (stopping) return T("Closing the game...", "Fermeture du jeu...");
            if (state == State.Starting && waits) return T("Waiting for Terra Nova: start it in DOSBox Staging. Click WAITING to give up.", "En attente de Terra Nova : lance-le dans DOSBox Staging. Clique sur ATTENTE pour abandonner.");
            if (state == State.Starting) return joined ? T("Joining the game that runs...", "TN+ rejoint le jeu en cours...") : T("The game is starting...", "Le jeu d\u00e9marre...");
            if (state == State.Running)
            {
                ink = CGreen;
                return T("The game is running. A change made here counts from the next start.", "Le jeu tourne. Un r\u00e9glage chang\u00e9 ici compte au prochain lancement.");
            }
            if (say != null) { ink = sayInk; return say; }
            ink = CRed;
            if (folderRefused && !someGame) return FolderSaid();
            if (GameDir == "") return GameDirSet != "" ? Refused(GameDirSet) : oldGogDir != "" ? Refused(oldGogDir)
                : T("Terra Nova comes from Steam or GOG. With a CD copy, see \"I have the CD\" in Settings.", "Terra Nova vient de Steam ou de GOG. Avec un CD, voir \u00ab J'ai le CD \u00bb dans R\u00e9glages.");
            if (IniUnread) return T("Another program holds TNPlus.ini: your settings could not be read, nothing is written over them. Close that program.",
                "Un autre programme occupe TNPlus.ini : tes r\u00e9glages n'ont pas pu \u00eatre lus, rien n'est \u00e9crit par-dessus. Ferme ce programme.");
            if (iniRefused) return T("Windows does not let TN+ write TNPlus.ini in this folder: your choices will be lost. Move TN+ to another folder.",
                "Windows emp\u00eache TN+ d'\u00e9crire TNPlus.ini dans ce dossier : tes choix seront perdus. D\u00e9place TN+ dans un autre dossier.");
            ink = CYellow;
            if (someGame) return T("A game is already running. PLAY joins it: mouse look, view distance and the fixes work, not HD.",
                "Un jeu tourne d\u00e9j\u00e0. JOUER le rejoint : la vue \u00e0 la souris, la distance et les correctifs marchent, pas la HD.");
            if (LaunchTarget > 0)
            {
                if (!HasDemo(GameDir, LaunchTarget)) { ink = CRed; return DemoMissing(LaunchTarget); }
                ink = CGreen;
                return Display == 0 ? T("Ready. The demo, in 320 x 200.", "Pr\u00eat. La d\u00e9mo, en 320 x 200.") : T("Ready. The demo, in 320 x 400: it has no HD.", "Pr\u00eat. La d\u00e9mo, en 320 x 400 : elle n'a pas la HD.");
            }
            if (DisplayRefused != "") return T("Ready, in HD: ", "Pr\u00eat, en HD : ") + DisplayWarning() + ".";
            string why;
            if (Display == 2 && !HdAvailable(out why)) return T("Ready, in 320 x 400: HD does not know this version of the game.", "Pr\u00eat, en 320 x 400 : la HD ne conna\u00eet pas cette version du jeu.");
            if (OptMusic == 3 && RomSize()) return T("Ready. awe32.raw is not the right size (exactly 1 MB): the music plays with Roland.", "Pr\u00eat. awe32.raw n'a pas la bonne taille (1 Mo exactement) : la musique passe en Roland.");
            if (OptMusic == 3 && AweRom() == null) return T("Ready. The AWE32 ROM is missing: the music plays with Roland.", "Pr\u00eat. Il manque la ROM AWE32 : la musique passe en Roland.");
            if (GameDirSet != "") return T("Ready. The folder in TNPlus.ini can't be used: this copy of the game was found instead.", "Pr\u00eat. Le dossier de TNPlus.ini ne convient pas : cette copie du jeu a \u00e9t\u00e9 trouv\u00e9e \u00e0 la place.");
            ink = CGreen;
            int p = PresetNow();
            string size = new[] { "320 x 200", "320 x 400", "640 x 400", "848 x 480", "1280 x 720" }[GuiDisplay()];
            return T("Ready. ", "Pr\u00eat. ") + (p < 0 ? T("Your own mix, ", "Tes r\u00e9glages, ") : T(PresetName(p) + " preset, ", "Pr\u00e9r\u00e9glage " + PresetName(p) + ", ")) + size + ".";
        }

        // ================================================================ DISPLAY
        // The presets of this window: the picture's settings and freelook. The three of the console menu (ApplyPreset) with
        // the distance of the objects, the field of view and the smoke; Light is new.
        // {resolution (GuiDisplay), terrain, view distance, objects, freelook, smoke}
        internal static readonly int[][] PRESETS = { new[] { 0, 0, 0, 0, 0, 0 }, new[] { 1, 1, 1, 1, 1, 0 }, new[] { 4, 2, 1, 2, 1, 1 }, new[] { 3, 1, 0, 0, 1, 0 } };
        static string PresetName(int i) { return new[] { T("Original", "Original"), T("Classic+", "Classique+"), T("Best", "Complet"), T("Light", "L\u00e9ger"), T("Custom", "Perso") }[i]; }
        static int[] ownMix;                         // the player's own mix, while a preset is tried: Custom brings it back

        static int[] MixNow() { return new[] { WideMode() == 1 ? -1 : GuiDisplay(), OptDetail, OptDistance, OptObjDist, OptFreelook ? 1 : 0, OptThickSmoke ? 1 : 0, WideMode(), Display, OptFov }; }

        // the preset in use, -1: none. (The smoke is left out: new settings start as Best without it)
        internal static int PresetNow()
        {
            int[] m = MixNow();
            if (OptFov != 0) return -1;
            for (int p = 0; p < PRESETS.Length; p++)
            {
                bool same = true;
                for (int i = 0; i < 5; i++) same &= m[i] == PRESETS[p][i];
                if (same) return p;
            }
            return -1;
        }

        internal static void SetPreset(int p)
        {
            if (p >= PRESETS.Length)
            {
                if (ownMix == null || PresetNow() < 0) return;
                SetWideMode(ownMix[6]); Display = ownMix[7]; OptFov = ownMix[8];
                OptDetail = ownMix[1]; OptDistance = ownMix[2]; OptObjDist = ownMix[3]; OptFreelook = ownMix[4] == 1; OptThickSmoke = ownMix[5] == 1;
            }
            else
            {
                int at = PresetNow();
                if (at < 0 || OptThickSmoke != (PRESETS[at][5] == 1)) ownMix = MixNow();   // (the smoke too is a choice of his)
                int[] v = PRESETS[p];
                SetSize(v[0]);
                OptDetail = v[1]; OptDistance = v[2]; OptObjDist = v[3]; OptFreelook = v[4] == 1; OptThickSmoke = v[5] == 1; OptFov = 0;
            }
            Changed();
        }

        // the resolutions, and after them the three that DOSBox can stretch to 16:9 (widescreen = 1)
        static string[] Sizes()
        {
            string wide = T(" wide", " large"), str = T(" stretched", " \u00e9tir\u00e9");
            return new[] { "320 x 200", "320 x 400", "640 x 400", "848 x 480" + wide, "1280 x 720" + wide, "320 x 200" + str, "320 x 400" + str, "640 x 400" + str };
        }
        internal static int SizeNow() { return WideMode() == 1 ? 5 + Display : GuiDisplay(); }
        internal static void SetSize(int i)
        {
            DisplayRefused = "";
            if (i >= 5) { Display = i - 5; SetWideMode(1); }
            else { SetGuiDisplay(i); if (i < 3) SetWideMode(0); }
        }

        static void DisplayPage(Surface p)
        {
            Surface c = Card(p, T("PRESET", "PR\u00c9R\u00c9GLAGE"), delegate { return T("Sets the lines below, not Scaling and Frame counter", "R\u00e8gle les lignes du dessous, sauf la mise \u00e0 l'\u00e9chelle et le compteur"); }, 16, 106);
            string[] lines = { T("As in 1996", "Comme en 1996"), T("Old look, small extras", "D'\u00e9poque, avec des plus"), T("Everything on", "Tout activ\u00e9"), T("For older PCs", "Pour vieux PC"), T("Your own mix", "Ton m\u00e9lange") };
            string[] tips = { T("The game's own picture and controls.", "L'image et les commandes du jeu, comme en 1996."),
                T("The 1996 look in 320 x 400, with the mouse look and a farther view.", "L'aspect de 1996 en 320 x 400, avec la vue \u00e0 la souris et une vue plus lointaine."),
                T("1280 x 720, the smoothest ground, everything drawn far away, the reactive smoke.", "1280 x 720, le sol le plus net, tout dessin\u00e9 au loin, la fum\u00e9e r\u00e9active."),
                T("848 x 480, wide, with the distances of the game: much less work for the PC than Best.", "848 x 480, en large, avec les distances du jeu : bien moins de travail pour le PC que Complet."),
                T("Change any line below and it becomes your own mix. A click here brings it back after a preset, as long as this window is open.", "Change une ligne plus bas et \u00e7a devient ton m\u00e9lange. Un clic ici le ram\u00e8ne apr\u00e8s un pr\u00e9r\u00e9glage, tant que cette fen\u00eatre est ouverte.") };
            for (int i = 0; i < 5; i++)
            {
                int n = i;
                PresetTile t = new PresetTile { Text = PresetName(i), Line = lines[i], Tip = tips[i], Bounds = new Rectangle(13 + i * 111, 34, 104, 60) };
                t.Click += delegate { SetPreset(n); };
                syncs.Add(delegate { int at = PresetNow(); t.On = n == (at < 0 ? 4 : at); t.Invalidate(); });
                c.Controls.Add(t);
            }

            c = Card(p, T("PICTURE", "IMAGE"), delegate {
                string why;
                return Display == 2 && LaunchTarget == 0 && GameDir != "" && !HdAvailable(out why) ? T("No HD for this version of the game: 320 x 400 is used", "Pas de HD pour cette version du jeu : 320 x 400 \u00e0 la place")
                    : T("Point at a line to see what it does", "Passe la souris sur une ligne pour voir ce qu'elle fait");
            }, 134, 154);
            Surface picture = c;
            string hint = null;
            syncs.Add(delegate { string h; string s = HdAvailable(out h) + "|" + Display + LaunchTarget + GameDir; if (s != hint) { hint = s; picture.Dirty(); } });
            const int L = 13, LW = 263, R = 300, RW = 261;
            List(c, T("Resolution", "R\u00e9solution"), L, 36, LW, 158, Sizes(), SizeNow, SetSize,
                T("320 x 200 is the game of 1996. 848 x 480 and 1280 x 720 are true 16:9 HD, in the full game only. Stretched: DOSBox pulls the picture to 16:9.",
                "320 x 200, c'est le jeu de 1996. 848 x 480 et 1280 x 720 sont de la vraie HD en 16:9, dans le jeu complet seulement. \u00c9tir\u00e9 : DOSBox tire l'image en 16:9."), "res");
            List(c, T("Field of view", "Champ de vision"), L, 65, LW, 138, new[] { T("The game's", "Celui du jeu"), "90\u00b0", "100\u00b0", "110\u00b0" }, delegate { return OptFov; }, delegate(int i) { OptFov = i; },
                T("How wide you see. The game shows 84.5 degrees, about 101 in 16:9. The small cockpit cameras keep theirs.", "La largeur de la vue. Le jeu montre 84,5 degr\u00e9s, environ 101 en 16:9. Les petites cam\u00e9ras du cockpit gardent la leur."), "fov");
            List(c, T("Scaling", "Mise \u00e0 l'\u00e9chelle"), L, 94, LW, 138, new[] { T("Sharp", "Nette"), T("The game's", "Celle du jeu") }, delegate { return 1 - OptScaling; }, delegate(int i) { OptScaling = 1 - i; },
                T("How the picture is brought to your screen's size. Sharp: every pixel has the same size, so the picture shimmers much less when the view moves.",
                "Comment l'image est mise \u00e0 la taille de ton \u00e9cran. Nette : tous les pixels ont la m\u00eame taille, l'image scintille bien moins quand la vue bouge."));
            Flip(c, T("Frame counter", "Compteur d'images"), L, 123, LW, delegate { return OptFpsCounter; }, delegate(bool b) { OptFpsCounter = b; },
                T("The number of pictures a second, small, at the top right. In every resolution of the full game.", "Le nombre d'images par seconde, en petit, en haut \u00e0 droite. Dans toutes les r\u00e9solutions du jeu complet."));
            Choice(c, "Terrain", R, 36, RW, new[] { T("Game", "Jeu"), T("Sharp", "Net"), T("Sharper", "Plus net") }, delegate { return OptDetail; }, delegate(int i) { OptDetail = i; },
                T("Smooth ground instead of stair steps, up to 32 cells away (Sharp) or 48 (Sharper). In HD, Sharper goes less far by itself when the PC can't keep up.",
                "Un sol lisse au lieu de marches d'escalier, jusqu'\u00e0 32 cases (Net) ou 48 (Plus net). En HD, Plus net va moins loin de lui-m\u00eame quand le PC ne suit pas."), "ter");
            Choice(c, T("View distance", "Distance de vue"), R, 65, RW, new[] { T("Normal", "Normale"), T("Far", "Loin") }, delegate { return OptDistance; }, delegate(int i) { OptDistance = i; },
                T("Far pushes the fog back. The " + KeyLabel(ScanDistance, 0) + " key changes it in a mission.", "Loin repousse le brouillard. La touche " + KeyLabel(ScanDistance, 0) + " la change en mission."));
            Choice(c, T("Objects", "Objets"), R, 94, RW, new[] { T("Game", "Jeu"), T("Far", "Loin"), "Max" }, delegate { return OptObjDist; }, delegate(int i) { OptObjDist = i; },
                T("How far trees, bushes, units and buildings are drawn.", "Jusqu'o\u00f9 les arbres, les buissons, les unit\u00e9s et les b\u00e2timents sont dessin\u00e9s."), "obj");
            Flip(c, T("Reactive smoke", "Fum\u00e9e r\u00e9active"), R, 123, RW, delegate { return OptThickSmoke; }, delegate(bool b) { OptThickSmoke = b; },
                T("Smoke grenades make a wide, thick cloud that hides whoever is behind it. Shots go through and leave holes, explosions blow it away, then it closes again.",
                "Les fumig\u00e8nes font un nuage large et \u00e9pais qui cache ce qu'il y a derri\u00e8re. Les tirs passent et laissent des trous, les explosions le soufflent, puis il se referme."), "smk").New = T("NEW", "NEUF");

            // the pictures: before and after, for the line pointed at
            string shown = "smk";
            c = Card(p, T("PREVIEW", "APER\u00c7U"), delegate { return T("Real pictures of the game", "De vraies images du jeu"); }, 300, 184);
            Surface pre = c;
            Action<Graphics> frame = c.Look;
            Dictionary<string, string[]> says = new Dictionary<string, string[]> {
                { "res", new[] { "320 x 400", "1280 x 720" } }, { "fov", new[] { T("The game's", "Celui du jeu"), "110\u00b0" } }, { "ter", new[] { T("Game", "Jeu"), T("Sharper", "Plus net") } },
                { "obj", new[] { T("Game", "Jeu"), "Max" } }, { "smk", new[] { T("Off: as in 1996", "Sans : comme en 1996"), T("On: shots leave holes in it", "Avec : les tirs y font des trous") } } };
            c.Look = delegate(Graphics g) {
                frame(g);
                if (shown == null)
                {
                    Plate(g, new RectangleF(13, 34, 548, 106), 4, CPanel, Color.Empty);
                    StrIn(g, T("No picture for this one", "Pas d'image pour celui-ci"), F11, CDim, new RectangleF(13, 34, 548, 106), TFMid);
                    return;
                }
                for (int i = 0; i < 2; i++)
                {
                    RectangleF r = new RectangleF(13 + i * 275, 34, 273, 106);
                    Cover(g, Picture("l13_" + shown + (i == 0 ? "_a.jpg" : "_b.jpg")), r);
                    float w = StrW(g, says[shown][i], F11) + 16;
                    Plate(g, new RectangleF(r.X + 7, r.Bottom - 24, w, 18), 3, Color.FromArgb(215, CBack), Color.Empty);
                    StrIn(g, says[shown][i], F11, Color.White, new RectangleF(r.X + 7, r.Bottom - 24, w, 18), TFMid);
                }
            };
            Page me = Find2(p);
            me.Help = HelpLine(c, T("Here, the reactive smoke. A change counts from the next start of the game.", "Ici, la fum\u00e9e r\u00e9active. Un changement compte au prochain lancement du jeu."), 13, 146, 548, 34);
            me.Shown = delegate(Drawn d) {
                if (d == null || d is PresetTile || shown == d.Shows) return;
                shown = d.Shows;
                pre.Dirty();
            };
        }

        // the page being filled (its own entry in pages)
        static Page Find2(Surface p) { return pages.Find(q => q.At == p); }

        // ================================================================ CONTROLS
        static float pitchShare;                     // sensitivity_y for one of sensitivity_x: the ini's own share is kept
        static void ControlsPage(Surface p)
        {
            Page me = Find2(p);
            Surface c = Card(p, T("MOUSE AND MOVEMENT", "SOURIS ET D\u00c9PLACEMENT"), null, 16, 124);
            const int L = 13, LW = 263, R = 300, RW = 261;
            Flip(c, T("Mouse freelook", "Vue \u00e0 la souris"), L, 34, LW, delegate { return OptFreelook; }, delegate(bool b) { OptFreelook = b; },
                T("The mouse turns your suit and looks up and down: you fire where you look. The " + KeyLabel(ScanFreelook, 0) + " key turns it on and off in a mission.",
                "La souris tourne ton armure et regarde en haut et en bas : tu tires o\u00f9 tu regardes. La touche " + KeyLabel(ScanFreelook, 0) + " l'allume et l'\u00e9teint en mission."));
            Flip(c, T("Invert mouse", "Inverser la souris"), R, 34, RW, delegate { return InvertY; }, delegate(bool b) { InvertY = b; },
                T("Mouse forward looks down, like a plane's stick.", "Pousser la souris vers l'avant fait regarder en bas, comme un manche d'avion."));
            string tip = T("How fast the view turns with the mouse look. Up and down follow in the same proportion.", "La vitesse de la vue \u00e0 la souris. Haut et bas suivent dans la m\u00eame proportion.");
            pitchShare = SensX > 0 && SensY > 0 ? SensY / (float)SensX : 8 / 12f;
            Txt name = Words(c, "", F13, CText, L, 62, 140, 22);
            name.Tip = tip;
            Slide s = new Slide { Minimum = 3, Maximum = Math.Max(36, SensX), Tip = tip, Bounds = new Rectangle(L + 143, 62, LW - 143, 22) };
            s.Changed += delegate {
                if (syncing) return;
                SensX = s.Value;
                SensY = Math.Max(1, (int)Math.Round(SensX * pitchShare));
                Changed();
            };
            syncs.Add(delegate { s.Value = SensX; name.Text = T("Mouse speed", "Vitesse souris") + "  x " + (SensX / 12f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); });
            c.Controls.Add(s);
            Flip(c, T("Run instead of Bound", "Courir au lieu de bondir"), R, 62, RW, delegate { return OptRun; }, delegate(bool b) { OptRun = b; },
                T("Shift and a move key: a run at about the same pace, without the game's leap every four strides.", "Maj et une touche de d\u00e9placement : une course \u00e0 peu pr\u00e8s aussi rapide, sans le bond du jeu toutes les quatre foul\u00e9es."));
            me.Help = HelpLine(c, T("Point at a line to see what it does.", "Passe la souris sur une ligne pour voir ce qu'elle fait."), L, 90, 548, 32);
            // KEYS: the rest of the page (Launcher13Keys.cs)
            Surface keys = new Surface(18, KEYS_Y, CARD_W, PAGE_H - KEYS_Y - 10);
            p.Controls.Add(keys);
            KeysBuild(keys);
        }
        const int KEYS_Y = 148;

        // ================================================================ SOUND
        static void SoundPage(Surface p)
        {
            const int L = 13, LW = 263;
            Surface c = Card(p, T("MUSIC", "MUSIQUE"), null, 16, 104);
            List(c, T("Music device", "Carte de musique"), L, 36, 300, 160, new[] { "Roland", "FM (Sound Blaster)", T("The game's own", "Celle du jeu"), "AWE32" }, delegate { return OptMusic; }, delegate(int i) { if (i == 2 && OptMusic != 2 && state == State.Idle) OwnMusicBack(GameDir); OptMusic = i; },
                T("Roland: the MIDI sounds of Windows. FM: the Sound Blaster of 1996. The game's own: its settings are left alone. AWE32: the game's own bank of sounds, which needs the ROM of that card.",
                "Roland : les sons MIDI de Windows. FM : la Sound Blaster de 1996. Celle du jeu : ses r\u00e9glages ne sont pas touch\u00e9s. AWE32 : la banque de sons du jeu, qui a besoin de la ROM de cette carte."));
            LedLine led = new LedLine { Bounds = new Rectangle(L, 70, 420, 19), Tip = T("The AWE32 music needs a copy of the card's ROM: awe32.raw, exactly 1 MB, beside TNPlus.exe. It belongs to Creative and is not part of Terra Nova Plus.",
                "La musique AWE32 a besoin d'une copie de la ROM de la carte : awe32.raw, exactement 1 Mo, \u00e0 c\u00f4t\u00e9 de TNPlus.exe. Elle appartient \u00e0 Creative et n'est pas fournie.") };
            c.Controls.Add(led);
            string browse = T("Browse...", "Parcourir...");
            int bw = WidthOf(browse, F12, 26);
            Btn find = Button(c, browse, CARD_W - 13 - bw, 66, bw, 26, PickRom);
            find.Tip = led.Tip;
            syncs.Add(delegate {
                bool rom = AweRom() != null;
                led.On = rom ? CGreen : CLedOff;
                led.Text = romSaid ?? (rom ? T("AWE32 ROM found", "ROM AWE32 trouv\u00e9e") : RomSize() ? T("awe32.raw is not the right size: exactly 1 MB", "awe32.raw n'a pas la bonne taille : 1 Mo exactement") : T("AWE32 ROM not found", "ROM AWE32 introuvable"));
                led.Invalidate();
            });

            c = Card(p, T("SOUND", "SON"), null, 132, 100);
            Flip(c, T("Fix reversed stereo", "Corriger la st\u00e9r\u00e9o invers\u00e9e"), L, 36, LW, delegate { return OptStereoFix; }, delegate(bool b) { OptStereoFix = b; },
                T("Only if left and right are swapped in your game. The " + KeyLabel(ScanStereo, 0) + " key swaps the sound effects in a mission, to compare.",
                "Seulement si la gauche et la droite sont invers\u00e9es chez toi. La touche " + KeyLabel(ScanStereo, 0) + " inverse les bruitages en mission, pour comparer."));
            Flip(c, T("Beep when an option changes", "Bip quand une option change"), L, 65, LW, delegate { return Sound; }, delegate(bool b) { Sound = b; },
                T("In a mission, a short beep tells you that a Terra Nova Plus key did something: mouse look, noclip, view distance.", "En mission, un petit bip confirme qu'une touche de Terra Nova Plus a agi : vue \u00e0 la souris, noclip, distance de vue."));
            Find2(p).Help = HelpLine(p, T("Point at a line to see what it does. A change counts from the next start of the game.", "Passe la souris sur une ligne pour voir ce qu'elle fait. Un changement compte au prochain lancement du jeu."), 31, 246, 548, 46);
        }

        // the file is there, but it can't be the ROM
        static bool RomSize() { return AweRom() == null && File.Exists(Path.Combine(ExeDir, "awe32.raw")); }
        static string romSaid;
        // the player's own dump of the ROM, copied beside TNPlus.exe under the name the music looks for
        static void PickRom()
        {
            string f;
            using (OpenFileDialog d = new OpenFileDialog { Title = "AWE32 ROM", Filter = "awe32.raw|*.raw;*.rom;*.bin|" + T("All files", "Tous les fichiers") + "|*.*", CheckFileExists = true })
            {
                if (d.ShowDialog(form) != DialogResult.OK) return;
                f = d.FileName;
            }
            romSaid = TakeRom(f);
            Sync();
        }

        internal static string TakeRom(string f)
        {
            string to = Path.Combine(ExeDir, "awe32.raw");
            try
            {
                if (new FileInfo(f).Length != 1048576) return T("Not the AWE32 ROM: it must be exactly 1 048 576 bytes", "Pas la ROM AWE32 : il faut exactement 1 048 576 octets");
                if (string.Equals(Path.GetFullPath(f), Path.GetFullPath(to), StringComparison.OrdinalIgnoreCase)) return null;
                File.Copy(f, to + ".new", true);
                if (File.Exists(to)) File.Delete(to);
                File.Move(to + ".new", to);
                return null;
            }
            catch (Exception e) { try { File.Delete(to + ".new"); } catch { } return T("Not copied: ", "Pas copi\u00e9e : ") + e.Message; }
        }

        // ================================================================ SETTINGS
        static void SettingsPage(Surface p)
        {
            const int L = 13, LW = 263, R = 300, RW = 261;
            Surface c = Card(p, T("GAME", "JEU"), null, 16, 126);
            Flip(c, T("Skip the intro videos", "Passer les vid\u00e9os du d\u00e9but"), L, 36, LW, delegate { return OptSkipIntro; }, delegate(bool b) { OptSkipIntro = b; },
                T("Straight to the main menu: no Looking Glass logo, no opening film. In the full game.", "Directement au menu principal : pas de logo Looking Glass, pas de film d'ouverture. Dans le jeu complet."));
            Flip(c, T("Projectile hits", "Tirs qui touchent"), L, 65, LW, delegate { return OptHitFix; }, delegate(bool b) { OptHitFix = b; },
                T("Above about 30 pictures a second the game misses moving targets (multipulsar, drones). Fixed at any speed, for you and for the enemies.",
                "Au-dessus d'environ 30 images par seconde, le jeu rate les cibles qui bougent (multipulsar, drones). Corrig\u00e9 \u00e0 toute vitesse, pour toi et pour les ennemis."));
            Flip(c, T("Physics speed", "Vitesse de la physique"), L, 94, LW, delegate { return OptPhysFix; }, delegate(bool b) { OptPhysFix = b; },
                T("Without it, the faster the picture, the faster everybody walks, jumps and falls. With it: the same speed on every PC.", "Sans lui, plus l'image est rapide, plus tout le monde marche, saute et tombe vite. Avec lui : la m\u00eame vitesse sur tous les PC."));
            Flip(c, "Noclip", R, 36, RW, delegate { return OptNoclip; }, delegate(bool b) { OptNoclip = b; },
                T("Fly through everything. The " + KeyLabel(ScanNoclip, 0) + " key starts and ends it in a mission. Land before you end it.", "Voler \u00e0 travers tout. La touche " + KeyLabel(ScanNoclip, 0) + " le lance et l'arr\u00eate en mission. Pose-toi avant de l'arr\u00eater.")).Em = T("cheat", "triche");
            string[] speeds = Array.ConvertAll(CYCLE_CHOICES, n => n == 0 ? T("The game's own", "Celle du jeu") : n.ToString("# ### ##0", System.Globalization.CultureInfo.InvariantCulture).Trim());
            Flip(c, "START AT", R, 65, RW, delegate { return OptStartAt; }, delegate(bool b) { OptStartAt = b; if (!b) { startAt = 0; LaunchTarget = 0; } },
                T("Adds START AT to the Play page: begin at any mission, even one you have not reached, or play the 1996 demos.", "Ajoute COMMENCER \u00c0 \u00e0 la page Jouer : commence \u00e0 n'importe quelle mission, m\u00eame pas encore atteinte, ou joue les d\u00e9mos de 1996.")).Em = T("cheat", "triche");
            List(c, T("CPU speed", "Vitesse processeur"), R, 94, RW, 128, speeds, delegate { return Math.Max(0, Array.IndexOf(CYCLE_CHOICES, CpuCycles)); }, delegate(int i) { CpuCycles = CYCLE_CHOICES[i]; },
                T("How fast DOSBox runs the game. Raise it if the game feels slow, lower it if the sound breaks up. DOSBox slows down by itself when the PC can't keep up.",
                "La vitesse \u00e0 laquelle DOSBox fait tourner le jeu. Monte-la si le jeu est lent, baisse-la si le son craque. DOSBox ralentit tout seul quand le PC ne suit pas."), null,
                delegate { return Array.IndexOf(CYCLE_CHOICES, CpuCycles) < 0 ? CpuCycles.ToString() : null; });

            c = Card(p, T("TOOLS", "OUTILS"), null, 154, 108);
            List<Btn> b1 = ButtonRow(c, 13, 34, 27, T("Saves and backups", "Sauvegardes et copies"), (Action)delegate { Go("saves"); }, T("Report a bug...", "Signaler un bug..."), (Action)delegate { Go("bug"); },
                T("I have the CD...", "J'ai le CD..."), (Action)delegate { Go("cd"); });
            List<Btn> b2 = ButtonRow(c, 13, 69, 27, T("Open the folder", "Ouvrir le dossier"), (Action)delegate { Open(ExeDir); }, T("Join a running game", "Rejoindre un jeu en cours"), (Action)delegate { Go("play"); StartGame(true); });
            b1[0].Tip = T("The game's nine saves, and the copies that Terra Nova Plus keeps of them.", "Les neuf sauvegardes du jeu, et les copies que Terra Nova Plus en garde.");
            b1[1].Tip = T("Puts together what is needed to find a bug.", "Rassemble ce qu'il faut pour trouver un bug.");
            b1[2].Tip = T("How to play a copy that comes from the 1996 CD.", "Comment jouer avec une copie qui vient du CD de 1996.");
            b2[0].Tip = T("The folder of Terra Nova Plus: TNPlus.ini, the copies of your saves.", "Le dossier de Terra Nova Plus : TNPlus.ini, les copies de tes sauvegardes.");
            b2[1].Tip = T("For a Terra Nova that you started yourself, in DOSBox Staging. Mouse look, noclip, view distance and most fixes work, HD and object distance do not.", "Pour un Terra Nova que tu as lanc\u00e9 toi-m\u00eame, dans DOSBox Staging. Vue \u00e0 la souris, noclip, distance de vue et la plupart des correctifs marchent, pas la HD ni la distance des objets.");
            syncs.Add(delegate { b2[1].Enabled = state == State.Idle; });

            c = Card(p, "VERSION", null, 274, 140);
            Words(c, TITLE + " " + VERSION, F13, CText, L, 37, 300, 22);
            Lights(c, L, 69, 548, 30);
            string see = T("See the versions on GitHub", "Voir les versions sur GitHub");
            int sw = WidthOf(see, F12, 26);
            Btn hub = Button(c, see, CARD_W - 13 - sw, 34, sw, 27, delegate { Open("https://github.com/skw-1337/terra-nova-plus/releases"); });
            hub.Tip = T("Opens the page in your browser. Nothing is downloaded or installed by itself.", "Ouvre la page dans ton navigateur. Rien n'est t\u00e9l\u00e9charg\u00e9 ni install\u00e9 tout seul.");
            Flip(c, T("Look for new versions", "Chercher les nouvelles versions"), L, 107, LW, delegate { return OptUpdateCheck; }, delegate(bool b) { OptUpdateCheck = b; if (b) LookForNewer(); },
                T("At the start, asks GitHub for the list of the versions. Nothing else is sent.", "Au d\u00e9marrage, demande \u00e0 GitHub le num\u00e9ro de la derni\u00e8re version. Rien d'autre n'est envoy\u00e9."));
            Find2(p).Help = HelpLine(p, T("Point at a line to see what it does. A change counts from the next start of the game.", "Passe la souris sur une ligne pour voir ce qu'elle fait. Un changement compte au prochain lancement du jeu."), 31, 426, 548, 46);
        }

        // ================================================================ UPLINK
        // Its pictures are those of Uplink 2.8.1's own page (docs\ of that version)
        static int upShown = 1;
        static void UplinkPage(Surface p)
        {
            p.Look = delegate(Graphics g) {
                Cover(g, Picture("l13_uplink" + upShown + ".jpg"), new RectangleF(0, 0, PAGE_W, PAGE_H));
                Shade(g, new RectangleF(0, 0, 230, PAGE_H), Color.FromArgb(232, CBack), Color.FromArgb(232, CBack), 0);
                Shade(g, new RectangleF(230, 0, 230, PAGE_H), Color.FromArgb(232, CBack), Color.FromArgb(0, CBack), 0);
                Shade(g, new RectangleF(0, 420, PAGE_W, 80), Color.FromArgb(0, CBack), Color.FromArgb(170, CBack), 90);
                Spaced(g, "TERRA NOVA", F25b, Color.White, 28, 38, 1.5f);
                Spaced(g, "UPLINK", F25b, Color.White, 28, 70, 1.5f);
                string[] l = { T("The whole 1996 campaign, with your own saves", "Toute la campagne de 1996, avec tes sauvegardes"), T("Co-op for two players through Steam", "La coop \u00e0 deux joueurs, par Steam"),
                    T("Terra Nova Plus is already inside", "Terra Nova Plus est d\u00e9j\u00e0 dedans"), T("Works with your copy of the game: Steam, GOG or CD", "Marche avec ta copie du jeu : Steam, GOG ou CD") };
                float y = 144;
                foreach (string s in l)
                {
                    float h = WrapH(g, s, F13, 220);
                    using (Brush b = new SolidBrush(CBlue)) g.FillEllipse(b, 30, y + 6, 5, 5);
                    StrIn(g, s, F13, CText, new RectangleF(45, y, 220, h + 1), TFWrap);
                    y += h + 13;
                }
            };
            Words(p, T("The same game, redrawn in 3D.", "Le m\u00eame jeu, redessin\u00e9 en 3D."), F13, CSky, 28, 108, 260, 20);
            Big get = new Big { Text = T("GET THE LATEST VERSION", "VOIR LA DERNI\u00c8RE VERSION"), F = F15b, Fill = CBlue, Inks = Color.White, Bounds = new Rectangle(28, 330, 246, 50) };
            get.Click += delegate { Open("https://github.com/skw-1337/terra-nova-uplink/releases/latest"); };
            p.Controls.Add(get);
            Button(p, "Discord", 28, 392, 74, 26, delegate { Open("https://discord.gg/UqtEpuUZh3"); });
            Words(p, T("Opens the download page in your browser.", "Ouvre la page de t\u00e9l\u00e9chargement dans ton navigateur."), F11, CSoft, 28, 428, 290, 16);
            List<Thumb> all = new List<Thumb>();
            for (int i = 1; i <= 4; i++)
            {
                int n = i;
                Thumb t = new Thumb { Img = Picture("l13_uplink" + i + ".jpg"), On = i == upShown, Bounds = new Rectangle(PAGE_W - 18 - (5 - i) * 68 + 6, 446, 62, 38) };
                t.Click += delegate { upShown = n; foreach (Thumb o in all) o.On = o == t; p.Dirty(); };
                all.Add(t);
                p.Controls.Add(t);
            }
        }

        // ================================================================ pages of text, reached from the others
        // a title, the way back; what is under it is the page's own
        static int SubPage(Surface p, string title)
        {
            p.Look = delegate(Graphics g) { Spaced(g, title, F20b, CYellow, 18, 18, 1f); };
            string back = T("Back", "Retour");
            int w = WidthOf(back, F12, 26);
            Button(p, back, PAGE_W - 18 - w, 16, w, 28, Back);
            return 60;
        }

        // lines one under the other (a line that begins with - is a point of a list); where the next thing can go
        static int Lines(Surface p, int y, params string[] lines)
        {
            using (Bitmap b = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(b))
                foreach (string l in lines)
                {
                    bool dot = l.StartsWith("- ");
                    string s = dot ? l.Substring(2) : l;
                    int x = dot ? 32 : 18, w = PAGE_W - 18 - x, h = (int)Math.Ceiling(WrapH(g, s, F13, w)) + 1;
                    if (dot) Words(p, "\u2022", F13, CYellow, 18, y, 10, h, true);
                    Words(p, s, F13, CText, x, y, w, h, true);
                    y += h + 9;
                }
            return y;
        }

        // one version: its name, then its lines (closer together than Lines)
        static int NewsPart(Surface p, int y, string name, params string[] lines)
        {
            Words(p, name, F13, CYellow, 18, y, 200, 18);
            y += 21;
            using (Bitmap b = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(b))
                foreach (string l in lines)
                {
                    int h = (int)Math.Ceiling(WrapH(g, l, F12, PAGE_W - 50)) + 1;
                    Words(p, "\u2022", F12, CYellow, 18, y, 10, h, true);
                    Words(p, l, F12, CText, 32, y, PAGE_W - 50, h, true);
                    y += h + 2;
                }
            return y;
        }

        static void NewsPage(Surface p)
        {
            int y = SubPage(p, T("WHAT'S NEW", "NOUVEAUT\u00c9S")) - 6;
            y = NewsPart(p, y, "BETA 2",
                "A new launcher, with real pictures of what each option does.",
                "HD 848x480, HD 640x400 and Sharp 320x400 run faster, with the same picture.",
                "The frame counter works in every resolution.",
                "Improved rain and snow in HD, in infrared too.",
                "The crosshair is in the middle of the full view (G) with mouse look.",
                "Improved buildings near the screen's edges, and a cleaner drone camera in 1280x720.",
                "Improved moon and Earth in the sky.",
                "Fixed a freeze near a lot of trees. Your squad's brackets stay visible there too.",
                "START AT, a cheat to turn on in Settings: begin at any mission. Your saves are never written over.",
                "Your nine saves with their mission and date. A copy is made before each game.",
                "Keys: a search, a mouse column, an undo. Also a Light preset and Report a bug.");
            y = NewsPart(p, y + 5, "BETA 1",
                "Reactive smoke, off by default: a thick cloud that hides you. Shots open holes in it.",
                "Two lights: is your version up to date, and is there a newer beta?",
                "HD 1280x720: faster, smoother ground, no more tearing, and the view follows the mouse sooner.",
                "Far hills no longer change colour and lose their trees when the frame rate drops.",
                "No more freeze at the landing or after \"Abort Mission?\", no more crash in big fights.",
                "\"Abort Mission?\" and \"Paused\" show in HD, FM music plays again after Roland, and HD works with the French CD.");
            bool low = y + 8 + 28 > PAGE_H;          // (no room left under the text, letters of Windows 7 at 175 %: beside the title)
            ButtonRow(p, low ? 200 : 18, low ? 16 : y + 8, 28, T("All the versions on GitHub", "Toutes les versions sur GitHub"), (Action)delegate { Open("https://github.com/skw-1337/terra-nova-plus/releases"); });
        }

        static void HelpPage(Surface p)
        {
            int y = SubPage(p, T("HELP", "AIDE"));
            y = Lines(p, y, T("- PLAY starts the game with the options of these pages. This window can be closed: Terra Nova Plus stays with the game until you leave it.", "- JOUER lance le jeu avec les options de ces pages. Tu peux fermer cette fen\u00eatre : Terra Nova Plus reste avec le jeu jusqu'\u00e0 ce que tu le quittes."),
                T("- In a mission: ", "- En mission : ") + KeyLabel(ScanFreelook, 0) + T(" mouse look, ", " vue \u00e0 la souris, ") + KeyLabel(ScanDistance, 0) + T(" view distance, ", " distance de vue, ") + KeyLabel(ScanStereo, 0) + T(" swaps left and right, ", " inverse gauche et droite, ") + KeyLabel(ScanNoclip, 0) + T(" noclip when it is on.", " noclip s'il est activ\u00e9."),
                T("- The game is slow: try the Light preset, or another CPU speed in Settings.", "- Le jeu est lent : essaie le pr\u00e9r\u00e9glage L\u00e9ger, ou une autre vitesse processeur dans R\u00e9glages."),
                T("- The game is not found: click Change on the Play page and show its folder.", "- Le jeu est introuvable : clique sur Changer dans la page Jouer et montre son dossier."),
                T("- START AT needs one save of yours: play the first mission and save once.", "- COMMENCER \u00c0 a besoin d'une sauvegarde \u00e0 toi : joue la premi\u00e8re mission et sauvegarde une fois."),
                T("- Terra Nova Plus reads and changes the memory of DOSBox. Close it before you play an online game that has an anti-cheat.", "- Terra Nova Plus lit et modifie la m\u00e9moire de DOSBox. Ferme-le avant de jouer \u00e0 un jeu en ligne qui a un anti-triche."));
            ButtonRow(p, 18, y + 8, 28, T("The full guide on GitHub", "Le guide complet sur GitHub"), (Action)delegate { Open("https://github.com/skw-1337/terra-nova-plus#readme"); }, T("Report a bug...", "Signaler un bug..."), (Action)delegate { Go("bug"); });
        }

        static void CreditsPage(Surface p)
        {
            int y = SubPage(p, T("CREDITS", "CR\u00c9DITS"));
            Lines(p, y, T("Terra Nova Plus is made by skw-1337, with the help of Claude Code.", "Terra Nova Plus est fait par skw-1337, avec l'aide de Claude Code."),
                T("The turret, descrambler and infrared fixes come from Callemann's TNova Native (MIT license).", "Les correctifs des tourelles, du d\u00e9crypteur et de l'infrarouge viennent de TNova Native, de Callemann (licence MIT)."),
                T("The AWE32 music follows awesfx by Takashi Iwai (GPL v2 or later). The program as a whole is under the GPL; the rest of its source is under the MIT license.", "La musique AWE32 suit awesfx, de Takashi Iwai (GPL v2 ou suivante). Le programme entier est sous GPL ; le reste de son code est sous licence MIT."),
                T("Terra Nova: Strike Force Centauri (1996) was made by Looking Glass Technologies. The game belongs to its owners; nothing of it is included here.", "Terra Nova: Strike Force Centauri (1996) a \u00e9t\u00e9 cr\u00e9\u00e9 par Looking Glass Technologies. Le jeu appartient \u00e0 ses propri\u00e9taires ; rien n'en est fourni ici."));
        }
    }
}
