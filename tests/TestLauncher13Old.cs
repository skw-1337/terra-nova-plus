// The new window beside the one of 1.2 (TNPlus.exe --old-window): for every option and every value, what the new one
// writes to TNPlus.ini is what the old one writes. The old window is the real one, opened on a desktop of its own that
// is never shown, its buttons stepped as a click steps them. (The keys: TestLauncher13Keys.cs)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static partial class TNPlus
{
    static partial class L13
    {
        // the control of a page whose line has this name: the switch itself, or the list or the row of choices beside the name
        static Drawn TestLine(string page, string name)
        {
            Drawn label = null, best = null;
            foreach (Drawn d in All(Find(page).At))
            {
                if (d is Switch && d.Text == name) return d;
                if (d is Txt && d.Text != null && (d.Text == name || d.Text.StartsWith(name + "  x "))) label = d;
            }
            if (label == null) throw new Exception("no line " + name + " on " + page);
            foreach (Drawn d in All(Find(page).At))
                if ((d is Drop || d is Seg || d is Slide) && d.Parent == label.Parent && Math.Abs(d.Top - label.Top) < 3 && d.Left > label.Left && (best == null || d.Left < best.Left)) best = d;
            if (best == null) throw new Exception("nothing beside " + name);
            return best;
        }
        internal static int TestCount(string page, string name)
        {
            Drawn d = TestLine(page, name);
            return d is Drop ? ((Drop)d).Items.Count : d is Seg ? ((Seg)d).Items.Length : 2;
        }
        internal static void TestPut(string page, string name, int i)
        {
            Drawn d = TestLine(page, name);
            if (d is Switch) ((Switch)d).Checked = i == 1;
            else if (d is Drop) ((Drop)d).Selected = i;
            else if (d is Seg) ((Seg)d).Selected = i;
            else ((Slide)d).Value = i;
        }
        internal static void TestStartAt(int i) { startDrop.Selected = i; }
        internal static bool TestStartShown { get { return !Gone(startDrop); } }
        internal static int TestStartNow { get { return startAt; } }
        internal static void TestSync() { Sync(); }
        internal static int TestStartRows { get { return startDrop.Items.Count; } }
    }

    internal static partial class Tests
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr sec);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetThreadDesktop(IntPtr desk);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desk);

        // opens the old window where nobody sees it, runs what is given in it, closes it
        static void L13oWindow(Action inside)
        {
            Exception wrong = null;
            IntPtr console = GetConsoleWindow();
            bool shown = console != IntPtr.Zero && IsWindowVisible(console);
            IntPtr desk = CreateDesktopW("tnplus_test_" + System.Diagnostics.Process.GetCurrentProcess().Id, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
            Ok(desk != IntPtr.Zero, "a desktop of its own");
            OptUpdateCheck = false;                  // (nothing asked of GitHub)
            guiTestArea = new Rectangle(0, 0, 3000, 3000);
            bool ran = false;
            Thread t = new Thread(delegate() {
                if (!SetThreadDesktop(desk)) { wrong = new Exception("SetThreadDesktop " + Marshal.GetLastWin32Error()); return; }
                EventHandler idle = null;
                idle = delegate {
                    if (ran || Application.OpenForms.Count == 0) return;
                    ran = true;
                    Form f = Application.OpenForms[0];
                    try { inside(); } catch (Exception e) { wrong = e; }
                    f.Close();
                };
                Application.Idle += idle;
                try { GuiMenu(); } catch (Exception e) { wrong = wrong ?? e; }
                Application.Idle -= idle;
            });
            t.SetApartmentState(ApartmentState.MTA);   // (an STA thread has a hidden window from its first moment, and can't change desktop any more)
            t.IsBackground = true;
            t.Start();
            bool done = t.Join(50000);
            if (shown) ShowWindow(console, 8);
            Ok(done, "the old window closed");
            CloseDesktop(desk);
            if (wrong != null) throw new Exception("in the old window: " + wrong);
            Ok(ran, "the old window opened");
        }

        // a click on a button of the old window (the right button goes back), as Windows gives it
        static void L13oPress(Control c, bool back)
        {
            if (c is CheckBox) { ((CheckBox)c).Checked = !((CheckBox)c).Checked; return; }
            typeof(Sel).GetMethod("OnMouseDown", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, new object[] { new MouseEventArgs(back ? MouseButtons.Right : MouseButtons.Left, 1, 5, 5, 0) });
        }
        static void L13oPut(Control c, int to)
        {
            if (c is CheckBox) { if (((CheckBox)c).Checked != (to == 1)) L13oPress(c, false); return; }
            Sel s = (Sel)c;
            for (int i = 0; s.Index != to; i++) { if (i > 20) throw new Exception("never at " + to); L13oPress(c, s.Index > to); }
        }

        static void L13oFrom(string ini) { File.WriteAllText(IniPath, ini); LoadSettings(); OptUpdateCheck = false; }

        // a file with everything as it comes, and one with everything set otherwise and a line of a later version
        static string L13oIni(bool other)
        {
            GameDir = GameDirSet = "";
            OptUpdateCheck = false;
            if (other)
            {
                Display = 1; SetWideMode(0); OptDetail = 1; OptDistance = 0; OptObjDist = 1; OptFov = 2; OptScaling = 0; OptMusic = 1; OptFreelook = false; OptNoclip = true; OptRun = true;
                OptStereoFix = true; OptHitFix = false; OptPhysFix = false; OptThickSmoke = true; OptSkipIntro = true; OptFpsCounter = false; Sound = false; InvertY = true; SensX = 9; SensY = 9; CpuCycles = 700000;
                OptEditionMenu = true; NoclipSpeed = 22.5; OptAweExact = true; OptTerrainFps = 40; UnknownIni.Add("of_a_later_version = 3");
            }
            else { Display = 0; SetWideMode(0); }
            SaveSettings();
            return File.ReadAllText(IniPath);
        }

        // {the old window's control, the page and the name of the new one's, 1 where the new list goes the other way}
        class L13oPair { internal string Page, Name, Old; internal bool Turned; }
        static readonly L13oPair[] L13oPairs = {
            new L13oPair { Old = "cbDetail", Page = "display", Name = "Terrain" }, new L13oPair { Old = "cbDist", Page = "display", Name = "View distance" },
            new L13oPair { Old = "cbObj", Page = "display", Name = "Objects" }, new L13oPair { Old = "cbFov", Page = "display", Name = "Field of view" },
            new L13oPair { Old = "cbScale", Page = "display", Name = "Scaling", Turned = true }, new L13oPair { Old = "ckSmoke", Page = "display", Name = "Reactive smoke" },
            new L13oPair { Old = "ckFree", Page = "controls", Name = "Mouse freelook" }, new L13oPair { Old = "ckRun", Page = "controls", Name = "Run instead of Bound" },
            new L13oPair { Old = "cbMusic", Page = "sound", Name = "Music device" }, new L13oPair { Old = "ckStereo", Page = "sound", Name = "Fix reversed stereo" },
            new L13oPair { Old = "ckHit", Page = "settings", Name = "Projectile hits" }, new L13oPair { Old = "ckPhys", Page = "settings", Name = "Physics speed" },
            new L13oPair { Old = "ckClip", Page = "settings", Name = "Noclip" }, new L13oPair { Old = "cbSpeed", Page = "settings", Name = "CPU speed" } };
        static Control L13oOld(string field) { return (Control)typeof(TNPlus).GetField(field, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null); }

        static string L13oWithout(string ini, params string[] keys)
        {
            List<string> l = new List<string>();
            foreach (string s in ini.Split('\n')) if (!Array.Exists(keys, k => s.StartsWith(k + " = "))) l.Add(s);
            return string.Join("\n", l.ToArray());
        }

        static void L13oOptions(bool other)
        {
            string start = L13oIni(other);
            Dictionary<string, string> old = new Dictionary<string, string>();
            L13oWindow(delegate {
                foreach (L13oPair p in L13oPairs)
                {
                    Control c = L13oOld(p.Old);
                    int n = c is CheckBox ? 2 : ((Sel)c).Items.Length;
                    for (int i = 0; i < n; i++)
                    {
                        L13oFrom(start); GuiRefresh();
                        L13oPut(c, i); SaveSettings();
                        old[p.Name + i] = File.ReadAllText(IniPath);
                    }
                    old[p.Name] = n.ToString();
                }
                Control d = L13oOld("cbDisplay"), w = L13oOld("cbWide"), r = L13oOld("cbTarget"), q = L13oOld("cbPreset");
                for (int i = 0; i < 8; i++)
                {   // the eight pictures: five in its first list, three of them stretched by its second
                    L13oFrom(start); GuiRefresh();
                    L13oPut(d, i < 5 ? i : i - 5);
                    if (i >= 5) L13oPut(w, 1);
                    SaveSettings();
                    old["size" + i] = File.ReadAllText(IniPath);
                }
                for (int i = 0; i < 3; i++)
                {
                    L13oFrom(start); GuiRefresh(); L13oPut(r, i); SaveSettings(); old["run" + i] = File.ReadAllText(IniPath);
                    L13oFrom(start); GuiRefresh();
                    if (((Sel)q).Index == i) L13oPress(q, false);
                    L13oPut(q, i); SaveSettings(); old["preset" + i] = File.ReadAllText(IniPath);
                }
                L13oFrom(start);
            });

            L13oFrom(start);
            L13.TestPages("EN");
            SaveSettings();
            Eq(start, File.ReadAllText(IniPath), "the pages made, nothing set: the same file");
            int same = 0;
            foreach (L13oPair p in L13oPairs)
            {
                int n = int.Parse(old[p.Name]);
                Eq(n, L13.TestCount(p.Page, p.Name), p.Name + ": as many choices");
                for (int i = 0; i < n; i++)
                {
                    L13oFrom(start); L13.TestSync();
                    int to = p.Turned ? n - 1 - i : i;
                    L13.TestPut(p.Page, p.Name, to);
                    if (old[p.Name + i] == start) L13oUnchanged(start, p.Name);
                    Eq(old[p.Name + i], File.ReadAllText(IniPath), p.Name + " " + i + ": the same file");
                    same++;
                }
            }
            Eq(8, L13.TestCount("display", "Resolution"), "as many pictures");
            for (int i = 0; i < 8; i++)
            {
                L13oFrom(start); L13.TestSync();
                L13.TestPut("display", "Resolution", i);
                Eq(old["size" + i], File.ReadAllText(IniPath), "picture " + i + ": the same file"); same++;
            }
            Eq(1 + 37 + 2, L13.TestStartRows, "the game's menus, the missions, the two demos");
            for (int i = 0; i < 3; i++)
            {
                L13oFrom(start); L13.TestSync();
                if (i > 0) L13.TestStartAt(37 + i); else { LaunchTarget = 0; SaveSettings(); }
                Eq(old["run" + i], File.ReadAllText(IniPath), "run " + i + ": the same file"); same++;
                // a preset sets three lines more than the old ones did (objects, field of view, smoke), nothing else
                L13oFrom(start); L13.TestSync();
                L13.SetPreset(i);
                string[] more = { "object_distance", "field_of_view", "thick_smoke" };
                Eq(L13oWithout(old["preset" + i], more), L13oWithout(File.ReadAllText(IniPath), more), "preset " + i + ": the same file but for them"); same++;
            }
            Console.WriteLine("  " + same + " choices, the same file each time");
        }
        static void L13oUnchanged(string start, string what) { Eq(start, File.ReadAllText(IniPath), what + ": already so, nothing changes"); }

        [Test] static void L13_Old_EveryOption_SameFile() { L13oOptions(false); }
        [Test] static void L13_Old_EveryOption_SameFile_FromAnotherFile() { L13oOptions(true); }

        // what only TNPlus.ini could set before: each line of the window changes its own line of the file and no other
        [Test] static void L13_Old_WhatWasOnlyInTheIni_OneLineEach()
        {
            string start = L13oIni(true);
            L13.TestPages("EN");
            object[][] all = { new object[] { "display", "Frame counter", 1, "fps_counter" }, new object[] { "controls", "Invert mouse", 0, "invert_y" }, new object[] { "sound", "Beep when an option changes", 1, "sound" },
                new object[] { "settings", "Skip the intro videos", 0, "skip_intro" } };
            foreach (object[] a in all)
            {
                L13oFrom(start); L13.TestSync();
                L13.TestPut((string)a[0], (string)a[1], (int)a[2]);
                string now = File.ReadAllText(IniPath), key = (string)a[3];
                Eq(start.Replace("\r\n" + key + " = " + (1 - (int)a[2]) + "\r\n", "\r\n" + key + " = " + a[2] + "\r\n"), now, (string)a[1]);
                Ok(now != start, a[1] + ": written");
            }
            L13oFrom(start); L13.TestSync();
            L13.TestPut("controls", "Mouse speed", 18);
            Eq(L13oWithout(start, "sensitivity_x", "sensitivity_y"), L13oWithout(File.ReadAllText(IniPath), "sensitivity_x", "sensitivity_y"), "mouse speed: nothing else");
            Eq(18, SensX, "its value"); Eq(18, SensY, "up and down in the file's own share");
        }

        // the old window opened and closed
        [Test] static void L13_Old_ItsWindowStillOpens()
        {
            string start = L13oIni(true);
            string title = null;
            int n = 0;
            L13oWindow(delegate { title = Application.OpenForms[0].Text; n = Application.OpenForms[0].Controls.Count; });
            Eq(TITLE + " " + VERSION, title, "its title");
            Ok(n > 0, "its controls");
            Eq(L13oWithout(start, "game_dir"), L13oWithout(File.ReadAllText(IniPath), "game_dir"), "nothing changed, nothing lost (it writes the game it found)");
        }
    }
}
