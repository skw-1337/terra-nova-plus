// Terra Nova Plus tests - the terrain crash guard (TNPlus.cs: RING_SIG, BestSig, TryRingGuard): the table of the game's
// terrain drawing routines found with its drawing loops, its empty entry (ring type 0) given the polygons' routine.
// Then what steady_ground puts in that table in HD 1280x720 (TryGroundFast, TNPlusGround.cs).
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

static partial class TNPlus
{
    internal static partial class Tests
    {
        // ================================================================== helpers (all named Ring*)
        const uint RingTable = 0x35C0E0, RingRings = 0x41EC20;
        // the game's table (English exe): no routine for type 0, then types 1 to 7
        static readonly uint[] RingGame = { 0, 0x2B2340, 0x2B2418, 0x2B2598, 0x2B24C0, 0x2B250C, 0x2B2584, 0x2B2690 };

        static void RingPut(FakeGame g, uint[] t)
        {
            for (int i = 0; i < t.Length; i++) g.PutUInt(RingTable + 4 * (uint)i, t[i]);
            haveRingDraw = true; aRingDraw = RingTable; ringGuardState = 0;
        }

        static void RingSame(FakeGame g, uint[] t, string what)
        {
            for (int i = 0; i < t.Length; i++) Eq(t[i], g.GetUInt(RingTable + 4 * (uint)i), what + ": entry " + i);
        }

        // ================================================================== the signature
        // the three drawing loops of the game, as they are in the English exe (each ends on a different "mov [esp+..],eax")
        [Test] static void Ring_SigFindsTheTableInEachLoop()
        {
            string[] tails = { "890424", "89442404", "89442404" };
            List<byte> code = new List<byte>(Bytes("9090"));
            foreach (string tail in tails)
            {
                code.AddRange(Bytes("31c08a471f39d0741c894424046bc00c8a80")); code.AddRange(BitConverter.GetBytes(RingRings));
                code.AddRange(Bytes("25ff0000008b0485")); code.AddRange(BitConverter.GetBytes(RingTable));
                code.AddRange(Bytes(tail)); code.AddRange(Bytes("c3909090"));
            }
            string mem = Latin1(code.ToArray());
            Eq(3, Sig(RING_SIG).Matches(mem).Count, "one match per loop");
            System.Text.RegularExpressions.Match m = BestSig(RING_SIG, mem);
            Ok(m != null, "found");
            Eq(RingRings, Cap(m, 1), "the rings of the camera being drawn");
            Eq(RingTable, Cap(m, 2), "the drawing routines");
        }

        [Test] static void Ring_SigNotInOtherCode()
        {
            // the same loop with another multiplier (imul eax,10) or without the "and eax,0xFF": not the terrain's
            string a = "6bc00a8a8020ec410025ff0000008b0485e0c0350089", b = "6bc00c8a8020ec41008b0485e0c0350089";
            Ok(BestSig(RING_SIG, Latin1(Bytes(a))) == null, "another multiplier");
            Ok(BestSig(RING_SIG, Latin1(Bytes(b))) == null, "no byte mask");
        }

        // ================================================================== the guard
        [Test] static void Ring_GuardGivesType0ThePolygonsRoutine()
        {
            using (FakeGame g = new FakeGame())
            {
                RingPut(g, RingGame);
                TryRingGuard();
                Eq(1, ringGuardState, "in place");
                uint[] want = (uint[])RingGame.Clone(); want[0] = RingGame[2];
                RingSame(g, want, "after the guard");
                // a second pass (the game seen again without having restarted): nothing changes
                ringGuardState = 0;
                TryRingGuard();
                Eq(1, ringGuardState, "already in place");
                RingSame(g, want, "second pass");
            }
        }

        // the display steady ground needs
        static bool[] Ring720(params bool[] v)
        {
            bool[] was = { OptHD, OptWide, OptWideTrue, OptHd720, OptWideAttach, OptSteadyGround };
            if (v.Length == 0) v = new bool[] { true, true, true, true, true, true };
            OptHD = v[0]; OptWide = v[1]; OptWideTrue = v[2]; OptHd720 = v[3]; OptWideAttach = v[4]; OptSteadyGround = v[5];
            return was;
        }

        [Test] static void Ring_SteadyGroundGivesEveryTypeTheNearRoutine()
        {
            bool[] was = Ring720();
            try
            {
                using (FakeGame g = new FakeGame())
                {
                    uint[] want = (uint[])RingGame.Clone(); want[0] = want[2] = RingGame[1];
                    RingPut(g, RingGame);
                    TryRingGuard();
                    Eq(1, ringGuardState, "in place");
                    RingSame(g, want, "steady ground");
                    ringGuardState = 0;
                    TryRingGuard();
                    Eq(1, ringGuardState, "second pass: the terrain may still adapt");
                    RingSame(g, want, "second pass");
                    // a game whose guard is already there (the tool started again): the ground follows
                    uint[] guarded = (uint[])RingGame.Clone(); guarded[0] = RingGame[2];
                    RingPut(g, guarded);
                    TryRingGuard();
                    Eq(1, ringGuardState, "over the guard");
                    RingSame(g, want, "over the guard");
                    // off, or in another display: the game's own routines, only the guard
                    OptSteadyGround = false;
                    RingPut(g, RingGame);
                    TryRingGuard();
                    RingSame(g, guarded, "steady_ground = 0");
                    OptSteadyGround = true; OptHd720 = false;
                    RingPut(g, RingGame);
                    TryRingGuard();
                    RingSame(g, guarded, "848x480");
                    OptWide = false;
                    RingPut(g, RingGame);
                    TryRingGuard();
                    RingSame(g, guarded, "640x400");
                    OptWide = OptHd720 = true; OptHD = false;
                    RingPut(g, RingGame);
                    TryRingGuard();
                    RingSame(g, guarded, "320x400");
                }
            }
            finally { Ring720(was); }
        }

        [Test] static void Ring_GuardLeavesAnUnknownTableAlone()
        {
            using (FakeGame g = new FakeGame())
            {
                string[] what = { "entry 0 already used by something else", "no polygon routine", "no near routine", "routines far apart (not one table)",
                                  "polygon routine outside the game's memory" };
                uint[][] tables = {
                    new uint[] { 0x2B1000, 0x2B2340, 0x2B2418 }, new uint[] { 0, 0x2B2340, 0 }, new uint[] { 0, 0, 0x2B2418 },
                    new uint[] { 0, 0x2B2340, 0x2F0000 }, new uint[] { 0, 0x2B2340, 0x7F000000 } };
                for (int i = 0; i < tables.Length; i++)
                {
                    RingPut(g, tables[i]);
                    TryRingGuard();
                    Eq(-1, ringGuardState, what[i] + ": unavailable");
                    RingSame(g, tables[i], what[i]);
                }
                RingPut(g, RingGame);
                haveRingDraw = false;
                TryRingGuard();
                Eq(-1, ringGuardState, "drawing loops not found: unavailable");
                RingSame(g, RingGame, "drawing loops not found");
            }
        }

        // ================================================================== the ground's own drawer (TNPlusGround.cs, TryGroundFast)
        const uint GroundNear = 0x2B2340, GroundLine = 0x2FB220, GroundDraw = 0x300000, GroundX = 0x470010, GroundPage = 0x471000;
        const uint GroundOurs = GroundPage + (uint)GroundFast.Off;
        // where the made-up game keeps what the module needs: not the addresses it was generated for
        static readonly string[] GroundName = { "IR", "VIS", "CANVAS", "CELLS", "TEX", "BM", "TINY", "SHADE", "LIT", "SMALL", "ANIM", "TABLE", "DRAW" };
        static readonly uint[] GroundAt = { 0x41DE44, 0x35C110, 0x44B1B0, 0x35BFC4, 0x41DC50, 0x41EB50, 0x36DF40, 0x35F8CC, 0x41C238, 0x2B21AC, 0x2AC5CC, 0x360000, GroundDraw };
        static uint GroundOf(string name) { return GroundAt[Array.IndexOf(GroundName, name)]; }

        // writes the code a signature describes, with these values in its captures
        static void GroundSig(FakeGame g, uint at, string sig, params uint[] v)
        {
            int k = 0;
            foreach (string tok in sig.Split(' '))
            {
                if (tok == "(....)") { g.PutUInt(at, v[k++]); at += 4; }
                else { g.Put(at, tok); at += (uint)(tok.Length / 2); }
            }
        }

        // a call at `at` to `to`
        static void GroundCall(FakeGame g, uint at, uint to) { g.Put(at, NearCall(at, to)); }

        static void GroundPut(FakeGame g)
        {
            HdPayload.Use(true, true, true); hdState = 1; groundState = walkState = 0;
            RingPut(g, RingGame);
            // the routine of ring type 1; the two calls are relative to the byte after them
            uint[] v = new uint[GroundFast.Near.Length];
            for (int i = 0; i < v.Length; i++) v[i] = GroundOf(GroundFast.Near[i]);
            GroundSig(g, GroundNear, GroundFast.SigNear, v);
            uint at = GroundNear; int k = 0;
            foreach (string tok in GroundFast.SigNear.Split(' '))
            {
                if (tok == "(....)")
                {
                    if (GroundFast.Near[k] == "SMALL" || GroundFast.Near[k] == "ANIM") g.PutUInt(at, unchecked(v[k] - (at + 4)));
                    k++; at += 4;
                }
                else at += (uint)(tok.Length / 2);
            }
            GroundSig(g, GroundNear + GroundFast.FarAt, GroundFast.SigFar, GroundOf("IR"));
            // mov ecx,[pointer] ... call [ecx+0x1A0]: the library's drawer for these pictures, through its table
            g.Put(GroundNear + 0xB4, "8B0D"); g.PutUInt(GroundNear + 0xB6, 0x360000); g.PutUInt(0x360000, 0x360100); g.PutUInt(0x360100 + 0x1B0, GroundDraw);
            g.Put(GroundNear + 0xC8, "FF91A0010000");
            uint light = GroundDraw + 0x1000, setup = GroundDraw + 0x2000;
            GroundSig(g, GroundDraw, GroundFast.SigDrawer, unchecked(light - (GroundDraw + 0x27)));
            GroundCall(g, GroundDraw + (uint)GroundFast.Setup, setup);
            GroundSig(g, light, GroundFast.SigLight); g.Put(light + 0x48, "8B15"); g.PutUInt(light + 0x4A, GroundOf("SHADE"));
            GroundSig(g, setup, GroundFast.SigSetup); g.Put(setup + 0x6A, "803D"); g.PutUInt(setup + 0x6C, GroundOf("TINY"));
            g.PutUInt(GroundOf("SHADE"), 0x180E54); g.PutUInt(0x180E54 + 0x20, GroundOf("LIT"));
            // the outline test and its four calls
            GroundSig(g, GroundLine, GroundFast.SigLine);
            foreach (uint b in GroundFast.BackAt) GroundCall(g, GroundNear - b - 5, GroundLine);
        }

        // the walks of the cells: each piece of code their module is made from, with addresses 0x20 further than the ones it was
        // generated for (Made); the routines they call, wherever they may be
        static int walkGame = -1;            // 0 French, 1 English: the pieces at that game's own places (TNPlusWalks.cs), -1: 0x20 further
        static uint WalkValue(string name)
        {
            if (walkGame >= 0 && name == "PER") return WalksFast.Near[walkGame];
            int own = walkGame < 0 ? -1 : Array.IndexOf(GroundFast.WalkNames, name);
            if (own >= 0) return WalksFast.Made[walkGame][own];
            foreach (string pair in GroundFast.WalkPairs) { string[] p = pair.Split(' '); if (p[0] == name) return unchecked(WalkValue(p[1]) + (uint)int.Parse(p[2])); }
            if (name == "PER") return GroundNear;
            if (name == "FIND") return 0x295D1C;
            if (name == "AWAY") return 0x2EC950;
            return GroundFast.Made[Array.IndexOf(GroundFast.Names, name)] + 0x20;
        }

        static uint WalkPiece(int i) { return unchecked(WalkValue(GroundFast.WalkFrom[i]) + (uint)GroundFast.WalkOff[i]); }

        // Where TN+ knows the game's code by its SHA-256 only (the far hills, the walks of the cells), the tests have no code to put in
        // their made-up game: they make some up, and its sums take the place of the game's. Once a test, before it starts.
        static readonly byte[][] walkCode = new byte[GroundFast.WalkCut.Length][];
        static readonly List<string> realSums = new List<string>();
        internal static void StandIns()
        {
            for (int l = 0; l < 2; l++) for (int v = 2; v >= 0; v--)      // (the 1280x720 has them all: the same sums in the other modes)
            {
                DataKit.Use(l, v);
                string[] was = HdPayload.PatchWas; byte[][] old = HdPayload.PatchOld, now = HdPayload.PatchNew; int f = HdPayload.PatchSpeed;
                for (int i = 0; i < was.Length; i++)
                {
                    if (was[i] == null) continue;
                    if (old[f + i].Length != 0) throw new Exception("the game's own bytes beside their sum");
                    byte[] b = MadeUp(now[f + i].Length, 16 * l + i); b[0] = 0x53;
                    if (v == 2) realSums.Add(was[i]); else if (!realSums.Contains(was[i])) throw new Exception("a sum the 1280x720 does not have");
                    old[f + i] = b; was[i] = Sha256(b);
                }
            }
            for (int l = 0; l < 2; l++) for (int i = 0; i < StripsFast.SeenSize.Length; i++)
                {
                    realSums.Add(StripsFast.SeenSum[l][i]); StripsFast.SeenSum[l][i] = Sha256(StripsCode(l, i));
                }
            for (int l = 0; l < 2; l++) for (int i = 0; i < WalksFast.SeenSize.Length; i++)
                {
                    realSums.Add(WalksFast.SeenSum[l][i]); WalksFast.SeenSum[l][i] = Sha256(WalksCode(l, i));
                }
            for (int i = 0; i < walkCode.Length; i++)
            {
                int[] cut = GroundFast.WalkCut[i]; int n = 0; foreach (int k in cut) n += k;
                byte[] b = MadeUp(n, 64 + i);
                for (int k = 0; k < 2; k++) if (GroundFast.WalkFrom[i] == "PER" && GroundFast.WalkOff[i] == -(int)GroundFast.WalkAt[k]) walkFirst.CopyTo(b, 0);
                string[] names = GroundFast.WalkIn[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int k = 0, at = 0; k < names.Length; k++) { at += cut[k]; if (Array.IndexOf(GroundFast.WalkRel, names[k]) >= 0) b[at - 1] = 0xE8; }
                realSums.Add(GroundFast.WalkSum[i]); walkCode[i] = b; GroundFast.WalkSum[i] = Sha256(b);
            }
        }
        internal static byte[] StripsCode(int l, int i) { return MadeUp(StripsFast.SeenSize[i], 200 + 8 * l + i); }
        internal static byte[] WalksCode(int l, int i) { return MadeUp(WalksFast.SeenSize[i], 300 + 8 * l + i); }
        static byte[] MadeUp(int n, int seed)
        {
            byte[] b = new byte[n]; uint x = (uint)seed * 2654435761u + 12345;
            for (int i = 0; i < n; i++) { x = x * 1103515245u + 12345; b[i] = (byte)(1 + (x >> 16) % 0xF0); }      // (never 0xFF: the first byte of our jmp)
            return b;
        }

        [Test] static void Data_GameCodeKnownByItsSums()
        {
            Eq(10 + 2 * StripsFast.SeenSize.Length + 2 * WalksFast.SeenSize.Length + GroundFast.WalkCut.Length, realSums.Count, "four pieces of the far hills and the place of the sprites' loops in each game, those of the cells and corners, and the walks' (their places in 848x480 and 640x400 too)");
            foreach (string s in realSums) Ok(Regex.IsMatch(s, "^[0-9a-f]{64}$"), s);
            Eq(realSums.Count, new HashSet<string>(realSums).Count, "no sum twice");
            for (int i = 0; i < GroundFast.WalkCut.Length; i++)
                Eq(GroundFast.WalkCut[i].Length - 1, GroundFast.WalkIn[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length, "piece " + i + ": code around each address");
        }

        static int WalkSize(int i) { int n = 4 * (GroundFast.WalkCut[i].Length - 1); foreach (int k in GroundFast.WalkCut[i]) n += k; return n; }

        static void WalkPut(FakeGame g)
        {
            for (int i = 0; i < GroundFast.WalkCut.Length; i++)
            {
                uint at = WalkPiece(i); int from = 0;
                string[] names = GroundFast.WalkIn[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int k = 0; k < GroundFast.WalkCut[i].Length; k++)
                {
                    byte[] b = new byte[GroundFast.WalkCut[i][k]]; Array.Copy(walkCode[i], from, b, 0, b.Length); from += b.Length;
                    g.Put(at, b); at += (uint)b.Length;
                    if (k == names.Length) break;
                    uint v = WalkValue(names[k]);
                    g.PutUInt(at, Array.IndexOf(GroundFast.WalkRel, names[k]) < 0 ? v : unchecked(v - (at + 4)));
                    at += 4;
                }
            }
        }

        // all that the walks of 848x480 and 640x400 look at, where that game has it
        internal static void WalksPut(FakeGame g, int l)
        {
            walkGame = l;
            try { WalkPut(g); } finally { walkGame = -1; }
            for (int i = 0; i < WalksFast.SeenSize.Length; i++) g.Put(WalksFast.SeenAt[l][i], WalksCode(l, i));
        }
        internal static uint WalksPiece(int l, int i) { walkGame = l; try { return WalkPiece(i); } finally { walkGame = -1; } }
        internal static int WalksPieceSize(int i) { return WalkSize(i); }

        static void WalkTest(Action<FakeGame> test)
        {
            GroundTest(delegate(FakeGame g) { WalkPut(g); walkState = outlineState = 0; test(g); });
        }

        static uint WalkSite(int i) { return GroundNear - GroundFast.WalkAt[i]; }

        static void WalkToStub(FakeGame g, string what)
        {
            for (int i = 0; i < 2; i++)
            {
                Ok(Same(g.Get(WalkSite(i), 2), Bytes("FF25")), what + ": jmp [pointer] " + i); Eq(GroundFast.WalkPtr[i], g.GetUInt(WalkSite(i) + 2), what + ": pointer " + i);
                Eq(GroundFast.WalkStub[i], g.GetUInt(GroundFast.WalkPtr[i]), what + ": to the stub " + i);
                Ok(Same(g.Get(GroundFast.WalkStub[i], 7), Bytes("535152565755E9")), what + ": the game's first six bytes, then a jmp " + i);
                Eq(WalkSite(i) + 6, unchecked(GroundFast.WalkStub[i] + 11 + g.GetUInt(GroundFast.WalkStub[i] + 7)), what + ": back to the rest of the game's routine " + i);
            }
        }

        [Test] static void Ground_WalksAtTheMenuThenOurs()
        {
            WalkTest(delegate(FakeGame g)
            {
                TryGroundFast();
                Eq(1, walkState, "entries in place before the first mission"); Eq(0, groundState, "the module: later");
                WalkToStub(g, "at the menu");
                // TN+ closed at the menu and started again
                byte[] menu = g.Get(0, 0x480000);
                ringGuardState = groundState = outlineState = walkState = 0;
                TryRingGuard(); TryGroundFast();
                Eq(1, walkState, "its own entries, known again"); Ok(Same(menu, g.Get(0, 0x480000)), "nothing written");
                g.PutUInt(HdPayload.XCode, GroundX);
                TryGroundFast();
                Eq(1, groundState, "the module"); Eq(1, walkState, "the walks");
                byte[] code = Hex(GroundFast.Code);
                for (int i = 0; i < 2; i++)
                {
                    Eq(GroundOurs + (uint)GroundFast.Walks[i], g.GetUInt(GroundFast.WalkPtr[i]), "our walk " + i);
                    Ok(Same(g.Get(GroundOurs + (uint)GroundFast.Walks[i], 6), Bytes("535152565755")), "it begins as the game's " + i);
                }
                // each address where the code expects it: 0x20 further, for data; the calls to the game to its routines
                List<uint> to = new List<uint>();
                foreach (int o in GroundFast.Down) to.Add(unchecked(GroundOurs + (uint)o + 4 + g.GetUInt(GroundOurs + (uint)o)));
                foreach (string name in GroundFast.WalkNames)
                {
                    int n = Array.IndexOf(GroundFast.Names, name);
                    if (name == "ATONE") { foreach (int o in GroundFast.Fix[n]) Eq(WalkSite(1) + GroundFast.CellCall, g.GetUInt(GroundOurs + (uint)o), name); continue; }
                    Ok(GroundFast.Fix[n].Length > 0, name + " is used");
                    if (name != "ONE" && Array.IndexOf(GroundFast.WalkRel, name) >= 0) { Ok(to.Contains(WalkValue(name)), "a call to " + name); continue; }
                    foreach (int o in GroundFast.Fix[n]) Eq(BitConverter.ToUInt32(code, o) + 0x20, g.GetUInt(GroundOurs + (uint)o), name + " at " + o);
                }
            });
        }

        [Test] static void Ground_WalksLeaveOtherCodeAlone()
        {
            for (int i = 0; i < GroundFast.WalkCut.Length; i++)
                WalkTest(delegate(FakeGame g)
                {
                    uint at = WalkPiece(i);
                    g.PutUInt(HdPayload.XCode, GroundX);
                    g.Mem[at] ^= 0x10;
                    byte[] one = g.Get(WalkSite(0), 64), two = g.Get(WalkSite(1), 64);
                    TryGroundFast();
                    Eq(-1, walkState, "piece " + i);
                    Ok(Same(one, g.Get(WalkSite(0), 64)) && Same(two, g.Get(WalkSite(1), 64)), "piece " + i + ": the game's walks untouched");
                    Ok(g.AllZero(GroundFast.WalkStub[0], 22) && g.AllZero(GroundFast.WalkPtr[0], 8), "piece " + i + ": nothing written");
                    Eq(1, groundState, "the drawer goes without them");
                });
        }

        // TN+ meets the game at the menu, before the game writes the speed fixes over two loops of what the walks lead to, then again
        // at the first mission, after them; with speed_fixes = 0 the loops stay as they were. Known each time, or the walks never go on
        [Test] static void Ground_WalksKnownBeforeAndAfterTheSpeedFixes()
        {
            string[] things = { "B90400000001C631C0F3A6740519C083D8FF85C0", "01C631C9B103AC473A47FF7511AC473A47FFE1F9" };      // the game's, then ours
            for (int menu = 0; menu < 2; menu++)
                for (int mission = menu; mission < 2; mission++)
                    WalkTest(delegate(FakeGame g)
                    {
                        string w = "fixes " + menu + ", then " + mission;
                        Action<int> put = delegate(int k)
                        {
                            g.Put(WalkValue("THINGS") + 0x7B, things[k]);
                            g.Put(WalkValue("FIND") + 0x3A, k == 0 ? "B904000000" : "8B8600000000");      // (its first bytes, enough to tell)
                        };
                        put(menu); TryGroundFast();
                        Eq(1, walkState, w + ": at the menu");
                        put(mission); g.PutUInt(HdPayload.XCode, GroundX); TryGroundFast();
                        Eq(1, walkState, w + ": in the mission"); Eq(1, groundState, w + ": the module");
                        for (int i = 0; i < 2; i++) Eq(GroundOurs + (uint)GroundFast.Walks[i], g.GetUInt(GroundFast.WalkPtr[i]), w + ": our walk " + i);
                    });
        }

        // reactive smoke: the game turns the second walk's call for one cell to the clouds' routine at the first random number it draws,
        // before the module goes in or after. The walks must know the piece either way, and go on asking the call itself where it leads
        [Test] static void Ground_WalksWithTheCloudsCall()
        {
            int s = Array.IndexOf(SmokeCloud.SiteAt[0], WalkSite(1) + GroundFast.CellCall - 1);
            Ok(s >= 0, "that call is one of the clouds'");
            for (int menu = 0; menu < 2; menu++)
                WalkTest(delegate(FakeGame g)
                {
                    string w = menu == 0 ? "turned between the menu and the mission" : "turned already at the menu";
                    uint call = SmokeCloud.SiteAt[0][s];
                    g.Put(0x2B1BC0, g.Get(WalkValue("ONE"), WalkSize(GroundFast.WalkCut.Length - 1)));      // where the game's own call leads
                    g.Put(call, SmokeCloud.SiteOld[0][s]);
                    if (menu == 1) g.Put(call, SmokeCloud.SiteNew[0][s]);
                    TryGroundFast();
                    Eq(1, walkState, w + ": entries");
                    g.Put(call, SmokeCloud.SiteNew[0][s]);
                    g.PutUInt(HdPayload.XCode, GroundX); TryGroundFast();
                    Eq(1, walkState, w + ": in the mission"); Eq(1, groundState, w + ": the module");
                    for (int i = 0; i < 2; i++) Eq(GroundOurs + (uint)GroundFast.Walks[i], g.GetUInt(GroundFast.WalkPtr[i]), w + ": our walk " + i);
                    EqBytes(Hex(SmokeCloud.SiteNew[0][s]), g.Get(call, 5), w + ": the clouds keep their call");
                    int one = Array.IndexOf(GroundFast.Names, "ONE");
                    foreach (int o in GroundFast.Fix[one]) Eq(0x2B1BC0u, g.GetUInt(GroundOurs + (uint)o), w + ": the routine compared with is the game's own");
                });
            // any other routine there is not known
            WalkTest(delegate(FakeGame g)
            {
                g.Put(SmokeCloud.SiteAt[0][s], NearCall(SmokeCloud.SiteAt[0][s], 0x2B1000));
                TryGroundFast();
                Eq(-1, walkState, "somebody else's");
            });
        }

        // no other fix of TN+ writes over the code the walks are known by (their entries, and the clouds' call, are allowed for)
        [Test] static void Ground_WalksCodeIsNobodyElses()
        {
            Dictionary<string, uint> at = new Dictionary<string, uint> { { "PER", 0x2B2340 }, { "FIND", 0x295CFC }, { "AWAY", 0x2EC930 } };
            foreach (string name in new[] { "THINGS", "LAY", "CLIP", "ONE" }) at[name] = GroundFast.Made[Array.IndexOf(GroundFast.Names, name)];
            List<DataKit.Area> writes = DataKit.GameWrites(1);
            Ok(writes.Count > 50, "what TN+ writes in the English game");
            for (int i = 0; i < GroundFast.WalkCut.Length; i++)
            {
                DataKit.Area piece = new DataKit.Area("Ground", "piece " + i, unchecked(at[GroundFast.WalkFrom[i]] + (uint)GroundFast.WalkOff[i]), WalkSize(i));
                foreach (DataKit.Area w in writes)
                    if (w.A != 0x2B1EDE) No(piece.Hits(w), piece + " and " + w);
            }
        }

        // a TN+ closed between the entries and the module, in a mission: the next one finishes the work
        [Test] static void Ground_WalksFinishedByTheNextTnPlus()
        {
            WalkTest(delegate(FakeGame g)
            {
                TryGroundFast(); Eq(1, walkState, "entries");
                ringGuardState = groundState = outlineState = walkState = 0; groundEntry = 0;
                g.PutUInt(HdPayload.XCode, GroundX);
                TryRingGuard(); TryGroundFast();
                Eq(1, groundState, "the module"); Eq(1, walkState, "the walks");
                for (int i = 0; i < 2; i++) Eq(GroundOurs + (uint)GroundFast.Walks[i], g.GetUInt(GroundFast.WalkPtr[i]), "our walk " + i);
                // and one started later still writes nothing
                byte[] all = g.Get(0x240000, 0x240000);
                ringGuardState = groundState = outlineState = walkState = 0; groundEntry = 0;
                TryRingGuard(); TryGroundFast();
                Eq(1, groundState, "known again");
                Ok(Same(all, g.Get(0x240000, 0x240000)), "nothing written");
            });
        }

        [Test] static void Ground_WalksOneAddressForOneName()
        {
            // the second look at the clipping routine names another one
            WalkTest(delegate(FakeGame g)
            {
                int i = Array.IndexOf(GroundFast.WalkIn, "CLIP CLIP"); Ok(i >= 0, "the piece with two calls");
                uint end = WalkPiece(i) + (uint)WalkSize(i);
                g.PutUInt(end - 4, g.GetUInt(end - 4) + 16);
                TryGroundFast();
                Eq(-1, walkState, "two addresses");
            });
        }

        [Test] static void Ground_WalksPlaceTaken()
        {
            foreach (uint taken in new uint[] { GroundFast.WalkStub[0], GroundFast.WalkStub[1] + 10, GroundFast.WalkPtr[0], GroundFast.WalkPtr[1] + 3 })
                WalkTest(delegate(FakeGame g)
                {
                    g.PutUInt(HdPayload.XCode, GroundX);
                    g.Mem[taken] = 1;
                    byte[] one = g.Get(WalkSite(0), 6), two = g.Get(WalkSite(1), 6);
                    TryGroundFast();
                    Eq(-1, walkState, "0x" + taken.ToString("X") + " is not free");
                    Ok(Same(one, g.Get(WalkSite(0), 6)) && Same(two, g.Get(WalkSite(1), 6)), "the game's walks untouched");
                    Eq(1, outlineState, "the outline test has its own place"); Eq(1, groundState, "the drawer");
                });
        }

        [Test] static void Ground_ModuleStaysOffItsData()
        {
            Ok(Hex(GroundFast.Code).Length <= GroundFast.State - GroundFast.Off, "the module ends before its data");
            Ok(GroundFast.Walks[0] < GroundFast.Walks[1] && GroundFast.Line < GroundFast.Walks[0], "the outline test, then the two walks");
        }

        static uint[] GroundRing(uint first) { uint[] t = (uint[])RingGame.Clone(); t[0] = t[1] = t[2] = first; return t; }

        // the module is in place at GroundOurs: each address where its code expects it, each call back to the game to its routine
        static void GroundInPlace(FakeGame g)
        {
            for (int n = 0; n < GroundFast.Names.Length; n++)
            {
                string name = GroundFast.Names[n];
                uint d = name == "STATE" ? GroundPage + (uint)GroundFast.State - GroundFast.Made[n] : name == "SMALL" || name == "ANIM" || Array.IndexOf(GroundName, name) < 0 ? 0 : GroundOf(name) - GroundFast.Made[n];
                if (name == "SMALL" || name == "ANIM" || name == "PER" || name == "FAR") continue;       // calls: below
                if (walkState != 1 && Array.IndexOf(GroundFast.WalkNames, name) >= 0) continue;         // no walks in this made-up game: nothing goes there
                foreach (int o in GroundFast.Fix[n]) Eq(BitConverter.ToUInt32(Hex(GroundFast.Code), o) + d, g.GetUInt(GroundOurs + (uint)o), name + " at " + o);
            }
            List<uint> to = new List<uint>();
            foreach (int o in GroundFast.Down) to.Add(unchecked(GroundOurs + (uint)o + 4 + g.GetUInt(GroundOurs + (uint)o)));
            foreach (uint a in new uint[] { GroundNear, GroundNear + GroundFast.FarAt, GroundOf("SMALL"), GroundOf("ANIM") }) Ok(to.Contains(a), "a call to 0x" + a.ToString("X"));
        }

        static void GroundTest(Action<FakeGame> test)
        {
            bool[] was = Ring720();
            try
            {
                using (FakeGame g = new FakeGame()) { GroundPut(g); TryRingGuard(); test(g); }
            }
            finally { Ring720(was); }
        }

        [Test] static void Ground_TakesThePlaceOfTheNearRoutine()
        {
            GroundTest(delegate(FakeGame g)
            {
                TryGroundFast();
                Eq(0, groundState, "no HD buffer yet");
                RingSame(g, GroundRing(GroundNear), "steady ground alone");
                g.PutUInt(HdPayload.XCode, GroundX);
                TryGroundFast();
                Eq(1, groundState, "on");
                RingSame(g, GroundRing(GroundOurs + (uint)GroundFast.Entry), "every distance");
                GroundInPlace(g);
                Ok(g.AllZero(GroundPage, GroundFast.Off), "the pages of the other modules: untouched");
                Ok(g.AllZero(GroundX + HdPayload.XCodeSize, 0x1000), "nothing past the buffer");
                // TN+ started again on the same game
                ringGuardState = groundState = 0;
                TryRingGuard(); TryGroundFast();
                Eq(1, ringGuardState, "second start: the guard"); Eq(1, groundState, "second start: on");
                RingSame(g, GroundRing(GroundOurs + (uint)GroundFast.Entry), "second start");
            });
        }

        // the game writes entry 1 again at every mission and after its Options screen
        [Test] static void Ground_StaysAfterTheGameWritesItsOwn()
        {
            foreach (uint own in new uint[] { GroundNear, RingGame[2] })
                GroundTest(delegate(FakeGame g)
                {
                    g.PutUInt(HdPayload.XCode, GroundX);
                    TryGroundFast();
                    uint E = GroundOurs + (uint)GroundFast.Entry;
                    g.PutUInt(RingTable + 4, own);
                    lastGround = 0; KeepGround(1);
                    RingSame(g, GroundRing(E), "ours again");
                    // TN+ closed, the game writes its own, TN+ started again
                    g.PutUInt(RingTable + 4, own);
                    ringGuardState = groundState = 0; groundEntry = 0;
                    TryRingGuard();
                    Eq(1, ringGuardState, "second start: the guard"); Eq(E, groundEntry, "second start: found");
                    TryGroundFast();
                    Eq(1, groundState, "second start: on");
                    RingSame(g, GroundRing(E), "second start");
                });
        }

        // perspective off in the game's options: it writes the other routine in entry 1, before TN+ comes or before the first mission
        [Test] static void Ground_WithPerspectiveOffInTheGame()
        {
            uint E = GroundOurs + (uint)GroundFast.Entry, flat = GroundNear + GroundFast.FarAt;
            GroundTest(delegate(FakeGame g)
            {
                g.PutUInt(RingTable + 4, flat);
                g.PutUInt(HdPayload.XCode, GroundX);
                TryGroundFast();
                Eq(1, groundState, "before the first mission: on");
                RingSame(g, GroundRing(E), "before the first mission");
            });
            GroundTest(delegate(FakeGame g)
            {
                g.PutUInt(RingTable, 0); g.PutUInt(RingTable + 4, flat); g.PutUInt(RingTable + 8, flat);
                ringGuardState = 0;
                TryRingGuard();
                Eq(1, ringGuardState, "before TN+: the guard");
                RingSame(g, GroundRing(GroundNear), "before TN+: perspective");
                g.PutUInt(HdPayload.XCode, GroundX);
                TryGroundFast();
                RingSame(g, GroundRing(E), "before TN+: ours");
            });
        }

        // a sliver of less than one point goes to the game's routine or nowhere: never to the infrared branch, which takes esi for
        // the canvas while it holds a product there (it read anywhere in memory, about one triangle in seven)
        [Test] static void Ground_SliverIsNotInfrared()
        {
            string code = BitConverter.ToString(Hex(GroundFast.Code)).Replace("-", "");
            int k = code.IndexOf("837E2001"), n = 0;                    // cmp [esi+20h], 1
            Ok(k >= 0 && code.IndexOf("837E2001", k + 1) < 0, "one place looks for infrared");
            for (int i = 0; i < code.Length / 2 - 6; i++)               // the long jumps to just before it
                if (code.Substring(2 * i, 3) == "0F8" && 2 * (i + 6 + BitConverter.ToInt32(Hex(code.Substring(2 * i + 4, 8)), 0)) == k) n++;
            Eq(1, n, "jumps to it: the canvas test at the entry alone");
            Eq("E9", code.Substring(k - 10, 2), "nothing runs into it");
        }

        // the corner of a cell cut at the left edge of the picture comes out at x = -640 / 65536: the polygon at the player's feet, up to a
        // tenth of the picture, went back to the game's slow routine for it. Its first column is 0 all the same
        [Test] static void Ground_CornerCutAtTheLeftEdgeIsOurs()
        {
            string code = BitConverter.ToString(Hex(GroundFast.Code)).Replace("-", "");
            Eq(1, (code.Length - code.Replace("8B0305FFFF000039C80F87", "").Length) / 22, "x is compared with the rounding up of its first column");
            Ok(code.IndexOf("390B0F87") < 0, "and not as it is");
        }

        // what the speed of the drawer rests on in DOSBox: a jump through a table or a return goes by a search each time, a plain jump does not;
        // and the 32 ways into the row of points join again at a jump after each pair (else each has its own translation of all the rest)
        [Test] static void Ground_DrawerHasNoTableOfJumps()
        {
            byte[] c = Hex(GroundFast.Code);
            int pairs = 0, table = 0;
            List<long> calls = new List<long>();
            for (int i = 0; i < GroundFast.Line - 7; i++)
            {
                if (c[i] == 0xEB && c[i + 1] == 0 && c[i - 6] == 0x88 && c[i - 5] == 0x87 || c[i] == 0xEB && c[i + 1] == 0 && c[i - 3] == 0x88 && c[i - 2] == 0x47) pairs++;
                if (c[i] == 0xFF && c[i + 1] == 0x24 && (c[i + 2] & 0xC7) == 0x85) table++;
                if (c[i] == 0xE8 && i >= GroundFast.Entry && Array.IndexOf(GroundFast.Down, i + 1) < 0)
                {
                    long to = i + 5 + (long)BitConverter.ToInt32(c, i + 1);
                    if (to >= 0 && to < c.Length && to != i + 5) calls.Add(to);      // (E8 00000000: the place of a value in the frame)
                }
            }
            Eq(15, pairs, "a jump after each pair of points");
            Eq(0, table, "no jump through a table");
            // the gradients of a sliver, the only routine: each of the eight looks at it in passing, few triangles take it
            Eq(8, calls.Count, "calls inside the module");
            foreach (long to in calls) Eq(calls[0], to, "one routine");
            Ok(c.Length <= GroundFast.State - GroundFast.Off, "the module ends before its data");
        }

        [Test] static void Ground_KeepsNothingWithoutTheDrawer()
        {
            GroundTest(delegate(FakeGame g)
            {
                Eq(0u, groundEntry, "not there");
                g.PutUInt(RingTable + 4, RingGame[2]);
                byte[] all = g.Get(0, 0x480000);
                lastGround = 0; KeepGround(1);
                Ok(Same(all, g.Get(0, 0x480000)), "nothing written");
            });
        }

        [Test] static void Ground_WaitsForTheLibrary()
        {
            foreach (uint empty in new uint[] { 0x360000, 0x360100 + 0x1B0, GroundOf("SHADE"), 0x180E54 + 0x20 })
                GroundTest(delegate(FakeGame g)
                {
                    g.PutUInt(HdPayload.XCode, GroundX);
                    uint was = g.GetUInt(empty);
                    g.PutUInt(empty, 0);
                    TryGroundFast();
                    Eq(0, groundState, "pointer at 0x" + empty.ToString("X") + " still empty: later");
                    RingSame(g, GroundRing(GroundNear), "until then");
                    g.PutUInt(empty, was);
                    TryGroundFast();
                    Eq(1, groundState, "then on");
                });
        }

        [Test] static void Ground_LeavesOtherCodeAlone()
        {
            // one byte of each piece of code it relies on
            foreach (uint at in new uint[] { GroundNear + 3, GroundNear + GroundFast.FarAt + 4, GroundNear + 0xB4, GroundNear + 0xC9, GroundDraw + 2, GroundDraw + (uint)GroundFast.Setup, GroundDraw + 0x1002,
                                             GroundDraw + 0x1048, GroundDraw + 0x2003, GroundDraw + 0x206A, GroundLine + 9, GroundNear - GroundFast.BackAt[2] - 5 })
                GroundTest(delegate(FakeGame g)
                {
                    g.PutUInt(HdPayload.XCode, GroundX);
                    g.Mem[at] ^= 0x10;
                    string said = PatchSaid(TryGroundFast);
                    Eq(-1, groundState, "a byte changed at 0x" + at.ToString("X"));
                    Has(said, "Steady ground speed fix unavailable: unexpected game code", "said");
                    RingSame(g, GroundRing(GroundNear), "the game's routine stays");
                    Ok(g.AllZero(GroundOurs, 0x1000), "nothing written");
                });
        }

        [Test] static void Ground_OnlyWithSteadyGroundInHd720()
        {
            GroundTest(delegate(FakeGame g)
            {
                g.PutUInt(HdPayload.XCode, GroundX);
                OptSteadyGround = false;
                TryGroundFast();
                Eq(-1, groundState, "steady_ground = 0");
                OptSteadyGround = true; groundState = 0; ringGuardState = -1;
                TryGroundFast();
                Eq(-1, groundState, "ring table unavailable");
                HdPayload.Use(true, true, false);       // 848x480: no room for it in that buffer
                groundState = 0; ringGuardState = 1; g.PutUInt(HdPayload.XCode, GroundX);
                TryGroundFast();
                Eq(-1, groundState, "848x480");
                RingSame(g, GroundRing(GroundNear), "table");
            });
        }

        // ================================================================== the line of the near ground (TryOutlineEntry)
        [Test] static void Ground_OutlineEntryAtTheMenuThenOurs()
        {
            GroundTest(delegate(FakeGame g)
            {
                byte[] first = g.Get(GroundLine, 7);
                TryGroundFast();
                Eq(1, outlineState, "entry in place before the first mission"); Eq(0, groundState, "the module: later");
                Ok(Same(g.Get(GroundLine, 2), Bytes("FF25")), "jmp [pointer]"); Eq(GroundFast.Ptr, g.GetUInt(GroundLine + 2), "pointer");
                Ok(Same(g.Get(GroundLine + 6, 1), new byte[] { first[6] }), "six bytes, no more");
                Eq(GroundFast.Stub, g.GetUInt(GroundFast.Ptr), "to the stub");
                Ok(Same(g.Get(GroundFast.Stub, 7), first), "stub: the game's first seven bytes");
                Eq(0xE9, (int)g.Mem[GroundFast.Stub + 7], "stub: jmp");
                Eq(GroundLine + 7, unchecked(GroundFast.Stub + 12 + g.GetUInt(GroundFast.Stub + 8)), "stub: back to the rest of the game's routine");
                g.PutUInt(HdPayload.XCode, GroundX);
                TryGroundFast();
                Eq(1, groundState, "the drawer");
                Eq(GroundOurs + (uint)GroundFast.Line, g.GetUInt(GroundFast.Ptr), "our outline test");
                GroundInPlace(g);
                byte[] all = g.Get(0, 0x480000);
                ringGuardState = groundState = outlineState = 0;
                TryRingGuard(); TryGroundFast();
                Eq(1, groundState, "second start");
                Ok(Same(all, g.Get(0, 0x480000)), "second start: nothing written");
            });
        }

        [Test] static void Ground_OutlineEntryThereButNoModuleYet()
        {
            // TN+ closed at the menu and started again before the first mission
            GroundTest(delegate(FakeGame g)
            {
                TryGroundFast();
                ringGuardState = groundState = outlineState = 0;
                TryRingGuard(); TryGroundFast();
                Eq(1, outlineState, "its own entry, known again");
                g.PutUInt(HdPayload.XCode, GroundX);
                TryGroundFast();
                Eq(1, groundState, "the drawer");
                Eq(GroundOurs + (uint)GroundFast.Line, g.GetUInt(GroundFast.Ptr), "our outline test");
            });
        }

        [Test] static void Ground_OutlinePlaceTaken()
        {
            foreach (uint taken in new uint[] { GroundFast.Stub + 3, GroundFast.Ptr })
                GroundTest(delegate(FakeGame g)
                {
                    g.PutUInt(HdPayload.XCode, GroundX);
                    g.Mem[taken] = 1;
                    byte[] code = g.Get(GroundLine, 64);
                    TryGroundFast();
                    Eq(-1, outlineState, "0x" + taken.ToString("X") + " is not free");
                    Ok(Same(code, g.Get(GroundLine, 64)), "the game's outline test untouched");
                    Eq(1, groundState, "the drawer goes without it");
                });
        }
    }
}
