// Terra Nova Plus - the launcher's window (1.2.13): the pages SAVES, REPORT A BUG and I HAVE THE CD, reached from Play,
// Settings, Help and the list of the game's folders. What they do is in Launcher13Copies.cs (the saves) and
// Launcher13Report.cs (the report's text); here is what is shown and asked.
//
// While the pages are only drawn (audit, Launcher13Check.cs) they show made-up saves and a made-up report: a picture of
// this window never holds the player's own, and the longest texts are looked at too.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

static partial class TNPlus
{
    static partial class L13
    {
        // ================================================================ a list, or a text, that is scrolled
        class Row
        {
            public string[] Cells;                   // (one: over the whole width)
            public bool Head, Dim;
            public object Of;                        // what it stands for: a slot, a copy, a save of a copy
        }

        class Rows : Drawn
        {
            public List<Row> Items = new List<Row>();
            public int[] Cols = { 0 };               // where each cell begins
            public int High = 25;
            public bool Reads;                       // a text: nothing is picked in it
            public string Empty = "";
            public event EventHandler Changed;
            int sel = -1, top, grab = -1;
            const int BAR = 10;
            public Rows() : base(true) { F = F12; Cursor = Cursors.Default; }

            public int Selected
            {
                get { return sel; }
                set
                {
                    value = Math.Max(-1, Math.Min(Items.Count - 1, value));
                    if (value >= 0) top = value < top ? value : value >= top + Fits ? value - Fits + 1 : top;
                    bool other = value != sel;
                    sel = value;
                    Invalidate();
                    if (other && Changed != null) Changed(this, EventArgs.Empty);
                }
            }
            public object Picked { get { return sel >= 0 ? Items[sel].Of : null; } }
            int Fits { get { return Math.Max(1, (int)(H / High + 0.1f)); } }   // (at 125 and 150 % its height is rounded)
            public int Last { get { return Math.Max(0, Items.Count - Fits); } }
            public void Fill(List<Row> rows, bool keepPlace)
            {
                Items = rows;
                sel = -1;
                top = keepPlace ? Math.Min(top, Last) : 0;
                Invalidate();
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
            void Roll(int by) { int to = Math.Max(0, Math.Min(Last, top + by)); if (to != top) { top = to; Invalidate(); } }

            protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.PageUp || k == Keys.PageDown || k == Keys.Home || k == Keys.End || base.IsInputKey(k); }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                int by = e.KeyCode == Keys.Up ? -1 : e.KeyCode == Keys.Down ? 1 : e.KeyCode == Keys.PageUp ? -Fits : e.KeyCode == Keys.PageDown ? Fits : e.KeyCode == Keys.Home ? -Items.Count : e.KeyCode == Keys.End ? Items.Count : 0;
                if (by == 0) return;
                e.Handled = true;
                if (Reads) Roll(by);
                else Selected = Math.Max(0, sel + by);
            }
            protected override void OnMouseWheel(MouseEventArgs e) { Roll(e.Delta > 0 ? -3 : 3); base.OnMouseWheel(e); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                if (Last > 0 && e.X / K >= W - BAR) { grab = e.Y; Drag(e.Y); return; }
                int i = top + (int)(e.Y / K / High);
                if (!Reads && i < Items.Count) Selected = i;
            }
            protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (grab >= 0) Drag(e.Y); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); grab = -1; }
            void Drag(int y)
            {
                float thumb = Thumb;
                Roll((int)Math.Round((y / K - thumb / 2) / Math.Max(1, H - thumb) * Last) - top);
            }
            float Thumb { get { return Math.Max(24, H * Fits / Math.Max(1, Items.Count)); } }

            protected override void Draw(Graphics g)
            {
                float right = W - (Last > 0 ? BAR + 4 : 2);
                if (Items.Count == 0) StrIn(g, Empty, F, CDim, new RectangleF(10, 0, W - 20, High), TFLeft);
                for (int i = top; i < Items.Count && i < top + Fits; i++)
                {
                    Row r = Items[i];
                    float y = (i - top) * High;
                    if (i == sel) Plate(g, new RectangleF(0, y, right, High - 1), 4, Color.FromArgb(30, 62, 56), Color.Empty);
                    else if (r.Head) Plate(g, new RectangleF(0, y, right, High - 1), 4, CPanel, Color.Empty);
                    Color ink = i == sel ? Color.White : r.Head ? CYellow : r.Dim ? CDim : CText;
                    for (int c = 0; c < r.Cells.Length; c++)
                    {
                        float x = r.Cells.Length == 1 ? (Reads ? 4 : 10) : Cols[c], to = c + 1 < r.Cells.Length ? Cols[c + 1] - 8 : right - 4;
                        Rectangle box = Rectangle.FromLTRB(S(x), S(y), S(to), S(y + High - 1));
                        // (names are the player's own, of any length: cut with dots, whole in the line under the list. Ours never)
                        if (audit != null && (Reads || r.Head)) AuditIn(g, r.Cells[c], F, box, TFLeft);
                        TextRenderer.DrawText(g, r.Cells[c], F, box, ink, TFLeft);
                    }
                }
                if (Last > 0)
                {
                    float h = Thumb;
                    Plate(g, new RectangleF(W - BAR, 0, 7, H - 1), 3.5f, CPanel, Color.Empty);
                    Plate(g, new RectangleF(W - BAR, (H - 1 - h) * top / Last, 7, h), 3.5f, over || grab >= 0 ? CKnob : CButtonLine, Color.Empty);
                }
                Ring(g, new RectangleF(0.5f, 0.5f, W - 1, H - 1), 4);
            }
        }

        // ================================================================ SAVES
        static readonly int[] SAVE_COLS = { 10, 32, 216, 432 };   // slot, name, mission, date
        static Seg savesView;
        static Rows savesList;
        static Txt savesSaid;
        static Btn copyAllBtn, freeBtn, putOneBtn, putAllBtn;

        static void SavesPage(Surface p)
        {
            SubPage(p, T("SAVES", "SAUVEGARDES"));
            savesView = new Seg { Items = new[] { T("In the game", "Dans le jeu"), T("Copies", "Copies") }, Bounds = new Rectangle(18, 54, 10, 24) };
            savesView.Fit(PAGE_W);
            savesView.Left = 18;
            savesView.Changed += delegate { SavesFill(null, CText, false); };
            p.Controls.Add(savesView);
            int x = savesView.Right + 14;
            Words(p, T("Every save is copied before each game started here.", "Chaque sauvegarde est copi\u00e9e avant une partie lanc\u00e9e d'ici."), F11, CSoft, x, 54, PAGE_W - 18 - x, 24);

            Surface c = new Surface(18, 88, CARD_W, 262);
            c.Look = delegate(Graphics g) {
                Plate(g, new RectangleF(0.5f, 0.5f, CARD_W - 1, 261), 7, CCard, CLine);
                string[] heads = { "", T("NAME", "NOM"), "MISSION", T("SAVED", "SAUVEGARD\u00c9E") };
                for (int i = 1; i < heads.Length; i++) Spaced(g, heads[i], F10b, CDim, 6 + SAVE_COLS[i], 10, 1f);
            };
            p.Controls.Add(c);
            savesList = new Rows { Cols = SAVE_COLS, Bounds = new Rectangle(6, 30, CARD_W - 12, 225) };
            savesList.Changed += delegate { SavesPick(); };
            c.Controls.Add(savesList);

            savesSaid = Words(p, "", F13, CText, 18, 358, CARD_W, 52, true);
            List<Btn> game = ButtonRow(p, 18, 418, 30, T("Copy all now", "Tout copier maintenant"), (Action)CopyNow, T("Empty this slot", "Lib\u00e9rer cet emplacement"), (Action)FreeNow);
            copyAllBtn = game[0]; freeBtn = game[1];
            List<Btn> back = ButtonRow(p, 18, 418, 30, T("Put this save back", "Remettre cette sauvegarde"), (Action)delegate { PutNow(false); }, T("Put the whole copy back", "Remettre toute la copie"), (Action)delegate { PutNow(true); });
            putOneBtn = back[0]; putAllBtn = back[1];
            string open = T("Open the folder", "Ouvrir le dossier");
            int w = WidthOf(open, F12, 26);
            Button(p, open, PAGE_W - 18 - w, 418, w, 30, OpenCopies);
            Words(p, T("The copies are in \"save backups\", beside TNPlus.exe. Terra Nova Plus never deletes one.", "Les copies sont dans \u00ab save backups \u00bb, \u00e0 c\u00f4t\u00e9 de TNPlus.exe. Terra Nova Plus n'en supprime jamais."),
                F11, CSoft, 18, 458, CARD_W, 30, true);
        }

        // each time the page is opened
        static void SavesShown()
        {
            savesView.Selected = 0;
            SavesFill(null, CText, false);
        }

        static bool InCopies { get { return savesView.Selected == 1; } }

        // the list read again, and what to say under it (null: the page's own words)
        static void SavesFill(string say, Color ink, bool keepPlace)
        {
            string dir = audit != null ? "" : SavesDir(), why = null;
            List<Row> l = new List<Row>();
            Put(copyAllBtn, !InCopies); Put(freeBtn, !InCopies);
            Put(putOneBtn, InCopies); Put(putAllBtn, InCopies);
            copyAllBtn.Enabled = dir != null;
            savesList.Empty = dir == null && !InCopies ? T("The game's folder is not known yet: click Change on the Play page.", "Le dossier du jeu n'est pas encore connu : clique sur Changer dans la page Jouer.") : T("No copy yet.", "Pas encore de copie.");
            try
            {
                if (InCopies)
                    foreach (Copy c in audit != null ? MadeUpCopies() : AllCopies(dir))
                    {
                        l.Add(new Row { Head = true, Of = c, Cells = new[] { Day(c.Made) + "    " + WhyOf(c) + (c.Here ? "" : T(", another copy of the game", ", une autre copie du jeu")) } });
                        foreach (Save s in c.Saves) l.Add(Line(s, s.Slot));
                    }
                else if (dir != null)
                {
                    List<Save> saves = audit != null ? MadeUpSaves() : ReadSaves(dir, out why);
                    for (int slot = 1; slot <= 9; slot++) l.Add(Line(saves.Find(s => s.Slot == slot) ?? (audit == null ? Hollow(dir, slot) : null), slot));
                }
            }
            catch (Exception e) { why = Reason(e); }
            savesSaid.Text = say ?? (why != null ? T("Not everything can be read: ", "Tout n'a pas pu \u00eatre lu : ") + why + "."
                : InCopies ? T("Pick a save, or the yellow line of a copy to put all of it back. What is in the game is copied first.", "Choisis une sauvegarde, ou la ligne jaune d'une copie pour tout remettre. Ce qui est dans le jeu est copi\u00e9 d'abord.")
                : T("The nine saves of the game. Pick one to see it whole, or to empty its slot.", "Les neuf sauvegardes du jeu. Choisis-en une pour la voir en entier, ou pour lib\u00e9rer son emplacement."));
            savesSaid.Ink = say == null && why != null ? CRed : ink;
            savesFilling = true;
            savesList.Fill(l, keepPlace);
            savesFilling = false;
        }
        static bool savesFilling;

        // a file of 0 bytes (the disk was full, or the power went, during a save): no save, but the slot is not free either
        static Save Hollow(string dir, int slot)
        {
            FileInfo f = new FileInfo(SaveFile(dir, slot));
            return f.Exists && f.Length == 0 ? new Save { Slot = slot, At = f.FullName, Date = f.LastWriteTimeUtc, Bytes = new byte[0] } : null;
        }
        static bool IsHollow(Save s) { return s.Bytes != null && s.Bytes.Length == 0; }

        static Row Line(Save s, int slot)
        {
            if (s == null) return new Row { Dim = true, Cells = new[] { slot.ToString(), T("(empty)", "(vide)"), "", "" } };
            if (!s.Whole) return new Row { Dim = true, Of = s, Cells = new[] { slot.ToString(), IsHollow(s) ? T("(a file with nothing in it)", "(fichier vide)") : T("(can't be read)", "(illisible)"), "", s.Date == DateTime.MinValue ? "" : Day(s.Date.ToLocalTime()) } };
            return new Row { Of = s, Cells = new[] { slot.ToString(), s.Name != "" ? s.Name : T("(no name)", "(sans nom)"), MissionOf(s), Day(s.Date.ToLocalTime()) } };
        }

        static string MissionOf(Save s)
        {
            if (s.Mission == 0) return "";
            string dir = audit != null ? null : SavesDir(), own = audit != null ? "OPERATION NID D'AIGLE" : "";
            if (dir != null && dir != namesOf) { namesOf = dir; saveNames = MissionNames(Path.GetDirectoryName(dir)); }
            if (dir != null && s.Miss > 0 && s.Miss <= saveNames.Length) own = saveNames[s.Miss - 1].Trim();
            return s.Mission.ToString("00") + (own != "" ? "  " + Titled(own) : "");
        }
        static string namesOf;                       // (the folder whose missions are named)
        static string[] saveNames = new string[0];

        static string Day(DateTime d) { return d.ToString(T("yyyy-MM-dd HH:mm", "dd/MM/yyyy HH:mm"), CultureInfo.InvariantCulture); }

        static string WhyOf(Copy c)
        {
            return c.At == null ? T("saves that had changed, or a slot emptied", "sauvegardes chang\u00e9es, ou emplacement lib\u00e9r\u00e9")
                : c.Why == BY_HAND ? T("all the saves, copied by you", "toutes les sauvegardes, copi\u00e9es par toi")
                : c.Why == BEFORE ? T("all the saves, before one was put back", "toutes les sauvegardes, avant une remise en place")
                : c.Why.StartsWith(AT_VERSION) ? T("all the saves, first start of ", "toutes les sauvegardes, 1er lancement de la ") + c.Why.Substring(AT_VERSION.Length)
                : T("all the saves", "toutes les sauvegardes");
        }

        // a line was picked: what can be done with it, and its texts whole
        static void SavesPick()
        {
            Save s = savesList.Picked as Save;
            Copy c = savesList.Picked as Copy;
            freeBtn.Enabled = s != null;
            putOneBtn.Enabled = s != null && s.Whole;
            putAllBtn.Enabled = c != null || s != null;
            if (savesFilling || (s == null && c == null)) return;
            savesSaid.Ink = CText;
            string m = s != null ? MissionOf(s).Replace("  ", " ") : "";
            savesSaid.Text = s != null && IsHollow(s) ? T("This file holds nothing (0 bytes): a save that was cut short. Empty the slot to use it again.", "Ce fichier ne contient rien (0 octet) : une sauvegarde interrompue. Lib\u00e8re l'emplacement pour t'en resservir.")
                : c != null ? WhyOf(c) + ", " + Day(c.Made) + (c.Here ? "" : "\r\n" + Middle(c.Game, 75))
                : !s.Whole ? T("This file can't be read as a save.", "Ce fichier ne se lit pas comme une sauvegarde.")
                : T("Slot ", "Emplacement ") + s.Slot + T(": ", " : ") + (s.Name != "" ? s.Name : T("(no name)", "(sans nom)")) + (m != "" ? ", mission " + m : "") + ", " + Day(s.Date.ToLocalTime());
        }

        // the copy that holds the line picked: its own yellow line, or the one above
        static Copy PickedCopy()
        {
            for (int i = savesList.Selected; i >= 0; i--) { Copy c = savesList.Items[i].Of as Copy; if (c != null) return c; }
            return null;
        }

        static void CopyNow()
        {
            string set, why, dir = SavesDir();
            int n;
            bool fresh;
            if (dir == null) return;
            bool all = CopyAll(dir, BY_HAND, out set, out n, out fresh, out why);
            string where = set != null ? Path.GetFileName(set) : "";
            SavesFill(!all && set == null ? T("Not copied: ", "Pas copi\u00e9 : ") + why + T(". Your saves are as they were.", ". Tes sauvegardes sont comme avant.")
                : !all ? T("Copied, but not everything: ", "Copi\u00e9, mais pas tout : ") + why + "."
                : n == 0 ? T("There is no save to copy yet.", "Il n'y a pas encore de sauvegarde \u00e0 copier.")
                : fresh ? T("Copied: ", "Copi\u00e9 : ") + Count(n) + T(", in \"save backups\\", ", dans \u00ab save backups\\") + where + T("\".", " \u00bb.")
                : T("Nothing has changed since the last copy (", "Rien n'a chang\u00e9 depuis la derni\u00e8re copie (") + where + T("): no new one was needed.", ") : pas besoin d'une nouvelle."),
                !all ? CRed : n > 0 ? CGreen : CText, true);
        }

        static string Count(int n) { return n == 1 ? T("1 save", "1 sauvegarde") : n + T(" saves", " sauvegardes"); }

        // (the checks replace these two: no question opens there, and no DOSBox of the player's counts)
        static Func<string, string, string, string, bool> asks = Ask;
        static Func<bool> dosRuns = AnyDosBox;

        // any DOSBox, whatever its name (GOG's 1.08 build and a game played from its CD have another than Steam's)
        static bool AnyDosBox()
        {
            bool any = false;
            foreach (Process p in Process.GetProcesses())
                using (p) try { any |= p.ProcessName.IndexOf("dosbox", StringComparison.OrdinalIgnoreCase) >= 0; } catch { }   // (it has just ended)
            return any;
        }

        // a game that runs has read its saves already, and may write one at any moment
        static bool GameHolds()
        {
            if (state == State.Idle && !dosRuns()) return false;
            savesSaid.Ink = CRed;
            savesSaid.Text = T("Close the game first: it could save at the same moment.", "Ferme d'abord le jeu : il pourrait sauvegarder au m\u00eame moment.");
            return true;
        }

        static void FreeNow()
        {
            Save s = savesList.Picked as Save;
            string dir = SavesDir();
            if (s == null || dir == null || GameHolds()) return;
            if (!asks(T("Empty this slot", "Lib\u00e9rer cet emplacement"), FreeAsks(s), T("Empty the slot", "Lib\u00e9rer"), T("Cancel", "Annuler"))) return;
            string why = FreeSlot(dir, s.Slot);
            SavesFill(why ?? (IsHollow(s) ? T("Slot " + s.Slot + " is empty.", "L'emplacement " + s.Slot + " est libre.") : T("Slot " + s.Slot + " is empty. Its save is in Copies.", "L'emplacement " + s.Slot + " est libre. Sa sauvegarde est dans Copies.")), why != null ? CRed : CGreen, true);
        }

        static string FreeAsks(Save s)
        {
            if (IsHollow(s)) return T("The file of slot " + s.Slot + " holds nothing (0 bytes). Take it away?", "Le fichier de l'emplacement " + s.Slot + " ne contient rien (0 octet). L'enlever ?");
            return T("Take the save of slot " + s.Slot + " out of the game?", "Sortir du jeu la sauvegarde de l'emplacement " + s.Slot + " ?") + (s.Name != "" ? "\r\n" + s.Name : "") +
                T("\r\nIt goes to the copies, where you can put it back at any time.", "\r\nElle va dans les copies, d'o\u00f9 tu peux la remettre quand tu veux.");
        }

        static void PutNow(bool all)
        {
            Copy c = PickedCopy();
            Save one = savesList.Picked as Save;
            string dir = SavesDir();
            if (c == null || (!all && one == null)) return;
            if (dir == null) { SavesFill(T("The game's folder is not known yet: click Change on the Play page.", "Le dossier du jeu n'est pas encore connu : clique sur Changer dans la page Jouer."), CRed, true); return; }
            if (GameHolds()) return;
            List<Save> what = all ? c.Saves : new List<Save> { one };
            if (!asks(all ?T("Put the whole copy back", "Remettre toute la copie") : T("Put this save back", "Remettre cette sauvegarde"), PutAsks(c, what), T("Put back", "Remettre"), T("Cancel", "Annuler"))) return;
            int n;
            string kept, why = PutBack(dir, what, out n, out kept);
            SavesFill(why ?? (n == 0 ? T("Already in the game, exactly as in this copy.", "D\u00e9j\u00e0 dans le jeu, exactement comme dans cette copie.")
                : T("Put back: ", "Remis : ") + Count(n) + "." + (kept != null ? T(" What was there is in the copy ", " Ce qui y \u00e9tait est dans la copie ") + Path.GetFileName(kept) + "." : "")),
                why != null ? CRed : n > 0 ? CGreen : CText, true);
        }

        static string PutAsks(Copy c, List<Save> what)
        {
            string slots = string.Join(", ", what.ConvertAll(s => s.Slot.ToString()).ToArray());
            return (what.Count == 1 ? T("Put this save back into slot ", "Remettre cette sauvegarde dans l'emplacement ") : T("Put these saves back into the slots ", "Remettre ces sauvegardes dans les emplacements ")) + slots + T("?", "\u00a0?") +
                (c.Here ? "" : T("\r\nThey come from another copy of the game: ", "\r\nElles viennent d'une autre copie du jeu : ") + Middle(c.Game, 100)) +
                T("\r\nWhat is there now is copied first. The other slots are not touched.", "\r\nCe qui s'y trouve est copi\u00e9 d'abord. Les autres emplacements ne changent pas.");
        }

        static void OpenCopies()
        {
            try { Directory.CreateDirectory(BackupDir); }
            catch (Exception e) { savesSaid.Ink = CRed; savesSaid.Text = Reason(e); return; }
            Open(BackupDir);
        }

        // (the pictures' own: nobody's saves)
        static List<Save> MadeUpSaves()
        {
            DateTime d = new DateTime(2026, 12, 20, 21, 14, 0, DateTimeKind.Local);
            Func<int, string, int, int, Save> one = (slot, name, mission, h) => new Save { Slot = slot, Name = name, Mission = mission, Miss = 0, Whole = name != null, Date = d.AddHours(h).ToUniversalTime() };
            return new List<Save> { one(1, "Base camp", 3, 0), one(2, "Avant la grotte", 7, 26), one(3, "TNPLUS Mission 12", 12, 49), one(5, null, 0, 60), one(6, "WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW", 21, 71), one(9, "Last night", 24, 98) };
        }

        static List<Copy> MadeUpCopies()
        {
            DateTime d = new DateTime(2026, 12, 27, 3, 10, 22);
            Func<string, string, bool, int, Copy> one = (at, why, here, days) => new Copy { At = at, Why = why, Here = here, Made = d.AddDays(-days), Game = @"D:\Games\Terra Nova (CD copy)\TNOVA", Saves = MadeUpSaves().FindAll(s => at != null || s.Slot == 2) };
            return new List<Copy> { one("x", BY_HAND, true, 0), one(null, "", true, 1), one("x", BEFORE, false, 2), one("x", AT_VERSION + VERSION, false, 3), one("x", "", false, 4) };
        }

        // ================================================================ REPORT A BUG
        static Rows bugText;
        static string bugIs = "";                    // (exactly what is shown, and copied)

        static void BugPage(Surface p)
        {
            int y = SubPage(p, T("REPORT A BUG", "SIGNALER UN BUG"));
            y = Lines(p, y - 4, T("Copy this text, open GitHub, paste it there and say what happened. Nothing is sent by itself.", "Copie ce texte, ouvre GitHub, colle-le et dis ce qui s'est pass\u00e9. Rien n'est envoy\u00e9 tout seul."),
                T("Your Windows name and your folders are taken out of it. No save is in it.", "Ton nom Windows et tes dossiers en sont retir\u00e9s. Aucune sauvegarde n'y est."));
            int h = 420 - y;
            Surface c = new Surface(18, y, CARD_W, h);
            c.Look = delegate(Graphics g) { Plate(g, new RectangleF(0.5f, 0.5f, CARD_W - 1, h - 1), 7, CCard, CLine); };
            p.Controls.Add(c);
            bugText = new Rows { Reads = true, High = 17, F = F11, Bounds = new Rectangle(8, 8, CARD_W - 16, (h - 16) / 17 * 17) };
            c.Controls.Add(bugText);
            Txt said = Words(p, "", F12, CGreen, 18, 466, CARD_W, 22);
            List<Btn> l = ButtonRow(p, 18, 430, 30, T("Copy the text", "Copier le texte"), (Action)delegate {
                bool ok = toClipboard(bugIs);
                said.Ink = ok ? CGreen : CRed;
                said.Text = ok ? T("Copied. Now open GitHub and paste it with Ctrl + V.", "Copi\u00e9. Ouvre GitHub et colle-le avec Ctrl + V.") : T("Not copied: another program holds the clipboard. Try again.", "Pas copi\u00e9 : un autre programme occupe le presse-papiers. R\u00e9essaie.");
            }, T("Open GitHub", "Ouvrir GitHub"), (Action)delegate { Open(BUG_URL); });
            l[0].Fill = l[0].Line = CYellow;
            l[0].Ink = CInk;
            // put together each time the page is opened
            bool was = false;
            syncs.Add(delegate {
                bool here = now != null && now.At == p;
                if (here && !was)
                {
                    said.Text = "";
                    bugIs = audit != null ? BUG_SAMPLE : ReportText();
                    bugText.Fill(Wrapped(bugIs, F11, CARD_W - 16 - 24), false);
                }
                was = here;
            });
        }
        const string BUG_SAMPLE = "What happened: \r\nWhich mission, and what I was doing: \r\n\r\n```\r\nTerra Nova Plus 1.2.13\r\nWindows: 11 (build 26100), 64-bit\r\nGraphics: NVIDIA GeForce GTX 1060 6GB, driver 32.0.15.6094; Intel(R) UHD Graphics 630, driver 31.0.101.2125; one more card, to see a line that is too long\r\n" +
            "Screens: 1920 x 1080 (main), scale 125 %\r\nGame: STEAM, English\r\nDOSBox: 0.82.2\r\nSaves: 6 of 9\r\nAWE32 ROM: no\r\n\r\nTNPlus.ini\r\ndisplay = HD\r\nwidescreen = 2\r\nterrain_detail = SHARPER\r\n\r\nLast game, 2026-12-20 21:14\r\nGame folder: <game>\r\n" +
            "WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW\r\n```\r\n";

        // a text in lines no longer than that, cut at a space when there is one
        static List<Row> Wrapped(string text, Font f, float w)
        {
            List<Row> l = new List<Row>();
            using (Bitmap b = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(b))
                foreach (string whole in text.TrimEnd().Replace("\r", "").Split('\n'))
                {
                    string s = whole.Replace("\t", "    ");
                    while (true)
                    {
                        int n = s.Length;
                        if (n > 0 && StrW(g, s, f) > w)
                        {
                            int lo = 1, hi = n;
                            while (lo < hi) { int m = (lo + hi + 1) / 2; if (StrW(g, s.Substring(0, m), f) <= w) lo = m; else hi = m - 1; }
                            int space = s.LastIndexOf(' ', lo - 1);
                            n = space > lo / 2 ? space + 1 : lo;
                        }
                        l.Add(new Row { Cells = new[] { s.Substring(0, n) } });
                        if (n >= s.Length) break;
                        s = s.Substring(n);
                    }
                }
            return l;
        }

        // ================================================================ I HAVE THE CD
        // Uplink 2.8 makes, from the player's own CD, a copy laid out as Steam's (Set up a CD copy): this program takes it as it is
        static void CdPage(Surface p)
        {
            int y = SubPage(p, T("I HAVE THE CD", "J'AI LE CD"));
            y = Lines(p, y, T("A game installed from the 1996 CD lacks the DOSBox that Terra Nova Plus works with. The launcher of Terra Nova Uplink can make a copy that has it, from your own CD. Your game and your CD are not changed.",
                "Un jeu install\u00e9 depuis le CD de 1996 n'a pas le DOSBox avec lequel Terra Nova Plus marche. Le lanceur de Terra Nova Uplink sait en faire une copie qui l'a, \u00e0 partir de ton CD. Ton jeu et ton CD ne changent pas."));
            string[] steps = {
                T("Get ready: the game installed from its CD, the CD or an image of it, and DOSBox Staging 0.82 or later. An English CD in version 1.08 also needs the 1.09 patch.",
                    "Pr\u00e9pare : le jeu install\u00e9 depuis son CD, le CD ou son image, et DOSBox Staging 0.82 ou plus r\u00e9cent. Un CD anglais en version 1.08 a aussi besoin du patch 1.09."),
                T("Get Terra Nova Uplink and open its launcher. At the top, click Change, then \"Set up a copy from your own CD\".", "Prends Terra Nova Uplink et ouvre son lanceur. En haut, clique sur Change, puis \u00ab Set up a copy from your own CD \u00bb."),
                T("Fill in its five lines: your game, its version, DOSBox Staging, your CD, and where the copy goes. It takes a few minutes.", "Remplis ses cinq lignes : ton jeu, sa version, DOSBox Staging, ton CD, et o\u00f9 mettre la copie. \u00c7a prend quelques minutes."),
                T("Come back here and click \"Choose the copy\": pick the new folder, \"Terra Nova (CD copy)\". Your saves are in it.", "Reviens ici et clique sur \u00ab Choisir la copie \u00bb : prends le nouveau dossier, \u00ab Terra Nova (CD copy)\u00a0\u00bb. Tes sauvegardes y sont.") };
            using (Bitmap b = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(b))
                for (int i = 0; i < steps.Length; i++)
                {
                    int h = (int)Math.Ceiling(WrapH(g, steps[i], F13, PAGE_W - 18 - 44)) + 1;
                    Words(p, (i + 1).ToString(), F17b, CYellow, 20, y - 3, 18, 24);
                    Words(p, steps[i], F13, CText, 44, y, PAGE_W - 18 - 44, h, true);
                    y += Math.Max(h, 21) + 10;
                }
            y += 4;
            List<Btn> l = ButtonRow(p, 18, y, 30, T("Choose the copy", "Choisir la copie"), (Action)delegate {
                if (state != State.Idle) return;
                string was = GameDir;
                PickGame();
                if (GameDir != was) Go("play");
            }, "Terra Nova Uplink", (Action)delegate { Open("https://github.com/skw-1337/terra-nova-uplink/releases/latest"); },
                "DOSBox Staging", (Action)delegate { Open("https://www.dosbox-staging.org/download/windows/"); },
                T("1.09 patch", "Patch 1.09"), (Action)delegate { Open("https://www.patches-scrolls.de/patch/4169/7/"); });
            l[0].Fill = l[0].Line = CYellow;
            l[0].Ink = CInk;
            syncs.Add(delegate { l[0].Enabled = state == State.Idle; });
            Words(p, T("The three others open a page in your browser. Nothing is downloaded by itself.", "Les trois autres ouvrent une page dans ton navigateur. Rien n'est t\u00e9l\u00e9charg\u00e9 tout seul."), F11, CSoft, 18, y + 38, CARD_W, 18);
        }

        // ================================================================ their own check (Launcher13Check.cs, SelfTest)
        // what the pages show besides their first look: the copies, a line picked, every answer and question. Pictures of
        // the copies and of a question into dir (null: none). How many
        static int AuditTools(string dir, string end)
        {
            int n = 0;
            Action<string> look = delegate(string said) { if (said != null) savesSaid.Text = said; foreach (Drawn d in All(Find("saves").At)) DrawOnly(d); };
            Go("play"); Go("saves");
            if (savesList.Last > 0) AuditSay("the nine slots don't fit");
            for (int i = 0; i < savesList.Items.Count; i++) { savesList.Selected = i; look(null); }
            string disk = T("Windows refuses access", "Windows refuse l'acc\u00e8s"), same = T(" Your saves are as they were.", " Tes sauvegardes sont comme avant.");
            foreach (string s in new[] { T("Copied: ", "Copi\u00e9 : ") + Count(9) + T(", in \"save backups\\", ", dans \u00ab save backups\\") + "2026-12-27 03-10-22" + T("\".", " \u00bb."),
                T("Nothing has changed since the last copy (", "Rien n'a chang\u00e9 depuis la derni\u00e8re copie (") + "2026-12-27 03-10-22" + T("): no new one was needed.", ") : pas besoin d'une nouvelle."),
                T("Close the game first: it could save at the same moment.", "Ferme d'abord le jeu : il pourrait sauvegarder au m\u00eame moment."),
                T("Nothing was put back: the saves that are there could not be copied first (", "Rien n'a \u00e9t\u00e9 remis : celles qui y sont n'ont pas pu \u00eatre copi\u00e9es d'abord (") + "SAVE03.RES: " + disk + ")." + same,
                T("Not put back: ", "Pas remis : ") + disk + "." + T(" Some slots were changed all the same: your own saves are in the copy just made.", " Certains emplacements ont quand m\u00eame chang\u00e9 : tes sauvegardes sont dans la copie qui vient d'\u00eatre faite."),
                T("The slot was not emptied: ", "L'emplacement n'a pas \u00e9t\u00e9 lib\u00e9r\u00e9 : ") + disk + T(". Your save is still there.", ". Ta sauvegarde y est toujours.") }) look(s);
            savesView.Selected = 1;
            for (int i = 0; i < savesList.Items.Count; i++) { savesList.Selected = i; look(null); }
            AuditPlaces(Find("saves").At);
            savesList.Selected = 0; savesList.Selected = 2;   // (from the top of the list)
            if (dir != null) using (Bitmap b = Shot("saves")) { b.Save(Path.Combine(dir, "saves_copies" + end), ImageFormat.Png); n++; }
            List<Copy> l = MadeUpCopies();
            foreach (string q in new[] { PutAsks(l[3], l[3].Saves), PutAsks(l[0], l[1].Saves), FreeAsks(l[0].Saves[0]) })
                using (Surface s = AskFace(q, T("Put back", "Remettre"), T("Cancel", "Annuler"), delegate { }))
                {
                    AuditPlaces(s);
                    foreach (Drawn d in All(s)) DrawOnly(d);
                    if (dir == null || q != PutAsks(l[3], l[3].Saves)) continue;
                    using (Bitmap b = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppRgb))
                    {
                        using (Graphics g = Graphics.FromImage(b)) DrawTree(s, g, 0, 0);
                        b.Save(Path.Combine(dir, "saves_question" + end), ImageFormat.Png);
                        n++;
                    }
                }
            foreach (Drawn d in All(Find("bug").At)) DrawOnly(d);
            return n;
        }
    }
}
