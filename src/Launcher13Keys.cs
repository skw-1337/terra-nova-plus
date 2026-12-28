// Terra Nova Plus - the launcher's window (1.2.13), THE KEYS: the lower part of the Controls page. Every command of the game
// and the four of Terra Nova Plus, with its key, a second key and a mouse button. A click on one of the three, then the
// new key is pressed; what another command already uses is said before anything changes.
//
// Nothing here decides which key goes where: that is AssignGameKey, AssignToolKey, AssignMouse, ApplyLayout and ResetKeys
// (TNPlusKeys.cs), the same as for the window of before, so TNPlus.ini is the same too. They change the keys at once and
// answer in English: they are tried here on the keys as they are, what they did is read (KeyState), the keys are put
// back, and the change is only made once the player has agreed. The same picture of the keys makes the undo.
//
// A command has one place besides its key (GameKey.Mouse): a second key OR a mouse button. Two columns show it.
//
// The frame (Launcher13.cs) calls KeysBuild, KeysCatch (each message of the window while the page is shown: true, taken)
// and KeysLeave; its check (Launcher13Check.cs) calls KeysStates.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

static partial class TNPlus
{
    static partial class L13
    {
        // ---------------------------------------------------------------- the commands
        // one line of the list: a command of the game (G), or of Terra Nova Plus (T: its place in KEY_WHAT)
        internal class KeyCmd
        {
            public GameKey G;
            public int T = -1;
            public bool Fixed { get { return G != null && G.Fixed; } }
            public int Sc { get { return G != null ? G.Sc : GetKey(T); } }
            public int Mod { get { return G != null ? G.Mod : 0; } }
            public int Bind { get { return G != null ? G.Mouse : ToolMouse[T]; } }       // (MOUSE_INI: 1 to 5 the mouse, then the keys)
        }

        internal static readonly List<KeyCmd> KeyCmds = AllKeyCmds();
        static List<KeyCmd> AllKeyCmds()
        {
            List<KeyCmd> l = new List<KeyCmd>();
            foreach (GameKey g in GameKeys) l.Add(new KeyCmd { G = g });
            for (int i = 0; i < KEY_WHAT.Length; i++) l.Add(new KeyCmd { T = i });
            return l;
        }
        internal static KeyCmd CmdOf(GameKey g) { return KeyCmds.Find(c => c.G == g); }
        internal static KeyCmd CmdOf(int tool) { return KeyCmds.Find(c => c.G == null && c.T == tool); }

        static readonly string[] TOOL_EN = { "Mouse freelook", "Noclip", "View distance", "Stereo swap" };
        static readonly string[] TOOL_FR = { "Vue \u00e0 la souris", "Noclip", "Distance de vue", "Inverser la st\u00e9r\u00e9o" };
        static readonly string[] KEYS_FR = {        // id, name (the English ones are the game's own list, BuildGameKeys)
            "fwd", "Avancer", "back", "Reculer", "turnl", "Tourner \u00e0 gauche", "turnr", "Tourner \u00e0 droite", "stop", "Marche lente (Stop)", "sidel", "Pas de c\u00f4t\u00e9 \u00e0 gauche",
            "sider", "Pas de c\u00f4t\u00e9 \u00e0 droite", "jump", "R\u00e9acteurs de saut", "crouch", "S'accroupir", "bound", "Bondir (maintenir)", "lookup", "Regarder en haut", "lookdn", "Regarder en bas",
            "lookl", "Regarder \u00e0 gauche", "lookr", "Regarder \u00e0 droite", "centre", "Recentrer la vue", "v360", "Vue \u00e0 360\u00b0", "full", "Vue plein \u00e9cran", "ir", "Infrarouge",
            "zoomin", "HUD : zoom avant", "zoomout", "HUD : zoom arri\u00e8re", "mfd", "MFD en plein \u00e9cran", "w1", "Arme 1", "w2", "Arme 2", "w3", "Arme 3", "w4", "Arme 4", "asf", "Utiliser l'ASF",
            "tnext", "Cible suivante", "tprev", "Cible pr\u00e9c\u00e9dente", "sq1", "Appeler le co\u00e9quipier 1", "sq2", "Appeler le co\u00e9quipier 2", "sq3", "Appeler le co\u00e9quipier 3",
            "sqall", "Appeler toute l'escouade", "drop", "Appeler la navette", "o_attack", "Attaque agressive", "o_cover", "Se mettre \u00e0 couvert", "o_caution", "Avancer prudemment",
            "o_form", "Se mettre en formation", "o_hold", "Ne pas tirer", "o_follow", "Me suivre", "o_nav", "Aller au point de navigation", "o_pickup", "Aller au point de ramassage",
            "o_retreat", "Battre en retraite", "o_status", "Rapport d'\u00e9tat", "o_target", "Attaquer ma cible", "recentre", "Recentrer la carte", "maphud", "Carte dans le HUD",
            "mapout", "Carte : zoom arri\u00e8re", "mapin", "Carte : zoom avant", "squadinfo", "Infos de l'escouade", "sensor", "Port\u00e9e des capteurs", "wrange", "Port\u00e9e des armes",
            "minfo", "Infos de la mission", "d_up", "Drone : monter", "d_down", "Drone : descendre", "d_recall", "Rappeler le drone", "pause", "Pause", "objectives", "Objectifs",
            "help", "Aide", "exit", "Quitter le jeu", "options", "Options", "abort", "Abandonner la mission" };
        static readonly string[] GROUPS_FR = { "D\u00c9PLACEMENT", "VUE", "ARMES", "ESCOUADE", "CARTE", "DRONE", "SYST\u00c8ME" };
        const string GROUP_TOOL = "TERRA NOVA PLUS";

        internal static string FrenchKey(string id)
        {
            for (int i = 0; i < KEYS_FR.Length; i += 2) if (KEYS_FR[i] == id) return KEYS_FR[i + 1];
            return null;
        }
        static string NameIn(KeyCmd c, bool fr)
        {
            if (c.G == null) return (fr ? TOOL_FR : TOOL_EN)[c.T];
            return fr ? FrenchKey(c.G.Id) ?? c.G.Name : c.G.Name;
        }
        internal static string CmdName(KeyCmd c) { return NameIn(c, french); }
        static string GroupIn(KeyCmd c, bool fr)
        {
            if (c.G == null) return GROUP_TOOL;
            int i = Array.IndexOf(KEY_GROUPS, c.G.Group);
            return fr && i >= 0 ? GROUPS_FR[i] : c.G.Group;
        }

        // ---------------------------------------------------------------- the keys' names, as printed on the keyboard (that of
        // the layout picked, else Windows': KeyName)
        internal static string KeyLabel(int sc, int mod)
        {
            if (sc == 0) return "-";
            return (mod == 1 ? T("Shift + ", "Maj + ") : mod == 2 ? "Ctrl + " : mod == 3 ? "Alt + " : "") + KeyAlone(sc);
        }

        static string KeyAlone(int sc)
        {
            switch (sc)
            {
                case 0xC9: return BindLabel(6); case 0xD1: return BindLabel(7); case 0xC7: return BindLabel(8); case 0xCF: return BindLabel(9);
                case 0xD2: return BindLabel(10); case 0xD3: return BindLabel(11);
                case 0x01: return T("Esc", "\u00c9chap"); case 0x39: return T("Space", "Espace"); case 0x1C: return T("Enter", "Entr\u00e9e"); case 0x0F: return "Tab";
                case 0x2A: case 0x36: return T("Shift", "Maj"); case 0x0E: return T("Backspace", "Retour arr."); case 0x3A: return T("Caps Lock", "Verr. maj");
                case 0x45: return T("Pause", "Pause"); case 0x46: return T("Scroll Lock", "Arr\u00eat d\u00e9fil"); case 0x37: return T("Pad ", "Pav\u00e9 ") + "*"; case 0x4A: return T("Pad ", "Pav\u00e9 ") + "-"; case 0x4E: return T("Pad ", "Pav\u00e9 ") + "+";
            }
            if (sc >= 0x47 && sc <= 0x53) return T("Pad ", "Pav\u00e9 ") + "789-456+1230."[sc - 0x47];
            int l = DisplayLayout();
            string n = l > 0 ? LayoutKeyName(l, sc) : null;
            if (n != null) return n;
            if (l <= 0 && !(sc >= 0x02 && sc <= 0x0B))   // (the digits: KeyName, also where they need Shift; the F keys have no character)
            {
                uint ch = MapVirtualKeyW(MapVirtualKey((uint)sc, 1), 2) & 0x7FFF;      // (the high bit: an accent that waits for its letter)
                if (ch > 0x20 && ch != 0x7F) return ((char)ch).ToString().ToUpperInvariant();
            }
            n = KeyName(sc);
            return n.StartsWith("scancode") ? T("Key ", "Touche ") + sc.ToString("X2") : n;
        }
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")] static extern uint MapVirtualKeyW(uint code, uint how);

        internal static string BindLabel(int m)
        {
            string[] en = { "", "Middle click", "Button 4", "Button 5", "Wheel up", "Wheel down", "PgUp", "PgDn", "Home", "End", "Ins", "Del" };
            string[] fr = { "", "Clic molette", "Bouton 4", "Bouton 5", "Molette haut", "Molette bas", "Pg pr\u00e9c", "Pg suiv", "D\u00e9but", "Fin", "Inser", "Suppr" };
            return (french ? fr : en)[m];
        }
        static bool OnMouse(int m) { return m > 0 && m < BIND_KEYS; }

        // the key a command comes with in the layout picked (the game's own keys without one)
        internal static void OwnChord(KeyCmd c, out int sc, out int mod)
        {
            mod = 0;
            if (c.G == null) { sc = new[] { 0x21, 0x16, 0x24, 0x41 }[c.T]; return; }     // (as ResetKeys)
            int i = GameKeys.IndexOf(c.G);
            int[,] ch = LayoutChords(Math.Max(0, ChosenLayout));
            sc = ch[i, 0]; mod = ch[i, 1];
        }

        // ---------------------------------------------------------------- all the keys at one moment
        internal class KeyState
        {
            int[] sc, mod, bind, tool, toolBind;
            int layout, putKey, putSpare;
            GameKey put;
            public static KeyState Now()
            {
                int n = GameKeys.Count, t = KEY_WHAT.Length;
                KeyState s = new KeyState { sc = new int[n], mod = new int[n], bind = new int[n], tool = new int[t], toolBind = (int[])ToolMouse.Clone(),
                    layout = ChosenLayout, put = boundPut, putKey = boundPutKey, putSpare = boundPutSpare };
                for (int i = 0; i < n; i++) { s.sc[i] = GameKeys[i].Sc; s.mod[i] = GameKeys[i].Mod; s.bind[i] = GameKeys[i].Mouse; }
                for (int i = 0; i < t; i++) s.tool[i] = GetKey(i);
                return s;
            }
            public void Put()
            {
                for (int i = 0; i < sc.Length; i++) { GameKeys[i].Sc = sc[i]; GameKeys[i].Mod = mod[i]; GameKeys[i].Mouse = bind[i]; }
                for (int i = 0; i < tool.Length; i++) { SetKey(i, tool[i]); ToolMouse[i] = toolBind[i]; }
                ChosenLayout = layout; boundPut = put; boundPutKey = putKey; boundPutSpare = putSpare;
            }
            public int Sc(KeyCmd c) { return c.G != null ? sc[GameKeys.IndexOf(c.G)] : tool[c.T]; }
            public int Mod(KeyCmd c) { return c.G != null ? mod[GameKeys.IndexOf(c.G)] : 0; }
            public int Bind(KeyCmd c) { return c.G != null ? bind[GameKeys.IndexOf(c.G)] : toolBind[c.T]; }
            public bool Same(KeyState o)
            {
                foreach (KeyCmd c in KeyCmds) if (Sc(c) != o.Sc(c) || Mod(c) != o.Mod(c) || Bind(c) != o.Bind(c)) return false;
                return layout == o.layout;
            }
            public List<KeyCmd> Moved(KeyState o) { return KeyCmds.FindAll(c => Sc(c) != o.Sc(c) || Mod(c) != o.Mod(c)); }
        }

        // what a change would give: made, read, put back
        static KeyState Try(Action change)
        {
            KeyState was = KeyState.Now();
            try { change(); return KeyState.Now(); } finally { was.Put(); }
        }

        static readonly List<KeyState> keyUndo = new List<KeyState>();      // (the last one is the latest)
        static string ToolNames() { string s = ""; for (int i = 0; i < KEY_WHAT.Length; i++) s += KeyName(GetKey(i)) + "|"; return s; }

        static void KeysKeep(KeyState to, string said)
        {
            keyUndo.Add(KeyState.Now());
            if (keyUndo.Count > 100) keyUndo.RemoveAt(0);
            KeysSet(to, said);
        }

        static void KeysSet(KeyState to, string said)
        {
            string names = ToolNames();
            KeyStop();
            to.Put();
            KeySay(said, CGreen);
            Changed();
            if (iniRefused) KeySay(T("Windows does not let TN+ write TNPlus.ini in this folder: this change will be lost. Move TN+ to another folder.",
                "Windows emp\u00eache TN+ d'\u00e9crire TNPlus.ini dans ce dossier : ce changement sera perdu. D\u00e9place TN+ dans un autre dossier."), CRed);
            // the other pages name these four keys: the window is made again with the new names
            if (form != null && names != ToolNames()) form.BeginInvoke((Action)delegate { Rebuild(now.Id); if (keyList.CanFocus) keyList.Focus(); });
        }

        internal static void KeysUndo()
        {
            if (keyUndo.Count == 0) return;
            KeyState s = keyUndo[keyUndo.Count - 1];
            keyUndo.RemoveAt(keyUndo.Count - 1);
            KeysSet(s, UndoSaid());
        }
        static string UndoSaid() { return T("Undone: the keys are as they were before the last change.", "Annul\u00e9 : les touches sont comme avant le dernier changement."); }

        internal static void KeysReset() { KeysKeep(Try(ResetKeys), ResetSaid()); }
        static string ResetSaid()
        {
            return T("Every key is as it came: the game's keys of 1996, and no second key or mouse button. \"Undo\" brings yours back.",
                "Toutes les touches sont comme au d\u00e9but : celles du jeu de 1996, sans deuxi\u00e8me touche ni bouton de souris. \u00ab Annuler le changement \u00bb ram\u00e8ne les tiennes.");
        }

        // ---------------------------------------------------------------- the layouts
        static string LayoutName(int l)
        {
            if (l == LAYOUT_COUNT) return T("Your own keys", "Tes propres touches");
            string[] en = { "The game's keys of 1996", "Modern: W A S D (QWERTY)", "Modern: Z Q S D (AZERTY)", "Modern: W A S D (QWERTZ)", "Modern (Dvorak)", "Modern (Colemak)" };
            string[] fr = { "Les touches du jeu de 1996", "Moderne : W A S D (QWERTY)", "Moderne : Z Q S D (AZERTY)", "Moderne : W A S D (QWERTZ)", "Moderne (Dvorak)", "Moderne (Colemak)" };
            return (french ? fr : en)[l];
        }
        internal static void KeysLayout(int l) { KeysKeep(Try(delegate { ApplyLayout(l); }), LayoutSaid(l)); }
        static string LayoutSaid(int l)
        {
            return LayoutName(l) + T(". Second keys, mouse buttons and the keys of Terra Nova Plus did not change.", ". Les deuxi\u00e8mes touches, les boutons de souris et les touches de Terra Nova Plus n'ont pas chang\u00e9.");
        }

        // ================================================================ a new key asked for
        const int KEY1 = 1, KEY2 = 2, MOUSE = 3;     // the three columns
        static KeyCmd askCmd;                        // the command that waits, null: none
        static int askCol;
        static Action askYes;                        // a question is on: what "yes" does
        static readonly HashSet<int> held = new HashSet<int>();   // the keys taken here, until they are let go: their repeats are nobody's
        static DateTime wheelAt;                     // the wheel was just taken: what is left of its turn is nobody's
        internal static bool KeysWaiting { get { return askCmd != null; } }
        internal static bool KeysAsking { get { return askYes != null; } }
        internal static string KeysSaid { get { return askCmd != null ? boxText.Text : keySaid; } }

        // a click on a command's key (KEY1), second key (KEY2) or mouse button (MOUSE)
        internal static void KeyAsk(KeyCmd c, int col)
        {
            KeyStop();
            if (c.Fixed) { KeySay(KeyHint(c, col), CYellow); return; }
            if (col != KEY1 && c.Sc == 0)
            {
                KeySay(CmdName(c) + T(" has no key yet: give it one first. A second key or a mouse button presses that key.", " n'a pas encore de touche : donne-lui-en une d'abord. La deuxi\u00e8me touche et la souris appuient sur celle-l\u00e0."), CYellow);
                return;
            }
            KeySay(null, CSoft);
            askCmd = c; askCol = col;
            string text, other = null;
            if (col == KEY1)
            {
                int sc, mod;
                OwnChord(c, out sc, out mod);
                if (sc != c.Sc || mod != c.Mod) other = sc == 0 ? T("No key", "Aucune touche") : T("Its usual key: ", "Sa touche d'origine : ") + KeyLabel(sc, mod);
                text = CmdName(c) + T(". Now: ", ". Maintenant : ") + (c.Sc == 0 ? T("none", "aucune") : KeyLabel(c.Sc, c.Mod)) + ".\n" +
                    (c.G == null || c.G.Id == "bound" ? T("One key alone.", "Une touche seule.") : T("Alone, or with Ctrl, Shift or Alt.", "Seule, ou avec Ctrl, Maj ou Alt.")) +
                    T(" If another command already uses it, you are told before anything changes.", " Si une autre commande s'en sert d\u00e9j\u00e0, on te le dit avant de changer quoi que ce soit.");
            }
            else
            {
                bool has = c.Bind > 0 && OnMouse(c.Bind) == (col == MOUSE);
                if (has) other = T("Remove ", "Enlever ") + BindLabel(c.Bind);
                text = CmdName(c) + T(". Now: ", ". Maintenant : ") + (has ? BindLabel(c.Bind) : T("none", "aucun")) + ".\n" + (col == KEY2 ? KEY2_WHAT() : MOUSE_WHAT()) +
                    T(" It does the same as ", " \u00c7a fait la m\u00eame chose que ") + KeyLabel(c.Sc, c.Mod) + T(", which stays.", ", qui reste.");
            }
            KeyBox(col == MOUSE ? T("PRESS THE BUTTON OR TURN THE WHEEL", "CLIQUE OU TOURNE LA MOLETTE") : col == KEY2 ? T("PRESS THE SECOND KEY", "APPUIE SUR LA DEUXI\u00c8ME TOUCHE") : T("PRESS THE NEW KEY", "APPUIE SUR LA NOUVELLE TOUCHE"),
                text, CSoft, null, other, delegate { if (col == KEY1) TakeOwn(c); else TakeBind(c, 0); });
        }
        static string KEY2_WHAT() { return T("PgUp, PgDn, Home, End, Ins or Del.", "Pg pr\u00e9c, Pg suiv, D\u00e9but, Fin, Inser ou Suppr."); }
        static string MOUSE_WHAT() { return T("Middle click, a side button, or the wheel up or down.", "Le clic molette, un bouton de c\u00f4t\u00e9, ou la molette vers le haut ou le bas."); }

        // not that one: said in the box, which goes on waiting
        static void KeyAgain(string why)
        {
            boxText.Ink = CYellow;
            boxText.Text = CmdName(askCmd) + T(". Now: ", ". Maintenant : ") + (askCol != KEY1 ? askCmd.Bind > 0 ? BindLabel(askCmd.Bind) : T("none", "aucun") : askCmd.Sc == 0 ? T("none", "aucune") : KeyLabel(askCmd.Sc, askCmd.Mod)) + ".\n" + why;
        }

        static void KeyQuestion(string title, string text, string yes, Action change)
        {
            KeyBox(title, text, CText, yes, null, null);
            askYes = change;
            if (boxYes.CanFocus) boxYes.Focus();
        }

        static KeyCmd OwnerOf(int sc, int mod, KeyCmd but)
        {
            GameKey g = GameKeyOwner(sc, mod, but.G);
            if (g != null) return CmdOf(g);
            int t = mod == 0 ? ToolKeyOwner(sc, but.T) : -1;
            return t >= 0 ? CmdOf(t) : null;
        }

        // the key pressed, for the command that waits
        internal static void TakeKey(KeyCmd c, int sc, int mod)
        {
            if (c.G == null) mod = 0;                // (as the window of before: the keys of Terra Nova Plus are keys alone)
            KeyCmd o = OwnerOf(sc, mod, c);
            if (sc == c.Sc && mod == c.Mod) { KeyStop(); KeySay(CmdName(c) + T(": unchanged.", " : inchang\u00e9."), CSoft); return; }
            string dos = DosBoxKey(sc, mod);
            if (dos != null) { KeyAgain(KeyLabel(sc, mod) + dos); return; }
            KeyState was = KeyState.Now(), then = Try(delegate { if (c.G != null) AssignGameKey(c.G, sc, mod, false); else AssignToolKey(c.T, sc, false); });
            string key = KeyLabel(sc, mod);
            if (then.Same(was)) { KeyAgain(Refusal(c, sc, mod, o)); return; }
            // the other one would get a key that only this one can have (Drone up's Ctrl + PgUp): it would do nothing in the
            // game, and TNPlus.ini would lose it. The window of before did it all the same
            if (o != null && (then.Sc(o) >= 0x80 || then.Sc(o) == 0))
            {
                KeyAgain(key + T(" is already used for: ", " sert d\u00e9j\u00e0 \u00e0 : ") + CmdName(o) + T(", which can't take ", ", qui ne peut pas prendre ") + KeyLabel(c.Sc, c.Mod) + T(" in exchange. Change that one first.", " en \u00e9change. Change d'abord celle-l\u00e0."));
                return;
            }
            string result = CmdName(c) + T(": ", " : ") + key + ".";
            foreach (KeyCmd k in then.Moved(was)) if (k != c) result += " " + CmdName(k) + T(": ", " : ") + KeyLabel(then.Sc(k), then.Mod(k)) + ".";
            if (o == null) { KeysKeep(then, result); return; }
            KeyQuestion(T("THIS KEY IS TAKEN", "CETTE TOUCHE EST D\u00c9J\u00c0 PRISE"), key + T(" is already used for: ", " sert d\u00e9j\u00e0 \u00e0 : ") + CmdName(o) + T(".\nIf you exchange them: ", ".\nSi tu les \u00e9changes : ") + result,
                T("Exchange", "\u00c9changer"), delegate { KeysKeep(then, result); });
        }

        // the shortcuts of DOSBox itself (its manual, part 5), and the one of Windows that closes a window: they would act together
        // with the command, Ctrl + F9 by closing the game. Null: free
        internal static string DosBoxKey(int sc, int mod)
        {
            if ((mod == 2 && sc == 0x43) || (mod == 3 && sc == 0x3E)) return T(" closes the game at once, whatever it is used for: press another one.", " ferme le jeu aussit\u00f4t, quoi qu'on en fasse : appuie sur une autre.");
            bool his = mod == 2 ? Array.IndexOf(new[] { 0x3B, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x44, 0x57, 0x58 }, sc) >= 0      // F1, F4 to F8, F10 to F12
                : mod == 3 && Array.IndexOf(new[] { 0x1C, 0x3F, 0x45, 0x58 }, sc) >= 0;                                   // Enter, F5, Pause, F12
            return his ? T(" is a shortcut of DOSBox itself: press another one.", " est un raccourci de DOSBox lui-m\u00eame : appuie sur une autre.") : null;
        }

        // why AssignGameKey or AssignToolKey said no
        static string Refusal(KeyCmd c, int sc, int mod, KeyCmd o)
        {
            string key = KeyLabel(sc, mod);
            if (o != null && o.Fixed) return key + T(" is the game's own key for: ", " est la touche du jeu pour : ") + CmdName(o) + T(". It can't move: press another one.", ". Elle ne peut pas changer : appuie sur une autre.");
            if (c.G == null && Array.IndexOf(KEY_RESERVED, sc) >= 0) return key + T(" is needed by the game or by noclip: press another one.", " sert au jeu ou au noclip : appuie sur une autre.");
            if (c.G != null && c.G.Id == "bound" && mod != 0) return T("This is a key you hold down: one key alone, without Ctrl, Shift or Alt.", "C'est une touche qu'on maintient : une touche seule, sans Ctrl, Maj ni Alt.");
            if (o != null) return key + T(" is already used for: ", " sert d\u00e9j\u00e0 \u00e0 : ") + CmdName(o) + T(", which can't take the other key in exchange. Change that one first.", ", qui ne peut pas prendre l'autre touche en \u00e9change. Change d'abord celle-l\u00e0.");
            return key + T(" can't be used: press another one.", " ne peut pas servir : appuie sur une autre.");
        }

        // back to the key it comes with
        internal static void TakeOwn(KeyCmd c)
        {
            int sc, mod;
            OwnChord(c, out sc, out mod);
            if (sc > 0 && sc < 0x80) { TakeKey(c, sc, mod); return; }
            // no key (Centre view), or a grey one (the drone's): the Assign functions don't take these, only Reset gave them back
            if (sc > 0 && GameKeyOwner(sc, mod, c.G) != null) { KeyAgain(Refusal(c, sc, mod, OwnerOf(sc, mod, c))); return; }
            KeysKeep(Try(delegate { c.G.Sc = sc; c.G.Mod = mod; if (sc == 0) c.G.Mouse = 0; }), CmdName(c) + T(": ", " : ") + (sc == 0 ? T("no key", "aucune touche") : KeyLabel(sc, mod)) + ".");
        }

        // a second key or a mouse button (0: none)
        internal static void TakeBind(KeyCmd c, int m)
        {
            KeyState was = KeyState.Now(), then = Try(delegate { AssignMouse(c.G, c.T, m); });
            if (then.Same(was)) { KeyStop(); KeySay(CmdName(c) + T(": unchanged.", " : inchang\u00e9."), CSoft); return; }
            string result = CmdName(c) + T(": ", " : ") + (m == 0 ? KeyLabel(c.Sc, c.Mod) + T(" only.", " seulement.") : BindLabel(m) + T(" as well as ", " en plus de ") + KeyLabel(c.Sc, c.Mod) + ".");
            KeyCmd o = m == 0 ? null : KeyCmds.Find(k => k != c && k.Bind == m);
            string ask = "";
            if (o != null) ask = BindLabel(m) + T(" is already used for: ", " sert d\u00e9j\u00e0 \u00e0 : ") + CmdName(o) + T(", which would keep only ", ", qui ne garderait que ") + KeyLabel(o.Sc, o.Mod) + ".";
            if (m > 0 && c.Bind > 0 && OnMouse(c.Bind) != OnMouse(m)) ask += (ask == "" ? "" : "\n") + CmdName(c) + T(" can have a second key or a mouse button, not both: ", " peut avoir une deuxi\u00e8me touche ou un bouton de souris, pas les deux : ") + BindLabel(c.Bind) + T(" would go.", " partirait.");
            if (ask == "") { KeysKeep(then, result); return; }
            KeyQuestion(o != null ? T("ALREADY TAKEN", "D\u00c9J\u00c0 PRIS") : T("ONE OR THE OTHER", "L'UN OU L'AUTRE"), ask, T("Change it", "Changer"), delegate { KeysKeep(then, result); });
        }

        // nothing is waited for any more
        static void KeyStop()
        {
            bool was = askCmd != null;
            askCmd = null; askCol = 0; askYes = null;
            if (!was || box == null) return;
            if (box.ContainsFocus && keyList.CanFocus) keyList.Focus();
            Put(box, false);
            keyList.Invalidate();
        }
        static void KeyCancel() { KeyStop(); KeySay(T("Nothing changed.", "Rien n'a chang\u00e9."), CSoft); }

        static Func<int, bool> isDown = delegate(int vk) { return ModDown(vk); };

        internal static bool KeysCatch(ref Message m)
        {
            long wp = m.WParam.ToInt64(), lp = m.LParam.ToInt64();
            if (m.Msg == 0x101 || m.Msg == 0x105) return held.Remove((int)wp) || (askCmd != null && askYes == null);   // WM_(SYS)KEYUP
            if (m.Msg == 0x100 || m.Msg == 0x104)
            {
                int vk = (int)wp;
                bool again = ((lp >> 30) & 1) != 0;                   // (it was down already: the repeats of a key held)
                if (!again) held.Remove(vk);
                if (again && (held.Contains(vk) || askCmd != null)) return true;
                if (askCmd == null) return false;
                held.Add(vk);
                if (askYes != null && vk != 0x1B) return false;      // (the question's own buttons: Enter, Space, Tab)
                if (vk == 0x1B) KeyCancel();
                else KeyDown(vk, (int)((lp >> 16) & 0xFF), ((lp >> 24) & 1) != 0);
                return true;
            }
            int b = m.Msg == 0x207 || m.Msg == 0x209 ? 1 : m.Msg == 0x20B || m.Msg == 0x20D ? ((wp >> 16) & 0xFFFF) == 1 ? 2 : 3 : m.Msg == 0x20A ? (short)((wp >> 16) & 0xFFFF) > 0 ? 4 : 5 : 0;
            if (askCmd == null || askYes != null)
            {
                if (m.Msg != 0x20A) return false;
                if ((DateTime.UtcNow - wheelAt).TotalMilliseconds < 400) { wheelAt = DateTime.UtcNow; return true; }
                return KeysWheel(m.HWnd, lp, (short)((wp >> 16) & 0xFFFF));
            }
            if (b == 0) return m.Msg == 0x208 || m.Msg == 0x20C;      // (their button let go)
            if (m.Msg == 0x20A) wheelAt = DateTime.UtcNow;
            if (askCol != MOUSE) KeyAgain(T("That goes in the MOUSE column. Here: ", "\u00c7a se met dans la colonne SOURIS. Ici : ") + (askCol == KEY2 ? KEY2_WHAT() : T("a key of the keyboard.", "une touche du clavier.")));
            else TakeBind(askCmd, b);
            return true;
        }

        static void KeyDown(int vk, int sc, bool ext)
        {
            bool shift = vk == 0x10 || vk == 0xA0 || vk == 0xA1;
            if (askCol == MOUSE) { if (!shift && vk != 0x11 && vk != 0x12) KeyAgain(T("That is a key. Here: ", "\u00c7a, c'est une touche. Ici : ") + MOUSE_WHAT()); return; }
            int k = ext ? Array.IndexOf(BIND_VK, vk, BIND_KEYS) : -1;   // (the pad's keys, not extended, are ordinary ones)
            if (askCol == KEY1 && (shift || vk == 0x11 || vk == 0x12 || (vk >= 0xA2 && vk <= 0xA5)))
            {   // a modifier: the key comes after it. Shift for the bound is its own key
                if (shift && askCmd.G != null && askCmd.G.Id == "bound") TakeKey(askCmd, 0x2A, 0);
                return;
            }
            if (ext && vk >= 0x25 && vk <= 0x28) { KeyAgain(T("The arrows are the game's own (forward, back, turn): press another one.", "Les fl\u00e8ches sont au jeu (avancer, reculer, tourner) : appuie sur une autre.")); return; }
            if (askCol == KEY2)
            {
                if (k >= BIND_KEYS) TakeBind(askCmd, k);
                else if (!shift && vk != 0x11 && vk != 0x12) KeyAgain(T("Only these can be a second key: ", "Seules celles-ci peuvent \u00eatre une deuxi\u00e8me touche : ") + KEY2_WHAT());
                return;
            }
            if (k >= BIND_KEYS) { KeyAgain(BindLabel(k) + T(" goes in the 2nd KEY column: the game can't have it as the first one.", " se met dans la colonne 2e TOUCHE : le jeu ne peut pas l'avoir en premi\u00e8re.")); return; }
            if (ext) { KeyAgain(T("The game can't use that key: press another one.", "Le jeu ne peut pas se servir de cette touche : appuie sur une autre.")); return; }
            int mod = 0, n = 0;
            if (isDown(0x10)) { mod = 1; n++; }
            if (isDown(0x11)) { mod = 2; n++; }
            if (isDown(0x12)) { mod = 3; n++; }
            if (n > 1 && askCmd.G != null) KeyAgain(T("Only one of Ctrl, Shift and Alt with a key (Alt Gr counts for two): try again.", "Un seul parmi Ctrl, Maj et Alt avec une touche (Alt Gr compte pour deux) : essaie encore."));
            else TakeKey(askCmd, sc, mod);
        }

        // the wheel turned over the list, wherever the keyboard is
        static bool KeysWheel(IntPtr at, long lp, int delta)
        {
            Control c = Control.FromChildHandle(at);
            while (c != null && c != form) c = c.Parent;
            if (c == null || keyList == null || !keyList.IsHandleCreated) return false;      // (a list that is open has its own wheel)
            if (!keyList.RectangleToScreen(keyList.ClientRectangle).Contains(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)))) return false;
            keyList.Scroll(-Math.Sign(delta) * 3);
            return true;
        }

        internal static void KeysLeave()
        {
            if (askCmd != null) KeyStop();
            held.Clear();
            KeySay(null, CSoft);
        }

        // ================================================================ the page
        static KeyList keyList;
        static Txt keyLine, boxHead, boxText;
        static Surface box;
        static Btn boxYes, boxOther, boxNo;
        static Action boxOtherDoes;
        static string keyFilter = "";
        static int keyTop, keyRow = 1, keyCol = KEY1;               // where the list is (kept when the window is made again)
        static string keySaid;                                       // the last thing said, null: nothing
        static Color keySaidInk = CSoft;
        static DateTime keySaidAt;
        static readonly List<string> keyHints = new List<string>();  // (what the buttons say, for the check)
        const int BOX_W = 440, BOX_H = 178, KEY_X = 264, KEY_CW = 106, KEY2_X = 376, KEY2_CW = 88, MOUSE_X = 470, MOUSE_CW = 92, ROW_H = 25;

        static void KeysBuild(Surface on)
        {
            askCmd = null; askCol = 0; askYes = null;
            keyHints.Clear();
            on.Look = delegate(Graphics g) {
                Spaced(g, T("KEYS", "TOUCHES"), F20b, CYellow, 0, 2, 1f);
                StrIn(g, T("KEY", "TOUCHE"), F10b, CDim, new RectangleF(KEY_X, 34, KEY_CW, 14), TFMid);
                StrIn(g, T("2nd KEY", "2e TOUCHE"), F10b, CDim, new RectangleF(KEY2_X, 34, KEY2_CW, 14), TFMid);
                StrIn(g, T("MOUSE", "SOURIS"), F10b, CDim, new RectangleF(MOUSE_X, 34, MOUSE_CW, 14), TFMid);
            };
            // the box where the key is waited for, over the list (first: above the others)
            box = new Surface((CARD_W - BOX_W) / 2, 72, BOX_W, BOX_H);
            box.Look = delegate(Graphics g) { Plate(g, new RectangleF(0.5f, 0.5f, BOX_W - 1, BOX_H - 1), 8, CPanel, CYellow); };
            box.Controls.Add(boxHead = new Txt { F = F15b, Bounds = new Rectangle(18, 14, BOX_W - 36, 22) });
            box.Controls.Add(boxText = new Txt { F = F13, Ink = CSoft, Wrap = true, Bounds = new Rectangle(18, 42, BOX_W - 36, 88) });
            boxOther = Button(box, "", 18, BOX_H - 42, 100, 28, delegate { if (boxOtherDoes != null) boxOtherDoes(); });
            boxYes = Button(box, "", 130, BOX_H - 42, 100, 28, delegate { Action a = askYes; if (a != null) a(); });
            boxYes.Fill = CYellow; boxYes.Line = CYellow; boxYes.Ink = CInk;
            boxNo = Button(box, T("Cancel", "Annuler"), BOX_W - 118, BOX_H - 42, 100, 28, KeyCancel);
            on.Controls.Add(box);
            Put(box, false);

            Finder find = new Finder { Hint = T("Search: map, squad, weapon...", "Chercher : carte, escouade, arme..."), Bounds = new Rectangle(CARD_W - 232, 1, 232, 25) };
            find.Text = keyFilter;
            find.Changed += delegate { keyFilter = find.Text; keyList.Home(); };
            on.Controls.Add(find);
            on.Controls.Add(keyList = new KeyList { Bounds = new Rectangle(0, 50, CARD_W, 9 * ROW_H) });
            find.Down += delegate { if (keyList.CanFocus) keyList.Focus(); };
            on.Controls.Add(keyLine = new Txt { F = F11, Ink = CSoft, Wrap = true, Bounds = new Rectangle(0, 280, CARD_W, 31) });

            string r = T("Reset all", "Tout r\u00e9initialiser"), u = T("Undo", "Annuler le changement");
            Btn reset = Button(on, r, 0, 315, WidthOf(r, F12, 24), 26, KeysReset), undo = Button(on, u, WidthOf(r, F12, 24) + 9, 315, WidthOf(u, F12, 24), 26, KeysUndo);
            undo.EachClick();
            Drop lay = new Drop { Bounds = new Rectangle(CARD_W - 276, 315, 276, 26) };
            int mine = DetectLayout();
            for (int l = 0; l < LAYOUT_COUNT; l++) lay.Items.Add(LayoutName(l) + (l == mine ? T(", your keyboard", ", ton clavier") : ""));
            lay.Changed += delegate { if (!syncing && lay.Selected < LAYOUT_COUNT) KeysLayout(lay.Selected); };
            on.Controls.Add(lay);
            Says(reset, T("Every key back to what a new installation has. \"Undo\" brings yours back.", "Toutes les touches comme sur une installation neuve. \u00ab Annuler le changement \u00bb ram\u00e8ne les tiennes."));
            Says(undo, T("Takes back the last change of a key, then the one before it.", "D\u00e9fait le dernier changement de touche, puis celui d'avant."));
            Says(lay, T("Modern: you walk with W A S D and the letters follow your keyboard (M map, P pause, Alt + A attack). Keys are named as that keyboard prints them.",
                "Moderne : on marche avec Z Q S D (ou W A S D) et les lettres suivent ton clavier (M carte, P pause, Alt + A attaque). Les touches portent le nom imprim\u00e9 sur ce clavier."));

            syncs.Add(delegate {
                undo.Enabled = keyUndo.Count > 0;
                int l = CurrentLayout();
                while (lay.Items.Count > LAYOUT_COUNT) lay.Items.RemoveAt(LAYOUT_COUNT);
                if (l == LAYOUT_COUNT) lay.Items.Add(LayoutName(l));
                lay.Selected = l;
                keyList.Invalidate();
                KeyIdle();
            });
        }

        static void Says(Drawn d, string text)
        {
            keyHints.Add(text);
            d.MouseEnter += delegate { KeyPoint(text); };
            d.MouseLeave += delegate { KeyIdle(); };
        }

        static void KeyBox(string head, string text, Color ink, string yes, string other, Action otherDoes)
        {
            boxHead.Text = head;
            boxText.Ink = ink; boxText.Text = text;
            int right = BOX_W - 18, w = Math.Max(90, WidthOf(boxNo.Text, F12, 26));
            Place(boxNo, right - w, w);
            right -= w + 9;
            if (yes != null) { boxYes.Text = yes; w = Math.Max(90, WidthOf(yes, F12, 26)); Place(boxYes, right - w, w); right -= w + 9; }
            Put(boxYes, yes != null);
            boxOtherDoes = otherDoes;
            if (other != null) { boxOther.Text = other; Place(boxOther, 18, WidthOf(other, F12, 26)); }
            Put(boxOther, other != null);
            Put(box, true);
            keyList.Invalidate();
        }
        static void Place(Btn b, int x, int w) { b.Bounds = Rectangle.FromLTRB(S(x), b.Top, S(x + w), b.Bottom); }   // (built and scaled already)

        // ---------------------------------------------------------------- the line under the list
        static void KeySay(string text, Color ink)
        {
            keySaid = text; keySaidInk = ink; keySaidAt = DateTime.UtcNow;
            if (keyLine == null) return;
            if (text == null) { KeyIdle(); return; }
            keyLine.Ink = ink; keyLine.Text = text;
        }
        // what the mouse is on: not over a thing just said
        static void KeyPoint(string text)
        {
            if (keySaid != null && (DateTime.UtcNow - keySaidAt).TotalSeconds < 3) return;
            keyLine.Ink = CSoft; keyLine.Text = text;
        }
        static void KeyIdle()
        {
            if (keyLine == null) return;
            if (keySaid != null && (DateTime.UtcNow - keySaidAt).TotalSeconds < 12) { keyLine.Ink = keySaidInk; keyLine.Text = keySaid; return; }
            string clash = Clashes();
            keyLine.Ink = clash != null ? CRed : CSoft;
            keyLine.Text = clash ?? KEYS_IDLE();
        }
        static string KEYS_IDLE()
        {
            return T("Click a key, then press the new one: alone, or with Ctrl, Shift or Alt. The game's keys change in missions only. A change counts from the next start of the game.",
                "Clique sur une touche, puis appuie sur la nouvelle : seule, ou avec Ctrl, Maj ou Alt. Les touches du jeu changent en mission seulement, au prochain lancement du jeu.");
        }

        // two commands on one key (a TNPlus.ini written by hand: it can't be done here)
        static bool Clash(KeyCmd c) { return ClashWith(c) != null; }
        static KeyCmd ClashWith(KeyCmd c) { return c.Sc == 0 ? null : KeyCmds.Find(k => k != c && k.Sc == c.Sc && k.Mod == c.Mod); }
        internal static string Clashes()
        {
            foreach (KeyCmd c in KeyCmds)
            {
                KeyCmd o = ClashWith(c);
                if (o != null) return KeyLabel(c.Sc, c.Mod) + T(" is on two commands: ", " est sur deux commandes : ") + CmdName(c) + T(" and ", " et ") + CmdName(o) + T(". Change one of them.", ". Change l'une des deux.");
            }
            return null;
        }

        static string KeyHint(KeyCmd c, int col)
        {
            string head = CmdName(c) + T(": ", " : ") + (c.Sc == 0 ? T("no key", "aucune touche") : KeyLabel(c.Sc, c.Mod));
            if (c.Fixed) return head + T(". The game keeps this key: it can't be changed.", ". Le jeu garde cette touche : on ne peut pas la changer.");
            if (col == KEY2) return T("A second key for: ", "Une deuxi\u00e8me touche pour : ") + CmdName(c) + ". " + KEY2_WHAT();
            if (col == MOUSE) return T("A mouse button for: ", "Un bouton de souris pour : ") + CmdName(c) + ". " + MOUSE_WHAT();
            if (c.G != null && c.G.Moved) head += T(" (in 1996: ", " (en 1996 : ") + KeyLabel(c.G.OwnSc, c.G.OwnMod) + ")";
            int t = c.G != null && c.Sc == 0 ? ToolKeyOwner(c.G.OwnSc, -1) : -1;
            if (t >= 0) head += T(". That key is now for: ", ". Cette touche sert \u00e0 : ") + CmdName(CmdOf(t));
            return head + T(". Click its key to change it.", ". Clique sur sa touche pour la changer.");
        }

        // ---------------------------------------------------------------- what the search looks for: the words, in both languages
        static string Plain(string s)                // (small letters without their accents)
        {
            StringBuilder b = new StringBuilder();
            foreach (char ch in s.Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) b.Append(char.ToLowerInvariant(ch));
            return b.ToString();
        }
        static bool Found(KeyCmd c, string filter)
        {
            string q = Plain(filter).Trim();
            if (q == "") return true;
            string tight = q.Replace(" ", "");
            if (Plain(KeyLabel(c.Sc, c.Mod)).Replace(" ", "") == tight || (c.Bind > 0 && Plain(BindLabel(c.Bind)).Replace(" ", "") == tight)) return true;   // (a key: what is on it)
            string all = Plain(NameIn(c, false) + " " + NameIn(c, true) + " " + GroupIn(c, false) + " " + GroupIn(c, true));
            foreach (string w in q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (all.IndexOf(w, StringComparison.Ordinal) < 0) return false;
            return true;
        }
        internal static List<object> KeyRows(string filter)          // the groups' names and their commands
        {
            List<object> l = new List<object>();
            string g = null;
            foreach (KeyCmd c in KeyCmds)
            {
                if (!Found(c, filter)) continue;
                string own = GroupIn(c, french);
                if (own != g) l.Add(g = own);
                l.Add(c);
            }
            return l;
        }

        // the list: the mouse, or the arrows and Enter
        class KeyList : Drawn
        {
            int hotRow = -1, hotCol, grip = -1;      // (grip: the bar at the right is dragged, from there in it)
            public KeyList() : base(true) { F = F13; }
            int Fits { get { return Math.Max(1, (int)Math.Round(H / ROW_H)); } }
            void Clip(int rows) { keyTop = Math.Max(0, Math.Min(rows - Fits, keyTop)); }
            public void Home() { keyTop = 0; keyRow = 1; keyCol = KEY1; Invalidate(); }
            public void Scroll(int n) { keyTop += n; Clip(KeyRows(keyFilter).Count); hotRow = -1; Invalidate(); }
            public int Pages(int page) { int n = KeyRows(keyFilter).Count; keyTop = page * Fits; Clip(n); return (n + Fits - 1) / Fits; }   // (the check)

            KeyCmd At(int row, List<object> rows) { return row >= 0 && row < rows.Count ? rows[row] as KeyCmd : null; }
            void Hit(MouseEventArgs e, out int row, out int col)
            {
                float x = e.X / K;
                row = keyTop + (int)(e.Y / K / ROW_H);
                col = x >= KEY_X && x < KEY_X + KEY_CW ? KEY1 : x >= KEY2_X && x < KEY2_X + KEY2_CW ? KEY2 : x >= MOUSE_X && x < MOUSE_X + MOUSE_CW ? MOUSE : 0;
            }

            protected override bool IsInputKey(Keys k) { k &= Keys.KeyCode; return k == Keys.Up || k == Keys.Down || k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.Z) { e.Handled = true; KeysUndo(); return; }
                List<object> rows = KeyRows(keyFilter);
                if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right) keyCol = Math.Max(KEY1, Math.Min(MOUSE, keyCol + (e.KeyCode == Keys.Right ? 1 : -1)));
                else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    KeyCmd c = At(keyRow, rows);
                    if (c != null) KeyAsk(c, keyCol);
                    return;
                }
                else
                {
                    int n = e.KeyCode == Keys.Down ? 1 : e.KeyCode == Keys.Up ? -1 : e.KeyCode == Keys.PageDown ? Fits - 1 : e.KeyCode == Keys.PageUp ? 1 - Fits : e.KeyCode == Keys.Home ? -9999 : e.KeyCode == Keys.End ? 9999 : 0;
                    if (n == 0) return;
                    int r = Math.Max(0, Math.Min(rows.Count - 1, keyRow + n)), step = n > 0 ? 1 : -1;
                    while (r > 0 && r < rows.Count - 1 && At(r, rows) == null) r += step;
                    if (At(r, rows) == null) { r = 1; keyTop = 0; }     // (the first line is a group's name)
                    keyRow = r;
                    keyTop = Math.Max(keyRow - Fits + 1, Math.Min(keyRow - (At(keyRow - 1, rows) == null ? 1 : 0), keyTop));
                    Clip(rows.Count);
                }
                e.Handled = true;
                KeyCmd at = At(keyRow, rows);
                if (at != null) KeyPoint(KeyHint(at, keyCol));
                Invalidate();
            }

            // the bar: its place and height
            bool Bar(int rows, out float y, out float h)
            {
                h = Math.Max(24, H * Fits / Math.Max(1, rows));
                y = (H - h) * keyTop / Math.Max(1, rows - Fits);
                return rows > Fits;
            }
            void Drag(float y, int rows)
            {
                float top, h;
                if (!Bar(rows, out top, out h)) return;
                keyTop = (int)Math.Round((y - grip) * (rows - Fits) / Math.Max(1, H - h));
                Clip(rows);
                Invalidate();
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                List<object> rows = KeyRows(keyFilter);
                if (grip >= 0) { Drag(e.Y / K, rows.Count); return; }
                int r, c;
                Hit(e, out r, out c);
                if (r == hotRow && c == hotCol) return;
                hotRow = r; hotCol = c;
                Invalidate();
                KeyCmd at = At(r, rows);
                Cursor = at != null && c > 0 && !at.Fixed || e.X / K > W - 10 ? Cursors.Hand : Cursors.Default;
                if (askCmd != null) return;
                if (at != null) KeyPoint(KeyHint(at, c)); else KeyIdle();
            }
            protected override void OnMouseLeave(EventArgs e) { hotRow = -1; base.OnMouseLeave(e); if (askCmd == null) KeyIdle(); }
            protected override void OnMouseUp(MouseEventArgs e) { grip = -1; base.OnMouseUp(e); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                List<object> rows = KeyRows(keyFilter);
                float top, h, y = e.Y / K;
                if (e.X / K > W - 10 && Bar(rows.Count, out top, out h)) { grip = (int)(y >= top && y < top + h ? y - top : h / 2); Drag(y, rows.Count); return; }
                int r, c;
                Hit(e, out r, out c);
                KeyCmd at = At(r, rows);
                if (at == null || c == 0) { if (askCmd != null) KeyCancel(); return; }
                keyRow = r; keyCol = c;
                KeyAsk(at, c);
                Invalidate();
            }

            protected override void Draw(Graphics g)
            {
                List<object> rows = KeyRows(keyFilter);
                Clip(rows.Count);
                if (rows.Count == 0) StrIn(g, T("No command has these words.", "Aucune commande n'a ces mots."), F, CDim, new RectangleF(10, 4, W - 20, 20), TFLeft);
                for (int i = 0; i < Fits && keyTop + i < rows.Count; i++)
                {
                    int row = keyTop + i;
                    float y = i * ROW_H;
                    KeyCmd c = rows[row] as KeyCmd;
                    if (c == null) { Spaced(g, (string)rows[row], F10b, CYellow, 2, y + 8, 1.2f); continue; }
                    bool cue = Cue && row == keyRow;
                    if (row == hotRow || cue) Plate(g, new RectangleF(0, y + 0.5f, W - 10, ROW_H - 1), 4, CCard, Color.Empty);
                    StrIn(g, CmdName(c), F, Clash(c) ? CRed : c.Fixed ? CDim : CText, new RectangleF(10, y, KEY_X - 16, ROW_H), TFLeft);
                    int sc, mod;
                    OwnChord(c, out sc, out mod);
                    bool own = c.Sc == sc && c.Mod == mod;
                    Cell(g, KEY_X, KEY_CW, y, c.Sc == 0 ? "+" : KeyLabel(c.Sc, c.Mod), c.Fixed || c.Sc == 0 ? CDim : Clash(c) ? CRed : own ? CText : CYellow, row, KEY1, c, cue);
                    if (c.Fixed) continue;
                    bool ms = OnMouse(c.Bind);
                    Cell(g, KEY2_X, KEY2_CW, y, c.Bind > 0 && !ms ? BindLabel(c.Bind) : "+", c.Bind > 0 && !ms ? CYellow : CDim, row, KEY2, c, cue);
                    Cell(g, MOUSE_X, MOUSE_CW, y, ms ? BindLabel(c.Bind) : "+", ms ? CYellow : CDim, row, MOUSE, c, cue);
                }
                float top, h;
                if (Bar(rows.Count, out top, out h)) Plate(g, new RectangleF(W - 6, top, 5, h), 2, grip >= 0 ? CKnob : CButtonLine, Color.Empty);
            }
            void Cell(Graphics g, float x, float w, float y, string text, Color ink, int row, int col, KeyCmd c, bool cue)
            {
                bool wait = askCmd == c && askCol == col, hot = row == hotRow && col == hotCol && !c.Fixed;
                Plate(g, new RectangleF(x + 0.5f, y + 2.5f, w - 1, ROW_H - 5), 4, wait ? CYellow : c.Fixed ? CBack : CButton, cue && keyCol == col ? Color.FromArgb(200, 255, 255, 255) : wait || hot ? CYellow : CButtonLine);
                StrIn(g, wait ? "?" : text, F12, wait ? CInk : ink, new RectangleF(x + 3, y + 1, w - 6, ROW_H - 3), TFMid);
            }
        }

        // the words to look for: typed at its end, Backspace, Ctrl + V; Esc or the cross empties it
        class Finder : Drawn
        {
            public string Hint;
            public event Action Changed, Down;
            public Finder() : base(true) { F = F12; Cursor = Cursors.IBeam; }
            void Set(string s) { if (s.Length > 28) s = s.Substring(0, 28); if (s == Text) return; Text = s; if (Changed != null) Changed(); }
            protected override bool IsInputKey(Keys k) { return (k & Keys.KeyCode) == Keys.Down || base.IsInputKey(k); }
            protected override bool IsInputChar(char c) { return true; }
            protected override void OnKeyPress(KeyPressEventArgs e)
            {
                e.Handled = true;
                if (e.KeyChar == '\b') { if (Text.Length > 0) Set(Text.Substring(0, Text.Length - 1)); }
                else if (e.KeyChar >= ' ' && e.KeyChar != '\x7F') Set(Text + e.KeyChar);
            }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                e.Handled = true;
                if (e.KeyCode == Keys.Escape || (e.KeyCode == Keys.Back && e.Control)) Set("");
                else if (e.KeyCode == Keys.Down) { if (Down != null) Down(); }
                else if (e.KeyCode == Keys.V && e.Control)
                {
                    string s = "";
                    try { s = Clipboard.GetText(); } catch { }        // (another program has it open)
                    StringBuilder b = new StringBuilder();
                    foreach (char ch in s) if (!char.IsControl(ch)) b.Append(ch);
                    Set(Text + b);
                }
                else e.Handled = false;
            }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (Text != "" && e.X / K > W - 24) Set(""); }
            protected override void Draw(Graphics g)
            {
                Plate(g, new RectangleF(0.5f, 0.5f, W - 1, H - 1), 4, CButton, Focused || over ? CYellow : CButtonLine);
                StrIn(g, Text == "" && !Focused ? Hint : Text, F, Text == "" ? CDim : CText, new RectangleF(9, 0, W - 34, H - 1), TFLeft);
                float x = 9 + (Text == "" ? 0 : StrW(g, Text, F)) + 1;
                if (Focused) using (Pen p = new Pen(CText)) g.DrawLine(p, Math.Min(x, W - 24), 6, Math.Min(x, W - 24), H - 7);
                if (Text != "") using (Pen p = new Pen(CSoft, 1.4f)) { g.DrawLine(p, W - 16, H / 2 - 4, W - 8, H / 2 + 4); g.DrawLine(p, W - 16, H / 2 + 4, W - 8, H / 2 - 4); }
            }
        }

        // ================================================================ the check (Launcher13Check.cs): the whole list, every box and
        // every line that can be written, looked at; three pictures. Nothing is changed. Returns how many pictures
        static int KeysStates(string dir, string tail)
        {
            KeyState was = KeyState.Now();
            string filter = keyFilter;
            int pictures13 = 0;
            Action<string> picture = delegate(string name) {
                if (dir == null) return;
                using (Bitmap b = Shot("controls")) b.Save(Path.Combine(dir, "keys_" + name + "_" + tail + ".png"), ImageFormat.Png);
                pictures13++;
            };
            Action look = delegate { if (askCmd == null) DrawOnly(keyLine); else { AuditPlaces(box); foreach (Drawn d in All(box)) if (!Gone(d)) DrawOnly(d); } };
            Action<string> line = delegate(string s) { keyLine.Text = s; DrawOnly(keyLine); };
            Go("controls");
            foreach (int l in new[] { -1, 0, 1, 2, 3, 4, 5 })
            {
                if (l >= 0) { ApplyLayout(l); line(LayoutSaid(l)); }
                for (int p = 0; p < keyList.Pages(p); p++) DrawOnly(keyList);
            }
            was.Put();
            foreach (string s in keyHints) line(s);
            line(ResetSaid()); line(UndoSaid()); line(KEYS_IDLE());
            KeyCmd longest = CmdOf(FindGameKey("o_nav"));
            foreach (KeyCmd c in KeyCmds)
                for (int col = KEY1; col <= MOUSE; col++)
                {
                    line(KeyHint(c, col));
                    KeyAsk(c, col); look();
                    if (askCmd == null) continue;
                    if (col != KEY1)
                    {
                        KeyDown(0x54, 0x14, false); look();
                        KeyCmd o = c == longest ? CmdOf(FindGameKey("d_recall")) : longest;
                        AssignMouse(o.G, -1, col == KEY2 ? 7 : 5);
                        AssignMouse(c.G, c.T, col == KEY2 ? 5 : 7);
                        KeyAsk(c, col); look();
                        TakeBind(c, col == KEY2 ? 7 : 5); look();
                        was.Put(); KeyStop();
                        continue;
                    }
                    foreach (KeyCmd o in new[] { longest, CmdOf(FindGameKey("o_form")), CmdOf(FindGameKey("options")), CmdOf(FindGameKey("fwd")), CmdOf(0) })
                    {
                        if (o == c) continue;
                        KeyAsk(c, col);
                        TakeKey(c, o.Sc, o.Mod); look();
                    }
                    KeyStop();
                    if (c.G != null && !c.Fixed) { c.G.Sc = 0x57; c.G.Mod = 0; KeyAsk(c, col); look(); KeyStop(); was.Put(); }
                }
            foreach (int k in new[] { 0x21, 0x26, 0x5B }) { KeyAsk(longest, KEY1); KeyDown(k, 0x49, true); look(); }
            KeyAsk(longest, KEY1); isDown = delegate { return true; }; KeyDown(0x54, 0x14, false); look(); isDown = delegate(int vk) { return ModDown(vk); };
            KeyStop();
            KeyCmd fwd = CmdOf(FindGameKey("fwd"));
            keyTop = 0;
            KeyAsk(fwd, KEY1); picture("ask");
            TakeKey(fwd, 0x14, 0); picture("taken"); KeyStop();
            FindGameKey("o_nav").Sc = 0x11; FindGameKey("o_nav").Mod = 0; line(Clashes()); was.Put();
            keyFilter = "zzz"; DrawOnly(keyList);
            keyFilter = T("map", "carte"); ApplyLayout(french ? 2 : 1); AssignMouse(FindGameKey("mapin"), -1, 4); AssignMouse(FindGameKey("mapout"), -1, 5); AssignMouse(FindGameKey("recentre"), -1, 8);
            foreach (Drawn d in All(Find("controls").At)) if (d is Finder) d.Text = keyFilter;
            KeySay(LayoutSaid(ChosenLayout), CGreen); Sync(); picture("search");
            was.Put(); keyFilter = filter; keyTop = 0;
            foreach (Drawn d in All(Find("controls").At)) if (d is Finder) d.Text = keyFilter;
            KeySay(null, CSoft); Sync();
            return pictures13;
        }
    }
}
