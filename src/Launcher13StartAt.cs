// Terra Nova Plus - START AT (the launcher's Play page): the game begins at any mission of the campaign. As in Terra
// Nova Uplink's launcher: a save is made from the player's most advanced one, with that mission in its header, and put
// in a free slot ("TNPLUS Mission 12"); the player opens it with the game's own Load Game.
//
// THE RULE: a save of the player's is only ever read. The slot written is a free one, or the one START AT itself made
// before and that nothing has changed since (known by the sum of its bytes, "save backups\start_at.txt"): one that the
// player played on from and saved over is his, also when it kept our name.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

static partial class TNPlus
{
    static partial class L13
    {
        // the missions in the order of the campaign: the number of each one's file (MISSnn.RES)
        internal static readonly int[] CAMPAIGN = { 37, 38, 1, 2, 3, 4, 5, 6, 7, 8, 9, 32, 33, 10, 11, 12, 13, 34, 29, 15, 17, 16, 36,
            14, 20, 39, 21, 35, 22, 23, 19, 24, 27, 25, 26, 30, 31 };
        const string START_SAVE = "TNPLUS Mission ";
        static readonly string[] MADE_SAVES = { START_SAVE, "UPLINK Mission ", "COOP Mission ", "LAB Mission " };   // (ours and Uplink's: never taken as the player's)
        const int CAMPAIGN_SAVE = 0x06EF0018;        // the first word of a campaign save's header

        // the missions' names (RESMISS.RES, block 1706), by their file's number - 1; empty when they can't be read
        internal static string[] MissionNames(string game)
        {
            try
            {
                LgFile r = new LgFile(File.ReadAllBytes(Path.Combine(game, "TNOVA", "DATA", "RESMISS.RES")));
                byte[] d = r.Data(1706);
                int n = BitConverter.ToUInt16(d, 0);
                string[] l = new string[n];
                for (int k = 0; k < n; k++)
                {
                    int a = BitConverter.ToInt32(d, 2 + 4 * k), b = BitConverter.ToInt32(d, 6 + 4 * k), z = Array.IndexOf(d, (byte)0, a, b - a);
                    l[k] = Encoding.GetEncoding(850).GetString(d, a, (z < 0 ? b : z) - a);
                }
                return l;
            }
            catch { return new string[0]; }
        }

        // OPERATION NID D'AIGLE -> Operation Nid d'Aigle
        internal static string Titled(string name)
        {
            string[] w = name.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < w.Length; i++)
            {
                if (i > 0 && i < w.Length - 1 && (w[i] == "de" || w[i] == "a")) continue;
                int cut = w[i].Length > 2 && w[i][1] == '\'' && (w[i][0] == 'd' || w[i][0] == 'l') ? 2 : 0;
                if (cut == 0 || i == 0) w[i] = char.ToUpperInvariant(w[i][0]) + w[i].Substring(1);
                if (cut > 0) w[i] = w[i].Substring(0, cut) + char.ToUpperInvariant(w[i][cut]) + w[i].Substring(cut + 1);
            }
            return string.Join(" ", w);
        }

        internal static string BackupDir { get { return Path.Combine(ExeDir, "save backups"); } }
        internal static string MadeFile { get { return Path.Combine(BackupDir, "start_at.txt"); } }
        static List<string> MadeSums()
        {
            try { return new List<string>(File.ReadAllLines(MadeFile)); } catch { return new List<string>(); }
        }

        static string SaveName(LgFile save) { return Encoding.ASCII.GetString(save.Data(1775)).TrimEnd('\0'); }

        // a save that START AT made (or Uplink's), by its name and its place in the campaign: "TNPLUS Mission 12" at mission 12
        static bool MadeName(LgFile save)
        {
            string name = SaveName(save), p = Array.Find(MADE_SAVES, s => name.StartsWith(s));
            return p != null && name == p + (BitConverter.ToInt32(save.Data(1776), 8) - 2).ToString("00");
        }

        // A save ready at that mission (0: the first one). Null: done, name is what Load Game shows. Else why not
        internal static string StartAt(string game, int mission, out string name)
        {
            name = START_SAVE + (mission + 1).ToString("00");
            string dir = Path.Combine(game, "TNOVA"), free = null, again = null;
            List<string> sums = MadeSums();
            LgFile best = null;
            int bestAt = -1;
            for (int slot = 1; slot <= 9; slot++)
            {
                string f = SaveFile(dir, slot);
                if (!File.Exists(f)) { if (!Directory.Exists(f)) free = free ?? f; continue; }
                try
                {
                    byte[] b = File.ReadAllBytes(f);
                    LgFile r = new LgFile(b);
                    byte[] h = r.Data(1776);
                    if (MadeName(r))
                    {
                        bool own = SaveName(r).StartsWith(START_SAVE), untouched = own && sums.Contains(Sum(b));
                        if (untouched) again = again ?? f;
                        if (!own || untouched) continue;   // (ours, but saved over since: the player's)
                    }
                    int at = BitConverter.ToInt32(h, 8);
                    if (BitConverter.ToInt32(h, 0) == CAMPAIGN_SAVE && at > bestAt) { bestAt = at; best = r; }
                }
                catch { }                            // (not a save that can be read: its slot is simply not free)
            }
            if (best == null) return T("START AT needs one save of yours: play the first mission and save once.", "COMMENCER \u00c0 a besoin d'une sauvegarde \u00e0 toi : joue la premi\u00e8re mission et sauvegarde une fois.");
            string to = again ?? free;
            if (to == null) return T("The game's 9 save slots are all used. Empty one with Saves, next to START AT.", "Les 9 emplacements de sauvegarde sont pris. Lib\u00e8res-en un avec Sauvegardes, \u00e0 c\u00f4t\u00e9.");
            byte[] head = (byte[])best.Data(1776).Clone();
            BitConverter.GetBytes(CAMPAIGN[mission]).CopyTo(head, 4);
            BitConverter.GetBytes(mission + 3).CopyTo(head, 8);
            best.Set(1775, Encoding.ASCII.GetBytes(name + "\0"));
            best.Set(1776, head);
            byte[] made = best.Bytes();
            string sum = Sum(made), was = null, part = to + ".new";
            try
            {   // beside it first: a full disk or a refused folder leaves everything as it was. The sum is noted before the save takes
                // its place: were it the other way round and cut short, the next START AT would only take another slot
                WriteWhole(part, made);
                if (again != null)
                {
                    was = Sum(File.ReadAllBytes(again));
                    if (!sums.Contains(was)) throw new IOException(T("the save changed", "la sauvegarde a chang\u00e9"));   // (saved over right now)
                }
                sums.Remove(sum);
                sums.Insert(0, sum);
                if (sums.Count > 18) sums.RemoveRange(18, sums.Count - 18);
                Directory.CreateDirectory(BackupDir);
                File.WriteAllLines(MadeFile, sums.ToArray());
                if (again != null) File.Delete(again);
                File.Move(part, to);                 // (never over a file: Move refuses)
                return null;
            }
            catch (Exception e)
            {
                try { File.Delete(part); } catch { }
                return T("START AT could not write its save: ", "COMMENCER \u00c0 n'a pas pu \u00e9crire sa sauvegarde : ") + Reason(e) + T(". Your saves are as they were.", ". Tes sauvegardes sont intactes.");
            }
        }

        static void WriteWhole(string to, byte[] b)
        {
            using (FileStream s = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None)) { s.Write(b, 0, b.Length); s.Flush(true); }
        }

        // Before each game: a copy of every save that has none yet, in "save backups" beside TNPlus.exe, under the name that a
        // deleted one gets there too ("SAVE03 2026-12-27 03-10-22.RES"). No copy is ever deleted or written over. The saves
        // that START AT made and nobody touched are left out. Null: each save has its copy; else what went wrong
        internal static string KeepSaves(string dir)
        {
            string why = null;
            List<string> sums = MadeSums();
            for (int slot = 1; slot <= 9; slot++)
                try
                {
                    string f = SaveFile(dir, slot), id = "SAVE" + slot.ToString("00") + " ";
                    if (!File.Exists(f)) continue;
                    byte[] b = File.ReadAllBytes(f);
                    string sum = Sum(b);
                    if (b.Length == 0 || sums.Contains(sum)) continue;
                    Directory.CreateDirectory(BackupDir);
                    bool have = false;
                    foreach (string c in Directory.GetFiles(BackupDir, id + "*.RES"))
                        if (!have && new FileInfo(c).Length == b.Length) have = Sum(File.ReadAllBytes(c)) == sum;
                    foreach (Copy c in Sets(dir))    // (Launcher13Copies.cs: it is in a whole copy already)
                        if (!have && File.Exists(SaveFile(c.At, slot)) && new FileInfo(SaveFile(c.At, slot)).Length == b.Length) have = Sum(File.ReadAllBytes(SaveFile(c.At, slot))) == sum;
                    if (have) continue;
                    CopyOne(new Save { Slot = slot, Bytes = b, Date = File.GetLastWriteTimeUtc(f) });
                }
                catch (Exception e) { why = why ?? Reason(e); }
            return why;
        }

        // a Looking Glass "LG Res File v2" (see ResBlock): its blocks as they are, one of them replaced, written again
        class LgFile
        {
            readonly byte[] head;
            readonly List<int> ids = new List<int>();
            readonly Dictionary<int, uint[]> entry = new Dictionary<int, uint[]>();
            readonly Dictionary<int, byte[]> data = new Dictionary<int, byte[]>();

            public LgFile(byte[] d)
            {
                if (d.Length < 0x80 || Encoding.ASCII.GetString(d, 0, 14) != "LG Res File v2") throw new InvalidDataException("not an LG Res file");
                int dir = BitConverter.ToInt32(d, 0x7C), n = BitConverter.ToUInt16(d, dir), off = BitConverter.ToInt32(d, dir + 2), p = dir + 6;
                head = new byte[off];
                Array.Copy(d, head, off);
                for (int i = 0; i < n; i++, p += 10)
                {
                    int id = BitConverter.ToUInt16(d, p);
                    uint a = BitConverter.ToUInt32(d, p + 2), b = BitConverter.ToUInt32(d, p + 6);
                    byte[] one = new byte[(int)(((a >> 24) & 1) != 0 ? b & 0xFFFFFF : a & 0xFFFFFF)];
                    Array.Copy(d, off, one, 0, one.Length);
                    off += (one.Length + 3) & ~3;
                    ids.Add(id);
                    entry[id] = new[] { a, b };
                    data[id] = one;
                }
            }

            public byte[] Data(int id)
            {
                if ((entry[id][0] >> 24 & 1) != 0) throw new InvalidDataException("packed block");
                return data[id];
            }

            public void Set(int id, byte[] d)
            {
                uint[] x = entry[id];
                entry[id] = new[] { (uint)d.Length | (x[0] & 0xFF000000), (uint)d.Length | (x[1] & 0xFF000000) };
                data[id] = d;
            }

            public byte[] Bytes()
            {
                using (MemoryStream m = new MemoryStream())
                {
                    m.Write(head, 0, head.Length);
                    foreach (int id in ids)
                    {
                        m.Write(data[id], 0, data[id].Length);
                        while ((m.Length - head.Length) % 4 != 0) m.WriteByte(0);
                    }
                    int dir = (int)m.Length;
                    m.Write(BitConverter.GetBytes((ushort)ids.Count), 0, 2);
                    m.Write(BitConverter.GetBytes(head.Length), 0, 4);
                    foreach (int id in ids)
                    {
                        m.Write(BitConverter.GetBytes((ushort)id), 0, 2);
                        m.Write(BitConverter.GetBytes(entry[id][0]), 0, 4);
                        m.Write(BitConverter.GetBytes(entry[id][1]), 0, 4);
                    }
                    byte[] o = m.ToArray();
                    BitConverter.GetBytes(dir).CopyTo(o, 0x7C);
                    return o;
                }
            }
        }
    }
}
