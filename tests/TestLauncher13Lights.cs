// The two lights STABLE and BETA of the new window, on its real pages (Play and Settings), for each answer of GitHub: colour,
// words, cursor, the page a click opens, the line of words under the mouse. Then the files of 1.2.10 and of 1.2.13 beta 1:
// read, written again, nothing lost. (What the lights say, for every pair of versions: Saves_TwoLights in TestSaves.cs)
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

static partial class TNPlus
{
    static partial class L13
    {
        static List<Lamp> TestLamps(string page)
        {
            List<Lamp> l = new List<Lamp>();
            foreach (Drawn d in All(Find(page).At)) if (d is Lamp) l.Add((Lamp)d);
            if (l.Count != 2 || l[0].Left >= l[1].Left) throw new Exception(page + ": the two lights, STABLE at the left");
            return l;
        }
        // GitHub's answer, as it comes in (asked: false: not yet)
        internal static void TestAnswer(string list, string version, bool asked = true) { channels = asked ? ReadChannels(list, version) : null; Sync(); }
        // "light|words|hand or not|address"
        internal static string TestLight(string page, int i)
        {
            Lamp l = TestLamps(page)[i];
            return l.Light + "|" + l.Text + "|" + (l.Cursor == Cursors.Hand ? "hand" : "") + "|" + l.Url;
        }
        internal static string TestLightClick(string page, int i)
        {
            string got = null;
            Action<string> was = opener;
            opener = delegate(string what) { got = what; };
            try { typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(TestLamps(page)[i], new object[] { EventArgs.Empty }); } finally { opener = was; }
            return got;
        }
        // the start page's line of words: with the mouse on a light, then away from it
        internal static string[] TestLightTip(int i)
        {
            Go("play");
            Lamp l = TestLamps("play")[i];
            string[] r = new string[2];
            for (int k = 0; k < 2; k++)
            {
                typeof(Control).GetMethod(k == 0 ? "OnMouseEnter" : "OnMouseLeave", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(l, new object[] { EventArgs.Empty });
                foreach (Drawn d in All(Find("play").At)) if (d is LedLine) r[k] = d.Text;
            }
            return r;
        }
    }

    internal static partial class Tests
    {
        const string L13rPage = "https://github.com/skw-1337/terra-nova-plus/releases";

        static void L13rLights(string what, string list, string version, string stable, string beta)
        {
            L13.TestAnswer(list, version);
            foreach (string page in new[] { "play", "settings" })
            {
                Eq(stable, L13.TestLight(page, 0), what + ", " + page + ", stable");
                Eq(beta, L13.TestLight(page, 1), what + ", " + page + ", beta");
                for (int i = 0; i < 2; i++)
                {
                    string url = (i == 0 ? stable : beta).Split('|')[3];
                    Eq(url == "" ? null : url, L13.TestLightClick(page, i), what + ", " + page + ": the click on light " + i);
                }
            }
        }

        [Test] static void L13_Lights_EachStateOnItsPages()
        {
            L13.TestPages("EN");
            L13.TestAnswer(null, null, false);
            Eq("0|STABLE: CHECKING...||", L13.TestLight("play", 0), "before the answer"); Eq("0|BETA: CHECKING...||", L13.TestLight("settings", 1), "the beta too");
            L13rLights("up to date, a beta out", SavesList("1.2.13-beta.2!", "1.2.10"), "1.2.10", "1|\u2713 STABLE: UP TO DATE||", "2|\u25B2 1.2.13 BETA 2: TRY IT|hand|" + L13rPage + "/tag/v1.2.13-beta.2");
            L13rLights("up to date, no beta", SavesList("1.2.10"), "1.2.10", "1|\u2713 STABLE: UP TO DATE||", "0|BETA: NONE||");
            L13rLights("behind, the beta is older", SavesList("1.2.13", "1.2.13-beta.2!"), "1.2.10", "2|\u25B2 STABLE 1.2.13: GET IT|hand|" + L13rPage + "/latest", "0|BETA: NONE||");
            L13rLights("in the beta", SavesList("1.2.13-beta.2!", "1.2.10"), "1.2.13-beta.2", "0|\u25C4 BACK TO STABLE 1.2.10|hand|" + L13rPage + "/latest", "1|\u2713 BETA: UP TO DATE||");
            L13rLights("in beta 1", SavesList("1.2.13-beta.2!", "1.2.13-beta.1!", "1.2.10"), "1.2.13-beta.1", "0|\u25C4 BACK TO STABLE 1.2.10|hand|" + L13rPage + "/latest", "2|\u25B2 1.2.13 BETA 2: TRY IT|hand|" + L13rPage + "/tag/v1.2.13-beta.2");
            L13rLights("in the beta, its release is out", SavesList("1.2.13", "1.2.13-beta.2!"), "1.2.13-beta.2", "2|\u25B2 STABLE 1.2.13: GET IT|hand|" + L13rPage + "/latest", "0|BETA: NONE||");
            L13rLights("no answer", null, "1.2.13-beta.2", "0|STABLE: CHECK FAILED||", "0|BETA: CHECK FAILED||");
            OptUpdateCheck = false;
            L13.TestAnswer(SavesList("1.2.13", "1.2.10"), "1.2.10");
            Eq("0|STABLE: CHECK OFF||", L13.TestLight("play", 0), "update_check = 0"); Eq("0|BETA: CHECK OFF||", L13.TestLight("play", 1), "both");
            OptUpdateCheck = true;
            L13.TestAnswer(null, null, false);
        }

        [Test] static void L13_Lights_WordsUnderTheMouse()
        {
            L13.TestPages("EN");
            L13.TestAnswer(SavesList("1.2.13-beta.2!", "1.2.10"), "1.2.13-beta.2");
            string[] said = L13.TestLightTip(0);
            Has(said[0], "Saves and most settings stay.", "the way back says what it does");
            HasNot(said[1], "Saves and most settings stay.", "and the line comes back after it");
            Ok(said[1] != "", "with the words of before");
            L13.TestAnswer(null, null, false);
        }

        // ---------------------------------------------------------------- the files of the versions before
        // every "name = value" of the file, the comments left out
        static List<string> L13rLines(string ini)
        {
            List<string> l = new List<string>();
            foreach (string s in ini.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries)) if (!s.StartsWith(";")) l.Add(s.Trim());
            return l;
        }

        static readonly string[] L13rOf1210 = {
            "display = HD", "launch = GAME", "edition_menu = 1", "skip_intro = 1", "freelook = 0", "noclip = 1", "shift_run = 1", "view_distance = NORMAL", "terrain_detail = SHARP", "terrain_fps = 45", "widescreen = 2", "wide_hud = 0",
            "wide_menus = 1", "fps_counter = 0", "speed_fixes = 0", "small_views = 0", "update_check = 0", "stereo_fix = 1", "scaling = GAME'S OWN", "music = AWE32", "awe32_exact = 1", "awe32_chorus = 3 1.2 0.3 0 sine", "awe32_reverb = auto",
            "hit_fix = 0", "phys_fix = 0", "thick_smoke = 1", "sky_pictures = 0", "field_of_view = 110", "object_distance = FAR", "edge_objects = 0", "sensitivity_x = 17", "sensitivity_y = 9", "invert_y = 1", "noclip_speed = 22",
            "cpu_cycles = 900000", "speed_version = 6", "key_freelook = 15", "key_noclip = 16", "key_distance = 24", "key_stereo = 41", "keys_version = 4", "keys_layout = AZERTY", "key_game_back = 1F", "key_game_turnl = 2C",
            "key_game_turnr = 2E", "key_game_stop = 2D", "key_game_sidel = 1E", "key_game_sider = 20", "key_game_centre = 21", "key_game_tprev = 25", "key_game_o_attack = ALT+10", "key_game_o_follow = ALT+27", "key_game_maphud = 27",
            "mouse_zoomin = WHEELUP", "mouse_zoomout = WHEELDOWN", "sound = 0", "game_dir = Z:\\not here\\Terra Nova" };
        static readonly string[] L13rNewInBeta1 = { "pause_fix = 0", "tear_free = 0", "steady_ground = 0" };

        static void L13rKept(params string[] lines)
        {
            string ini = string.Join("\r\n", lines) + "\r\n", map = Path.Combine(ExeDir, "TNPlus_keys.map");
            PutFile(IniPath, ini);
            PutFile(map, "[keys]\r\nkbd_q \"key 26\"\r\n");
            LoadSettings();
            L13.TestPages("EN");                     // the window opened, every page of it
            foreach (string page in new[] { "play", "display", "sound", "settings", "saves", "controls" }) typeof(L13).GetMethod("Go", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { page });
            Eq(ini, File.ReadAllText(IniPath), "opening the window writes nothing");
            SaveSettings();
            List<string> now = L13rLines(File.ReadAllText(IniPath));
            foreach (string l in lines) Ok(now.Contains(l), "kept: " + l);
            No(File.ReadAllText(IniPath).Contains("does not know"), "every line is one this version knows");
            Eq("[keys]\r\nkbd_q \"key 26\"\r\n", File.ReadAllText(map), "TNPlus_keys.map as it was");
            // one thing changed in the window: that line, and no other
            L13.TestPut("sound", "Beep when an option changes", 1);
            List<string> after = L13rLines(File.ReadAllText(IniPath));
            now[now.IndexOf("sound = 0")] = "sound = 1";
            EqList(now.ToArray(), after, "one change, one line");
        }

        [Test] static void L13_Files_Of1210Kept() { L13rKept(L13rOf1210); }
        [Test] static void L13_Files_OfBeta1Kept()
        {
            List<string> l = new List<string>(L13rOf1210);
            l.AddRange(L13rNewInBeta1);
            L13rKept(l.ToArray());
        }
    }
}
