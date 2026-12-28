// The KEYS page of the new launcher (Launcher13Keys.cs), its messages given to it as Windows gives them: what it writes to
// TNPlus.ini is what the window of before writes for the same key (its own KeyCatcher runs beside it, for every command),
// a key that is taken is asked about before anything changes, undo gives the same file back, the names, the search.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static partial class TNPlus
{
    static partial class L13
    {
        // the pages made without a window, as the self-test does
        internal static void TestPages(string language)
        {
            french = language == "FR"; K = 1f; names = null;
            MakeFonts();
            gone.Clear();
            now = before = null;
            Build();
            Go("controls");
        }
        internal static void TestYes() { Action a = askYes; if (a == null) throw new Exception("no question"); a(); }
        internal static void TestOther() { if (Gone(boxOther)) throw new Exception("no such button"); boxOtherDoes(); }
        internal static bool TestHasOther() { return !Gone(boxOther); }
        internal static int TestUndos { get { return keyUndo.Count; } }
        internal static void TestDefaultKeys() { keyUndo.Clear(); }
        internal static void TestQuiet() { syncs.Clear(); }          // (thousands of changes: the pages are not drawn up again after each)
        internal static string TestLayoutShown()
        {
            foreach (Drawn d in All(Find("controls").At)) { Drop l = d as Drop; if (l != null) return l.Items[l.Selected]; }
            return null;
        }
    }

    internal static partial class Tests
    {

        // Ctrl, Shift, Alt as this thread alone sees them (nothing is typed anywhere)
        static void L13kMods(params int[] vks)
        {
            ModDown = delegate(int vk) { return Array.IndexOf(vks, vk) >= 0; };   // (never the real keyboard: somebody may be typing on it)
        }
        static readonly int[] L13kModVk = { 0, 0x10, 0x11, 0x12 };

        static IntPtr L13kLp(int sc, bool ext, bool again) { return (IntPtr)(1 | sc << 16 | (ext ? 1 << 24 : 0) | (again ? 1 << 30 : 0)); }
        static Message L13kMsg(int msg, int wp, IntPtr lp) { return Message.Create(IntPtr.Zero, msg, (IntPtr)wp, lp); }

        // the same message for the window of before: it changes the keys, writes TNPlus.ini, then paints controls that are not
        // there. rebind: what its click on the badge sets
        static void L13kOld(L13.KeyCmd c, bool bind, Message m)
        {
            rebindKey = -1; rebindGame = null; mouseGame = null; mouseTool = -1;
            if (bind) { mouseGame = c.G; mouseTool = c.G == null ? c.T : -1; } else { rebindGame = c.G; rebindKey = c.G == null ? c.T : -1; }
            try { new KeyCatcher().PreFilterMessage(ref m); Fail("the old window's painting was expected to stop here"); }
            catch (NullReferenceException) { }
            rebindKey = -1; rebindGame = null; mouseGame = null; mouseTool = -1; guiBusy = false;
        }

        static string L13kIni() { return File.Exists(IniPath) ? File.ReadAllText(IniPath) : ""; }

        // every command, every kind of key: free, taken by a command, by Terra Nova Plus, a chord, a fixed one, reserved
        // (not DOSBox's own shortcuts: the window of before takes them, this one refuses them, see TestLauncher13Qa.cs)
        static void L13kEvery(int layout, int first, int step, ref int same, ref int asked, ref int refused)
        {
            int[][] press = { new[] { 0x25, 0 }, new[] { 0x25, 3 }, new[] { 0x3C, 2 }, new[] { 0x11, 0 }, new[] { 0x14, 0 }, new[] { 0x14, 3 }, new[] { 0x21, 0 }, new[] { 0x16, 0 }, new[] { 0x41, 0 }, new[] { 0x31, 0 },
                new[] { 0x31, 3 }, new[] { 0x18, 0 }, new[] { 0x39, 0 }, new[] { 0x0F, 0 }, new[] { 0x3B, 0 }, new[] { 0x3B, 1 }, new[] { 0x1E, 3 }, new[] { 0x56, 0 }, new[] { 0x47, 0 }, new[] { 0x0E, 0 } };
            foreach (L13.KeyCmd c in L13.KeyCmds)
            {
                if (c.Fixed) continue;
                for (int i = first; i < press.Length; i += step)
                {
                    int[] p = press[i];
                    KeysFresh(); L13.TestDefaultKeys();
                    if (layout > 0) ApplyLayout(layout);
                    SaveSettings();
                    string start = L13kIni(), what = L13.CmdName(c) + " <- " + KeysChord(p[0], p[1]);
                    L13.KeyState was = L13.KeyState.Now();
                    if (p[1] > 0) L13kMods(L13kModVk[p[1]]); else L13kMods();
                    Message m = L13kMsg(p[1] == 3 ? 0x104 : 0x100, 0x54, L13kLp(p[0], false, false));   // (what counts is the scancode)
                    L13kOld(c, false, m);
                    string old = L13kIni(), oldKeys = KeysSnap();
                    was.Put(); SaveSettings();
                    Eq(start, L13kIni(), what + ": put back");
                    L13.KeyAsk(c, 1);
                    Ok(L13.KeysWaiting, what + ": waits");
                    Ok(L13.KeysCatch(ref m), what + ": taken");
                    if (L13.KeysAsking)
                    {
                        asked++;
                        Eq(start, L13kIni(), what + ": nothing written before the answer");
                        Eq(KeysSnap(), KeysSnapOf(was), what + ": nor changed");
                        L13.TestYes();
                    }
                    if (L13.KeysWaiting)
                    {   // refused: the old one too, but for a grey key (a drone's) handed to another command
                        refused++;
                        Eq(start, L13kIni(), what + ": refused, nothing written");
                        if (old != start)
                        {
                            Ok(c.G != null && c.G.Group == "DRONE", what + ": refused here, done by the old window: " + L13.KeysSaid);
                            Ok(oldKeys.Contains("=" + KeysChord(c.G.DefSc, c.G.DefMod)), what + ": the old window gave " + KeysChord(c.G.DefSc, c.G.DefMod) + " to another command");
                        }
                        Ok(L13.KeysSaid.Length > 20, what + ": said why");
                        L13.KeysLeave();
                    }
                    else { same++; Eq(old, L13kIni(), what + ": the same file"); Eq(oldKeys, KeysSnap(), what + ": the same keys"); }
                    if (L13.TestUndos > 0) { L13.KeysUndo(); Eq(start, L13kIni(), what + ": undone"); }
                }
            }
            L13kMods();
        }
        static string KeysSnapOf(L13.KeyState s) { L13.KeyState now = L13.KeyState.Now(); s.Put(); string t = KeysSnap(); now.Put(); return t; }

        // (all the presses with the game's keys, a third of them with each of two layouts: each test writes the file thousands
        // of times, and must stay far under the runner's minute)
        [Test] static void L13_Keys_SameFileAsTheOldWindow_Game1() { L13kSame(0, 0, 2); }
        [Test] static void L13_Keys_SameFileAsTheOldWindow_Game2() { L13kSame(0, 1, 2); }
        [Test] static void L13_Keys_SameFileAsTheOldWindow_Qwerty() { L13kSame(1, 1, 3); }
        [Test] static void L13_Keys_SameFileAsTheOldWindow_Azerty() { L13kSame(2, 2, 3); }
        static void L13kSame(int layout, int first, int step)
        {
            Display = 0;
            L13.TestPages("EN"); L13.TestQuiet();
            int same = 0, asked = 0, refused = 0;
            L13kEvery(layout, first, step, ref same, ref asked, ref refused);
            Ok(same > 200 && asked > 100 && refused > 10, "all three happened: " + same + " the same, " + asked + " asked first, " + refused + " refused");
        }

        // second keys and mouse buttons, for every command: free, taken by another, in the place of one's own, removed
        [Test] static void L13_Keys_SecondAndMouse_SameFileAsTheOldWindow()
        {
            Display = 0;
            L13.TestPages("EN"); L13.TestQuiet();
            int[] vk ={ 0, 0, 0, 0, 0, 0, 0x21, 0x22, 0x24, 0x23, 0x2D, 0x2E };
            foreach (L13.KeyCmd c in L13.KeyCmds)
            {
                if (c.Fixed) continue;
                for (int b = 1; b < 12; b++)
                    for (int before = 0; before < 4; before++)     // nothing; another has it; its own other column; both
                    {
                        if (before > 0 && b != 1 && b != 4 && b != 6 && b != 11) continue;
                        KeysFresh(); L13.TestDefaultKeys();
                        L13.KeyCmd o = c.G != null && c.G.Id == "jump" ? L13.CmdOf(1) : L13.CmdOf(KeysG("jump"));
                        int own = b < 6 ? 9 : 3;
                        if ((before & 1) != 0) AssignMouse(o.G, o.T, b);
                        if ((before & 2) != 0) AssignMouse(c.G, c.T, own);
                        SaveSettings();
                        string start = L13kIni(), what = L13.CmdName(c) + " <- " + MOUSE_INI[b] + " (" + before + ")";
                        Message m = b == 1 ? L13kMsg(0x207, 0x10, IntPtr.Zero) : b < 4 ? L13kMsg(0x20B, (b - 1) << 16, IntPtr.Zero) : b < 6 ? L13kMsg(0x20A, b == 4 ? 120 << 16 : unchecked((int)0xFF880000), IntPtr.Zero)
                            : L13kMsg(0x100, vk[b], L13kLp(0x40 + b, true, false));
                        L13.KeyState was = L13.KeyState.Now();
                        L13kOld(c, true, m);
                        string old = L13kIni();
                        was.Put(); SaveSettings();
                        int col = b < 6 ? 3 : 2;
                        L13.KeyAsk(c, col);
                        if (c.Sc == 0) { No(L13.KeysWaiting, what + ": no key yet, nothing to wait for"); Eq(start, old, what + ": the old one refuses too"); continue; }
                        Ok(L13.KeysCatch(ref m), what + ": taken");
                        Eq(before != 0, L13.KeysAsking, what + ": asked when something is lost");
                        Eq(start, L13.KeysAsking ? L13kIni() : start, what + ": not written before");
                        if (L13.KeysAsking) L13.TestYes();
                        Eq(old, L13kIni(), what + ": the same file");
                        // taken away: Backspace there, the button here
                        L13.KeyState has = L13.KeyState.Now();
                        string with = L13kIni();
                        L13kOld(c, true, L13kMsg(0x100, 0x08, L13kLp(0x0E, false, false)));
                        old = L13kIni();
                        has.Put(); SaveSettings();
                        L13.KeyAsk(c, col);
                        L13.TestOther();
                        Eq(old, L13kIni(), what + ": removed, the same file");
                        L13.KeysUndo(); Eq(with, L13kIni(), what + ": undone");
                        L13.KeysUndo(); Eq(start, L13kIni(), what + ": undone twice");
                    }
            }
        }

        [Test] static void L13_Keys_LayoutsAndReset_SameFileAndUndo()
        {
            Display = 0;
            L13.TestPages("EN");
            for (int l = 0; l < LAYOUT_COUNT; l++)
            {
                KeysFresh(); L13.TestDefaultKeys();
                AssignGameKey(KeysG("fwd"), 0x25, 0, false); AssignMouse(KeysG("jump"), -1, 4); AssignToolKey(0, 0x26, false);
                SaveSettings();
                string start = L13kIni();
                L13.KeyState was = L13.KeyState.Now();
                ApplyLayout(l); SaveSettings();
                string old = L13kIni();
                was.Put(); SaveSettings();
                L13.KeysLayout(l);
                Eq(old, L13kIni(), LAYOUT_NAMES[l] + ": the same file");
                L13.KeysUndo();
                Eq(start, L13kIni(), LAYOUT_NAMES[l] + ": undone");
                ResetKeys(); SaveSettings(); old = L13kIni();
                was.Put(); SaveSettings();
                L13.KeysReset();
                Eq(old, L13kIni(), "reset: the same file");
                L13.KeysUndo();
                Eq(start, L13kIni(), "reset undone");
                Eq(0, L13.TestUndos, "nothing left to undo");
                L13.KeysUndo();
                Eq(start, L13kIni(), "one more does nothing");
            }
        }

        // what is written is read back: the next start has the same keys
        [Test] static void L13_Keys_ReadBackAtTheNextStart()
        {
            Display = 0;
            L13.TestPages("EN");
            foreach (L13.KeyCmd c in L13.KeyCmds)
            {
                if (c.Fixed) continue;
                KeysFresh(); L13.TestDefaultKeys();
                L13.KeyAsk(c, 1); L13.TakeKey(c, 0x14, 0); if (L13.KeysAsking) L13.TestYes(); L13.KeysLeave();
                string s = KeysSnap();
                KeysRestart();
                Eq(s, KeysSnap(), L13.CmdName(c));
            }
        }

        [Test] static void L13_Keys_ItsUsualKeyBack()
        {
            Display = 0;
            L13.TestPages("EN");
            foreach (int l in new[] { 0, 2 })
                foreach (L13.KeyCmd c in L13.KeyCmds)
                {
                    if (c.Fixed) continue;
                    KeysFresh(); L13.TestDefaultKeys();
                    if (l > 0) ApplyLayout(l);
                    string start = KeysSnap();
                    L13.KeyAsk(c, 1);
                    No(L13.TestHasOther(), L13.CmdName(c) + ": on its key, no button for it");
                    L13.TakeKey(c, 0x56, 0);
                    Ok(start != KeysSnap(), L13.CmdName(c) + ": moved");
                    L13.KeyAsk(c, 1);
                    L13.TestOther();
                    if (L13.KeysAsking) L13.TestYes();
                    Eq(start, KeysSnap(), L13.CmdName(c) + ": back");
                }
        }

        [Test] static void L13_Keys_DroneKeyNeverHandedOver()
        {
            Display = 0;
            L13.TestPages("EN");
            KeysFresh();
            string start = KeysSnap();
            L13.KeyCmd d = L13.CmdOf(KeysG("d_up"));
            L13.KeyAsk(d, 1); L13.TakeKey(d, 0x14, 0);
            Ok(L13.KeysWaiting && !L13.KeysAsking, "refused, still waiting");
            Eq(start, KeysSnap(), "nothing changed");
            Has(L13.KeysSaid, "Next target", "says who has it");
            L13.TakeKey(d, 0x25, 0);
            Eq(0x25, KeysG("d_up").Sc, "a free key is fine");
        }

        // a key held down, let go, Esc, the wrong kind of key, two modifiers
        [Test] static void L13_Keys_WaitingTakesOnlyWhatItShould()
        {
            Display = 0;
            L13.TestPages("EN");
            KeysFresh(); L13kMods();
            string start = KeysSnap();
            L13.KeyCmd fwd = L13.CmdOf(KeysG("fwd"));
            Message m = L13kMsg(0x100, 0x54, L13kLp(0x14, false, false));
            No(L13.KeysCatch(ref m), "nothing waited for: the window's own");
            L13.KeyAsk(fwd, 1);
            m = L13kMsg(0x100, 0x0D, L13kLp(0x1C, false, true));
            Ok(L13.KeysCatch(ref m) && L13.KeysWaiting, "the Enter that opened it, still down: not the answer");
            Eq(start, KeysSnap(), "Enter's repeats");
            foreach (int[] k in new[] { new[] { 0x10, 0x2A }, new[] { 0x11, 0x1D }, new[] { 0x12, 0x38 } })
            {
                m = L13kMsg(k[0] == 0x12 ? 0x104 : 0x100, k[0], L13kLp(k[1], false, false));
                Ok(L13.KeysCatch(ref m) && L13.KeysWaiting, "a modifier alone: waits for the key");
            }
            L13kMods(0x11, 0x12);
            m = L13kMsg(0x100, 0x4B, L13kLp(0x25, false, false));
            Ok(L13.KeysCatch(ref m) && L13.KeysWaiting, "Ctrl and Alt together (Alt Gr)");
            Has(L13.KeysSaid, "Only one of", "said");
            L13kMods();
            foreach (int[] k in new[] { new[] { 0x26, 0x48 }, new[] { 0x21, 0x49 }, new[] { 0x5B, 0x5B } })
            {
                m = L13kMsg(0x100, k[0], L13kLp(k[1], true, false));
                Ok(L13.KeysCatch(ref m) && L13.KeysWaiting, "an arrow, PgUp, the Windows key");
            }
            m = L13kMsg(0x207, 0, IntPtr.Zero);
            Ok(L13.KeysCatch(ref m) && L13.KeysWaiting, "a mouse button in the KEY column");
            Has(L13.KeysSaid, "MOUSE", "says where it goes");
            m = L13kMsg(0x201, 0, IntPtr.Zero);
            No(L13.KeysCatch(ref m), "the left button goes on (Cancel)");
            Eq(start, KeysSnap(), "nothing changed by all that");
            m = L13kMsg(0x100, 0x1B, L13kLp(1, false, false));
            Ok(L13.KeysCatch(ref m) && !L13.KeysWaiting, "Esc");
            m = L13kMsg(0x100, 0x1B, L13kLp(1, false, true));
            Ok(L13.KeysCatch(ref m), "Esc held");
            m = L13kMsg(0x101, 0x1B, L13kLp(1, false, true));
            Ok(L13.KeysCatch(ref m), "let go");
            // a taken key held: its repeats don't answer the question; Esc does, with no
            L13.KeyAsk(fwd, 1);
            m = L13kMsg(0x100, 0x20, L13kLp(0x39, false, false));
            Ok(L13.KeysCatch(ref m) && L13.KeysAsking, "Space is Jump jets': asked");
            m = L13kMsg(0x100, 0x20, L13kLp(0x39, false, true));
            Ok(L13.KeysCatch(ref m) && L13.KeysAsking, "Space held: not a yes");
            m = L13kMsg(0x101, 0x20, L13kLp(0x39, false, true)); L13.KeysCatch(ref m);
            m = L13kMsg(0x100, 0x20, L13kLp(0x39, false, false));
            No(L13.KeysCatch(ref m), "Space again: for the question's button");
            m = L13kMsg(0x100, 0x1B, L13kLp(1, false, false)); L13.KeysCatch(ref m);
            Eq(start, KeysSnap(), "no: nothing changed");
            L13.KeyAsk(fwd, 1);
            L13.KeysLeave();
            No(L13.KeysWaiting, "the page left");
            L13.KeyAsk(L13.CmdOf(KeysG("options")), 1);
            No(L13.KeysWaiting, "the game keeps O");
            No(File.Exists(IniPath), "TNPlus.ini never written");
        }

        [Test] static void L13_Keys_BoundTakesShiftAndNoChord()
        {
            Display = 0;
            L13.TestPages("EN");
            KeysFresh(); L13kMods();
            L13.KeyCmd b = L13.CmdOf(KeysG("bound"));
            L13.KeyAsk(b, 1); L13.TakeKey(b, 0x25, 3);
            Ok(L13.KeysWaiting, "a chord: refused");
            Has(L13.KeysSaid, "hold down", "why");
            L13.TakeKey(b, 0x39, 0);
            Ok(L13.KeysAsking, "Space is taken");
            L13.TestYes();
            Eq(0x39, KeysG("bound").Sc, "on Space"); Eq(0x25, KeysG("jump").Sc, "jump jets on the first free key");
            L13.KeyAsk(b, 1);
            Message m = L13kMsg(0x100, 0x10, L13kLp(0x36, false, false));
            L13.KeysCatch(ref m);
            Eq(0x2A, KeysG("bound").Sc, "Shift: its own key"); Eq(0x39, KeysG("jump").Sc, "and Space is jump jets' again");
        }

        // ---------------------------------------------------------------- names, search, a file with two commands on one key
        [Test] static void L13_Keys_FrenchForEveryCommand()
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (GameKey g in GameKeys)
            {
                Ok(L13.FrenchKey(g.Id) != null, "a French name for " + g.Id);
                Ok(seen.Add(L13.FrenchKey(g.Id)), "used once: " + L13.FrenchKey(g.Id));
            }
        }

        [Test] static void L13_Keys_NamesOfTheKeyboardPicked()
        {
            L13.TestPages("EN");
            ApplyLayout(1); Eq("W", L13.KeyLabel(0x11, 0), "QWERTY"); Eq("Alt + A", L13.KeyLabel(0x1E, 3), "QWERTY, chord"); Eq("`", L13.KeyLabel(0x29, 0), "left of 1");
            ApplyLayout(2); Eq("Z", L13.KeyLabel(0x11, 0), "AZERTY"); Eq("Q", L13.KeyLabel(0x1E, 0), "AZERTY"); Eq("\u00b2", L13.KeyLabel(0x29, 0), "left of 1");
            Eq("Pad 7", L13.KeyLabel(0x47, 0), "the pad"); Eq("Ctrl + PgUp", L13.KeyLabel(0xC9, 2), "the drone");
            L13.TestPages("FR");
            Eq("Maj + Espace", L13.KeyLabel(0x39, 1), "French"); Eq("F7", L13.KeyLabel(0x41, 0), "F keys");
            Eq("Moderne : Z Q S D (AZERTY)", L13.TestLayoutShown().Replace(", ton clavier", ""), "the layout in the list");
            KeysG("fwd").Sc = 0x25;
            L13.TestPages("FR");
            Eq("Tes propres touches", L13.TestLayoutShown(), "a key of one's own");
        }

        static string L13kFound(string q)
        {
            List<string> l = new List<string>();
            foreach (object o in L13.KeyRows(q)) { L13.KeyCmd c = o as L13.KeyCmd; if (c != null) l.Add(c.G != null ? c.G.Id : TOOL_IDS[c.T]); }
            return string.Join(" ", l.ToArray());
        }
        [Test] static void L13_Keys_Search()
        {
            L13.TestPages("FR");
            KeysFresh(); ApplyLayout(1);
            Eq(GameKeys.Count + 4, L13kFound("").Split(' ').Length, "nothing typed: all");
            Eq("jump", L13kFound("reacteurs"), "without the accent");
            Eq("stop", L13kFound("marche lente"), "the 1996 key card's Stop: forward at half speed");
            Eq("mapin", L13kFound("zoom in map"), "the English words too, in any order");
            Eq("mapin", L13kFound("carte avant"), "with the group's name");
            Ok(L13kFound("W").StartsWith("fwd"), "a key: what is on it too");
            Eq("squadinfo", L13kFound("F9"), "a key alone");
            Eq("o_nav", L13kFound("alt+n"), "a chord");
            Eq("", L13kFound("zzz"), "nothing");
        }

        [Test] static void L13_Keys_TwoCommandsOnOneKeyAreSaid()
        {
            L13.TestPages("EN");
            KeysFresh();
            Eq(null, L13.Clashes(), "as it comes: none");
            for (int l = 0; l < LAYOUT_COUNT; l++) { ApplyLayout(l); Eq(null, L13.Clashes(), LAYOUT_NAMES[l]); }
            KeysG("fwd").Sc = 0x14; ApplyLayout(1); KeysG("fwd").Sc = KeysG("tnext").Sc;
            Has(L13.Clashes(), "Forward and Next target", "said");
        }
    }
}
