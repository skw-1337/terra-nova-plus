// Terra Nova Plus - the copies of the player's saves (1.2.13): made, listed, put back. No window here: the Saves page
// (Launcher13Tools.cs) asks and shows, tests/TestLauncher13Saves.cs checks.
//
// THE RULES. No copy is ever deleted or written over. A save of the game is replaced only by a copy put back, and leaves
// its slot only when the player frees it: in both cases its own copy is on the disk, and was read again, before. A file
// is written beside its place, then takes it in one move: a power cut or a full disk never leaves half of one.
//
// In "save backups", beside TNPlus.exe:
//   2026-12-27 03-10-22\            all the saves at that moment (SAVE01 to 09.RES), and about.txt: which game, and why
//   SAVE03 2026-12-27 03-10-22.RES  one save alone: before a game (KeepSaves, Launcher13StartAt.cs), or a slot freed
//   versions.txt                    the versions that have made their first copy, for each game
//   start_at.txt                    START AT's own
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

static partial class TNPlus
{
    static partial class L13
    {
        const string COPY_TIME = "yyyy-MM-dd HH-mm-ss", ABOUT = "about.txt";
        const string BY_HAND = "hand", BEFORE = "put back", AT_VERSION = "version ";   // (why a whole copy was made: in its about.txt)

        // ---------------------------------------------------------------- where the game keeps its saves
        // TNOVA in the folder of Steam's and GOG's editions and of a copy made from the CD; the folder itself for a game
        // installed from the CD; GOG's 1.08 build writes them in cloud_saves\TN, laid over its TN. Null: none of these
        internal static string SavesDirOf(string game)
        {
            if (string.IsNullOrEmpty(game)) return null;
            try
            {
                foreach (string d in new[] { Path.Combine(game, "TNOVA"), Path.Combine(game, "cloud_saves", "TN"), Path.Combine(game, "TN") })
                    if (Directory.Exists(d)) return Path.GetFullPath(d);
                if (File.Exists(Path.Combine(game, "TN.CFG")) || File.Exists(Path.Combine(game, "__FF.EXE"))) return Path.GetFullPath(game);
            }
            catch { }
            return null;
        }

        // of the game in use; else of the one that can't be started from here (its saves can be copied all the same)
        static string SavesDir() { return SavesDirOf(GameDir) ?? SavesDirOf(GameDirSet) ?? SavesDirOf(oldGogDir); }

        // ---------------------------------------------------------------- one save
        internal class Save
        {
            public int Slot;
            public string At;                        // its file
            public byte[] Bytes;
            public DateTime Date;                    // (UTC: when it was saved)
            public bool Whole;                       // it can be read
            public string Name = "";
            public int Mission, Miss;                // its place in the campaign (0: not a campaign's), the number of its MISSnn.RES
            public string Sum { get { return L13.Sum(Bytes); } }
        }

        // A save read without being in the way of the game. One that the game is writing right now lacks its end, where the
        // list of what is in it is: read again for a moment, then taken as it is. Null: there is none
        internal static Save ReadSave(string f, int slot, int again = 10)
        {
            for (int i = 0; ; i++)
            {
                if (!File.Exists(f)) return null;
                Save s = new Save { Slot = slot, At = f, Date = File.GetLastWriteTimeUtc(f) };
                try
                {
                    using (FileStream r = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (MemoryStream m = new MemoryStream()) { r.CopyTo(m); s.Bytes = m.ToArray(); }
                }
                catch (IOException) { if (i >= again) throw; }
                if (s.Bytes != null)
                {
                    Look(s);
                    if (s.Whole || i >= again || (DateTime.UtcNow - s.Date).TotalSeconds > 10) return s;
                }
                Thread.Sleep(100);
            }
        }

        static void Look(Save s)
        {
            try
            {
                LgFile r = new LgFile(s.Bytes);
                byte[] n = r.Data(1775), h = r.Data(1776);
                int z = Array.IndexOf(n, (byte)0);
                s.Name = Regex.Replace(Encoding.GetEncoding(850).GetString(n, 0, z < 0 ? n.Length : z), @"\p{C}", " ").Trim();
                if (h.Length >= 12 && BitConverter.ToInt32(h, 0) == CAMPAIGN_SAVE)
                {
                    s.Miss = BitConverter.ToInt32(h, 4);
                    s.Mission = Math.Max(0, BitConverter.ToInt32(h, 8) - 2);
                }
                s.Whole = true;
            }
            catch { }
        }

        // the saves of the game (an empty file holds nothing: not one). why: what could not be read, null when all was
        internal static List<Save> ReadSaves(string dir, out string why)
        {
            List<Save> l = new List<Save>();
            why = null;
            for (int slot = 1; slot <= 9; slot++)
                try
                {
                    Save s = ReadSave(SaveFile(dir, slot), slot);
                    if (s != null && s.Bytes.Length > 0) l.Add(s);
                }
                catch (Exception e) { why = why ?? "SAVE" + slot.ToString("00") + ".RES: " + Reason(e); }
            return l;
        }

        // what went wrong, in a few words
        static string Reason(Exception e)
        {
            int h = Marshal.GetHRForException(e) & 0xFFFF;
            return h == 0x70 || h == 0x27 ? T("the disk is full", "le disque est plein") : h == 0x20 || h == 0x21 ? T("another program holds it", "un autre programme l'occupe")
                : e is UnauthorizedAccessException ? T("Windows refuses access", "Windows refuse l'acc\u00e8s") : Middle(Regex.Replace(e.Message, @"[\r\n]+", " ").TrimEnd('.', ' '), 90);
        }

        // ---------------------------------------------------------------- files that take their place in one move
        [DllImport("kernel32.dll", EntryPoint = "MoveFileExW", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string from, string to, int how);

        // over: the file that is there is replaced; without it, one that is there is never touched
        internal static void MoveOne(string from, string to, bool over, bool sure = true)
        {
            for (int i = 0; ; i++)
            {
                if (MoveFileEx(from, to, (over ? 1 : 0) | (sure ? 8 : 0))) return;   // (8: on the disk before it returns. One drive, never a copy)
                int e = Marshal.GetLastWin32Error();
                if (i < 20 && (e == 5 || e == 32) && (over || !File.Exists(to))) { Thread.Sleep(50); continue; }   // (an antivirus looks at it)
                string say = new Win32Exception(e).Message;
                if (e == 5) throw new UnauthorizedAccessException(say);
                throw new IOException(say, unchecked((int)0x80070000) | e);
            }
        }

        // written, on the disk, read again: the same bytes
        static void WriteSure(string to, byte[] b, DateTime date)
        {
            WriteWhole(to, b);
            try { File.SetLastWriteTimeUtc(to, date); } catch { }     // (the day it was saved, not today)
            if (Sum(File.ReadAllBytes(to)) != Sum(b)) throw new IOException(T("the copy is not the same as the save", "la copie n'est pas identique \u00e0 la sauvegarde"));
        }

        static string Beside() { return Path.Combine(BackupDir, "copying " + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp"); }

        // ---------------------------------------------------------------- copies made
        // All the saves of the game in a folder of their own. True: every save that is there is in "set". set null: there is
        // none. fresh false: nothing has changed since the last whole copy, which is then the one named. What could be read
        // is copied also when something else could not (why says what)
        internal static bool CopyAll(string dir, string reason, out string set, out int count, out bool fresh, out string why)
        {
            set = null; fresh = false;
            List<Save> l = ReadSaves(dir, out why);
            count = l.Count;
            if (count == 0) return why == null;
            string part = null;
            try
            {
                Copy last = Sets(dir).Find(c => c.Here);
                if (last != null && SameSaves(last.At, l)) { set = last.At; return why == null; }
                Directory.CreateDirectory(BackupDir);
                part = Beside();
                Directory.CreateDirectory(part);
                foreach (Save s in l) WriteSure(SaveFile(part, s.Slot), s.Bytes, s.Date);
                WriteWhole(Path.Combine(part, ABOUT), Encoding.UTF8.GetBytes("\uFEFFgame = " + dir + "\r\nwhy = " + reason + "\r\n\r\n" +
                    "The saves of this game as they were at that moment, copied by Terra Nova Plus.\r\nTo put them back: Saves, in the launcher.\r\n"));
                DateTime now = DateTime.Now;
                for (int i = 0; ; i++)
                {
                    string to = Path.Combine(BackupDir, now.ToString(COPY_TIME, CultureInfo.InvariantCulture));
                    if (Directory.Exists(to) || File.Exists(to)) { now = now.AddSeconds(1); continue; }
                    try { Directory.Move(part, to); set = to; break; }
                    catch { if (i >= 20) throw; Thread.Sleep(50); }
                }
                fresh = true;
                return why == null;
            }
            catch (Exception e)
            {
                if (part != null && set == null)     // (only what was written here a moment ago)
                    try { foreach (Save s in l) File.Delete(SaveFile(part, s.Slot)); File.Delete(Path.Combine(part, ABOUT)); Directory.Delete(part); } catch { }
                why = Reason(e);
                return false;
            }
        }

        static bool SameSaves(string set, List<Save> l)
        {
            for (int slot = 1, n = 0; slot <= 9; slot++)
            {
                string f = SaveFile(set, slot);
                bool there = n < l.Count && l[n].Slot == slot;
                if (File.Exists(f) != there) return false;
                if (there && Sum(File.ReadAllBytes(f)) != l[n++].Sum) return false;
            }
            return true;
        }

        // one save alone, under the name that KeepSaves gives. Its file
        static string CopyOne(Save s)
        {
            Directory.CreateDirectory(BackupDir);
            string part = Beside();
            try
            {
                WriteSure(part, s.Bytes, s.Date);
                DateTime now = DateTime.Now;
                string to;
                for (int i = 0; ; i++)
                {
                    while (File.Exists(to = Path.Combine(BackupDir, "SAVE" + s.Slot.ToString("00") + " " + now.ToString(COPY_TIME, CultureInfo.InvariantCulture) + ".RES"))) now = now.AddSeconds(1);
                    try { MoveOne(part, to, false); return to; }
                    catch (IOException) { if (i >= 20 || !File.Exists(to)) throw; }   // (a second window took that name just now)
                }
            }
            catch { try { File.Delete(part); } catch { } throw; }
        }

        // The first time that this version meets this game: all its saves are copied before anything can write over one.
        // Not noted when something could not be copied: tried again the next time
        internal static void CopyAtVersion() { CopyAtVersion(SavesDir()); }
        internal static bool CopyAtVersion(string dir)
        {
            if (dir == null) return false;
            try
            {
                string file = Path.Combine(BackupDir, "versions.txt"), line = VERSION + " | " + dir;
                if (File.Exists(file) && Array.Exists(File.ReadAllLines(file), l => string.Equals(l.Trim(), line, StringComparison.OrdinalIgnoreCase))) return false;
                string set, why;
                int n;
                bool fresh;
                if (!CopyAll(dir, AT_VERSION + VERSION, out set, out n, out fresh, out why)) return false;
                Directory.CreateDirectory(BackupDir);
                File.AppendAllText(file, line + "\r\n", new UTF8Encoding(false));
                return fresh;
            }
            catch { return false; }                  // (PLAY copies each save too, and says it when it can't)
        }

        // ---------------------------------------------------------------- the copies there are
        internal class Copy
        {
            public string At, Why = "", Game;        // (At: its folder; null for saves kept alone)
            public DateTime Made;                    // (local time, from its name)
            public bool Here = true;                 // of the game in use (not known for saves kept alone)
            public List<Save> Saves = new List<Save>();
        }

        static bool TimeOf(string s, out DateTime at) { return DateTime.TryParseExact(s, COPY_TIME, CultureInfo.InvariantCulture, DateTimeStyles.None, out at); }

        // the whole copies, the last made first, their saves not read yet
        static List<Copy> Sets(string dir)
        {
            List<Copy> l = new List<Copy>();
            if (!Directory.Exists(BackupDir)) return l;
            foreach (string d in Directory.GetDirectories(BackupDir))
            {
                Copy c = new Copy { At = d };
                if (!TimeOf(Path.GetFileName(d), out c.Made)) continue;
                try
                {
                    foreach (string line in File.ReadAllLines(Path.Combine(d, ABOUT)))
                        if (line.StartsWith("game = ")) c.Game = c.Game ?? line.Substring(7).Trim();
                        else if (line.StartsWith("why = ")) c.Why = line.Substring(6).Trim();
                }
                catch { }                            // (a folder of the player's own with such a name: shown too)
                c.Here = c.Game == null || dir == null || string.Equals(c.Game, dir, StringComparison.OrdinalIgnoreCase);
                l.Add(c);
            }
            l.Sort((a, b) => b.Made.CompareTo(a.Made));
            return l;
        }

        // every copy with its saves, the last made first; saves kept alone within some seconds of each other go together
        internal static List<Copy> AllCopies(string dir)
        {
            List<Copy> l = Sets(dir);
            foreach (Copy c in l)
                for (int slot = 1; slot <= 9; slot++) Take(c, SaveFile(c.At, slot), slot);
            List<KeyValuePair<DateTime, string>> alone = new List<KeyValuePair<DateTime, string>>();
            if (Directory.Exists(BackupDir))
                foreach (string f in Directory.GetFiles(BackupDir, "SAVE0*.RES"))
                {
                    Match m = Regex.Match(Path.GetFileName(f), @"^SAVE0[1-9] (.{19})\.RES$", RegexOptions.IgnoreCase);
                    DateTime at;
                    if (m.Success && TimeOf(m.Groups[1].Value, out at)) alone.Add(new KeyValuePair<DateTime, string>(at, f));
                }
            alone.Sort((a, b) => a.Key != b.Key ? b.Key.CompareTo(a.Key) : string.CompareOrdinal(a.Value, b.Value));
            Copy now = null;
            foreach (KeyValuePair<DateTime, string> k in alone)
            {
                int slot = Path.GetFileName(k.Value)[5] - '0';
                if (now == null || (now.Made - k.Key).TotalSeconds > 10 || now.Saves.Exists(s => s.Slot == slot)) l.Add(now = new Copy { Made = k.Key });
                Take(now, k.Value, slot);
            }
            l.RemoveAll(c => c.Saves.Count == 0);
            foreach (Copy c in l) c.Saves.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            l.Sort((a, b) => b.Made.CompareTo(a.Made));
            return l;
        }

        static void Take(Copy c, string f, int slot)
        {
            try
            {
                Save s = ReadSave(f, slot, 0);
                if (s == null) return;
                s.Bytes = null;                      // (there can be hundreds: what its line says is enough, it is read again when put back)
                c.Saves.Add(s);
            }
            catch { c.Saves.Add(new Save { Slot = slot, At = f }); }   // (held or refused: shown as one that can't be read)
        }

        // ---------------------------------------------------------------- put back, or taken out of its slot
        // These saves into the game, each in its own slot. All or none. What is there is copied first, whole. Null: done
        // (changed: how many were not already there; kept: where what was there is now)
        internal static string PutBack(string dir, List<Save> what, out int changed, out string kept)
        {
            changed = 0; kept = null;
            string same = T(" Your saves are as they were.", " Tes sauvegardes sont comme avant."), why;
            List<Save> put = new List<Save>(), was = new List<Save>(), done = new List<Save>();
            try
            {
                foreach (Save w in what)
                {
                    Save c = ReadSave(w.At, w.Slot);
                    if (c == null || !c.Whole) return T("This copy can't be read: slot ", "Cette copie est illisible : emplacement ") + w.Slot + "." + same;
                    Save o = ReadSave(SaveFile(dir, w.Slot), w.Slot);
                    if (o != null && o.Sum == c.Sum) continue;
                    put.Add(c);
                    was.Add(o);
                }
                if (put.Count == 0) return null;
                if (was.Exists(o => o != null && o.Bytes.Length > 0))
                {
                    int n;
                    bool fresh;
                    if (!CopyAll(dir, BEFORE, out kept, out n, out fresh, out why) || kept == null)
                        return T("Nothing was put back: the saves that are there could not be copied first (", "Rien n'a \u00e9t\u00e9 remis : celles qui y sont n'ont pas pu \u00eatre copi\u00e9es d'abord (") + why + ")." + same;
                    foreach (Save o in was)          // (the very ones that go away now, not a game's newer ones)
                        if (o != null && o.Bytes.Length > 0 && Sum(File.ReadAllBytes(SaveFile(kept, o.Slot))) != o.Sum)
                            return T("The game is saving right now. Nothing was put back.", "Le jeu est en train de sauvegarder. Rien n'a \u00e9t\u00e9 remis.") + same;
                }
            }
            catch (Exception e) { return T("Nothing was put back: ", "Rien n'a \u00e9t\u00e9 remis : ") + Reason(e) + "." + same; }
            try
            {
                for (int i = 0; i < put.Count; i++) { Swap(SaveFile(dir, put[i].Slot), put[i], was[i]); done.Add(was[i]); }
                changed = put.Count;
                return null;
            }
            catch (Exception e)
            {   // the ones already put back go out again: never a half of a copy without a word
                why = Reason(e);
                bool all = true;
                for (int i = done.Count - 1; i >= 0; i--)
                    try
                    {
                        string f = SaveFile(dir, put[i].Slot);
                        if (done[i] != null) Swap(f, done[i], put[i]);
                        else if (Sum(File.ReadAllBytes(f)) == put[i].Sum) File.Delete(f);   // (the copy put there just now; the copy itself stays)
                    }
                    catch { all = false; }
                return T("Not put back: ", "Pas remis : ") + why + "." + (all ? same : T(" Some slots were changed all the same: your own saves are in the copy just made.",
                    " Certains emplacements ont quand m\u00eame chang\u00e9 : tes sauvegardes sont dans la copie qui vient d'\u00eatre faite."));
            }
        }

        // a save in the place of the one that is there (null: of none), if that one is still the same
        static void Swap(string to, Save by, Save was)
        {
            string part = to + ".new";
            try
            {
                WriteSure(part, by.Bytes, by.Date);
                if (File.Exists(to) ? was == null || Sum(File.ReadAllBytes(to)) != was.Sum : was != null)
                    throw new IOException(T("the game saved in slot " + by.Slot + " meanwhile", "le jeu vient de sauvegarder dans l'emplacement " + by.Slot));
                MoveOne(part, to, was != null);
            }
            catch { try { File.Delete(part); } catch { } throw; }
        }

        // a slot made empty: its save is in the copies first. Null: done
        internal static string FreeSlot(string dir, int slot)
        {
            string f = SaveFile(dir, slot);
            try
            {
                Save s = ReadSave(f, slot);
                if (s == null) return null;
                if (s.Bytes.Length > 0) CopyOne(s);  // (a file of 0 bytes, a save cut short: nothing to keep)
                if (Sum(File.ReadAllBytes(f)) != s.Sum) throw new IOException(T("the game saved there meanwhile", "le jeu vient d'y sauvegarder"));
                File.Delete(f);
                return null;
            }
            catch (Exception e) { return T("The slot was not emptied: ", "L'emplacement n'a pas \u00e9t\u00e9 lib\u00e9r\u00e9 : ") + Reason(e) + T(". Your save is still there.", ". Ta sauvegarde y est toujours."); }
        }
    }
}
