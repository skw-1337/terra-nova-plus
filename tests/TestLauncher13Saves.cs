// The Saves page and the bug report of the new launcher (Launcher13Copies.cs, Launcher13Report.cs) without a window: no
// save is ever lost, whatever goes wrong; nothing personal is left in the report.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

static partial class TNPlus
{
    internal static partial class Tests
    {
        // ---------------------------------------------------------------- helpers (prefix L13S)
        static string L13SCopyAll(string reason, bool expected, int count)
        {
            string set, why;
            int n;
            bool fresh;
            Eq(expected, L13.CopyAll(SavesTnova(), reason, out set, out n, out fresh, out why), "copied (" + why + ")");
            Eq(count, n, "how many");
            return set;
        }

        static string[] L13SSets() { return Directory.Exists(L13.BackupDir) ? Directory.GetDirectories(L13.BackupDir) : new string[0]; }

        static void L13SSame(Dictionary<string, string> before, string what)
        {
            Dictionary<string, string> now = L13All();
            Eq(before.Count, now.Count, what + ": files in TNOVA");
            foreach (string f in before.Keys) Ok(now.ContainsKey(f) && now[f] == before[f], what + ": " + f);
        }

        static List<L13.Save> L13SOf(string set)
        {
            L13.Copy c = L13.AllCopies(SavesTnova()).Find(x => x.At == set);
            Ok(c != null, "the copy is listed");
            return c.Saves;
        }

        // ---------------------------------------------------------------- copies
        [Test] static void L13S_CopyAll_WholeThenNothingNew()
        {
            byte[] one = SavesSave("ONE", 5), odd = Encoding.ASCII.GetBytes("not a save");
            PutFile(L13Slot(1), one);
            PutFile(L13Slot(4), odd);
            PutFile(L13Slot(6), new byte[0]);
            DateTime day = new DateTime(2025, 3, 4, 5, 6, 8, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(L13Slot(1), day);
            Dictionary<string, string> before = L13All();
            string set = L13SCopyAll("hand", true, 2);
            EqBytes(one, File.ReadAllBytes(Path.Combine(set, "SAVE01.RES")), "slot 1");
            EqBytes(odd, File.ReadAllBytes(Path.Combine(set, "SAVE04.RES")), "one that can't be read is copied as it is");
            No(File.Exists(Path.Combine(set, "SAVE06.RES")), "an empty file is not a save");
            Eq(day, File.GetLastWriteTimeUtc(Path.Combine(set, "SAVE01.RES")), "the day it was saved");
            L13SSame(before, "the game's own are only read");
            Eq(set, L13SCopyAll("hand", true, 2), "nothing changed: the same copy");
            Eq(1, L13SSets().Length, "one copy");
            File.Delete(L13Slot(4));
            Ok(set != L13SCopyAll("hand", true, 1), "a slot emptied: another copy");
            Eq(2, L13SSets().Length, "two, nothing left half made");
        }

        [Test] static void L13S_CopyAll_NoSave()
        {
            Eq(null, L13SCopyAll("hand", true, 0), "nothing to copy");
            No(Directory.Exists(L13.BackupDir), "no folder made");
        }

        [Test] static void L13S_CopyAll_OneHeld()
        {
            PutFile(L13Slot(1), SavesSave("ONE", 5));
            PutFile(L13Slot(2), SavesSave("TWO", 5));
            using (new FileStream(L13Slot(1), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                string set = L13SCopyAll("hand", false, 1);
                Ok(File.Exists(Path.Combine(set, "SAVE02.RES")), "the other one is copied");
            }
        }

        [Test] static void L13S_CopyAll_FolderRefused()
        {
            PutFile(L13Slot(1), SavesSave("ONE", 5));
            PutFile(L13.BackupDir, "a file in the way");
            Dictionary<string, string> before = L13All();
            Eq(null, L13SCopyAll("hand", false, 1), "said, no copy");
            L13SSame(before, "the saves");
        }

        // two copies of the game: what one has copied is not taken for the other's
        [Test] static void L13S_CopyAll_TwoGames()
        {
            byte[] same = SavesSave("ONE", 5);
            PutFile(L13Slot(1), same);
            string set = L13SCopyAll("hand", true, 1), other = TestDir("other", "TNOVA"), set2, why;
            PutFile(Path.Combine(other, "SAVE01.RES"), same);
            int n;
            bool fresh;
            Ok(L13.CopyAll(other, "hand", out set2, out n, out fresh, out why) && fresh && set2 != set, "its own copy");
            Eq(true, L13.AllCopies(other).Find(c => c.At == set2).Here, "of this game");
            Eq(false, L13.AllCopies(other).Find(c => c.At == set).Here, "of the other one");
        }

        // PLAY copies the whole at the first start of a version, then each save: the same one is not kept twice
        [Test] static void L13S_KeepSaves_NotAgainWhatAWholeCopyHas()
        {
            PutFile(L13Slot(1), SavesSave("ONE", 5));
            PutFile(L13Slot(2), SavesSave("TWO", 6));
            Ok(L13.CopyAtVersion(SavesTnova()), "the whole");
            Eq(null, L13.KeepSaves(SavesTnova()), "then each");
            Eq(0, L13Copies().Length, "none alone");
            PutFile(L13Slot(2), SavesSave("TWO", 7));
            Eq(null, L13.KeepSaves(SavesTnova()), "one played on");
            Eq(1, L13Copies().Length, "that one");
        }

        [Test] static void L13S_AtVersion_Once()
        {
            PutFile(L13Slot(1), SavesSave("ONE", 5));
            Ok(L13.CopyAtVersion(SavesTnova()), "the first start");
            PutFile(L13Slot(1), SavesSave("ONE", 6));
            No(L13.CopyAtVersion(SavesTnova()), "the second one");
            Eq(1, L13SSets().Length, "one copy");
            Eq("version " + VERSION, L13.AllCopies(SavesTnova())[0].Why, "it says why");
            string file = Path.Combine(L13.BackupDir, "versions.txt");
            File.WriteAllText(file, File.ReadAllText(file).Replace(VERSION, "1.0"));
            Ok(L13.CopyAtVersion(SavesTnova()), "another version");
            Eq(2, L13SSets().Length, "one copy more");
            No(L13.CopyAtVersion(null), "no game: nothing");
        }

        // ---------------------------------------------------------------- put back
        [Test] static void L13S_PutBack_OneAndWhatWasThereIsKept()
        {
            byte[] old = SavesSave("OLD", 5), late = SavesSave("LATE", 20), two = SavesSave("TWO", 8);
            PutFile(L13Slot(1), old);
            PutFile(L13Slot(2), two);
            string set = L13SCopyAll("hand", true, 2), kept;
            PutFile(L13Slot(1), late);
            int n;
            Eq(null, L13.PutBack(SavesTnova(), L13SOf(set).FindAll(s => s.Slot == 1), out n, out kept), "done");
            Eq(1, n, "one changed");
            EqBytes(old, File.ReadAllBytes(L13Slot(1)), "back in its slot");
            EqBytes(late, File.ReadAllBytes(Path.Combine(kept, "SAVE01.RES")), "the later one is in the copy named");
            EqBytes(two, File.ReadAllBytes(Path.Combine(kept, "SAVE02.RES")), "with the others");
            Eq(2, L13All().Count, "nothing left beside them");
            Ok(File.Exists(Path.Combine(set, "SAVE01.RES")), "the copy stays");
            Eq(null, L13.PutBack(SavesTnova(), L13SOf(set).FindAll(s => s.Slot == 1), out n, out kept), "again");
            Eq(0, n, "already there");
            Eq(2, L13SSets().Length, "no copy for nothing");
        }

        [Test] static void L13S_PutBack_All_OthersNotTouched()
        {
            PutFile(L13Slot(1), SavesSave("A", 5));
            PutFile(L13Slot(3), SavesSave("C", 7));
            string set = L13SCopyAll("hand", true, 2), kept;
            Dictionary<string, string> then = L13All();
            File.Delete(L13Slot(1));
            PutFile(L13Slot(3), SavesSave("C2", 9));
            byte[] later = SavesSave("E", 11);
            PutFile(L13Slot(5), later);
            int n;
            Eq(null, L13.PutBack(SavesTnova(), L13SOf(set), out n, out kept), "done");
            Eq(2, n, "both");
            EqBytes(later, File.ReadAllBytes(L13Slot(5)), "a save made since stays");
            foreach (string f in then.Keys) Eq(then[f], L13All()[f], f);
        }

        [Test] static void L13S_PutBack_AllOrNone()
        {
            PutFile(L13Slot(1), SavesSave("A", 5));
            PutFile(L13Slot(2), SavesSave("B", 6));
            PutFile(L13Slot(3), SavesSave("C", 7));
            string set = L13SCopyAll("hand", true, 3), kept;
            File.Delete(L13Slot(1));
            PutFile(L13Slot(2), SavesSave("B2", 8));
            PutFile(L13Slot(3), SavesSave("C2", 9));
            Dictionary<string, string> before = L13All();
            int n;
            using (new FileStream(L13Slot(3), FileMode.Open, FileAccess.Read, FileShare.Read))   // (can be read, not replaced)
                Ok(L13.PutBack(SavesTnova(), L13SOf(set), out n, out kept) != null, "said");
            Eq(0, n, "none");
            L13SSame(before, "as before, slot 1 empty again");
        }

        [Test] static void L13S_PutBack_NoCopyFirst_NothingDone()
        {
            byte[] was = SavesSave("HIS", 5);
            PutFile(L13Slot(1), was);
            string from = PutFile(Path.Combine(TestDir("other"), "SAVE01.RES"), SavesSave("OLD", 3)), kept;
            PutFile(L13.BackupDir, "a file in the way");
            int n;
            Ok(L13.PutBack(SavesTnova(), new List<L13.Save> { new L13.Save { Slot = 1, At = from } }, out n, out kept) != null, "said");
            EqBytes(was, File.ReadAllBytes(L13Slot(1)), "his save");
            Eq(1, L13All().Count, "nothing beside it");
        }

        [Test] static void L13S_PutBack_BadCopyRefused()
        {
            PutFile(L13Slot(1), SavesSave("HIS", 5));
            byte[] whole = SavesSave("OLD", 3), half = new byte[whole.Length / 2];
            Array.Copy(whole, half, half.Length);
            string from = PutFile(Path.Combine(TestDir("other"), "SAVE01.RES"), half), kept;
            Dictionary<string, string> before = L13All();
            int n;
            Ok(L13.PutBack(SavesTnova(), new List<L13.Save> { new L13.Save { Slot = 1, At = from } }, out n, out kept) != null, "half a save is refused");
            Ok(L13.PutBack(SavesTnova(), new List<L13.Save> { new L13.Save { Slot = 1, At = from + "x" } }, out n, out kept) != null, "one that is gone too");
            L13SSame(before, "the saves");
        }

        // ---------------------------------------------------------------- a slot freed, the list
        [Test] static void L13S_FreeSlot_CopyFirst()
        {
            byte[] was = SavesSave("HIS", 5);
            PutFile(L13Slot(3), was);
            Eq(null, L13.FreeSlot(SavesTnova(), 3), "done");
            No(File.Exists(L13Slot(3)), "free");
            Eq(1, L13Copies().Length, "one copy");
            EqBytes(was, File.ReadAllBytes(L13Copies()[0]), "the same");
            L13.Copy c = L13.AllCopies(SavesTnova())[0];
            Eq("HIS", c.Saves[0].Name, "listed");
            Eq(3, c.Saves[0].Slot, "with its slot");
            int n;
            string kept;
            Eq(null, L13.PutBack(SavesTnova(), c.Saves, out n, out kept), "put back");
            EqBytes(was, File.ReadAllBytes(L13Slot(3)), "there again");
            Eq(null, L13.FreeSlot(SavesTnova(), 7), "an empty slot: nothing to do");
        }

        [Test] static void L13S_FreeSlot_NoCopy_NotFreed()
        {
            byte[] was = SavesSave("HIS", 5);
            PutFile(L13Slot(3), was);
            PutFile(L13.BackupDir, "a file in the way");
            Ok(L13.FreeSlot(SavesTnova(), 3) != null, "said");
            EqBytes(was, File.ReadAllBytes(L13Slot(3)), "still there");
        }

        [Test] static void L13S_AllCopies_OldOnesToo()
        {
            Directory.CreateDirectory(L13.BackupDir);
            foreach (string f in new[] { "SAVE01 2026-01-02 03-04-05.RES", "SAVE02 2026-01-02 03-04-06.RES", "SAVE01 2026-01-02 03-04-07.RES", "SAVE03 2025-01-02 03-04-07.RES", "SAVE04.RES", "start_at.txt" })
                PutFile(Path.Combine(L13.BackupDir, f), SavesSave("X", 5));
            Directory.CreateDirectory(Path.Combine(L13.BackupDir, "copying 12345678.tmp"));
            PutFile(Path.Combine(L13.BackupDir, "copying 12345678.tmp", "SAVE01.RES"), SavesSave("HALF", 5));
            List<L13.Copy> l = L13.AllCopies(SavesTnova());
            Eq(3, l.Count, "two saves of slot 1: two copies; the older one; nothing half made");
            Eq(2, l[0].Saves.Count + l[1].Saves.Count - 1, "three saves in the first two");
            Eq(new DateTime(2025, 1, 2, 3, 4, 7), l[2].Made, "the last made first");
        }

        // Steam, GOG's Beta and a copy made from the CD: TNOVA; the CD's own folder; GOG's 1.08
        [Test] static void L13S_SavesDir_EveryEdition()
        {
            string a = TestDir("steam"), b = TestDir("cd"), c = TestDir("gog108");
            TestDir("steam", "TNOVA"); TestDir("steam", "cloud_saves", "TN");
            PutFile(Path.Combine(b, "TN.CFG"), "x");
            TestDir("gog108", "TN");
            Eq(Path.Combine(a, "TNOVA"), L13.SavesDirOf(a), "Steam, GOG Beta, CD copy");
            Eq(b, L13.SavesDirOf(b), "installed from the CD");
            Eq(Path.Combine(c, "TN"), L13.SavesDirOf(c), "GOG 1.08 before its first save");
            TestDir("gog108", "cloud_saves", "TN");
            Eq(Path.Combine(c, "cloud_saves", "TN"), L13.SavesDirOf(c), "GOG 1.08");
            Eq(null, L13.SavesDirOf(TestDir("nothing")), "none");
            Eq(null, L13.SavesDirOf(""), "not known");
        }

        [Test] static void L13S_FrenchName()
        {
            byte[] name = SavesName("Op ration");
            name[2] = 0x82;                          // (e acute in the French game)
            Encoding.ASCII.GetBytes("junk").CopyTo(name, 12);
            L13.Save s = L13.ReadSave(PutFile(L13Slot(2), SavesSave(name, SavesHead(SavesHeadMagic, 14, 16))), 2);
            Eq("Op\u00e9ration", s.Name, "its letters, and nothing after its end");
            Eq(12, s.Mission, "its mission");
            Ok(s.Whole, "read");
        }

        // ---------------------------------------------------------------- the page itself, its buttons pressed without a window
        const BindingFlags L13SAny = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static object L13SCall(string name, params object[] a) { return typeof(L13).GetMethod(name, L13SAny).Invoke(null, a); }
        static object L13SGet(string field) { return typeof(L13).GetField(field, L13SAny).GetValue(null); }
        static void L13SPick(string control, int i) { object c = L13SGet(control); c.GetType().GetProperty("Selected").SetValue(c, i, null); }
        static string L13SSaid() { object c = L13SGet("savesSaid"); return (string)c.GetType().GetProperty("Text").GetValue(c, null); }

        [Test] static void L13S_Page_CopyFreePutBack()
        {
            byte[] one = SavesSave("ONE", 5), three = SavesSave("THREE", 9);
            PutFile(L13Slot(1), one);
            PutFile(L13Slot(3), three);
            GameDir = L13Game();
            bool yes = false, runs = false;
            int asked = 0;
            typeof(L13).GetField("asks", L13SAny).SetValue(null, (Func<string, string, string, string, bool>)delegate { asked++; return yes; });
            typeof(L13).GetField("dosRuns", L13SAny).SetValue(null, (Func<bool>)delegate { return runs; });
            L13SCall("MakeFonts");
            L13SCall("Build");
            L13SCall("Go", "saves");
            Dictionary<string, string> before = L13All();
            L13SCall("CopyNow");
            Has(L13SSaid(), "Copied: 2 saves", "copied");
            L13SCall("CopyNow");
            Has(L13SSaid(), "Nothing has changed", "again");
            L13SCall("FreeNow");
            Eq(0, asked, "nothing picked: nothing asked");
            L13SPick("savesList", 2);
            Has(L13SSaid(), "Slot 3: THREE, mission 07", "the save picked");
            L13SCall("FreeNow");
            Eq(1, asked, "asked");
            L13SSame(before, "answer No");
            yes = runs = true;
            L13SCall("FreeNow");
            Has(L13SSaid(), "Close the game first", "the game runs");
            L13SSame(before, "nothing done while it runs");
            runs = false;
            L13SCall("FreeNow");
            Has(L13SSaid(), "Slot 3 is empty", "emptied");
            No(File.Exists(L13Slot(3)), "empty");
            PutFile(L13Slot(1), SavesSave("LATER", 11));
            L13SPick("savesView", 1);
            Rows13(5);                               // (the slot freed and its save; the whole copy and its two, below or above)
            for (int i = 0; i < 5; i++) L13SPick("savesList", i);
            string whole = L13SSets()[0];
            int at = L13.AllCopies(SavesTnova())[0].At == whole ? 0 : 2;
            L13SPick("savesList", at);
            L13SCall("PutNow", true);
            Has(L13SSaid(), "Put back: 2 saves. What was there is in the copy ", "the whole copy");
            L13SSame(before, "as it was at the start");
            Eq(2, L13SSets().Length, "what was there is a copy more");
        }
        static void Rows13(int n) { object l = L13SGet("savesList"), i = l.GetType().GetField("Items").GetValue(l); Eq(n, ((System.Collections.ICollection)i).Count, "lines"); }

        [Test] static void L13S_Page_ReportIsWhatIsCopied()
        {
            string got = null;
            typeof(L13).GetField("toClipboard", L13SAny).SetValue(null, (Func<string, bool>)delegate(string s) { got = s; return true; });
            L13SCall("MakeFonts");
            L13SCall("Build");
            Eq("", (string)L13SGet("bugIs"), "not made before the page is opened");
            L13SCall("Go", "bug");
            string shown = (string)L13SGet("bugIs");
            Has(shown, "Terra Nova Plus " + VERSION, "made");
            object list = L13SGet("bugText");
            System.Windows.Forms.Control page = ((System.Windows.Forms.Control)list).Parent.Parent, copy = null;
            foreach (System.Windows.Forms.Control c in page.Controls) if (c.Text == "Copy the text") copy = c;
            copy.GetType().GetMethod("OnClick", L13SAny).Invoke(copy, new object[] { EventArgs.Empty });
            Eq(shown, got, "the text shown is the text copied");
        }

        // ---------------------------------------------------------------- the report
        [Test] static void L13S_Scrub_NoPathNoName()
        {
            GameDir = @"D:\Jeux de Paul\Terra Nova";
            string t = L13.Scrub("Game: D:\\Jeux de Paul\\Terra Nova\\TNOVA\\TN.CFG kept\nGame folder: d:/jeux de paul/terra nova (STEAM)\n" +
                "Access to the path 'C:\\Users\\Jean Paul\\Desktop\\my things\\TNPlus.ini' is denied.\nD:\\\\Private\\\\Jean Dupont\n" +
                "from C:\\Users\\Jean Paul\\a.txt -> E:\\Secret Place\\b.conf\nfile:///C:/Users/JPaul/x\n\\\\NAS-DUPONT\\Family\\Terra\\SAVE01.RES\n" +
                "user JPaul on OFFICE-PC, jean.paul@example.com, 76561198000000000\n" + ExeDir + "awe32.raw\nhttps://github.com/skw-1337/terra-nova-plus speed 1800000\n", "JPaul", "OFFICE-PC");
            foreach (string bad in new[] { "Paul", "paul", "Dupont", "DUPONT", "Secret", "Private", "Family", "OFFICE", "example", "7656", "C:", "D:\\", "d:/", "my things", "TNPlusTests" }) HasNot(t, bad, "gone");
            foreach (string good in new[] { "<game>\\TNOVA\\TN.CFG kept", "Game folder: <game> (STEAM)", "'<folder>\\TNPlus.ini' is denied.", "<folder>\\a.txt -> <folder>\\b.conf", "<folder>\\SAVE01.RES",
                "user <user> on <pc>, <e-mail>, <id>", "awe32.raw", "https://github.com/skw-1337/terra-nova-plus speed 1800000" }) Has(t, good, "kept");
        }

        [Test] static void L13S_Report_WhatHelps()
        {
            GameDir = TestDir("Jeux de Paul");
            GameDirSet = "";
            PutFile(IniPath, "; words\r\nnoclip = 1\r\ngame_dir = " + GameDir + "\r\nfoo = " + ExeDir + "thing\r\n");
            StringBuilder log = new StringBuilder();
            for (int i = 1; i <= 100; i++) log.Append("line ").Append(i).Append(" in ").Append(GameDir).Append("\\TNOVA\r\n");
            PutFile(Path.Combine(ExeDir, "TNPlus_log.txt"), log.ToString());
            string t = L13.ReportText();
            foreach (string good in new[] { "Terra Nova Plus " + VERSION, "Windows: ", "Graphics: ", "Screens: ", "noclip = 1", "foo = ", "line 100 in <game>\\TNOVA", "(40 lines before)" }) Has(t, good, "in it");
            foreach (string bad in new[] { "game_dir", "; words", "Paul", ExeDir.TrimEnd('\\'), "line 40 ", ":\\" }) HasNot(t, bad, "not in it");
            No(File.Exists(Path.Combine(ExeDir, "TNPlus_awe32.sf2")), "nothing made");
        }
    }
}
