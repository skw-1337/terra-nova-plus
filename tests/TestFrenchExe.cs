// Terra Nova Plus - tests: the French exe. The French hashes were taken from a copy of the French CD exe with one byte
// changed (FR_ODD_BYTE); the untouched CD exe must be known too, and that byte is never written by the tool.
// The tests with real exes read them from the folder named by the TNPLUS_GAME_EXES environment variable (FR_CD.EXE,
// FR_OWNER.EXE, EN.EXE: __FF.EXE of the French CD, the same with 0xC3 at FR_ODD_BYTE, English 1.09). Without it they
// are skipped, or they fail when TNPLUS_REQUIRE_GAME_EXES=1 (set both for a release run). No game file is ever added
// to the repository.
using System;
using System.IO;

static partial class TNPlus
{
    internal static partial class Tests
    {
        static byte[] GameExe(string name)
        {
            string dir = Environment.GetEnvironmentVariable("TNPLUS_GAME_EXES");
            string f = string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, name);
            if (f == null || !File.Exists(f)) SkipNoGameFiles(name + " (set TNPLUS_GAME_EXES)");
            return File.ReadAllBytes(f);
        }

        // prepares d as the game folder's __FF.EXE; returns the prepared exe, backup in bak
        static byte[] PrepareThis(byte[] d, out byte[] bak)
        {
            LaunchKit.Game();
            string exe = PutFile(Path.Combine(GameDir, "TNOVA", "__FF.EXE"), d), msg;
            Ok(PrepareExeForHd(out msg), "PrepareExeForHd: " + msg);
            Eq("prepared (HD memory, far smooth terrain; original kept as __FF.EXE.tnplus-original)", msg, "msg");
            bak = File.ReadAllBytes(exe + ".tnplus-original");
            byte[] r = File.ReadAllBytes(exe);
            Ok(PrepareExeForHd(out msg), "second run: " + msg);
            Eq("ready", msg, "second run: nothing to do");
            EqBytes(r, File.ReadAllBytes(exe), "second run: exe untouched");
            return r;
        }

        [Test] static void FrExe_OddByte_OnlyForFrenchHashes()
        {
            // made-up exes with 0x53 at the odd byte stay unknown, their hash unchanged; short ones too
            byte[] d = new byte[1856813];
            for (int i = 0; i < d.Length; i++) d[i] = (byte)(i * 13 + 1);
            d[FR_ODD_BYTE] = 0x53;
            Eq(Sha256(d), ExeSha(d), "a made-up exe of the French size");
            No(KnownSha(ExeSha(d)), "still unknown");
            Eq(0x53, (int)d[FR_ODD_BYTE], "the data itself untouched");
            foreach (int n in new[] { 0, 16, FR_ODD_BYTE, FR_ODD_BYTE + 1 })
            {
                byte[] s = new byte[n];
                if (n > FR_ODD_BYTE) s[FR_ODD_BYTE] = 0x53;
                Eq(Sha256(s), ExeSha(s), n + " bytes");
            }
        }

        [Test] static void FrExe_CdExe_Known()
        {
            byte[] cd = GameExe("FR_CD.EXE");
            Eq(0x53, (int)cd[FR_ODD_BYTE], "the CD byte");
            No(KnownSha(Sha256(cd)), "its own hash is not in the list");
            Eq(HD_SHA_ORIGINAL, ExeSha(cd), "hashed as the French original");
            string dir = TestDir("cd");
            PutFile(Path.Combine(dir, "TNOVA", "__FF.EXE"), cd);
            Eq("French", ExeLanguage(dir), "ExeLanguage");
            GameDir = dir;
            string why;
            Ok(HdAvailable(out why), "HdAvailable: " + why);
        }

        [Test] static void FrExe_CdExe_PreparedByteKept()
        {
            byte[] cd = GameExe("FR_CD.EXE"), bak;
            byte[] r = PrepareThis(cd, out bak);
            EqBytes(cd, bak, "the backup is the CD exe, byte for byte");
            Eq(0x53, (int)r[FR_ODD_BYTE], "0xC3 never written");
            Eq(HD_SHA_READY5, ExeSha(r), "prepared French exe");
            No(Sha256(r) == HD_SHA_READY5, "not the other copy's bytes");
            byte[] owner = (byte[])r.Clone();
            owner[FR_ODD_BYTE] = 0xC3;
            Eq(HD_SHA_READY5, Sha256(owner), "the same prepared exe but for that byte");
        }

        [Test] static void FrExe_OwnerExe_PreparedByteKept()
        {
            byte[] o = GameExe("FR_OWNER.EXE"), bak;
            Eq(0xC3, (int)o[FR_ODD_BYTE], "this copy's byte");
            Eq(HD_SHA_ORIGINAL, Sha256(o), "the listed original");
            Eq(HD_SHA_ORIGINAL, ExeSha(o), "hashed as before");
            byte[] r = PrepareThis(o, out bak);
            EqBytes(o, bak, "the backup is this exe, byte for byte (not turned back to the CD's)");
            Eq(0xC3, (int)r[FR_ODD_BYTE], "its byte kept");
            Eq(HD_SHA_READY5, Sha256(r), "the same prepared exe as before");
        }

        [Test] static void FrExe_EnglishExe_AsBefore()
        {
            byte[] en = GameExe("EN.EXE"), bak;
            Eq(EN_SHA, Sha256(en), "English 1.09");
            Eq(Sha256(en), ExeSha(en), "its own hash");
            byte b = en[FR_ODD_BYTE];
            byte[] r = PrepareThis(en, out bak);
            EqBytes(en, bak, "backup");
            Eq(EN_SHA_READY5, Sha256(r), "the same prepared exe as before");
            Eq(b, r[FR_ODD_BYTE], "that offset untouched");
            string dir = TestDir("en");
            PutFile(Path.Combine(dir, "TNOVA", "__FF.EXE"), en);
            Eq("English", ExeLanguage(dir), "ExeLanguage");
        }

        [Test] static void FrExe_CdExe_CoopCopyByteKept()
        {
            byte[] cd = GameExe("FR_CD.EXE"), bak;
            byte[] r = PrepareThis(cd, out bak);
            string msg;
            Ok(PrepareCoopExe(out msg), "PrepareCoopExe: " + msg);
            byte[] c = File.ReadAllBytes(Path.Combine(CoopOverlay, "TNOVA", "__FF.EXE"));
            Eq(r.Length, c.Length, "coop copy: size");
            Eq(0x53, (int)c[FR_ODD_BYTE], "coop copy: 0xC3 never written");
            int diff = 0;
            for (int i = 0; i < r.Length; i++) if (r[i] != c[i]) diff++;
            Ok(diff >= 1 && diff <= 4, "coop copy: only object 3's size differs (" + diff + " bytes)");
            EqBytes(r, File.ReadAllBytes(Path.Combine(GameDir, "TNOVA", "__FF.EXE")), "the edition's exe untouched");
        }
    }
}
