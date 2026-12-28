// Terra Nova Plus - the text of "Report a bug" (1.2.13): what helps to find a bug, put together and shown to the player, who
// copies it. Nothing is sent from here and no file is made. As in Terra Nova Uplink's report, nothing personal is left in
// it: no folder of this PC, no name of the Windows account nor of the PC, no e-mail address, no long number (Scrub).
// It is written in English for whoever reads it; only the two lines to fill in are in the player's language.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

static partial class TNPlus
{
    static partial class L13
    {
        const string BUG_URL = "https://github.com/skw-1337/terra-nova-plus/issues/new";
        const int LOG_LINES = 60;                    // (the end of the last game's log)

        internal static string ReportText()
        {
            StringBuilder s = new StringBuilder();
            s.AppendLine(T("What happened: ", "Ce qui s'est pass\u00e9 : "));
            s.AppendLine(T("Which mission, and what I was doing: ", "Quelle mission, et ce que je faisais : "));
            s.AppendLine();
            s.AppendLine("```");                    // (GitHub: what follows is shown as it is)
            s.AppendLine(TITLE + " " + VERSION);
            Say(s, "Windows", WindowsName);
            Say(s, "Graphics", Cards);
            Say(s, "Screens", delegate {
                List<string> l = new List<string>();
                foreach (Screen m in Screen.AllScreens) l.Add(m.Bounds.Width + " x " + m.Bounds.Height + (m.Primary ? " (main)" : ""));
                return string.Join(", ", l.ToArray()) + ", scale " + Math.Round(DpiGdi * 100 / 96f) + " %";
            });
            Say(s, "Game", delegate {
                if (GameDir == "") return GameDirSet != "" ? "the folder in TNPlus.ini can't be used" : oldGogDir != "" ? "GOG's 1.08 build only" : "not found";
                string lang = ExeLanguage(GameDir), why;
                return InstallKind(GameDir) + ", " + (lang != "" ? lang : "unknown version") + (HdAvailable(out why) ? "" : ", no HD (" + why + ")");
            });
            Say(s, "DOSBox", delegate {
                string f = Path.Combine(GameDir, "_DOSBOX", "dosbox-staging.exe");
                return GameDir != "" && File.Exists(f) ? FileVersionInfo.GetVersionInfo(f).ProductVersion : "-";
            });
            Say(s, "Saves", delegate { string why, dir = SavesDir(); return dir == null ? "-" : ReadSaves(dir, out why).Count + " of 9" + (why != null ? ", one can't be read" : ""); });
            Say(s, "AWE32 ROM", delegate { return AweRom() != null ? "yes" : "no"; });
            s.AppendLine();
            s.AppendLine("TNPlus.ini");
            try { foreach (string l in SettingLines(File.ReadAllLines(IniPath))) s.AppendLine(l); }
            catch (Exception e) { s.AppendLine("(" + e.GetType().Name + ")"); }
            s.AppendLine();
            string log = Path.Combine(ExeDir, LOG);
            try
            {
                if (!File.Exists(log)) s.AppendLine("No game started from this window yet.");
                else
                {
                    string[] l;
                    using (StreamReader r = new StreamReader(new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                        l = r.ReadToEnd().TrimEnd().Replace("\r", "").Replace("```", "'''").Split('\n');
                    s.AppendLine("Last game, " + File.GetLastWriteTime(log).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture));
                    if (l.Length > LOG_LINES) s.AppendLine("(" + (l.Length - LOG_LINES) + " lines before)");
                    for (int i = Math.Max(0, l.Length - LOG_LINES); i < l.Length; i++) s.AppendLine(l[i]);
                }
            }
            catch (Exception e) { s.AppendLine("Last game: (" + e.GetType().Name + ")"); }
            s.AppendLine("```");
            return Scrub(s.ToString(), Environment.UserName, Environment.MachineName);
        }

        // one line; what can't be known is said so, and stops nothing
        static void Say(StringBuilder s, string what, Func<string> how)
        {
            string v;
            try { v = how(); } catch (Exception e) { v = "(" + e.GetType().Name + ")"; }
            s.AppendLine(what + ": " + v);
        }

        static string WindowsName()
        {
            Version v = Environment.OSVersion.Version;
            return (v.Major == 10 ? (v.Build >= 22000 ? "11" : "10") : v.Major + "." + v.Minor) + " (build " + v.Build + ")" + (Environment.Is64BitOperatingSystem ? ", 64-bit" : "");
        }

        // the graphics cards and their drivers, as Windows keeps them
        static string Cards()
        {
            List<string> l = new List<string>();
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                if (k != null)
                    foreach (string n in k.GetSubKeyNames())
                    {
                        if (!Regex.IsMatch(n, @"^\d{4}$")) continue;   // (the others are closed to a normal account)
                        using (RegistryKey c = k.OpenSubKey(n))
                        {
                            string name = c != null ? c.GetValue("DriverDesc") as string : null;
                            if (name != null && !l.Contains(name = name + ", driver " + c.GetValue("DriverVersion"))) l.Add(name);
                        }
                    }
            return l.Count > 0 ? string.Join("; ", l.ToArray()) : "?";
        }

        // the ini without its own explanations and without the game's folder
        internal static List<string> SettingLines(string[] ini)
        {
            List<string> l = new List<string>();
            foreach (string line in ini)
            {
                string t = line.Trim();
                if (t != "" && !t.StartsWith(";") && !Regex.IsMatch(t, @"^game_dir\s*=", RegexOptions.IgnoreCase)) l.Add(t);
            }
            return l;
        }

        // a piece of a path (it stops where another path begins), and the names of files that say nothing of anybody
        const string BIT = @"(?:(?![a-z]:[\\/])[^\\/"":*?<>|\r\n])";
        static readonly Regex PATH = new Regex(@"(?:(?<![\p{L}\p{N}])[a-z]:|(?<![\\/:\w>])\\\\+" + BIT + @"+)[\\/]+(?:" + BIT + @"+[\\/]+)*(" + BIT + "*)", RegexOptions.IgnoreCase);
        static readonly Regex OUR_FILE = new Regex(@"^\S+?\.(?:exe|dll|bat|sh|conf|ini|cfg|res|sbk|mdi|sf2|raw|txt|log|tmp|new|iso|cue|img)(?![\p{L}\p{N}])", RegexOptions.IgnoreCase);

        // the folders of this PC, then the names. The game's folder and this program's keep what is inside them (<game>\TNOVA\TN.CFG);
        // any other path keeps the name of its file at most
        internal static string Scrub(string t, string user, string pc)
        {
            List<string[]> known = new List<string[]>();
            foreach (string[] k in new[] { new[] { GameDir, "<game>" }, new[] { GameDirSet, "<game>" }, new[] { oldGogDir, "<game>" }, new[] { ExeDir, "<Terra Nova Plus>" } })
                if (k[0] != null && k[0].TrimEnd('\\', '/').Length >= 4) known.Add(new[] { k[0].TrimEnd('\\', '/'), k[1] });
            known.Sort((a, b) => b[0].Length.CompareTo(a[0].Length));
            foreach (string[] k in known)
            {
                string[] bits = k[0].Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
                string find = string.Join(@"[\\/]+", Array.ConvertAll(bits, b => Regex.Escape(b)));
                t = Regex.Replace(t, (k[0].StartsWith("\\") ? @"[\\/]*" : "") + find + @"(?![^\\/""'<>|:*?\r\n,;)\s.])", k[1], RegexOptions.IgnoreCase);
            }
            t = PATH.Replace(t, delegate(Match m) {
                string last = m.Groups[1].Value;
                return OUR_FILE.IsMatch(last) ? "<folder>\\" + last : "<folder>";
            });
            t = Regex.Replace(t, @"[\p{L}\p{N}._%+-]+@[A-Za-z0-9-]+\.[A-Za-z0-9.-]+", "<e-mail>");
            foreach (string[] w in new[] { new[] { user, "<user>" }, new[] { pc, "<pc>" } })
                if (!string.IsNullOrEmpty(w[0]) && w[0].Length >= 2)
                    t = Regex.Replace(t, @"(?<![\p{L}\p{N}])" + Regex.Escape(w[0]) + @"(?![\p{L}\p{N}])", w[1], RegexOptions.IgnoreCase);
            return Regex.Replace(t, @"(?<![0-9a-fA-F.])\d{15,20}(?![0-9])", "<id>");   // (Steam's numbers)
        }

        // in the clipboard (the checks replace it: nothing goes there)
        static Func<string, bool> toClipboard = delegate(string s) { try { Clipboard.SetDataObject(s, true, 5, 100); return true; } catch { return false; } };
    }
}
