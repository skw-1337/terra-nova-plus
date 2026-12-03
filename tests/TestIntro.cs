// skip_intro (TNPlus.cs IntroSite, INTRO_SKIP): the game's start sequence found by its bytes, and the jump written there.
using System;

static partial class TNPlus
{
    internal static partial class Tests
    {
        // the sequence as it is in the English exe's memory (0x2DBE82), with what follows it
        const string INTRO_EN = "B859000000BA01000000E8C303000085C07519B87D000000BA01000000E8F01E0200B857000000E8A6030000803D2C97350000750F";

        static byte[] IntroMem(int at, string hex, int size)
        {
            byte[] m = new byte[size];
            for (int i = 0; i < size; i++) m[i] = (byte)(i * 7 + 3);
            Hex(hex).CopyTo(m, at);
            return m;
        }

        [Test] static void Intro_Site_FoundByItsBytes()
        {
            Eq(0x1234, IntroSite(IntroMem(0x1234, INTRO_EN, 0x4000)), "the English exe's sequence");
            // another exe: the calls go elsewhere, the rest is the same
            string other = INTRO_EN.Replace("E8C3030000", "E811223344").Replace("E8F01E0200", "E855667788").Replace("E8A6030000", "E899AABBCC");
            Eq(0x20, IntroSite(IntroMem(0x20, other, 0x100)), "other call targets");
            Eq(0, IntroSite(IntroMem(0, INTRO_EN, INTRO_EN.Length / 2)), "at the very start, nothing after");
        }

        [Test] static void Intro_Site_NotThereOrTwice()
        {
            Eq(-1, IntroSite(IntroMem(0, "00", 0x4000)), "no sequence");
            Eq(-1, IntroSite(IntroMem(0x10, INTRO_EN.Replace("B857000000", "B858000000"), 0x200)), "another video in second place");
            Eq(-1, IntroSite(IntroMem(0x10, INTRO_EN.Replace("7519", "7520"), 0x200)), "another jump after the first video");
            Eq(-1, IntroSite(IntroMem(0x10, INTRO_EN.Substring(0, 80), 0x10 + 40)), "cut short at the end of what was read");
            byte[] twice = IntroMem(0x100, INTRO_EN, 0x1000);
            Hex(INTRO_EN).CopyTo(twice, 0x800);
            Eq(-1, IntroSite(twice), "there twice: nothing is written");
            Eq(-1, IntroSite(new byte[0]), "nothing read");
        }

        [Test] static void Intro_Skip_JumpsToWhatFollowsTheVideos()
        {
            byte[] code = Hex(INTRO_EN);
            Eq(2, INTRO_SKIP.Length, "two bytes");
            Eq(0xEB, (int)INTRO_SKIP[0], "a short jump");
            int target = 2 + INTRO_SKIP[1];
            Eq(0x2C, target, "over both videos");
            Eq(17 + 2 + code[18], target, "where the game's own jump goes when the logo cannot be played");
            Eq(0x80, (int)code[target], "the cmp that follows the opening film");
            Eq(0x3D, (int)code[target + 1], "the cmp that follows the opening film (its second byte)");
            Eq(INTRO_SIG.Length / 2, target + 2, "the signature ends on that cmp");
        }

        [Test] static void Intro_Ini_OffUnlessAsked()
        {
            No(OptSkipIntro, "the code default: the videos play");
            IniPut("freelook = 1");
            IniLoad();
            No(OptSkipIntro, "no skip_intro line: the videos play");
            SaveSettings();
            Eq("0", IniSavedValue("skip_intro"), "written as 0");
            IniPut("skip_intro = 1");
            IniLoad();
            Ok(OptSkipIntro, "skip_intro = 1");
            SaveSettings();
            Eq("1", IniSavedValue("skip_intro"), "written as 1");
        }
    }
}
