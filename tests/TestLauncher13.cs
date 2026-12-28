// The new launcher window (Launcher13*.cs) without a window: START AT never writes over a save of the player's, the
// copies made before a game, the presets, the resolutions, the ini's unknown lines and language, the pages' own check.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

static partial class TNPlus
{
    internal static partial class Tests
    {
        // ---------------------------------------------------------------- helpers (prefix L13)
        static string L13Slot(int n) { return Path.Combine(SavesTnova(), "SAVE0" + n + ".RES"); }
        static string L13Game() { return Path.GetDirectoryName(SavesTnova()); }

        // every save of the folder, by name
        static Dictionary<string, string> L13All()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            foreach (string f in Directory.GetFiles(SavesTnova())) d[Path.GetFileName(f)] = Convert.ToBase64String(File.ReadAllBytes(f));
            return d;
        }

        static int L13Int(string file, int block, int at) { return BitConverter.ToInt32(ResBlock(file, block), at); }
        static string L13Name(string file) { return Encoding.ASCII.GetString(ResBlock(file, 1775)).TrimEnd('\0'); }
        static string[] L13Copies() { return Directory.Exists(L13.BackupDir) ? Directory.GetFiles(L13.BackupDir, "*.RES") : new string[0]; }

        // ---------------------------------------------------------------- START AT
        [Test] static void L13_StartAt_FreeSlotFromTheMostAdvancedSave()
        {
            PutFile(L13Slot(1), SavesSave("EARLY", 5));
            PutFile(L13Slot(3), SavesSave("LATE", 20));
            Dictionary<string, string> before = L13All();
            string name;
            Eq(null, L13.StartAt(L13Game(), 11, out name), "done");
            Eq("TNPLUS Mission 12", name, "its name");
            Dictionary<string, string> after = L13All();
            Eq(3, after.Count, "one file more, nothing left beside it");
            foreach (string f in before.Keys) Eq(before[f], after[f], f + " untouched");
            Eq("TNPLUS Mission 12", L13Name(L13Slot(2)), "in the first free slot");
            Eq(SavesHeadMagic, L13Int(L13Slot(2), 1776, 0), "header");
            Eq(32, L13Int(L13Slot(2), 1776, 4), "mission 12 is MISS32");
            Eq(14, L13Int(L13Slot(2), 1776, 8), "place in the campaign");
            Eq(0x55AA55AA, L13Int(L13Slot(2), 1776, 12), "the rest of the header as in the save it comes from");
            EqBytes(ResBlock(L13Slot(3), 1000), ResBlock(L13Slot(2), 1000), "the other blocks too");
            EqBytes(ResBlock(L13Slot(3), 2000), ResBlock(L13Slot(2), 2000), "also after the changed ones");
        }

        [Test] static void L13_StartAt_ItsOwnSlotAgainUntilThePlayerSavesThere()
        {
            PutFile(L13Slot(1), SavesSave("MINE", 5));
            string name;
            Eq(null, L13.StartAt(L13Game(), 3, out name), "first");
            Eq(null, L13.StartAt(L13Game(), 30, out name), "second");
            Eq(2, L13All().Count, "the same slot");
            Eq("TNPLUS Mission 31", L13Name(L13Slot(2)), "written again");
            // the player equips his squad and saves over it: same name, same place, other bytes
            byte[] his = SavesSave(SavesName("TNPLUS Mission 31"), SavesHead(SavesHeadMagic, 33, 16));
            PutFile(L13Slot(2), his);
            Eq(null, L13.StartAt(L13Game(), 4, out name), "third");
            EqBytes(his, File.ReadAllBytes(L13Slot(2)), "his save is still there");
            Eq("TNPLUS Mission 05", L13Name(L13Slot(3)), "another slot was taken");
        }

        [Test] static void L13_StartAt_AllSlotsUsedOrNoSave_NothingWritten()
        {
            string name;
            SavesTnova();
            Ok(L13.StartAt(L13Game(), 3, out name) != null, "no save at all: said");
            Eq(0, L13All().Count, "nothing written");
            PutFile(L13Slot(4), SavesSave("UPLINK Mission 12", 14));   // (made by Uplink, not a save of his)
            Ok(L13.StartAt(L13Game(), 3, out name) != null, "only one of Uplink's: said");
            for (int i = 1; i <= 9; i++) PutFile(L13Slot(i), SavesSave("S" + i, 4 + i));
            Dictionary<string, string> before = L13All();
            Ok(L13.StartAt(L13Game(), 3, out name) != null, "9 used: said");
            Dictionary<string, string> after = L13All();
            Eq(9, after.Count, "no file more");
            foreach (string f in before.Keys) Eq(before[f], after[f], f);
        }

        [Test] static void L13_StartAt_SaveThatCantBeReadIsNeverAFreeSlot()
        {
            byte[] odd = Encoding.ASCII.GetBytes("not a save");
            PutFile(L13Slot(1), odd);
            PutFile(L13Slot(2), new byte[0]);
            PutFile(L13Slot(3), SavesSave("MINE", 5));
            string name;
            Eq(null, L13.StartAt(L13Game(), 0, out name), "done");
            EqBytes(odd, File.ReadAllBytes(L13Slot(1)), "slot 1");
            Eq(0L, new FileInfo(L13Slot(2)).Length, "slot 2");
            Eq("TNPLUS Mission 01", L13Name(L13Slot(4)), "slot 4 taken");
            Eq(37, L13Int(L13Slot(4), 1776, 4), "the first mission is MISS37");
        }

        [Test] static void L13_Campaign_37DifferentMissions()
        {
            Eq(37, L13.CAMPAIGN.Length, "missions");
            Eq(37, new HashSet<int>(L13.CAMPAIGN).Count, "all different");
            Eq("Operation Nid d'Aigle", L13.Titled("OPERATION NID D'AIGLE"), "names");
        }

        // ---------------------------------------------------------------- the copies made before a game
        [Test] static void L13_KeepSaves_OneCopyOfEachNoneTwice()
        {
            PutFile(L13Slot(1), SavesSave("ONE", 5));
            PutFile(L13Slot(7), SavesSave("SEVEN", 9));
            Eq(null, L13.KeepSaves(SavesTnova()), "all copied");
            Eq(2, L13Copies().Length, "two copies");
            Eq(null, L13.KeepSaves(SavesTnova()), "again");
            Eq(2, L13Copies().Length, "still two");
            byte[] changed = SavesSave("ONE", 6);
            PutFile(L13Slot(1), changed);
            Eq(null, L13.KeepSaves(SavesTnova()), "one changed");
            Eq(3, L13Copies().Length, "its new state is a copy more, the old one stays");
            EqBytes(changed, File.ReadAllBytes(L13Slot(1)), "the save itself is only read");
            string name;
            Eq(null, L13.StartAt(L13Game(), 2, out name), "START AT");
            Eq(null, L13.KeepSaves(SavesTnova()), "with START AT's save");
            Eq(3, L13Copies().Length, "that one is not the player's: no copy");
        }

        [Test] static void L13_KeepSaves_SaysWhatWentWrong()
        {
            PutFile(L13Slot(1), SavesSave("ONE", 5));
            PutFile(L13Slot(2), SavesSave("TWO", 5));
            using (new FileStream(L13Slot(1), FileMode.Open, FileAccess.Read, FileShare.None)) Ok(!string.IsNullOrEmpty(L13.KeepSaves(SavesTnova())), "said");
            Eq(1, L13Copies().Length, "the other one is copied all the same");
        }

        // ---------------------------------------------------------------- presets and resolutions
        [Test] static void L13_Presets_EachIsRecognized()
        {
            Eq(2, L13.PresetNow(), "new settings: Best");
            for (int p = 0; p < L13.PRESETS.Length; p++) { L13.SetPreset(p); Eq(p, L13.PresetNow(), "preset " + p); }
            OptFov = 2;
            Eq(-1, L13.PresetNow(), "another field of view: his own mix");
            L13.SetPreset(0);
            Eq(0, OptFov, "a preset puts it back");
            L13.SetPreset(4);
            Eq(2, OptFov, "Custom brings his mix back");
        }

        // the three presets that the console menu has too give what they give there
        [Test] static void L13_Presets_SameAsTheConsoleMenus()
        {
            for (int p = 0; p < 3; p++)
            {
                L13.SetPreset(p);
                Eq(p, CurrentPreset(), "preset " + p);
            }
        }

        [Test] static void L13_Sizes_AllReachableAndKeptInTheIni()
        {
            for (int i = 0; i < 8; i++)
            {
                L13.SetSize(i);
                Eq(i, L13.SizeNow(), "size " + i);
                SaveSettings();
                Display = 0; SetWideMode(0);
                LoadSettings();
                Eq(i, L13.SizeNow(), "size " + i + " read again");
            }
        }

        // ---------------------------------------------------------------- TNPlus.ini
        [Test] static void L13_Ini_UnknownLinesKept()
        {
            PutFile(IniPath, "noclip = 1\r\nfoo = bar\r\nkey_game_nothing = 20\r\nmouse_nothing = MID\r\n; a comment\r\nsound = 0\r\n");
            LoadSettings();
            SaveSettings();
            string t = File.ReadAllText(IniPath);
            foreach (string l in new[] { "foo = bar", "key_game_nothing = 20", "mouse_nothing = MID", "noclip = 1", "sound = 0" }) Has(t, l + "\r\n", l);
            LoadSettings(); SaveSettings();
            Eq(t, File.ReadAllText(IniPath), "the same file the second time (kept once)");
        }

        [Test] static void L13_Ini_NothingNewInAnOrdinaryOne()
        {
            SaveSettings();
            string t = File.ReadAllText(IniPath);
            No(t.Contains("language"), "no line for the language");
            No(t.Contains("does not know"), "no unknown lines");
            Ok(t.EndsWith("game_dir = \r\n"), "ends as it always did");
        }

        // ---------------------------------------------------------------- the rest
        [Test] static void L13_Rom_OnlyTheRightSize()
        {
            string f = PutFile(Path.Combine(TestDir("other"), "rom.bin"), new byte[1000]), to = Path.Combine(ExeDir, "awe32.raw");
            Ok(L13.TakeRom(f) != null, "refused");
            No(File.Exists(to), "nothing copied");
            PutFile(f, new byte[1048576]);
            Eq(null, L13.TakeRom(f), "taken");
            Eq(1048576L, new FileInfo(to).Length, "copied");
            Ok(File.Exists(f), "his own file stays");
            Eq(null, L13.TakeRom(to), "the one already there: nothing to do");
            Ok(File.Exists(to), "and it stays");
        }

        // every page, in both languages, at 100, 125 and 150 %: no text cut, no control over another, no setting written
        [Test] static void L13_Pages_NoTextCut_100() { L13Pages(1f); }
        [Test] static void L13_Pages_NoTextCut_125() { L13Pages(1.25f); }
        [Test] static void L13_Pages_NoTextCut_150() { L13Pages(1.5f); }
        static void L13Pages(float scale)
        {
            string dir = TestDir("pages");
            StringWriter said = new StringWriter();
            TextWriter was = Console.Out;
            Console.SetOut(said);
            int code;
            try { code = L13.SelfTest(dir, scale); } finally { Console.SetOut(was); }
            Eq(0, code, said.ToString());
            Ok(Directory.GetFiles(dir, "*.png").Length >= 15, "the pictures");
            No(File.Exists(IniPath), "TNPlus.ini not written");
        }
    }
}
