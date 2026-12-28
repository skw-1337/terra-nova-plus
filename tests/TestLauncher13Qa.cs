// What the QA of 28/12/2026 found in the new launcher, one test each: a folder where Windows refuses new files, a game that
// closes at once, TNPlus.ini changed by somebody else, or held, or with a folder that can't be one, DOSBox's own shortcuts,
// the mouse's other buttons and quick clicks (on a desktop of its own, that nobody sees), a save file with nothing in it...
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

static partial class TNPlus
{
    static partial class L13
    {
        // two looks of the window's clock, as when 0.8 s go by
        internal static void TestTicks() { GameTick(); GameTick(); }
        internal static string TestStatus() { Color c; string s = StatusText(out c); return (c == CRed ? "red|" : c == CGreen ? "green|" : "yellow|") + s; }
        internal static void TestPlay() { PlayClick(); }
        internal static void TestEnded(int code, bool ran)
        {
            ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c exit " + code) { UseShellExecute = false, CreateNoWindow = true };
            form = new Form();                       // (never shown)
            try
            {
                child = Process.Start(i);
                child.WaitForExit();
                state = ran ? State.Running : State.Starting;
                GameTick();
            }
            finally { form.Dispose(); form = null; }
        }
        internal static void TestPick(string page, int list, int line)
        {
            int n = 0;
            foreach (Drawn d in All(Find(page).At)) { Drop l = d as Drop; if (l != null && n++ == list) { l.Selected = line; return; } }
            throw new Exception("no such list");
        }
        internal static string TestTips(string page) { string s = ""; foreach (Drawn d in All(Find(page).At)) s += d.Text + "\n" + d.Tip + "\n"; return s; }
        internal static string TestSaveLine(int slot, bool free)
        {
            Go("saves");
            SavesFill(null, CText, false);
            savesList.Selected = slot - 1;
            string s = savesList.Items[slot - 1].Cells[1] + "|" + freeBtn.Enabled + "|" + savesSaid.Text;
            if (!free) return s;
            string asked = null;
            asks = delegate(string a, string b, string c, string d) { asked = b; return true; };
            dosRuns = delegate { return false; };
            FreeNow();
            return asked + "|" + savesSaid.Text;
        }

        // the pages in a window that is on no screen: a control by its kind and words
        internal static Form TestShow()
        {
            Form f = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, ClientSize = root.Size };
            f.Controls.Add(root);
            f.Show();
            Application.DoEvents();
            return f;
        }
        internal static Control TestFind(string page, string text) { foreach (Drawn d in All(Find(page).At)) if (d.Text == text) return d; throw new Exception("no " + text); }
        internal static bool TestOn(Control c) { return ((Switch)c).Checked; }
    }

    internal static partial class Tests
    {
        static string L13QGame()
        {
            string dir = TestDir("game");
            PutFile(Path.Combine(dir, "_DOSBOX", "dosbox-staging.exe"), "");
            PutFile(Path.Combine(dir, "_DOSBOX", "dosbox_terranova_windows.conf"), "");
            TestDir("game", "TNOVA");
            return dir;
        }

        // ---------------------------------------------------------------- PLAY that fails says why
        [Test] static void L13Q_FolderRefused_SaidAtOnce()
        {
            GameDir = L13QGame();
            FileSystemAccessRule no = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.WriteData | FileSystemRights.AppendData, AccessControlType.Deny);
            DirectorySecurity s = Directory.GetAccessControl(ExeDir);
            s.AddAccessRule(no);
            Directory.SetAccessControl(ExeDir, s);
            try
            {
                L13.TestPages("EN");
                L13.TestPlay();
                Has(L13.TestStatus(), "red|Windows does not let TN+ write in its own folder", "what is wrong");
                Has(L13.TestStatus(), "Move TN+ to another folder", "and what to do");
            }
            finally { s.RemoveAccessRule(no); Directory.SetAccessControl(ExeDir, s); }
            No(File.Exists(Path.Combine(ExeDir, "TNPlus_launch.conf")), "nothing left behind");
        }

        [Test] static void L13Q_ClosedAtOnce_Said()
        {
            foreach (bool ran in new[] { false, true })
            {
                L13.TestPages("EN");
                GameDir = L13QGame();
                L13.TestEnded(4, ran);
                Has(L13.TestStatus(), "red|The game closed as soon as it started", "ran " + ran);
            }
            L13.TestEnded(0, true);
            HasNot(L13.TestStatus(), "closed", "a game that was played: nothing to say");
            HasNot(L13.TestStatus(), "red|", "nor anything wrong");
        }

        [Test] static void L13Q_GameMovedAway_SaidWithoutGameDir()
        {
            string dir = L13QGame();
            GameDir = dir;
            L13.TestPages("EN");
            File.Delete(Path.Combine(dir, "_DOSBOX", "dosbox-staging.exe"));
            L13.TestPlay();
            Has(L13.TestStatus(), "red|dosbox-staging.exe is missing", "a file taken away");
            Directory.Delete(dir, true);
            L13.TestPlay();
            Has(L13.TestStatus(), "red|This folder is not there any more", "the folder moved");
        }

        // ---------------------------------------------------------------- TNPlus.ini and the others
        [Test] static void L13Q_IniChangedElsewhere_ReadAgain()
        {
            GameDir = L13QGame();
            SaveSettings();
            L13.TestPages("EN");
            L13.SetPreset(3);                        // (the window has written it)
            string t = File.ReadAllText(IniPath);
            GameKey fwd = FindGameKey("fwd");
            Has(t, "field_of_view = GAME", "before");
            t = t.Replace("field_of_view = GAME", "field_of_view = 110").Replace("skip_intro = 0", "skip_intro = 1").Replace("sensitivity_x = 12", "sensitivity_x = 20").Replace("sound = 1", "sound = 1\r\nkey_game_fwd = 25");
            File.WriteAllText(IniPath, t);
            L13.TestTicks();
            Eq(3, OptFov, "field of view");
            Eq(0x25, fwd.Sc, "a key");
            L13.TestPick("sound", 0, 1);             // a change here
            string now = File.ReadAllText(IniPath);
            foreach (string l in new[] { "field_of_view = 110", "skip_intro = 1", "sensitivity_x = 20", "key_game_fwd = 25", "music = FM" }) Has(now, l + "\r\n", l);
            // the key given back over there: here too
            File.WriteAllText(IniPath, now.Replace("key_game_fwd = 25\r\n", "").Replace("skip_intro = 1", "skip_intro = 0 "));
            L13.TestTicks();
            Eq(0x11, fwd.Sc, "the key as it came");
            Eq(L13QGame(), GameDir, "the game's folder is the same");
        }

        [Test] static void L13Q_IniUnread_NotWrittenOver()
        {
            string his = "field_of_view = 110\r\nskip_intro = 1\r\n";
            PutFile(IniPath, his);
            FieldInfo tries = typeof(TNPlus).GetField("IniTries", BindingFlags.Static | BindingFlags.NonPublic);
            if (tries != null) tries.SetValue(null, 2);   // (a second of waiting less)
            using (new FileStream(IniPath, FileMode.Open, FileAccess.Read, FileShare.Delete))   // (Delete: the replacement of the file would go through)
            {
                LoadSettings();                      // (it threw: TN+ never opened)
                SaveSettings();
                Ok(IniSaveFailed, "the save is refused");
            }
            Eq(his, File.ReadAllText(IniPath), "his file is as it was");
            GameDir = L13QGame();
            L13.TestPages("EN");
            Has(L13.TestStatus(), "red|Another program holds TNPlus.ini", "said");
            L13.TestTicks();
            Eq(3, OptFov, "read as soon as it can be");
            HasNot(L13.TestStatus(), "holds", "and no more said");
        }

        [Test] static void L13Q_FolderWithABadCharacter_NotACrash()
        {
            foreach (string bad in new[] { "\"C:\\Games\\TN\" (mine)", "C:\\Games<", "C:\\a|b", "C:\\Games\0\0" })
            {
                PutFile(IniPath, "game_dir = " + bad + "\r\n");
                GameDir = ""; GameDirSet = "";
                LoadSettings();
                string read = GameDir;
                ResolveGameDir();
                Eq(read, GameDirSet, "kept, as a folder that can't be used");
                Ok(GameDirWhy != null && GameDirWhy.Length >= 2, "and why");
                GameDir = "";
                L13.TestPages("EN");
                Has(L13.TestStatus(), "red|The game_dir line of TNPlus.ini holds a character", bad);
                SaveSettings();
                Has(File.ReadAllText(IniPath), "game_dir = " + read, "his line stays");
            }
        }

        // ---------------------------------------------------------------- the keys
        [Test] static void L13Q_DosBoxShortcuts_Refused()
        {
            L13.TestPages("EN");
            L13.KeyCmd fwd = L13.CmdOf(FindGameKey("fwd"));
            foreach (int[] k in new[] { new[] { 0x43, 2 }, new[] { 0x3B, 2 }, new[] { 0x3E, 2 }, new[] { 0x3F, 2 }, new[] { 0x40, 2 }, new[] { 0x41, 2 }, new[] { 0x42, 2 }, new[] { 0x44, 2 },
                new[] { 0x57, 2 }, new[] { 0x58, 2 }, new[] { 0x3E, 3 }, new[] { 0x1C, 3 }, new[] { 0x3F, 3 }, new[] { 0x58, 3 } })
            {
                L13.KeyAsk(fwd, 1);
                L13.TakeKey(fwd, k[0], k[1]);
                Eq(0x11, fwd.Sc, L13.KeyLabel(k[0], k[1]) + " refused");
                Ok(L13.KeysWaiting, "another one is waited for");
            }
            L13.TakeKey(fwd, 0x43, 2);
            Has(L13.KeysSaid, "Ctrl + F9 closes the game at once", "why");
            L13.TakeKey(fwd, 0x3C, 2);               // (F2: DOSBox has nothing there)
            Eq(0x3C, fwd.Sc, "Ctrl + F2 is taken");
        }

        // every page at 175 % too, with the letters of Windows 7 (What's new: its button was partly outside)
        [Test] static void L13Q_Pages_NoTextCut_175() { L13Pages(1.75f); }

        [Test] static void L13Q_Tips_KeysNamedAsInTheList()
        {
            ScanNoclip = 0x3A; ScanStereo = 0x4C;
            L13.TestPages("EN");
            Has(L13.TestTips("settings"), "The Caps Lock key starts", "noclip");
            Has(L13.TestTips("sound"), "The Pad 5 key swaps", "stereo");
            Has(L13.TestTips("help"), "Caps Lock noclip", "help");
        }

        // START AT is a cheat: hidden on a new install, shown by its switch in Settings, and nothing stays picked once it is off
        [Test] static void L13Q_StartAt_HiddenUntilTurnedOn()
        {
            Ok(!OptStartAt, "off by default");
            L13.TestPages("EN"); L13.TestSync();
            Ok(!L13.TestStartShown, "hidden");
            L13.TestPut("settings", "START AT", 1);
            Ok(OptStartAt && L13.TestStartShown, "on: shown");
            Has(File.ReadAllText(IniPath), "\r\nstart_at = 1\r\n", "kept");
            L13.TestStartAt(12);
            Eq(12, L13.TestStartNow, "a mission is picked");
            L13.TestPut("settings", "START AT", 0);
            Ok(!L13.TestStartShown, "off: hidden again");
            Eq(0, L13.TestStartNow, "PLAY starts from the game's menus");
            L13.TestPut("settings", "START AT", 1); L13.TestStartAt(12);
            OptStartAt = false; L13.TestSync();      // (TNPlus.ini changed by another window)
            Eq(0, L13.TestStartNow, "off from outside: the same");
            L13.TestStartAt(38);
            Ok(L13.TestStartShown && LaunchTarget == 1, "a demo picked before is still shown");
        }

        // ---------------------------------------------------------------- the mouse
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern IntPtr L13QSend(IntPtr h, int msg, IntPtr wp, IntPtr lp);
        static void L13QUnseen(Action what)
        {
            Exception error = null;
            Thread t = new Thread(delegate() {
                try
                {
                    IntPtr d = CreateDesktopW("tnplus_tests", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
                    Ok(d != IntPtr.Zero && SetThreadDesktop(d), "a desktop of its own");
                    what();
                }
                catch (Exception e) { error = e; }
            });
            t.SetApartmentState(ApartmentState.MTA);   // (as in TestLauncher13Old.cs)
            t.Start();
            t.Join();
            if (error != null) Fail(error.Message);
        }
        static void L13QClick(Control c, int down, bool twice)
        {
            IntPtr at = (IntPtr)((c.Height / 2) << 16 | c.Width / 2);
            L13QSend(c.Handle, down, IntPtr.Zero, at); L13QSend(c.Handle, down + 1, IntPtr.Zero, at);
            if (!twice) return;
            L13QSend(c.Handle, down + 2, IntPtr.Zero, at); L13QSend(c.Handle, down + 1, IntPtr.Zero, at);   // (how Windows says the second one)
        }

        [Test] static void L13Q_Mouse_LeftOnly_EachClickOfASwitch()
        {
            L13QUnseen(delegate {
                L13.TestPages("EN");
                using (L13.TestShow())
                {
                    Control s = L13.TestFind("controls", "Invert mouse"), reset = L13.TestFind("controls", "Reset all"), undo = L13.TestFind("controls", "Undo");
                    L13QClick(s, 0x201, false);
                    Eq(true, InvertY, "a left click");
                    L13QClick(s, 0x204, false);
                    Eq(true, InvertY, "a right one: nothing");
                    L13QClick(s, 0x207, false);
                    Eq(true, InvertY, "a middle one: nothing");
                    L13QClick(s, 0x201, true);
                    Eq(true, InvertY, "two quick ones: there and back");
                    int n = L13.TestUndos;
                    L13QClick(reset, 0x204, false);
                    Eq(n, L13.TestUndos, "Reset all, right click: nothing");
                    L13.KeysLayout(1); L13.KeysLayout(4); L13.KeysLayout(5);
                    Eq(n + 3, L13.TestUndos, "three changes");
                    L13QClick(undo, 0x201, true);
                    Eq(n + 1, L13.TestUndos, "Undo clicked twice: two undone");
                }
            });
        }

        // ---------------------------------------------------------------- sound, presets
        [Test] static void L13Q_Music_TheGamesOwnComesBackOnce()
        {
            GameDir = L13QGame();
            string cfg = PutFile(Path.Combine(GameDir, "TNOVA", "TN.CFG"), "snd_num 3\r\nmidi_num 3\r\nmidi_io 904\r\nlast 1\r\n");
            string first = File.ReadAllText(cfg);
            LaunchTarget = 0; OptMusic = 0;
            ApplyMusic("TNOVA");
            Has(File.ReadAllText(cfg), "midi_num 12", "Roland written");
            L13.TestPages("EN");
            L13.TestPick("sound", 0, 2);
            Eq(first, File.ReadAllText(cfg), "as before TN+");
            // his own choice, made in the game since then
            string his = first.Replace("midi_num 3", "midi_num 7").Replace("904", "888");
            File.WriteAllText(cfg, his);
            L13.TestPick("sound", 0, 1); L13.TestPick("sound", 0, 2);
            Eq(his, File.ReadAllText(cfg), "left alone");
        }

        [Test] static void L13Q_Custom_BringsTheSmokeBack()
        {
            L13.TestPages("EN");
            L13.SetPreset(2);
            Eq(true, OptThickSmoke, "Best");
            OptThickSmoke = false;                   // (its switch)
            L13.SetPreset(3);
            L13.SetPreset(4);
            Eq(2, L13.PresetNow(), "Best again");
            Eq(false, OptThickSmoke, "without the smoke, as he had it");
        }

        [Test] static void L13Q_Rom_WrongSizeSaid()
        {
            PutFile(Path.Combine(ExeDir, "awe32.raw"), new byte[524288]);
            L13.TestPages("EN");
            Has(L13.TestTips("sound"), "awe32.raw is not the right size", "the Sound page");
            HasNot(L13.TestTips("sound"), "not found", "it was found");
        }

        // ---------------------------------------------------------------- saves
        [Test] static void L13Q_SaveOf0Bytes_CanBeTakenAway()
        {
            GameDir = L13QGame();
            for (int i = 1; i <= 8; i++) PutFile(L13Slot(i), SavesSave("S" + i, 4 + i));
            PutFile(L13Slot(9), new byte[0]);
            File.SetLastWriteTimeUtc(L13Slot(9), new DateTime(2025, 1, 1));
            Dictionary<string, string> before = L13All();
            string name;
            Ok(L13.StartAt(L13Game(), 3, out name) != null, "START AT: 9 slots used");
            L13.TestPages("EN");
            Has(L13.TestSaveLine(9, false), "(a file with nothing in it)|True|This file holds nothing", "its line");
            Has(L13.TestSaveLine(9, true), "holds nothing (0 bytes). Take it away?|Slot 9 is empty.", "taken away");
            before.Remove("SAVE09.RES");
            L13SSame(before, "the 8 others");
            Eq(0, L13Copies().Length, "no copy of nothing");
            Eq(null, L13.StartAt(L13Game(), 3, out name), "START AT works again");
        }

        [Test] static void L13Q_KeepSaves_FourAtOnce()
        {
            for (int i = 1; i <= 9; i++) PutFile(L13Slot(i), SavesSave("S" + i, 4 + i));
            string dir = SavesTnova(), said = null;
            for (int round = 0; round < 6 && said == null; round++)
            {
                if (Directory.Exists(L13.BackupDir)) Directory.Delete(L13.BackupDir, true);
                List<Thread> l = new List<Thread>();
                for (int k = 0; k < 4; k++) { Thread t = new Thread(delegate() { string w = L13.KeepSaves(dir); if (w != null) said = w; }); l.Add(t); }
                foreach (Thread t in l) t.Start();
                foreach (Thread t in l) t.Join();
                Eq(0, Directory.GetFiles(L13.BackupDir, "*.tmp").Length, "nothing left half made");
                for (int i = 1; i <= 9; i++)
                    foreach (string f in Directory.GetFiles(L13.BackupDir, "SAVE0" + i + " *.RES")) EqBytes(File.ReadAllBytes(L13Slot(i)), File.ReadAllBytes(f), f);
            }
            Eq(null, said, "nobody is told that the saves could not be copied");
        }

        [Test] static void L13Q_KeepSaves_ShortReason()
        {
            PutFile(L13Slot(1), SavesSave("ONE", 5));
            using (new FileStream(L13Slot(1), FileMode.Open, FileAccess.Read, FileShare.None)) Eq("another program holds it", L13.KeepSaves(SavesTnova()), "no path of Windows' own");
        }
    }
}
