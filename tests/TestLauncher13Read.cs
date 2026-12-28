// The new launcher, what its second reading added: the settings file is never left half written, the process that plays
// gets the very folder the window shows, and the saves with odd files in their slots.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

static partial class TNPlus
{
    internal static partial class Tests
    {
        // ---------------------------------------------------------------- TNPlus.ini
        [Test] static void L13R_Ini_HeldByAnother_OldOneWhole()
        {
            OptNoclip = true;
            SaveSettings();
            string before = File.ReadAllText(IniPath);
            OptNoclip = false;
            using (new FileStream(IniPath, FileMode.Open, FileAccess.Read, FileShare.Read)) SaveSettings();
            Ok(IniSaveFailed, "said");
            Eq(before, File.ReadAllText(IniPath), "the file of before, whole");
            No(File.Exists(IniPath + ".new"), "nothing left beside it");
            SaveSettings();
            No(IniSaveFailed, "let go: written");
            Has(File.ReadAllText(IniPath), "noclip = 0\r\n", "the change is in it");
            No(File.Exists(IniPath + ".new"), "nothing left beside it");
        }

        [Test] static void L13R_Ini_ReadOnly_SaidAtOnce()
        {
            SaveSettings();
            string before = File.ReadAllText(IniPath);
            OptNoclip = !OptNoclip;
            File.SetAttributes(IniPath, FileAttributes.ReadOnly);
            try
            {
                DateTime t = DateTime.UtcNow;
                SaveSettings();
                Ok(IniSaveFailed, "said");
                Ok((DateTime.UtcNow - t).TotalMilliseconds < 700, "without waiting: it is written at every change");
                Eq(before, File.ReadAllText(IniPath), "as it was");
            }
            finally { File.SetAttributes(IniPath, FileAttributes.Normal); }
        }

        // a folder that takes no new file (here: a folder is in the way): in place, as before
        [Test] static void L13R_Ini_NoFileBeside_WrittenInPlace()
        {
            SaveSettings();
            Directory.CreateDirectory(IniPath + ".new");
            OptNoclip = true;
            SaveSettings();
            No(IniSaveFailed, "written");
            Has(File.ReadAllText(IniPath), "noclip = 1\r\n", "the change");
        }

        // ---------------------------------------------------------------- the process that plays
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string line, out int n);
        static string[] L13RArgs(string line)
        {
            int n;
            IntPtr p = CommandLineToArgvW("x.exe " + line, out n);
            string[] a = new string[n - 1];
            for (int i = 1; i < n; i++) a[i - 1] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, i * IntPtr.Size));
            return a;
        }

        [Test] static void L13R_Play_AnyFolderArrivesWhole()
        {
            foreach (string dir in new[] { "D:\\", "C:\\Jeux \u00e9t\u00e9\\Terra Nova (CD copy)", "C:\\a\\", "\\\\nas\\my games\\TN", "C:\\100% \u65e5\u672c & co" })
            {
                GameDir = dir;
                string[] a = L13RArgs("--play" + L13.GameArg() + " --pid 12");
                Eq(5, a.Length, dir + ": nothing runs into the next one");
                GameDir = "";
                L13.TakeGame(a);
                Eq(dir.Length > 3 ? dir.TrimEnd('\\') : dir, GameDir, "the folder");
            }
            GameDir = "";
            Eq("", L13.GameArg(), "no game: nothing");
            GameDir = "C:\\ini";
            L13.TakeGame(new[] { "--play" });
            Eq("C:\\ini", GameDir, "not handed on: the one of the file");
            L13.TakeGame(new[] { "--play", "--game" });
            Eq("C:\\ini", GameDir, "cut short: the same");
        }

        // the folder in TNPlus.ini is gone and another copy was found: the window says Ready, so that copy must be the one played
        [Test] static void L13R_Play_TheCopyFoundInstead()
        {
            string gone = Path.Combine(ExeDir, "gone");
            LaunchKit.Game();
            string found = GameDir;
            GameDirSet = gone;
            SaveSettings();
            string[] a = L13RArgs("--play" + L13.GameArg());
            GameDir = GameDirSet = "";
            LoadSettings();                          // (the second process begins)
            Eq(gone, GameDir, "the file keeps the player's own folder");
            L13.TakeGame(a);
            Eq(found, GameDir, "the game played is the one shown");
            Ok(IsInstall(GameDir), "and it can start");
        }

        // ---------------------------------------------------------------- odd files in the slots
        // one of each kind; which slots can be read as a save
        static void L13ROdd()
        {
            byte[] good = SavesSave("GOOD", 12), cut = new byte[good.Length - 40], far = (byte[])good.Clone(), many = (byte[])good.Clone();
            Array.Copy(good, cut, cut.Length);
            BitConverter.GetBytes(0x7FFFFFF0).CopyTo(far, 0x7C);
            int dir = BitConverter.ToInt32(many, 0x7C);
            many[dir] = many[dir + 1] = 0xFF;
            PutFile(L13Slot(1), good);
            PutFile(L13Slot(2), cut);                // (the game was cut while it saved)
            PutFile(L13Slot(3), far);
            PutFile(L13Slot(4), many);
            PutFile(L13Slot(5), Encoding.ASCII.GetBytes(SavesMagic));
            Directory.CreateDirectory(L13Slot(6));
            PutFile(L13Slot(7), SavesSave(SavesName("SHORT"), new byte[4]));
            foreach (int i in new[] { 2, 3, 4, 5, 7 }) File.SetLastWriteTimeUtc(L13Slot(i), DateTime.UtcNow.AddDays(-1));   // (not being saved right now)
        }

        [Test] static void L13R_Odd_ListedCopiedNeverTaken()
        {
            L13ROdd();
            Dictionary<string, string> before = L13All();
            string why;
            List<L13.Save> l = L13.ReadSaves(SavesTnova(), out why);
            Eq(null, why, "nothing in the way");
            Eq(6, l.Count, "six files");
            Eq(true, l.Find(s => s.Slot == 1).Whole, "the good one");
            foreach (int i in new[] { 2, 3, 4, 5 }) Eq(false, l.Find(s => s.Slot == i).Whole, "slot " + i + " can't be read");
            Eq(0, l.Find(s => s.Slot == 7).Mission, "no mission in the short one");
            Eq(null, L13.KeepSaves(SavesTnova()), "before a game");
            Eq(6, L13Copies().Length, "each has its copy, also the ones that can't be read");
            string name;
            Eq(null, L13.StartAt(L13Game(), 9, out name), "START AT");
            Eq("TNPLUS Mission 10", L13Name(L13Slot(8)), "in slot 8: a folder and broken files are never a place");
            File.Delete(L13Slot(8));
            L13SSame(before, "every file as it was");
        }

        [Test] static void L13R_Odd_FreedAndPutBack()
        {
            L13ROdd();
            byte[] cut = File.ReadAllBytes(L13Slot(2));
            Eq(null, L13.FreeSlot(SavesTnova(), 2), "a broken one leaves its slot");
            No(File.Exists(L13Slot(2)), "empty");
            EqBytes(cut, File.ReadAllBytes(L13Copies()[0]), "its bytes are in the copies");
            Dictionary<string, string> before = L13All();
            int n;
            string kept, why = L13.PutBack(SavesTnova(), new List<L13.Save> { new L13.Save { Slot = 6, At = SaveCopyOf(1) } }, out n, out kept);
            Ok(why != null, "a folder is in slot 6: said");
            Ok(Directory.Exists(L13Slot(6)), "and it stays");
            L13SSame(before, "nothing half done");
        }
        static string SaveCopyOf(int slot)
        {
            string f = Path.Combine(TestDir("aside"), "SAVE06.RES");
            File.Copy(L13Slot(slot), f, true);
            return f;
        }

        // read-only saves (copied from a disc): the slot can't be emptied, the save stays
        [Test] static void L13R_ReadOnlySave_StaysAndIsCopied()
        {
            byte[] b = SavesSave("DISC", 6);
            PutFile(L13Slot(1), b);
            File.SetAttributes(L13Slot(1), FileAttributes.ReadOnly);
            try
            {
                Eq(null, L13.KeepSaves(SavesTnova()), "copied before a game");
                Ok(L13.FreeSlot(SavesTnova(), 1) != null, "not emptied, and said");
                EqBytes(b, File.ReadAllBytes(L13Slot(1)), "still there");
            }
            finally { File.SetAttributes(L13Slot(1), FileAttributes.Normal); }
        }

        // START AT when its list of made saves can't be written: nothing changes, and its own older save is not lost either
        [Test] static void L13R_StartAt_ListHeld_NothingWritten()
        {
            PutFile(L13Slot(1), SavesSave("MINE", 5));
            string name;
            Eq(null, L13.StartAt(L13Game(), 3, out name), "the first one");
            Dictionary<string, string> before = L13All();
            using (new FileStream(L13.MadeFile, FileMode.Open, FileAccess.Read, FileShare.Read)) Has(L13.StartAt(L13Game(), 7, out name), "Your saves are as they were.", "said");
            L13SSame(before, "the slots");
        }
    }
}
