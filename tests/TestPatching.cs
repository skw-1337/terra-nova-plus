// Terra Nova Plus tests - the memory patches on made-up game memory (FakeGame): TryFix / TryPieces and the fixes built
// on them, object distance, terrain rings, periodic fixes, smooth terrain, in-place rewrites, zoom fix, HD injection, span fix.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;

static partial class TNPlus
{
    internal static partial class Tests
    {
        // ================================================================ helpers (Patch*)
        // what the tool printed (Say...) while a runs; also passed on to the runner's console (shown on a failure)
        static string PatchSaid(Action a)
        {
            TextWriter old = Console.Out;
            StringWriter sw = new StringWriter();
            Console.SetOut(sw);
            try { a(); }
            finally { Console.SetOut(old); old.Write(sw.ToString()); }
            return sw.ToString();
        }

        // the prepared exe's free area is there: the game's pool variable holds the pool base (French or English game)
        static void PatchPool(FakeGame g, bool english)
        {
            if (english) g.PutUInt(HdPayloadEn.PoolVar, HdPayloadEn.PoolBase);
            else g.PutUInt(HdPayloadFr.PoolVar, HdPayloadFr.PoolBase);
        }

        static void PatchPutAll(FakeGame g, uint[] at, string[] hex) { for (int i = 0; i < at.Length; i++) g.Put(at[i], hex[i]); }
        static bool PatchIs(FakeGame g, uint at, string hex) { byte[] b = Hex(hex); return Same(g.Get(at, b.Length), b); }

        static string PatchSha(byte[] d)
        {
            using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(d)).Replace("-", "").ToLowerInvariant();
        }

        static void PatchShort(byte[] b, int at, int v) { BitConverter.GetBytes((short)v).CopyTo(b, at); }

        // a ring block as the game keeps it for a camera (0xA8 bytes): ring count at +0x5A, index of the first type-0 ring at
        // +0x58, the rings at +0x5C, 12 bytes each: type, (from, to) x the camera's zoom scale, step, (from, to), a zero byte.
        // Everything else is filler, to see what gets written.
        static byte[] PatchRingBlock(int count, int firstFlat, int[] types, int[] steps, int[] ends, double zoom)
        {
            byte[] b = new byte[0xA8];
            for (int i = 0; i < b.Length; i++) b[i] = (byte)(0x40 + i % 0x31);
            PatchShort(b, 0x58, firstFlat);
            PatchShort(b, 0x5A, count);
            int from = 0;
            for (int k = 0; k < types.Length; k++)
            {
                int o = 0x5C + 12 * k;
                b[o] = (byte)types[k];
                PatchShort(b, o + 1, (int)Math.Round(from * zoom)); PatchShort(b, o + 3, (int)Math.Round(ends[k] * zoom));
                PatchShort(b, o + 5, steps[k]);
                PatchShort(b, o + 7, from); PatchShort(b, o + 9, ends[k]);
                b[o + 11] = 0;
                from = ends[k];
            }
            return b;
        }

        // the main view's terrain camera as the game loads it: 6 rings, types 1 2 0 0 0 0, steps 1 1 1 2 4 8
        static readonly int[] PatchTypes6 = { 1, 2, 0, 0, 0, 0 }, PatchSteps6 = { 1, 1, 1, 2, 4, 8 };
        static readonly int[] PatchGameEnds6 = { 4, 12, 30, 64, 100, 240 };
        static byte[] PatchMainRings(int[] ends) { return PatchRingBlock(6, 2, PatchTypes6, PatchSteps6, ends, 1); }

        // a cockpit camera (MFD view) as the game loads it: 5 rings, types 2 0 0 0 0, steps 1 1 2 2 4
        static readonly int[] PatchSmallTypes = { 2, 0, 0, 0, 0 }, PatchSmallGameSteps = { 1, 1, 2, 2, 4 };
        static readonly int[] PatchSmallGameEnds = { 9, 20, 40, 80, 160 };
        static byte[] PatchSmallRings(double zoom) { return PatchRingBlock(5, 1, PatchSmallTypes, PatchSmallGameSteps, PatchSmallGameEnds, zoom); }

        // cockpit camera s of the HD 1280x720 module: pointer at SvPtr + 4 + 4 s to a block whose first dword is the camera's
        // ring block (HdPayload.Use(..., true, true) first)
        static uint PatchSmallCam(FakeGame g, int s, byte[] rings)
        {
            uint blk = 0x300000 + (uint)s * 0x100, v = 0x310000 + (uint)s * 0x1000;
            g.PutUInt(HdPayload.SvPtr + 4 + 4 * (uint)s, blk);
            g.PutUInt(blk, v);
            g.Put(v, rings);
            return v;
        }

        // the call site of the view reset that TryZoomFix looks for: mov edx,4 / mov ebx,[mode] / mov eax,camera /
        // sub edx,ebx / xor ebx,ebx / xor ecx,ecx / call target; returns the address of the call
        static uint PatchZoomSite(FakeGame g, uint site, uint cam, uint mode, uint target)
        {
            uint hook = site + 22;
            g.Put(site, "BA04000000 8B1D"); g.PutUInt(site + 7, mode);
            g.Put(site + 11, "B8"); g.PutUInt(site + 12, cam);
            g.Put(site + 16, "29DA 31DB 31C9 E8"); g.PutInt(site + 23, (int)target - (int)(hook + 5));
            return hook;
        }

        // the made-up game that TryHdInject expects (HdPayload.Use first): the game's bytes at every patch, the pool there
        static void PatchHdGame(FakeGame g)
        {
            for (int i = 0; i < HdPayload.PatchAt.Length; i++) g.Put(HdPayload.PatchAt[i], HdPayload.PatchOld[i]);
            g.PutUInt(HdPayload.PoolVar, HdPayload.PoolBase);
        }

        // made-up fix for TryFix: the French exe's place, then the English one's
        static readonly uint[] PatchFixAt = { 0x100000, 0x100100 };
        static readonly byte[] PatchFixOld = { 0x89, 0xC2, 0xC1, 0xFA }, PatchFixNew = { 0x31, 0xED, 0x90, 0x90 };
        static int PatchFix() { return TryFix(PatchFixAt, PatchFixOld, PatchFixNew, "Made-up fix", "it works"); }

        // made-up fix for TryPieces, two executables: a code area (free: zeros) then a hook each
        static readonly uint[][] PatchPieceAt = { new uint[] { 0x100000, 0x100100 }, new uint[] { 0x100010, 0x100110 } };
        static readonly string[][] PatchPieceOld = { new[] { "00000000", "E812345678" }, new[] { "00000000", "E8ABCDEF01" } };
        static readonly string[][] PatchPieceNew = { new[] { "C3909090", "E8FBFEFFFF" }, new[] { "C3CCCCCC", "E8EBFEFFFF" } };
        static int PatchPieces() { return TryPieces(PatchPieceAt, PatchPieceOld, PatchPieceNew, "Made-up fix", "it works"); }

        // ================================================================ FreeAreaReady
        [Test] static void Patch_FreeArea_PoolAtItsBaseInEitherExe()
        {
            using (FakeGame g = new FakeGame())
            {
                No(FreeAreaReady(), "no pool yet (zeros)");
                PatchPool(g, false);
                Ok(FreeAreaReady(), "French pool variable = pool base");
                g.PutUInt(HdPayloadFr.PoolVar, 0);
                PatchPool(g, true);
                Ok(FreeAreaReady(), "English pool variable = pool base");
            }
        }

        [Test] static void Patch_FreeArea_OtherPoolValuesAreNotReady()
        {
            using (FakeGame g = new FakeGame())
            {
                // exe not prepared: the game puts its pool where the free area would be, or anywhere else
                foreach (uint v in new uint[] { HdPayloadFr.PoolBase - 0x6000, HdPayloadFr.PoolBase + 4, HdPayloadFr.PoolBase - 1, 0x01000000 })
                {
                    g.PutUInt(HdPayloadFr.PoolVar, v); g.PutUInt(HdPayloadEn.PoolVar, v);
                    No(FreeAreaReady(), "pool at 0x" + v.ToString("X"));
                }
            }
        }

        // ================================================================ TryFix
        [Test] static void Patch_TryFix_OldBytesBecomeNew()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(PatchFixAt[0], PatchFixOld);
                int r = 0;
                string said = PatchSaid(delegate { r = PatchFix(); });
                Eq(1, r, "result");
                EqBytes(PatchFixNew, g.Get(PatchFixAt[0], 4), "new bytes at the first address");
                Ok(g.AllZero(PatchFixAt[1], 4), "second address untouched");
                Has(said, "Made-up fix ON: it works", "said");
            }
        }

        [Test] static void Patch_TryFix_SecondAddressForTheOtherExe()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(PatchFixAt[1], PatchFixOld);
                Eq(1, PatchFix(), "result");
                EqBytes(PatchFixNew, g.Get(PatchFixAt[1], 4), "new bytes at the second address");
                Ok(g.AllZero(PatchFixAt[0], 4), "first address untouched");
            }
        }

        [Test] static void Patch_TryFix_AlreadyNewIsOnQuietly()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(PatchFixAt[0], PatchFixNew);
                g.Put(PatchFixAt[1], PatchFixOld);      // never looked at: the first exe already has the fix
                int r = 0;
                string said = PatchSaid(delegate { r = PatchFix(); });
                Eq(1, r, "result");
                Eq("", said, "nothing said");
                EqBytes(PatchFixOld, g.Get(PatchFixAt[1], 4), "second address left as it is");
            }
        }

        [Test] static void Patch_TryFix_UnknownBytesNothingWritten()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(PatchFixAt[0], "89C2C1FB");       // the old bytes but the last one
                g.Put(PatchFixAt[1], "31ED9091");       // the new bytes but the last one
                int r = 0;
                string said = PatchSaid(delegate { r = PatchFix(); });
                Eq(-1, r, "result");
                Has(said, "Made-up fix unavailable: unsupported game version", "said");
                EqBytes(Bytes("89C2C1FB"), g.Get(PatchFixAt[0], 4), "first address untouched");
                EqBytes(Bytes("31ED9091"), g.Get(PatchFixAt[1], 4), "second address untouched");
            }
        }

        // ================================================================ hit fix, physics fix chain
        [Test] static void Patch_HitFix_FrenchThenEnglishExe()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(0x3117D3, HITFIX_OLD);
                TryHitFix();
                Eq(1, hitFixState, "French: state");
                EqBytes(Bytes("8D4418FF 99 F7FB 909090909090"), g.Get(0x3117D3, 13), "French: lea eax,[eax+ebx-1] / cdq / idiv ebx / nop x6");
                Ok(g.AllZero(0x311553, 13), "French: the English place untouched");
            }
            hitFixState = 0;
            using (FakeGame g = new FakeGame())
            {
                g.Put(0x311553, HITFIX_OLD);
                TryHitFix();
                Eq(1, hitFixState, "English: state");
                EqBytes(HITFIX_NEW, g.Get(0x311553, 13), "English: new bytes");
                Ok(g.AllZero(0x3117D3, 13), "English: the French place untouched");
            }
            hitFixState = 0;
            using (FakeGame g = new FakeGame())
            {
                PatchSaid(TryHitFix);
                Eq(-1, hitFixState, "neither exe: unavailable");
            }
        }

        // the game's wait for the turn of the screen (fades) counts three of them when DOSBox's screen is three times faster
        [Test] static void Patch_Fades_ThreeTurnsOfTheScreen()
        {
            for (int l = 0; l < 2; l++)                 // English, French
                using (FakeGame g = new FakeGame())
                {
                    uint at = l == 0 ? 0x2E421Cu : 0x2E435Cu, driver = l == 0 ? 0x44B19Cu : 0x44B24Cu;
                    string load = "A1" + BitConverter.ToString(BitConverter.GetBytes(driver)).Replace("-", ""), rest = "FF501C85C075F4" + load + "FF501C85C074F4C3";
                    g.Put(at, load + rest);
                    retraceState = 0; PatchSaid(TryRetrace);
                    Eq(0, retraceState, "the free area is not there yet: again later"); EqBytes(Bytes(load + rest), g.Get(at, 25), "untouched");
                    g.PutUInt(l == 0 ? HdPayloadEn.PoolVar : HdPayloadFr.PoolVar, HdPayloadFr.PoolBase);
                    PatchSaid(TryRetrace);
                    Eq(1, retraceState, "state");
                    byte[] j = g.Get(at, 25), c = g.Get(RETRACE_CAVE, 19), e = g.Get(RETRACE_END, 9);
                    Eq((byte)0xE9, j[0], "jmp"); Eq((int)RETRACE_CAVE, (int)at + 5 + BitConverter.ToInt32(j, 1), "to the cave");
                    EqBytes(Bytes(rest), Slice(j, 5, 20), "the rest as it was: a wait under way ends in it");
                    EqBytes(Bytes("52 66BADA03 B4"), Slice(c, 0, 6), "edx kept, port 3DA, ah =");
                    Eq((byte)SCREEN_TURNS, c[6], "as many turns as DOSBox makes for one of 1996");
                    EqBytes(Bytes("ECA80875FB ECA80874FB EB"), Slice(c, 7, 11), "until bit 3 falls, until it rises, on to the end");
                    Eq((int)RETRACE_END, (int)RETRACE_CAVE + 19 + (sbyte)c[18], "the end");
                    EqBytes(Bytes("FECC 75"), Slice(e, 0, 3), "one less, again"); Eq((int)RETRACE_CAVE + 7, (int)RETRACE_END + 4 + (sbyte)e[3], "from the first wait");
                    EqBytes(Bytes("5A 6A01 58 C3"), Slice(e, 4, 5), "edx, eax = 1 as the game's routine gave, back");
                    string said = PatchSaid(() => { retraceState = 0; TryRetrace(); });
                    Eq(1, retraceState, "TN+ opened again"); Eq("", said, "nothing said twice");
                }
        }

        static void PatchPhysGame(FakeGame g, bool english)
        {
            g.Put(PHYSFIX_AT[english ? 1 : 0], PHYSFIX_OLD);
            g.Put(PHYSFIX2_AT[english ? 1 : 0], PHYSFIX2_OLD);
            g.Put(LANDFIX_AT[english ? 1 : 0], LANDFIX_OLD);
            g.Put(IDLEFIX2_AT[0], IDLEFIX2_OLD);        // same place in both exe
            g.Put(IDLEFIX_AT[0], IDLEFIX_OLD);
        }

        [Test] static void Patch_PhysFix_AllPartsFrench()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPhysGame(g, false);
                string said = PatchSaid(TryPhysFix);
                Eq(1, physFixState, "state");
                EqBytes(Bytes("31ED892D"), g.Get(0x3121F7, 4), "remainder cleared: jmp +6 -> xor ebp,ebp");
                EqBytes(Bytes("81FD83000000"), g.Get(0x3121DA, 6), "cmp ebp,0x28F -> cmp ebp,0x83");
                EqBytes(IDLEFIX2_NEW, g.Get(0x280CB4, IDLEFIX2_NEW.Length), "idle turn step");
                EqBytes(IDLEFIX_NEW, g.Get(0x280C58, IDLEFIX_NEW.Length), "idle gesture chance");
                foreach (string n in new[] { "Physics speed fix ON", "Landing fix ON", "Physics smoothing ON", "Idle turn speed ON", "Idle animation fix ON" }) Has(said, n, "said");
                Ok(said.IndexOf("Landing fix ON") < said.IndexOf("Physics smoothing ON"), "the landing fix before the smoothing");
            }
        }

        // the three loops that could turn for ever compare as unsigned numbers, and the smoothing's short slices never go in
        // without them
        [Test] static void Patch_PhysFix_NoSmoothingWithoutTheLandingFix()
        {
            uint[] first = { 0x312F74, 0x312CF4 };          // French, English
            string[] was = { "3B160F9CC0", "3B170F9CC0", "3B130F9CC0" }, want = { "3B160F92C0", "3B170F92C0", "3B130F92C0" };
            for (int l = 0; l < 2; l++)
            {
                physFixState = 0;
                using (FakeGame g = new FakeGame())
                {
                    PatchPhysGame(g, l == 1);
                    for (uint i = 0; i < 3; i++) EqBytes(Bytes(was[i]), g.Get(first[l] + 0x20 * i, 5), "loop " + i + " as the game has it");
                    TryPhysFix();
                    for (uint i = 0; i < 3; i++) EqBytes(Bytes(want[i]), g.Get(first[l] + 0x20 * i, 5), "loop " + i + ": setl -> setb");
                    int changed = 0;
                    byte[] now = g.Get(first[l], LANDFIX_OLD.Length);
                    for (int i = 0; i < now.Length; i++) if (now[i] != LANDFIX_OLD[i]) changed++;
                    Eq(3, changed, "three bytes and no more");
                    EqBytes(PHYSFIX2_NEW, g.Get(PHYSFIX2_AT[l], 6), "smoothing");
                }
                physFixState = 0;
                using (FakeGame g = new FakeGame())
                {
                    PatchPhysGame(g, l == 1);
                    g.Put(first[l] + 0x42, "0F9EC0");       // the third loop is not the game's
                    string said = PatchSaid(TryPhysFix);
                    Has(said, "Landing fix unavailable", "said");
                    EqBytes(PHYSFIX2_OLD, g.Get(PHYSFIX2_AT[l], 6), "smoothing left out");
                    EqBytes(Bytes(was[0]), g.Get(first[l], 5), "no loop changed");
                    Eq(1, physFixState, "the speed fix all the same");
                    EqBytes(IDLEFIX_NEW, g.Get(0x280C58, IDLEFIX_NEW.Length), "idle gestures applied anyway");
                }
            }
        }

        // what is left of a turn after its slices of 30 ms, for every length up to a minute: a rest that is played is never
        // under 2 ms (1 to 3 of 65536 s after 390, 420... ms stopped the game), and no frame of 4 ms or more goes unplayed
        [Test] static void Patch_PhysFix_NoSliceTooShortNoFrameSkipped()
        {
            int limit = BitConverter.ToInt32(PHYSFIX2_NEW, 2), slice = 1966, shortest = int.MaxValue;     // 1966: [0x453991], 0.03 s
            for (int ms = 1; ms <= 60000; ms++)
            {
                int raw = (int)(ms * 65536L / 1000), rest = raw % slice;
                if (rest > limit) shortest = Math.Min(shortest, rest);
                if (ms >= 4 && ms < 30) Ok(rest > limit, ms + " ms: played at once");
            }
            Ok(shortest * 1000L >= 2 * 65536, "shortest rest played: " + shortest + " of 65536 s");
            Ok((1L << 32) / shortest * 33 / 65536 < 32768, "speed / slice fits at 33 m/s");
        }

        [Test] static void Patch_PhysFix_EnglishAddresses()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPhysGame(g, true);
                TryPhysFix();
                Eq(1, physFixState, "state");
                EqBytes(LANDFIX_NEW, g.Get(0x312CF4, LANDFIX_NEW.Length), "landing fix at 0x312CF4");
                EqBytes(PHYSFIX_NEW, g.Get(0x311F77, 4), "physics fix at 0x311F77");
                EqBytes(PHYSFIX2_NEW, g.Get(0x311F5A, 6), "smoothing at 0x311F5A");
                EqBytes(IDLEFIX2_NEW, g.Get(0x280CB4, IDLEFIX2_NEW.Length), "idle turn step");
                EqBytes(IDLEFIX_NEW, g.Get(0x280C58, IDLEFIX_NEW.Length), "idle gesture chance");
                Ok(g.AllZero(0x3121F7, 4) && g.AllZero(0x3121DA, 6) && g.AllZero(0x312F74, LANDFIX_NEW.Length), "French places untouched");
            }
        }

        // the jets by the clock: what is left under 5 ms of a turn waits; without them, and in a game that has it already, as it was
        [Test] static void Patch_PhysFix_SmoothingWithTheJets()
        {
            byte[][] with = { PHYSFIX2_JETS, PHYSFIX2_NEW };
            try
            {
                foreach (bool english in new[] { false, true })
                    foreach (int first in new[] { 28, 0 })
                        using (FakeGame g = new FakeGame())
                        {
                            uint at = PHYSFIX2_AT[english ? 1 : 0]; byte[] its = with[first > 0 ? 0 : 1];
                            PatchPhysGame(g, english);
                            OptJets = first; physFixState = 0;
                            Has(PatchSaid(TryPhysFix), "Physics smoothing ON", "said");
                            EqBytes(its, g.Get(at, 6), "jets = " + first);
                            foreach (int then in new[] { 0, 28 })
                            {
                                OptJets = then; physFixState = 0;
                                Eq("", PatchSaid(TryPhysFix), "opened again: quiet");
                                Eq(1, physFixState, "opened again");
                                EqBytes(its, g.Get(at, 6), "jets = " + first + ", then " + then + ": DOSBox would not see another number");
                            }
                        }
            }
            finally { OptJets = 0; }
        }

        // the jump jets by the clock (ini jets): the number is in the compare, TN+ opened again leaves this game's number
        [Test] static void Patch_Jets_KickEverySoManyMs()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(0x288F4A, "8A42033C01720F770D668B1A4366891A6683FB02"); g.Put(0x288F68, "66C7020000");
                OptJets = JETS_1996;
                string said = PatchSaid(TryJets);
                Eq(1, jetsState, "state"); Has(said, "Jump jets ON", "said"); Has(said, "80 ms", "said");
                EqBytes(Bytes("807A0301740766C7025800EB0966011A66833A50"), g.Get(0x288F4A, 20), "80 ms");
                EqBytes(Bytes("66832A5090"), g.Get(0x288F68, 5), "80 ms, after a kick");
                OptJets = 28; jetsState = 0;
                Eq("", PatchSaid(TryJets), "opened again: quiet");
                Eq(1, jetsState, "opened again");
                Eq(80, g.Get(0x288F4A + 19, 1)[0], "DOSBox would not see another number: the game keeps the first");
                EqBytes(Bytes("66832A5090"), g.Get(0x288F68, 5), "there too");
            }
            foreach (string[] two in new[] { new[] { "8A42033C01720F770D668B1A4366891A6683FB03", "66C7020000" }, new[] { "8A42033C01720F770D668B1A4366891A6683FB02", "66C7020100" } })
                using (FakeGame g = new FakeGame())
                {
                    g.Put(0x288F4A, two[0]); g.Put(0x288F68, two[1]);        // one of the two is not the game's
                    OptJets = 80; jetsState = 0;
                    Has(PatchSaid(TryJets), "Jump jets unavailable", "said");
                    Eq(-1, jetsState, "unknown bytes"); EqBytes(Bytes(two[0]), g.Get(0x288F4A, 20), "nothing written"); EqBytes(Bytes(two[1]), g.Get(0x288F68, 5), "nothing written there");
                }
        }

        [Test] static void Patch_Jets_WhatTheIniSays()
        {
            string[] said = { "80", "0", "", "-5", "off", "3", "120", "500", "1" };
            int[] ms = { 80, 0, 0, 0, 0, 8, 120, 120, 8 };
            for (int i = 0; i < said.Length; i++) Eq(ms[i], JetsMs(said[i]), "jets = " + said[i]);
            for (int m = 8; m <= 120; m++) Ok(JetsNew(m)[19] == m && JetsNew(m)[9] == m + 8 && JetsNew(m).Length == JETS_OLD.Length && Jets2New(m)[3] == m && Jets2New(m).Length == JETS2_OLD.Length, "one byte holds " + m);
        }

        [Test] static void Patch_PhysFix_UnknownMainPartStopsTheChain()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPhysGame(g, false);
                g.Put(0x3121F7, "EB07892D");            // not the game's jmp +6
                PatchSaid(TryPhysFix);
                Eq(-1, physFixState, "state");
                EqBytes(PHYSFIX2_OLD, g.Get(0x3121DA, 6), "smoothing not applied");
                EqBytes(IDLEFIX2_OLD, g.Get(0x280CB4, IDLEFIX2_OLD.Length), "idle turn not applied");
                EqBytes(IDLEFIX_OLD, g.Get(0x280C58, IDLEFIX_OLD.Length), "idle gestures not applied");
            }
        }

        [Test] static void Patch_PhysFix_SmoothingIsOptional()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPhysGame(g, false);
                g.Put(0x3121DA, "81FD90020000");        // another value than 0x28F
                string said = PatchSaid(TryPhysFix);
                Eq(1, physFixState, "the physics fix stays on");
                EqBytes(Bytes("81FD90020000"), g.Get(0x3121DA, 6), "unknown smoothing bytes left");
                Has(said, "Physics smoothing unavailable", "said");
                EqBytes(IDLEFIX2_NEW, g.Get(0x280CB4, IDLEFIX2_NEW.Length), "idle turn applied anyway");
                EqBytes(IDLEFIX_NEW, g.Get(0x280C58, IDLEFIX_NEW.Length), "idle gestures applied anyway");
            }
        }

        [Test] static void Patch_PhysFix_IdleGesturesNeedTheIdleTurn()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPhysGame(g, false);
                g.Put(0x280CB4, "3D23020000");          // idle turn code not the game's
                PatchSaid(TryPhysFix);
                Eq(1, physFixState, "state");
                EqBytes(PHYSFIX2_NEW, g.Get(0x3121DA, 6), "smoothing applied");
                EqBytes(IDLEFIX_OLD, g.Get(0x280C58, IDLEFIX_OLD.Length), "idle gestures left as the game has them");
            }
            physFixState = 0;
            using (FakeGame g = new FakeGame())
            {
                PatchPhysGame(g, false);
                g.Put(0x280CB4, IDLEFIX2_NEW);          // idle turn already fixed (TN+ attached again): gestures follow
                TryPhysFix();
                EqBytes(IDLEFIX_NEW, g.Get(0x280C58, IDLEFIX_NEW.Length), "idle gestures applied");
            }
        }

        // ================================================================ TryPieces
        [Test] static void Patch_TryPieces_WaitsForTheFreeArea()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPutAll(g, PatchPieceAt[0], PatchPieceOld[0]);
                int r = 9;
                string said = PatchSaid(delegate { r = PatchPieces(); });
                Eq(0, r, "0: look again later");
                Eq("", said, "nothing said");
                Ok(g.AllZero(0x100000, 4), "code area not written");
                Ok(PatchIs(g, 0x100100, "E812345678"), "hook not written");
            }
        }

        [Test] static void Patch_TryPieces_AllPiecesOfTheFirstExe()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                PatchPutAll(g, PatchPieceAt[0], PatchPieceOld[0]);
                int r = 0;
                string said = PatchSaid(delegate { r = PatchPieces(); });
                Eq(1, r, "result");
                Ok(PatchIs(g, 0x100000, "C3909090"), "code written");
                Ok(PatchIs(g, 0x100100, "E8FBFEFFFF"), "hook written");
                Ok(g.AllZero(0x100010, 4) && g.AllZero(0x100110, 5), "the other exe's places untouched");
                Has(said, "Made-up fix ON: it works", "said");
            }
        }

        [Test] static void Patch_TryPieces_OtherExeAllOrNothing()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, true);                     // either pool variable will do
                PatchPutAll(g, PatchPieceAt[1], PatchPieceOld[1]);
                Eq(1, PatchPieces(), "result");
                Ok(PatchIs(g, 0x100010, "C3CCCCCC") && PatchIs(g, 0x100110, "E8EBFEFFFF"), "second exe's pieces written");
                // the first exe's code area matched (free) but its hook did not: none of its pieces written
                Ok(g.AllZero(0x100000, 4), "first exe's code area left free");
                Ok(g.AllZero(0x100100, 5), "first exe's hook place untouched");
            }
        }

        [Test] static void Patch_TryPieces_AlreadyNewIsOnQuietly()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                PatchPutAll(g, PatchPieceAt[0], PatchPieceNew[0]);
                int r = 0;
                string said = PatchSaid(delegate { r = PatchPieces(); });
                Eq(1, r, "result");
                Eq("", said, "nothing said");
            }
        }

        [Test] static void Patch_TryPieces_MixOfOldAndNewCompleted()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                g.Put(0x100000, "C3909090");            // code already there (an earlier run), hook still the game's
                g.Put(0x100100, "E812345678");
                int r = 0;
                string said = PatchSaid(delegate { r = PatchPieces(); });
                Eq(1, r, "result");
                Ok(PatchIs(g, 0x100100, "E8FBFEFFFF"), "hook written");
                Has(said, "Made-up fix ON", "said");
            }
        }

        [Test] static void Patch_TryPieces_UnknownOrTakenNothingWritten()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                g.Put(0x100100, "E812345679");          // first exe: hook not the game's
                g.Put(0x100010, "00000001");            // second exe: hook fine but its code area is not free
                g.Put(0x100110, "E8ABCDEF01");
                int r = 0;
                string said = PatchSaid(delegate { r = PatchPieces(); });
                Eq(-1, r, "result");
                Has(said, "Made-up fix unavailable: unexpected game code or memory", "said");
                Ok(g.AllZero(0x100000, 4), "first exe's code area untouched");
                Ok(PatchIs(g, 0x100010, "00000001") && PatchIs(g, 0x100110, "E8ABCDEF01"), "second exe untouched");
            }
        }

        // ================================================================ fixes on TryPieces, with their own tables
        [Test] static void Patch_TurretFix_FrenchOrEnglishCode()
        {
            No(TurretFix.New[0][0] == TurretFix.New[1][0], "the two exe's code differs (else this test proves nothing)");
            for (int l = 0; l < 2; l++)
            {
                turretFixState = 0;
                using (FakeGame g = new FakeGame())
                {
                    PatchPool(g, l == 1);
                    // the code areas are free (zeros, their Old), the hooks hold the game's bytes
                    for (int i = TurretFix.Zones; i < TurretFix.At[l].Length; i++) g.Put(TurretFix.At[l][i], TurretFix.Old[l][i]);
                    TryTurretFix();
                    Eq(1, turretFixState, "exe " + l + ": state");
                    for (int i = 0; i < TurretFix.At[l].Length; i++)
                        Ok(PatchIs(g, TurretFix.At[l][i], TurretFix.New[l][i]), "exe " + l + ": piece " + i + " at 0x" + TurretFix.At[l][i].ToString("X"));
                }
            }
        }

        [Test] static void Patch_DescramblerAndFillerFix()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                for (int i = DescramblerFix.Zones; i < DescramblerFix.At[0].Length; i++) g.Put(DescramblerFix.At[0][i], DescramblerFix.Old[0][i]);
                PatchPutAll(g, FillerFix.At[1], FillerFix.Old[1]);     // the filler's English bytes in the same made-up game
                TryDescramblerFix();
                TryFillerFix();
                Eq(1, descrFixState, "descrambler state");
                Eq(1, fillerFixState, "filler state");
                for (int i = 0; i < DescramblerFix.At[0].Length; i++) Ok(PatchIs(g, DescramblerFix.At[0][i], DescramblerFix.New[0][i]), "descrambler piece " + i);
                for (int i = 0; i < FillerFix.At[1].Length; i++) Ok(PatchIs(g, FillerFix.At[1][i], FillerFix.New[1][i]), "filler piece " + i);
            }
        }

        [Test] static void Patch_AshfordFix_UnknownExeQuietlyOff()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                string said = PatchSaid(TryAshfordFix);
                Eq(-1, ashfordState, "state");
                Eq("", said, "nothing said: another exe simply has no such call");
                Ok(g.AllZero(AshfordFix.At[0][0], AshfordFix.New[0][0].Length / 2), "nothing written");
            }
        }

        [Test] static void Patch_ColumnFix_BothExesWithoutAFreshGameOrHd()
        {
            for (int l = 0; l < 2; l++)
                foreach (bool hd in new[] { false, true })
                    using (FakeGame g = new FakeGame())
                    {
                        PatchPool(g, l == 0);
                        OptHD = hd; hdState = hd ? 1 : -1; OptSpeedFix = false; columnState = 0;   // no switch turns it off
                        for (int i = 0; i < 3; i++) g.Put(ColumnFix.At[l][i], ColumnFix.Old[l][i]);
                        string said = PatchSaid(TryColumnFix);
                        Eq(1, columnState, "exe " + l + ": state");
                        for (int i = 0; i < 3; i++)
                        {
                            Ok(PatchIs(g, ColumnFix.At[l][i], ColumnFix.New[l][i]), "exe " + l + ", place " + i);
                            uint end = ColumnFix.At[l][i] + (uint)ColumnFix.Old[l][i].Length / 2;
                            Ok(g.AllZero(ColumnFix.At[l][i] - 8, 8) && g.AllZero(end, 8), "exe " + l + ", place " + i + ": nothing else written");
                        }
                        Has(said, "Landing freeze fix ON", "said");
                        columnState = 0;
                        Eq("", PatchSaid(TryColumnFix), "TN+ opened again: already there, nothing said");
                        Eq(1, columnState, "exe " + l + ": still on");
                    }
        }

        [Test] static void Patch_ColumnFix_OtherBytesQuietlyOff()
        {
            using (FakeGame g = new FakeGame())
            {
                columnState = 0;
                Eq("", PatchSaid(TryColumnFix), "the game's memory is not ready: nothing said");
                Eq(0, columnState, "looked at again later");
            }
            for (int l = 0; l < 2; l++)
                for (int odd = 0; odd < 3; odd++)
                    using (FakeGame g = new FakeGame())
                    {
                        PatchPool(g, l == 0); columnState = 0;
                        for (int i = 0; i < 3; i++) g.Put(ColumnFix.At[l][i], ColumnFix.Old[l][i]);
                        byte[] last = Hex(ColumnFix.Old[l][odd]); last[last.Length - 1] ^= 1;
                        g.Put(ColumnFix.At[l][odd], last);
                        Eq("", PatchSaid(TryColumnFix), "nothing said");
                        Eq(-1, columnState, "exe " + l + ", place " + odd + ": state");
                        for (int i = 0; i < 3; i++) if (i != odd) Ok(PatchIs(g, ColumnFix.At[l][i], ColumnFix.Old[l][i]), "exe " + l + ", place " + i + " left as the game has it");
                    }
        }

        [Test] static void Patch_AshfordFix_FrenchDeceased()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                g.Put(AshfordFix.At[1][2], AshfordFix.Old[1][2]);      // English then French: the French hook
                string said = PatchSaid(TryAshfordFix);
                Eq(1, ashfordState, "state");
                Ok(PatchIs(g, AshfordFix.At[1][0], AshfordFix.New[1][0]), "code");
                // "Decede" with its e acutes in the game's code page 437 (0x82), then its NUL
                EqBytes(Bytes("44 82 63 82 64 82 00"), g.Get(AshfordFix.At[1][1], 7), "the French text");
                Ok(PatchIs(g, AshfordFix.At[1][2], AshfordFix.New[1][2]), "hook");
                Has(said, "Ashford fix ON", "said");
            }
        }

        [Test] static void Patch_NativeFixes_WaitForTheFreeAreaThenNeedAFreshGame()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(NativeFixes.SkyAt[1][0], NativeFixes.SkyOld[1][0]);
                TryNativeFixes();
                Eq(0, skyFixState, "no free area yet: sky fix waits");
                Eq(0, droneFixState, "no free area yet: drone fix waits");
                PatchPool(g, false);
                TryNativeFixes();                       // no game start counted for this DOSBox: not in place
                Eq(-1, skyFixState, "sky fix off");
                Eq(-1, droneFixState, "drone fix off");
                Eq(-1, soundFixState, "sound fix off");
                Eq(-1, pauseFixState, "pause fix off");
                Eq(-1, clockFixState, "clock fix off");
                Ok(PatchIs(g, NativeFixes.SkyAt[1][0], NativeFixes.SkyOld[1][0]), "sky code left as the game has it");
            }
        }

        [Test] static void Patch_NativeFixes_FirstGameStartFrench()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                OptInPlaceAttach = true; pidGames[gamePid] = 1;
                g.Put(NativeFixes.SkyAt[1][0], NativeFixes.SkyOld[1][0]);     // English then French
                g.Put(NativeFixes.DroneAt[1][0], NativeFixes.DroneOld[1][0]);
                g.Put(NativeFixes.SoundAt[1][0], NativeFixes.SoundOld[1][0]);
                TryNativeFixes();
                Eq(1, skyFixState, "sky fix");
                Eq(1, droneFixState, "drone fix");
                Ok(PatchIs(g, NativeFixes.SkyAt[1][0], NativeFixes.SkyNew[1][0]), "sky code rewritten");
                Ok(PatchIs(g, NativeFixes.DroneAt[1][0], NativeFixes.DroneNew[1][0]), "drone test rewritten");
                Eq(1, soundFixState, "sound fix");
                Ok(PatchIs(g, NativeFixes.SoundAt[1][0], NativeFixes.SoundNew[1][0]), "sound slots checked");
            }
        }

        // the two places where a question of the game is answered No, both exes; and pause_fix = 0
        [Test] static void Patch_PauseFix_BothLanguagesAndSwitch()
        {
            uint[][] at = { new uint[] { 0x245804, 0x24589E }, new uint[] { 0x24586F, 0x245909 } };        // English, French
            for (int n = 0; n < 4; n++)
                using (FakeGame g = new FakeGame())
                {
                    int l = n % 2;
                    bool on = n < 2;
                    PatchPool(g, l == 0);
                    OptInPlaceAttach = true; pidGames[gamePid] = 1; pauseFixState = 0; OptPauseFix = on;
                    for (int i = 0; i < 2; i++) g.Put(at[l][i], NativeFixes.PauseOld[l][i]);
                    string said = PatchSaid(TryNativeFixes);
                    Eq(on ? 1 : 0, pauseFixState, "exe " + l + ": state");
                    Eq(on, said.Contains("Pause fix ON"), "exe " + l + ": said");
                    for (int i = 0; i < 2; i++)
                        Ok(PatchIs(g, at[l][i], (on ? NativeFixes.PauseNew : NativeFixes.PauseOld)[l][i]), "exe " + l + ", place " + i);
                    // no byte of the handler around them: what comes before the key's, and its shared end after the click's
                    Ok(g.AllZero(at[l][0] - 8, 8) && g.AllZero(at[l][0] + 28, (int)(at[l][1] - at[l][0] - 28)) && g.AllZero(at[l][1] + 28, 8), "exe " + l + ": nothing else written");
                }
        }

        // the armour that comes back (suits, tanks) by the clock: ini armour_back, and always with the jets by the clock (ini
        // jets); what the jets burn: only with those jets. Both exes, each with its own code
        [Test] static void Patch_ClockFix_ArmourAloneOrWithTheJets()
        {
            uint[] at = { 0x289FFF, 0x28E95B, 0x28911E };                                                   // the same places in both
            try
            {
                for (int n = 0; n < 8; n++)
                    using (FakeGame g = new FakeGame())
                    {
                        int l = n & 1, jets = (n & 2) != 0 ? 28 : 0;                                        // English, French
                        bool armour = (n & 4) != 0;
                        int asked = jets > 0 ? 3 : armour ? 2 : 0;
                        string what = "jets = " + jets + ", armour_back = " + (armour ? 1 : 0) + ", exe " + l;
                        PatchPool(g, l == 0);
                        OptInPlaceAttach = true; pidGames[gamePid] = 1; clockFixState = 0; OptJets = jets; OptArmourBack = armour;
                        for (int i = 0; i < 3; i++) { Eq(at[i], NativeFixes.ClockAt[l][i], "place " + i); g.Put(at[i], NativeFixes.ClockOld[l][i]); }
                        string said = PatchSaid(TryNativeFixes);
                        Eq(asked > 0 ? 1 : 0, clockFixState, what + ": state");
                        Eq(asked > 0, said.Contains("Clock fix ON: armour comes back"), what + ": said");
                        Eq(asked > 2, said.Contains("jets burn"), what + ": the jets said");
                        for (int i = 0; i < 3; i++)
                        {
                            Ok(PatchIs(g, at[i], (i < asked ? NativeFixes.ClockNew : NativeFixes.ClockOld)[l][i]), what + ", place " + i);
                            Ok(g.AllZero(at[i] - 8, 8) && g.AllZero(at[i] + (uint)NativeFixes.ClockOld[l][i].Length / 2, 8), what + ", place " + i + ": nothing else written");
                        }
                    }
            }
            finally { OptJets = 0; OptArmourBack = ARMOUR_BACK; }
        }

        // the third piece (what the jets burn) is the same code of the game in both exes: it must never be looked for alone,
        // the English one would go into a French game. The first two tell the exes apart
        [Test] static void Patch_ClockFix_ItsFirstTwoPiecesTellTheLanguage()
        {
            Eq(NativeFixes.ClockOld[0][2], NativeFixes.ClockOld[1][2], "the jets' fuel: the same code in both");
            No(NativeFixes.ClockNew[0][2] == NativeFixes.ClockNew[1][2], "the jets' fuel: ours reads each exe's own clock");
            for (int i = 0; i < 2; i++) No(NativeFixes.ClockOld[0][i] == NativeFixes.ClockOld[1][i], "piece " + i + " tells them apart");
        }

        // the game's own routine is known by its sum only: made up bytes stand for it here (their sum laid before the first test)
        static readonly string[] skySums = SkySums();
        static string[] SkySums()
        {
            string[] was = (string[])SkyPictures.SeenSum.Clone();
            for (int l = 0; l < 2; l++) SkyPictures.SeenSum[l] = Sha256(SkyCode(l));
            return was;
        }
        internal static byte[] SkyCode(int l) { return MadeUp(SkyPictures.SeenSize, 240 + l); }

        // the Earth and the moon held with the land: the same code in every display, 1280x720 and the game's own 320x400 too
        // (until the 1.2.13 beta 1 those two were left as they were), in the running game's language, once
        [Test] static void Patch_SkyPictures_InEveryDisplay()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < 4; k++)                                   // 320x400, 640x400, 848x480, 1280x720
                    using (FakeGame g = new FakeGame())
                    {
                        PatchPool(g, l == 1);
                        OptInPlaceAttach = true; pidGames[gamePid] = 1; OptHD = k > 0; hdState = k > 0 ? 1 : 0; OptHd720 = k == 3; skyPicState = 0;
                        if (k > 1) { fovState = 1; g.PutUInt(FOV_CAVE, 0xB3EC); g.Put(FOV_HOOK[l == 0 ? 1 : 0], TRUE_A_NEW[l == 0 ? 1 : 0]); }
                        g.Put(SkyPictures.SeenAt[l], SkyCode(l));
                        string said = PatchSaid(TryNativeFixes), w = "game " + l + ", display " + k;
                        Eq(1, skyPicState, w); Has(said, "Sky pictures fix ON", w);
                        byte[] now = g.Get(SkyPictures.SeenAt[l], SkyPictures.SeenSize), want = SkyCode(l); Hex(SkyPictures.New[l]).CopyTo(want, (int)(SkyPictures.At[l] - SkyPictures.SeenAt[l]));
                        EqBytes(want, now, w + ": ours, the rest of the routine as the game has it");
                        Eq(1, TrySkyPictures(), w + ": already there"); EqBytes(want, g.Get(SkyPictures.SeenAt[l], SkyPictures.SeenSize), w + ": nothing written twice");
                    }
        }

        [Test] static void Patch_SkyPictures_OffOrUnknownCodeLeavesTheGame()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < 2; k++)
                    using (FakeGame g = new FakeGame())
                    {
                        PatchPool(g, l == 1);
                        OptInPlaceAttach = true; pidGames[gamePid] = 1; OptHD = true; hdState = 1; skyPicState = 0; OptSkyPictures = k == 1;
                        byte[] was = SkyCode(l); if (k == 1) was[was.Length - 1] ^= 1;
                        g.Put(SkyPictures.SeenAt[l], was); TryNativeFixes();
                        Eq(k == 0 ? 0 : -1, skyPicState, k == 0 ? "sky_pictures = 0: not tried" : "one byte that is not the game's: refused");
                        EqBytes(was, g.Get(SkyPictures.SeenAt[l], SkyPictures.SeenSize), "left as the game has it");
                    }
        }

        // TN+ opened again on a running game: nothing written, whether our code is there or not
        [Test] static void Patch_SkyPictures_RunningGameIsLeftAlone()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < 2; k++)
                    using (FakeGame g = new FakeGame())
                    {
                        PatchPool(g, l == 1);
                        OptInPlaceAttach = false; pidGames[gamePid] = 1; OptHD = true; hdState = 1; skyPicState = 0;
                        byte[] was = SkyCode(l); if (k == 1) Hex(SkyPictures.New[l]).CopyTo(was, (int)(SkyPictures.At[l] - SkyPictures.SeenAt[l]));
                        g.Put(SkyPictures.SeenAt[l], was); TryNativeFixes();
                        Eq(-1, skyPicState, "not tried again"); EqBytes(was, g.Get(SkyPictures.SeenAt[l], SkyPictures.SeenSize), "as it was");
                    }
        }

        // our code: inside the game's routine, after its entry; its ways out go to the rest of that same routine
        [Test] static void Patch_SkyPictures_StaysInItsRoutine()
        {
            foreach (string s in skySums) Ok(s != null && System.Text.RegularExpressions.Regex.IsMatch(s, "^[0-9a-f]{64}$"), "a SHA-256");
            No(skySums[0] == skySums[1], "one for each game"); Eq(SkyPictures.New[0].Length, SkyPictures.New[1].Length, "same size in both games");
            for (int l = 0; l < 2; l++)
            {
                byte[] c = Hex(SkyPictures.New[l]); uint a = SkyPictures.At[l], b = SkyPictures.SeenAt[l];
                Eq(6, (int)(a - b), "after the entry"); Ok(a + c.Length <= b + 0x148, "before the scaled draw");
                Eq(0xEB, (int)c[c.Length - 7], "to the draw"); Eq(b + 0x148, a + (uint)c.Length - 5 + c[c.Length - 6], "the scaled draw");
                Eq(0xE9, (int)c[c.Length - 5], "to the end"); Eq(b + 0x1CA, unchecked(a + (uint)c.Length + (uint)BitConverter.ToInt32(c, c.Length - 4)), "the end of the routine");
            }
        }

        // the routine that notes a unit for the brackets and the unused one that holds the rest: known by their sums, made up bytes here
        static readonly string[][] bracketSums = BracketSums();
        static string[][] BracketSums()
        {
            string[][] was = new string[2][];
            for (int l = 0; l < 2; l++)
            {
                was[l] = (string[])BracketsFix.SeenSum[l].Clone();
                for (int i = 0; i < 2; i++) BracketsFix.SeenSum[l][i] = Sha256(BracketCode(l, i));
            }
            return was;
        }
        static byte[] BracketCode(int l, int i) { return MadeUp(BracketsFix.SeenSize[i], 230 + 2 * l + i); }
        static byte[] BracketOurs(int l, int i) { byte[] b = BracketCode(l, i); Hex(BracketsFix.New[l][i]).CopyTo(b, 0); return b; }

        // in every display, the game's language, once; and finished when TN+ was closed between the two places
        [Test] static void Patch_Brackets_InEveryDisplay()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < 5; k++)                                   // 320x400, 640x400, 848x480, 1280x720; the room already ours
                    using (FakeGame g = new FakeGame())
                    {
                        PatchPool(g, l == 1);
                        OptInPlaceAttach = true; pidGames[gamePid] = 1; OptHD = k > 0; hdState = k > 0 ? 1 : 0; OptHd720 = k == 3; bracketsState = 0;
                        for (int i = 0; i < 2; i++) g.Put(BracketsFix.At[l][i], k == 4 && i == 0 ? BracketOurs(l, i) : BracketCode(l, i));
                        string said = PatchSaid(TryNativeFixes), w = "game " + l + ", case " + k;
                        Eq(1, bracketsState, w); Has(said, "Brackets fix ON", w);
                        for (int i = 0; i < 2; i++) EqBytes(BracketOurs(l, i), g.Get(BracketsFix.At[l][i], BracketsFix.SeenSize[i]), w + ": ours, the rest as the game has it, place " + i);
                        No(PatchSaid(TryNativeFixes).Contains("Brackets"), w + ": once"); Eq(1, TryBrackets(), w + ": already there");
                    }
        }

        // another version (one byte that is not the game's, in one place or the other), or TN+ opened again on a running game:
        // nothing written in either place
        [Test] static void Patch_Brackets_UnknownCodeOrRunningGameIsLeftAlone()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < 4; k++)                                   // the room, the routine, a running game as it was, a running game with ours
                    using (FakeGame g = new FakeGame())
                    {
                        PatchPool(g, l == 1);
                        OptInPlaceAttach = k < 2; pidGames[gamePid] = 1; OptHD = true; hdState = 1; bracketsState = 0;
                        byte[][] was = { k == 3 ? BracketOurs(l, 0) : BracketCode(l, 0), k == 3 ? BracketOurs(l, 1) : BracketCode(l, 1) };
                        if (k < 2) was[k][was[k].Length - 1] ^= 1;
                        for (int i = 0; i < 2; i++) g.Put(BracketsFix.At[l][i], was[i]);
                        string said = PatchSaid(TryNativeFixes), w = "game " + l + ", case " + k;
                        Eq(-1, bracketsState, w); if (k < 2) Has(said, "Brackets fix unavailable", w);
                        for (int i = 0; i < 2; i++) EqBytes(was[i], g.Get(BracketsFix.At[l][i], BracketsFix.SeenSize[i]), w + ": place " + i + " as it was");
                    }
        }

        [Test] static void Patch_Brackets_WaitsForTheFreeAreaAndStaysInItsPlaces()
        {
            using (FakeGame g = new FakeGame()) { bracketsState = 0; TryNativeFixes(); Eq(0, bracketsState, "no game yet: it waits"); }
            List<string> all = new List<string>();
            for (int l = 0; l < 2; l++)
                for (int i = 0; i < 2; i++)
                {
                    string s = bracketSums[l][i], w = "game " + l + ", place " + i;
                    Ok(System.Text.RegularExpressions.Regex.IsMatch(s, "^[0-9a-f]{64}$"), w + ": a SHA-256"); No(all.Contains(s), w + ": one of its own"); all.Add(s);
                    byte[] c = Hex(BracketsFix.New[l][i]); Ok(c.Length <= BracketsFix.SeenSize[i], w + ": no longer than what it replaces");
                    Eq(0xC3, (int)c[c.Length - 1], w + ": ends with a return");
                    if (i == 0) continue;
                    int at = Array.IndexOf(c, (byte)0xE8), calls = 0; foreach (byte b in c) if (b == 0xE8) calls++;
                    Eq(1, calls, w + ": one call"); Eq(BracketsFix.At[l][0], unchecked(BracketsFix.At[l][1] + (uint)at + 5 + (uint)BitConverter.ToInt32(c, at + 1)), w + ": to its room");
                }
        }

        // each game's own addresses in our code, none of the other's: the count, the list and its end, the unit locked, the
        // units' classes, the props' types, the 3D window (as the game's own routines have them: brackets_fix.py test IMAGES)
        [Test] static void Patch_Brackets_EachGameItsOwnAddresses()
        {
            uint[][] room = { new[] { 0x35BF80U, 0x397CA0U, 0x397CA0U + 640, 0x35A93CU, 0x3C3241U, 0x3960C4U },
                              new[] { 0x35BFA0U, 0x397D50U, 0x397D50U + 640, 0x35A95CU, 0x3C32F1U, 0x396174U } };
            uint[][] note = { new[] { 0x35BF80U, 0x38FB40U }, new[] { 0x35BFA0U, 0x38FBF0U } };
            for (int l = 0; l < 2; l++)
                for (int i = 0; i < 2; i++)
                {
                    byte[] c = Hex(BracketsFix.New[l][i]);
                    uint[][] t = i == 0 ? room : note;
                    foreach (uint a in t[l]) Ok(DataKit.Contains(c, DataKit.Le(a)), "game " + l + ", place " + i + ": its own " + a.ToString("X"));
                    foreach (uint a in t[1 - l]) No(DataKit.Contains(c, DataKit.Le(a)), "game " + l + ", place " + i + ": not the other's " + a.ToString("X"));
                }
        }

        // the rain in HD: its room is a routine of the game known by its sum, made up bytes here
        static readonly string[] rainSums = RainSums();
        static string[] RainSums()
        {
            string[] was = (string[])RainFix.SeenSum.Clone();
            for (int l = 0; l < 2; l++) RainFix.SeenSum[l] = Sha256(MadeUp(RainFix.SeenSize, 250 + l));
            return was;
        }
        static void RainGame(FakeGame g, int l, int k)                    // k: 0 = 320x400, 1 = 640x400, 2 = 848x480, 3 = 1280x720
        {
            PatchPool(g, l == 0);
            OptInPlaceAttach = true; pidGames[gamePid] = 1; OptHD = k > 0; hdState = k > 0 ? 1 : 0; OptHd720 = k == 3; OptWide = OptWideTrue = OptWideAttach = k > 1; rainState = 0;
            HdPayload.Use(l == 0, k > 1, k == 3);
            g.Put(RainFix.At[l][0], MadeUp(RainFix.SeenSize, 250 + l));
            for (int i = 1; i < 3; i++) g.Put(RainFix.At[l][i], RainFix.Old[i]);
        }

        // in the three HD sizes, each its own code, once; 320x400 stays the game's
        [Test] static void Patch_Rain_InHdOnly()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < 4; k++)
                    using (FakeGame g = new FakeGame())
                    {
                        RainGame(g, l, k); string w = "game " + l + ", display " + k, said = PatchSaid(TryNativeFixes);
                        Eq(k > 0 ? 1 : -1, rainState, w); Eq(k > 0, said.Contains("Rain and snow in HD ON"), w + ": said");
                        byte[] room = MadeUp(RainFix.SeenSize, 250 + l);
                        if (k > 0) Hex(RainFix.New[l][k == 3 ? 1 : 0][0]).CopyTo(room, 0);
                        EqBytes(room, g.Get(RainFix.At[l][0], RainFix.SeenSize), w + ": the room");
                        for (int i = 1; i < 3; i++) Ok(PatchIs(g, RainFix.At[l][i], k > 0 ? RainFix.New[l][k == 3 ? 1 : 0][i] : RainFix.Old[i]), w + ": jump " + i);
                        if (k > 0) { Eq(1, TryRain(), w + ": already there"); g.Put(RainFix.At[l][2], RainFix.Old[2]); Eq(1, TryRain(), w + ": finished"); Ok(PatchIs(g, RainFix.At[l][2], RainFix.New[l][k == 3 ? 1 : 0][2]), w + ": jump 2 again"); }
                    }
        }

        // a byte that is not the game's in any of the three places, or a game that was already running: nothing written
        [Test] static void Patch_Rain_UnknownCodeOrRunningGameIsLeftAlone()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < 4; k++)
                    using (FakeGame g = new FakeGame())
                    {
                        RainGame(g, l, 3); string w = "game " + l + ", case " + k; OptInPlaceAttach = k < 3;
                        if (k < 3) { byte[] b = g.Get(RainFix.At[l][k], 4); b[3] ^= 1; g.Put(RainFix.At[l][k], b); }
                        byte[][] was = new byte[3][]; for (int i = 0; i < 3; i++) was[i] = g.Get(RainFix.At[l][i], i == 0 ? RainFix.SeenSize : 6);
                        PatchSaid(TryNativeFixes); Eq(-1, rainState, w);
                        for (int i = 0; i < 3; i++) EqBytes(was[i], g.Get(RainFix.At[l][i], was[i].Length), w + ": place " + i);
                    }
        }

        // the jumps lead into the room, and the code reads the variables its HD display really has
        [Test] static void Patch_Rain_JumpsAndVariables()
        {
            for (int l = 0; l < 2; l++)
            {
                Ok(System.Text.RegularExpressions.Regex.IsMatch(rainSums[l], "^[0-9a-f]{64}$"), "a SHA-256");
                for (int m = 0; m < 2; m++)
                {
                    string w = "game " + l + ", size " + m; string[] n = RainFix.New[l][m]; byte[] c = Hex(n[0]), a = Hex(n[1]), b = Hex(n[2]); uint[] at = RainFix.At[l];
                    Ok(c.Length <= RainFix.SeenSize, w + ": fits"); Eq(0xC3, (int)c[c.Length - 1], w + ": ends with a return");
                    Eq(at[0], unchecked(at[1] + 6 + (uint)BitConverter.ToInt32(a, 2)), w + ": the infrared's jump, to the start");
                    uint to = unchecked(at[2] + 5 + (uint)BitConverter.ToInt32(b, 1)); Ok(to > at[0] && to < at[0] + c.Length && c[to - at[0]] == 0x51, w + ": a drop's jump");
                    byte[] hd = m == 1 ? (l == 0 ? HdPayloadEn720.CodeBytes : HdPayloadFr720.CodeBytes) : l == 0 ? HdPayloadEnWide.CodeBytes : HdPayloadFrWide.CodeBytes;
                    // what the HD code itself does: mov [S_CANVAS], esi ; mov [W_CUR], eax ; mov edx, [SVCUR]
                    foreach (string s in m == 1 ? new[] { "893554694600", "A364694600", "8B15606A4600" } : new[] { "893574614600", "A384614600" })
                    {
                        byte[] q = Hex(s); Ok(DataKit.Contains(hd, q), w + ": the HD code has " + s);
                        byte[] v = new byte[4]; Array.Copy(q, q.Length - 4, v, 0, 4); Ok(DataKit.Contains(c, v), w + ": ours reads it");
                    }
                }
            }
        }

        [Test] static void Patch_Smoke_OnAndOff()
        {
            for (int l = 0; l < 2; l++)
                using (FakeGame g = new FakeGame())
                {
                    uint[] at = SmokeCloud.At[l]; int n = at.Length, e = n - SmokeCloud.Switches;
                    PatchPool(g, l == 0);
                    for (int i = 0; i < e; i++) g.Put(at[i], SmokeCloud.New[l][i]);         // (the game's own code is not in the repository)
                    g.Put(at[e - 2], new byte[8]);                                            // the behaviour as in the game: empty
                    for (int i = e; i < n; i++) g.Put(at[i], SmokeCloud.Off[l][i - e]);
                    for (int i = 0; i < SmokeCloud.SiteAt[l].Length; i++) g.Put(SmokeCloud.SiteAt[l][i], SmokeCloud.SiteOld[l][i]);
                    OptThickSmoke = true; smokeState = 0; TrySmoke();
                    Eq(1, smokeState, "on");
                    for (int i = 0; i < SmokeCloud.SiteAt[l].Length; i++) Ok(PatchIs(g, SmokeCloud.SiteAt[l][i], SmokeCloud.SiteOld[l][i]), "call " + i + ": left to the game, DOSBox would not see it");
                    for (int i = 0; i < SmokeCloud.SiteAt[l].Length; i++) g.Put(SmokeCloud.SiteAt[l][i], SmokeCloud.SiteNew[l][i]);       // what the game does at its first cloud
                    for (int i = 0; i < n; i++) Ok(PatchIs(g, at[i], SmokeCloud.New[l][i]), "piece " + i);
                    Eq(256, g.GetInt(at[e - 1]), "particles"); Eq(1, g.GetInt(at[e - 1] + 0xC), "drawn by ours");
                    OptThickSmoke = false; TrySmoke();
                    Eq(2, smokeState, "off");
                    for (int i = e; i < n; i++) Ok(PatchIs(g, at[i], SmokeCloud.Off[l][i - e]), "the grenade's effect and the switch are the game's again");
                    for (int i = 0; i < e; i++) Ok(PatchIs(g, at[i], SmokeCloud.New[l][i]), "piece " + i + " stays for the clouds still there");
                    OptThickSmoke = true; TrySmoke();
                    Eq(1, smokeState, "on again"); for (int i = e; i < n; i++) Ok(PatchIs(g, at[i], SmokeCloud.New[l][i]), "ours again");
                    OptThickSmoke = false; smokeState = 0; TrySmoke();                      // TN+ closed, then opened again with the option off
                    Eq(2, smokeState, "off in a game an earlier TN+ had changed");
                    for (int i = e; i < n; i++) Ok(PatchIs(g, at[i], SmokeCloud.Off[l][i - e]), "the game's own smoke there too");
                }
        }

        // the option off from the start: not one byte of the game changes, whatever is in memory
        [Test] static void Patch_Smoke_OffFromTheStart_NothingWritten()
        {
            for (int l = 0; l < 2; l++)
                using (FakeGame g = new FakeGame())
                {
                    PatchPool(g, l == 0);
                    uint[] at = SmokeCloud.At[l];
                    for (int i = at.Length - SmokeCloud.Switches; i < at.Length; i++) g.Put(at[i], SmokeCloud.Off[l][i - at.Length + SmokeCloud.Switches]);
                    byte[] before = (byte[])g.Mem.Clone();
                    OptThickSmoke = false; smokeState = 0; TrySmoke();
                    Eq(2, smokeState, "off"); EqBytes(before, g.Mem, "nothing written");
                }
        }

        [Test] static void Patch_Smoke_UnknownCode_NothingWritten()
        {
            for (int k = 0; k < SmokeCloud.At[1].Length + SmokeCloud.SiteAt[1].Length; k++)
                using (FakeGame g = new FakeGame())
                {
                    PatchPool(g, false);
                    uint[] at = SmokeCloud.At[1]; int n = at.Length, e = n - SmokeCloud.Switches;
                    for (int i = 0; i < e; i++) g.Put(at[i], SmokeCloud.New[1][i]);
                    for (int i = e; i < n; i++) g.Put(at[i], SmokeCloud.Off[1][i - e]);
                    for (int i = 0; i < SmokeCloud.SiteAt[1].Length; i++) g.Put(SmokeCloud.SiteAt[1][i], SmokeCloud.SiteOld[1][i]);
                    g.Mem[k < n ? at[k] : SmokeCloud.SiteAt[1][k - n]] ^= 0x40;
                    byte[] before = (byte[])g.Mem.Clone();
                    OptThickSmoke = true; smokeState = 0; TrySmoke();
                    Eq(-1, smokeState, "piece " + k + " not the game's: unavailable");
                    EqBytes(before, g.Mem, "nothing written");
                }
        }

        // ================================================================ object distance
        static void PatchObjGame(FakeGame g, bool english)
        {
            foreach (CodePatch p in OBJ_PATCHES) g.Put(english ? p.En : p.Fr, english ? p.OldEn : p.Old);
            PutProps(g, english ? 0 : 1); g.PutUInt(POOL_SIZE[english ? 0 : 1], 0x180000);
        }

        // the seven places of the trees fix: known by their sums, made up bytes here
        static readonly string[][] propsSums = PropsSums();
        static string[][] PropsSums()
        {
            string[][] was = new string[2][];
            for (int l = 0; l < 2; l++)
            {
                was[l] = (string[])PropsFix.SeenSum[l].Clone();
                for (int i = 0; i < was[l].Length; i++) PropsFix.SeenSum[l][i] = Sha256(PropsCode(l, i));
            }
            return was;
        }
        static byte[] PropsCode(int l, int i) { return MadeUp(PropsFix.New[l][i].Length / 2, 260 + 10 * l + i); }
        static void PutProps(FakeGame g, int l) { for (int i = 0; i < PropsFix.At[l].Length; i++) g.Put(PropsFix.At[l][i], PropsCode(l, i)); }

        // each game, alone or before Object distance, TN+ closed half way, opened again: all seven, once
        [Test] static void Patch_Props_GoInTogether()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < 4; k++)                                   // as the game has it, with Object distance, half done, all done in a running game
                    using (FakeGame g = new FakeGame())
                    {
                        OptObjDist = 2; propsState = 0; objState = 0; pidGames[gamePid] = 1;
                        PatchObjGame(g, l == 0);
                        for (int i = 0; i < PropsFix.At[l].Length; i++) if (k == 3 || (k == 2 && i % 2 == 0)) g.Put(PropsFix.At[l][i], PropsFix.New[l][i]);
                        if (k == 3) { g.PutUInt(PROPS_LIST[l], 0x56B430); pidGames[gamePid] = 2; }
                        string said = k == 1 ? PatchSaid(TryObjDist) : PatchSaid(TryPropsFix), w = "game " + l + ", case " + k;
                        Eq(1, propsState, w); Eq(k == 1 ? 1 : 0, objState, w + ": Object distance");
                        Eq(k < 3, said.Contains("Trees fix ON"), w + ": said once it is written");
                        for (int i = 0; i < PropsFix.At[l].Length; i++) Ok(PatchIs(g, PropsFix.At[l][i], PropsFix.New[l][i]), w + ", place " + i);
                    }
        }

        // one byte that is not the game's in any place, a game that has already drawn, a DOSBox where one ran before: nothing is
        // written, and Object distance does not go in without it
        [Test] static void Patch_Props_AllOrNothing()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < PropsFix.At[l].Length + 3; k++)
                    using (FakeGame g = new FakeGame())
                    {
                        int n = PropsFix.At[l].Length;
                        OptObjDist = 2; propsState = 0; objState = 0; OptInPlaceAttach = false; pidGames[gamePid] = k == n + 1 ? 2 : 1;
                        PatchObjGame(g, l == 0);
                        if (k < n) { byte[] b = PropsCode(l, k); b[b.Length - 1] ^= 1; g.Put(PropsFix.At[l][k], b); }
                        if (k == n) g.PutUInt(PROPS_LIST[l], 0x56B430);
                        if (k == n + 2) g.PutUInt(POOL_SIZE[l], 0x4E000);       // the game's own memory for a picture: no room
                        byte[] before = (byte[])g.Mem.Clone();
                        string said = PatchSaid(TryObjDist), w = "game " + l + ", case " + k;
                        Eq(-1, propsState, w); Eq(-1, objState, w + ": Object distance"); Has(said, "Object distance unavailable", w);
                        EqBytes(before, g.Mem, w + ": nothing written");
                    }
        }

        // without the fix the smooth ground stays short too: alone it can bring more trees than the game has room for
        [Test] static void Patch_Props_NoFarGroundWithoutIt()
        {
            for (int l = 0; l < 2; l++)
                using (FakeGame g = new FakeGame())
                {
                    OptObjDist = 0; propsState = 0; OptInPlaceAttach = false; pidGames[gamePid] = 1; OptDetail = 2; OptSmoothCells = 0; adaptCells = 0; farTerrain = true; smoothState = 1;
                    PatchObjGame(g, l == 0); g.PutUInt(PROPS_LIST[l], 0x56B430);
                    PatchSaid(TryPropsFix); Eq(-1, propsState, "a game that has already drawn");
                    Eq(24, SmoothCells(), "SHARPER"); Eq(24, SmoothReach(), "the fog follows it");
                    OptSmoothCells = 48; Eq(24, SmoothCells(), "smooth_cells too"); OptSmoothCells = 0;
                    propsState = 0; g.PutUInt(PROPS_LIST[l], 0); PatchSaid(TryPropsFix); Eq(1, propsState, "a fresh one"); Eq(48, SmoothCells(), "all of it");
                }
        }

        [Test] static void Patch_Props_WaitsForTheGamesMemory()
        {
            using (FakeGame g = new FakeGame())
            {
                OptObjDist = 2; propsState = 0; objState = 0; pidGames[gamePid] = 1; PatchObjGame(g, true); g.PutUInt(POOL_SIZE[0], 0);
                byte[] before = (byte[])g.Mem.Clone();
                Eq("", PatchSaid(TryObjDist), "nothing said"); Eq(0, propsState, "it waits"); Eq(0, objState, "Object distance too"); EqBytes(before, g.Mem, "nothing written");
                g.PutUInt(POOL_SIZE[0], 0x180000); PatchSaid(TryObjDist); Eq(1, propsState, "then goes in"); Eq(1, objState, "with it");
            }
        }

        // the sizes agree in every place, each game has its own addresses, and the old tables are not used any more
        [Test] static void Patch_Props_SizesAndAddresses()
        {
            int bits = PropsFix.Props * 4;
            List<string> all = new List<string>();
            for (int l = 0; l < 2; l++)
            {
                uint d = l == 0 ? 0 : 0xB0U;
                Func<int, int, bool> has = (i, v) => DataKit.Contains(Hex(PropsFix.New[l][i]), DataKit.Le((uint)v));
                string w = "game " + l;
                Ok(has(2, bits + PropsFix.Props / 8), w + ": memory for the heights and the bits"); Ok(has(2, bits), w + ": the bits after the heights");
                Ok(has(2, PropsFix.Props / 8), w + ": all of them cleared"); Ok(has(2, PropsFix.Objects * 12), w + ": memory for the objects");
                Ok(has(2, 0x14B0), w + ": the list where it was, behind the old table's room");
                Ok(has(3, PropsFix.Objects) && has(5, PropsFix.Objects), w + ": the list's end, units and props");
                Ok(has(5, PropsFix.Props) && has(5, bits) && has(6, bits), w + ": the last prop, its bit read and set");
                for (int i = 0; i < PropsFix.New[l].Length; i++)
                {
                    No(has(i, (int)(0x3C9E1C + d)), w + ", place " + i + ": not the game's 1024 bits");
                    foreach (uint a in new[] { 0x420140U, 0x42014CU, 0x420156U, 0x3CB8ECU, 0x3CB8F0U }) No(has(i, (int)(a + 0xB0 - d)), w + ", place " + i + ": not the other game's " + a.ToString("X"));
                    string s = propsSums[l][i];
                    Ok(System.Text.RegularExpressions.Regex.IsMatch(s, "^[0-9a-f]{64}$") && !all.Contains(s), w + ", place " + i + ": a SHA-256 of its own"); all.Add(s);
                }
                foreach (int i in new[] { 2, 3, 5 }) Ok(has(i, (int)(PropsFix.At.Length > 0 ? 0x420156 + d : 0)), w + ", place " + i + ": its own count");
                Eq(PROPS_LIST[l], 0x420140 + d, w + ": the list");
            }
        }

        [Test] static void Patch_ObjDist_FrenchMax()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchObjGame(g, false);
                objWritten = new byte[1];
                string said = PatchSaid(TryObjDist);
                Eq(1, objState, "state");
                Eq(0, objLang, "French");
                Ok(objWritten == null, "range table to be scaled again");
                for (int i = 0; i < PropsFix.At[1].Length; i++) Ok(PatchIs(g, PropsFix.At[1][i], PropsFix.New[1][i]), "the trees fix, place " + i);
                Ok(PatchIs(g, 0x2B3B16, "3D8000000090"), "side buckets 128");
                Ok(PatchIs(g, 0x2B584C, "83F97F"), "row cap 127");
                Ok(PatchIs(g, 0x2B55F7, "B83000000090"), "scenery radius: mov eax,48 / nop");
                foreach (CodePatch p in OBJ_PATCHES) Ok(g.AllZero(p.En, p.OldEn.Length / 2), "English place 0x" + p.En.ToString("X") + " untouched");
                Has(said, "Object distance MAX: scenery up to 48 cells, unit and building ranges x3", "said");
            }
        }

        [Test] static void Patch_ObjDist_EnglishFar()
        {
            using (FakeGame g = new FakeGame())
            {
                OptObjDist = 1;
                PatchObjGame(g, true);
                string said = PatchSaid(TryObjDist);
                Eq(1, objState, "state");
                Eq(1, objLang, "English");
                foreach (CodePatch p in OBJ_PATCHES)
                    if (p.New != "") Ok(PatchIs(g, p.En, p.New), "0x" + p.En.ToString("X"));
                Ok(PatchIs(g, 0x2B5607, "B81E00000090"), "scenery radius: mov eax,30 / nop");
                Has(said, "Object distance FAR: scenery up to 30 cells, unit and building ranges x2", "said");
            }
        }

        [Test] static void Patch_ObjDist_OneUnknownByteNothingWritten()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchObjGame(g, false);
                g.Put(0x2B584C, "83F977");               // cmp ecx,119 instead of the game's 120
                string said = PatchSaid(TryObjDist);
                Eq(-1, objState, "state");
                Has(said, "Object distance unavailable: unsupported game version", "said");
                foreach (CodePatch p in OBJ_PATCHES)
                    if (p.Fr != 0x2B584C) Ok(PatchIs(g, p.Fr, p.Old), "0x" + p.Fr.ToString("X") + " left as the game has it");
            }
        }

        [Test] static void Patch_ObjDist_AlreadyOn()
        {
            using (FakeGame g = new FakeGame())
            {
                foreach (CodePatch p in OBJ_PATCHES) g.Put(p.Fr, p.New != "" ? p.New : "B83000000090");
                for (int i = 0; i < PropsFix.At[1].Length; i++) g.Put(PropsFix.At[1][i], PropsFix.New[1][i]);
                TryObjDist();
                Eq(1, objState, "state");
                Eq(0, objLang, "French");
            }
        }

        [Test] static void Patch_ObjTable_NothingWhileNoMissionLoaded()
        {
            using (FakeGame g = new FakeGame())
            {
                objLang = 0;
                ObjDistTable();
                Ok(objWritten == null, "nothing recorded");
                Ok(g.AllZero(OBJ_TABLE[0], 9 * 128), "table still zeros");
            }
        }

        [Test] static void Patch_ObjTable_ScaledAndCappedAt120()
        {
            using (FakeGame g = new FakeGame())
            {
                objLang = 0;                            // OptObjDist 2 (MAX): x3
                uint t = OBJ_TABLE[0];
                g.Mem[t] = 20; g.Mem[t + 1] = 50; g.Mem[t + 2] = 1; g.Mem[t + 3] = 255; g.Mem[t + 9 * 128 - 1] = 90;
                g.Mem[t + 9 * 128] = 50;                // past the 9 x 128 table
                ObjDistTable();
                Eq(60, (int)g.Mem[t], "20 x3");
                Eq(120, (int)g.Mem[t + 1], "50 x3 = 150, capped");
                Eq(3, (int)g.Mem[t + 2], "1 x3");
                Eq(120, (int)g.Mem[t + 3], "255 x3, capped (no byte overflow)");
                Eq(120, (int)g.Mem[t + 9 * 128 - 1], "last entry 90 x3, capped");
                Eq(0, (int)g.Mem[t + 4], "zeros stay zeros");
                Eq(50, (int)g.Mem[t + 9 * 128], "the byte after the table untouched");
                EqBytes(g.Get(t, 9 * 128), objWritten, "what was written is remembered");
            }
        }

        [Test] static void Patch_ObjTable_ScaledOncePerLoadedTable()
        {
            using (FakeGame g = new FakeGame())
            {
                objLang = 0;
                uint t = OBJ_TABLE[0];
                g.Mem[t] = 20; g.Mem[t + 7] = 30;
                ObjDistTable();
                ObjDistTable();
                Eq(60, (int)g.Mem[t], "not scaled again while unchanged");
                Eq(90, (int)g.Mem[t + 7], "not scaled again while unchanged (2)");
                byte[] next = new byte[9 * 128];        // the next mission loads its own table
                next[0] = 10; next[5] = 40;
                g.Put(t, next);
                ObjDistTable();
                Eq(30, (int)g.Mem[t], "new table scaled");
                Eq(120, (int)g.Mem[t + 5], "new table scaled (2)");
                Eq(0, (int)g.Mem[t + 7], "nothing left of the old table");
            }
        }

        [Test] static void Patch_ObjTable_FarDoublesTheEnglishTable()
        {
            using (FakeGame g = new FakeGame())
            {
                objLang = 1; OptObjDist = 1;
                uint t = 0x41ECC0;
                g.Mem[t] = 20; g.Mem[t + 1] = 70; g.Mem[t + 2] = 60;
                ObjDistTable();
                Eq(40, (int)g.Mem[t], "20 x2");
                Eq(120, (int)g.Mem[t + 1], "70 x2 = 140, capped");
                Eq(120, (int)g.Mem[t + 2], "60 x2");
            }
        }

        // ================================================================ terrain rings (FixDetail)
        [Test] static void Patch_Detail_GameRingsBecomeSharper()
        {
            using (FakeGame g = new FakeGame())
            {
                aTerrain = 0x200000;
                byte[] game = PatchMainRings(PatchGameEnds6);
                g.Put(aTerrain, game);
                FixDetail(DETAIL_RINGS[2]);
                // ring 0 keeps its end (4), ring 1 the game's 12 (no smooth terrain), then SHARPER's 64 / 128 / 180 / 280;
                // each ring starts where the one before ends; both copies of (from, to) written
                EqBytes(Bytes(
                    "01 0000 0400 0100 0000 0400 00" +
                    "02 0400 0C00 0100 0400 0C00 00" +
                    "00 0C00 4000 0100 0C00 4000 00" +
                    "00 4000 8000 0200 4000 8000 00" +
                    "00 8000 B400 0400 8000 B400 00" +
                    "00 B400 1801 0800 B400 1801 00"), g.Get(aTerrain + 0x5C, 72), "the six rings");
                EqBytes(Bytes("4000 8000 B400"), g.Get(aTerrain + 0x30, 6), "ring distances at +0x30: 64 / 128 / 180");
                byte[] now = g.Get(aTerrain, 0xA8);
                for (int i = 0; i < 0xA8; i++)
                    if (i < 0x30 || (i >= 0x36 && i < 0x5C) || i >= 0x5C + 72) Eq(game[i], now[i], "byte +0x" + i.ToString("X") + " untouched");
            }
        }

        [Test] static void Patch_Detail_SmoothRingEndsAtSmoothCells()
        {
            using (FakeGame g = new FakeGame())
            {
                aTerrain = 0x200000;
                smoothState = 1;                        // polygon buffers enlarged: SHARPER's 24 cells (not prepared exe)
                g.Put(aTerrain, PatchMainRings(new[] { 7, 12, 30, 64, 100, 240 }));
                FixDetail(DETAIL_RINGS[1]);
                uint r = aTerrain + 0x5C;
                Eq((short)7, g.GetShort(r + 9), "ring 0 keeps its own end");
                Eq((short)7, g.GetShort(r + 12 + 7), "ring 1 starts there");
                Eq((short)24, g.GetShort(r + 12 + 9), "ring 1 (polygons) up to SmoothCells()");
                Eq((short)24, g.GetShort(r + 24 + 7), "ring 2 starts there");
                int[] d = DETAIL_RINGS[1];
                for (int k = 0; k < 4; k++) Eq((short)d[k], g.GetShort(r + 12 * (uint)(k + 2) + 9), "ring " + (k + 2) + ": SHARP's end");
                farTerrain = true;                      // prepared exe: 48 cells
                FixDetail(DETAIL_RINGS[1]);
                Eq((short)48, g.GetShort(r + 12 + 9), "ring 1 up to 48 cells with the prepared exe");
            }
        }

        [Test] static void Patch_Detail_OtherLayoutsLeftAlone()
        {
            using (FakeGame g = new FakeGame())
            {
                aTerrain = 0x200000;
                List<byte[]> others = new List<byte[]>();
                byte[] b = PatchMainRings(PatchGameEnds6); PatchShort(b, 0x5A, 5); others.Add(b);          // 5 rings
                b = PatchMainRings(PatchGameEnds6); PatchShort(b, 0x58, 3); others.Add(b);                 // first flat ring 3
                others.Add(PatchRingBlock(6, 2, new[] { 1, 0, 0, 0, 0, 0 }, PatchSteps6, PatchGameEnds6, 1));   // another type
                others.Add(PatchRingBlock(6, 2, PatchTypes6, new[] { 1, 1, 1, 2, 4, 4 }, PatchGameEnds6, 1));   // another step
                for (int i = 0; i < others.Count; i++)
                {
                    g.Put(aTerrain, others[i]);
                    FixDetail(DETAIL_RINGS[2]);
                    EqBytes(others[i], g.Get(aTerrain, 0xA8), "layout " + i + " untouched");
                }
            }
        }

        [Test] static void Patch_Detail_NothingWrittenWhenTheEndsAreOurs()
        {
            using (FakeGame g = new FakeGame())
            {
                aTerrain = 0x200000;
                // our ring ends already, the zoomed copies and +0x30 as the game has them now: left alone (only the ends count)
                byte[] ours = PatchRingBlock(6, 2, PatchTypes6, PatchSteps6, new[] { 4, 12, 64, 128, 180, 280 }, 1.29);
                g.Put(aTerrain, ours);
                FixDetail(DETAIL_RINGS[2]);
                EqBytes(ours, g.Get(aTerrain, 0xA8), "block untouched");
            }
        }

        // ================================================================ cockpit camera rings (FixSmallRings)
        [Test] static void Patch_SmallRings_GameCameraSharper()
        {
            using (FakeGame g = new FakeGame())
            {
                HdPayload.Use(false, true, true);
                uint v = PatchSmallCam(g, 0, PatchSmallRings(1));
                FixSmallRings();
                EqBytes(Bytes(
                    "02 0000 1800 0100 0000 1800 00" +
                    "00 1800 3000 0100 1800 3000 00" +
                    "00 3000 6000 0200 3000 6000 00" +
                    "00 6000 A000 0400 6000 A000 00" +
                    "00 A000 0001 0800 A000 0001 00"), g.Get(v + 0x5C, 60), "SHARPER: 24 / 48 / 96 / 160 / 256, steps 1 1 2 4 8");
                EqBytes(Bytes("3000 6000 A000"), g.Get(v + 0x30, 6), "ring distances 48 / 96 / 160");
            }
        }

        [Test] static void Patch_SmallRings_ZoomScaleKeptSharp()
        {
            using (FakeGame g = new FakeGame())
            {
                HdPayload.Use(true, true, true);
                OptDetail = 1;
                uint v = PatchSmallCam(g, 0, PatchSmallRings(1.5));     // zoomed: ring 4 at 240 for 160
                FixSmallRings();
                EqBytes(Bytes(
                    "02 0000 1800 0100 0000 1000 00" +
                    "00 1800 3C00 0100 1000 2800 00" +
                    "00 3C00 7800 0200 2800 5000 00" +
                    "00 7800 E100 0400 5000 9600 00" +
                    "00 E100 8001 0800 9600 0001 00"), g.Get(v + 0x5C, 60), "SHARP 16 / 40 / 80 / 150 / 256, zoomed copy x1.5");
                EqBytes(Bytes("3C00 7800 E100"), g.Get(v + 0x30, 6), "ring distances 40 / 80 / 150 x1.5");
            }
        }

        [Test] static void Patch_SmallRings_ThreeCameraPointers()
        {
            using (FakeGame g = new FakeGame())
            {
                HdPayload.Use(false, true, true);
                regSize = 0x400000;                     // the game's RAM ends at 4 MB: above is not the game's (readable here)
                byte[] game = PatchSmallRings(1);
                g.PutUInt(HdPayload.SvPtr + 4, 0x410000);               // camera 0: its block above the game's RAM
                g.PutUInt(0x410000, 0x320000); g.Put(0x320000, game);
                g.PutUInt(HdPayload.SvPtr + 8, 0x300100);               // camera 1: its ring block above the game's RAM
                g.PutUInt(0x300100, 0x410100); g.Put(0x410100, game);
                uint v = PatchSmallCam(g, 2, game);                     // camera 2
                FixSmallRings();
                Eq((short)24, g.GetShort(v + 0x5C + 9), "camera 2 rewritten");
                EqBytes(game, g.Get(0x320000, 0xA8), "camera 0 (block outside the game's RAM) not followed");
                EqBytes(game, g.Get(0x410100, 0xA8), "camera 1 (rings outside the game's RAM) not written");
                g.PutUInt(HdPayload.SvPtr + 4, 0); g.PutUInt(HdPayload.SvPtr + 8, 0x300100); g.PutUInt(0x300100, 0);
                g.Put(v, game);
                FixSmallRings();                        // no block / block without rings yet: skipped, the others still done
                Eq((short)24, g.GetShort(v + 0x5C + 9), "camera 2 rewritten again");
            }
        }

        [Test] static void Patch_SmallRings_OursOtherOrOffLeftAlone()
        {
            using (FakeGame g = new FakeGame())
            {
                HdPayload.Use(false, true, true);
                byte[] ours = PatchRingBlock(5, 1, PatchSmallTypes, SMALL_STEPS, SMALL_ENDS[2], 1.5);
                byte[] other = PatchRingBlock(5, 1, PatchSmallTypes, new[] { 1, 1, 2, 2, 8 }, PatchSmallGameEnds, 1);
                byte[] four = PatchRingBlock(4, 1, new[] { 2, 0, 0, 0 }, new[] { 1, 1, 2, 2 }, new[] { 9, 20, 40, 80 }, 1);
                uint v0 = PatchSmallCam(g, 0, ours), v1 = PatchSmallCam(g, 1, other), v2 = PatchSmallCam(g, 2, four);
                FixSmallRings();
                EqBytes(ours, g.Get(v0, 0xA8), "ours already: nothing written");
                EqBytes(other, g.Get(v1, 0xA8), "steps not the game's: untouched");
                EqBytes(four, g.Get(v2, 0xA8), "4 rings: untouched");
                byte[] game = PatchSmallRings(1);
                g.Put(v1, game);
                OptSmallViews = false;
                FixSmallRings();
                EqBytes(game, g.Get(v1, 0xA8), "small_views off: untouched");
            }
        }

        // ================================================================ PeriodicFixes
        static void PatchFogGame(FakeGame g, int weather)
        {
            haveFog = true; aFogTable = 0x200000; aWeather = 0x201000;
            g.PutInt(aWeather, weather);
        }

        [Test] static void Patch_Periodic_FogTableAndItsCopy()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchFogGame(g, 100);
                PeriodicFixes(1);                       // FAR: radius 180
                EqBytes(FogTable(180), g.Get(aFogTable, 1024), "fog table, radius 180");
                EqBytes(FogTable(180), g.Get(aFogTable + 1024, 1024), "its check copy, the same");
                No(Same(FogTable(100), FogTable(180)), "the two radii give other tables (else this test proves nothing)");
                PeriodicFixes(0);                       // NORMAL: the weather's own radius
                EqBytes(FogTable(100), g.Get(aFogTable, 1024), "fog table, weather radius 100");
                EqBytes(FogTable(100), g.Get(aFogTable + 1024, 1024), "copy, weather radius 100");
            }
        }

        [Test] static void Patch_Periodic_CopyRepairedWithTheTable()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchFogGame(g, 300);
                g.Put(aFogTable, FogTable(180));        // the table is right, its copy is not: both written at once
                g.Mem[aFogTable + 2047] = 0x0E;
                PeriodicFixes(1);
                EqBytes(FogTable(180), g.Get(aFogTable + 1024, 1024), "copy repaired");
                EqBytes(FogTable(180), g.Get(aFogTable, 1024), "table unchanged");
            }
        }

        [Test] static void Patch_Periodic_WeatherRadiusFrom20To2000()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchFogGame(g, 0);
                byte[] junk = new byte[2048];
                for (int i = 0; i < junk.Length; i++) junk[i] = 0x77;
                foreach (int w in new[] { 0, 19, 2001, -180, int.MaxValue })
                {
                    g.Put(aFogTable, junk); g.PutInt(aWeather, w);
                    PeriodicFixes(1);
                    EqBytes(junk, g.Get(aFogTable, 2048), "weather " + w + ": nothing written");
                }
                foreach (int w in new[] { 20, 2000 })
                {
                    g.Put(aFogTable, junk); g.PutInt(aWeather, w);
                    PeriodicFixes(0);
                    EqBytes(FogTable(w), g.Get(aFogTable + 1024, 1024), "weather " + w + ": written");
                }
                haveFog = false;
                g.Put(aFogTable, junk); g.PutInt(aWeather, 100);
                PeriodicFixes(1);
                EqBytes(junk, g.Get(aFogTable, 2048), "no fog found: nothing written");
            }
        }

        static void PatchResGame(FakeGame g, byte flags, byte button)
        {
            have400 = true; aResFlags = 0x200000; aResMode = 0x200010; aResCallback = 0x2A0000; aResButton = 0x200100;
            g.Mem[aResFlags] = flags; g.PutInt(aResMode, 5);
            g.PutUInt(aResButton, aResCallback); g.Mem[aResButton + 8] = button;
        }

        [Test] static void Patch_Periodic_Force400()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchResGame(g, 0x10, 1);
                PeriodicFixes(0);
                Eq(1, g.GetInt(aResMode), "mode 320x400");
                Eq(0x13, (int)g.Mem[aResFlags], "flags: pending | 400 lines, other bits kept");
                Eq(2, (int)g.Mem[aResButton + 8], "radio button on 320x400");
                g.Mem[aResFlags] = 0x12; g.PutInt(aResMode, 5); g.Mem[aResButton + 8] = 1;
                PeriodicFixes(0);
                Eq(5, g.GetInt(aResMode), "already 400 lines: mode not written");
                Eq(0x12, (int)g.Mem[aResFlags], "already 400 lines: flags not written");
                Eq(1, (int)g.Mem[aResButton + 8], "already 400 lines: button not written");
            }
        }

        [Test] static void Patch_Periodic_Force400RadioButtonChecks()
        {
            using (FakeGame g = new FakeGame())
            {
                foreach (byte st in new byte[] { 0, 3, 0x81 })
                {
                    PatchResGame(g, 0, st);
                    PeriodicFixes(0);
                    Eq(3, (int)g.Mem[aResFlags], "state " + st + ": flags");
                    Eq((int)st, (int)g.Mem[aResButton + 8], "state " + st + ": button left as it is");
                }
                PatchResGame(g, 0, 1);
                g.PutUInt(aResButton, aResCallback + 1);   // not the 320x400 button's data
                PeriodicFixes(0);
                Eq(1, g.GetInt(aResMode), "mode written");
                Eq(1, (int)g.Mem[aResButton + 8], "not the button: left as it is");
                PatchResGame(g, 0, 1);
                aResButton = 0;                         // no button found by the scan
                PeriodicFixes(0);
                Eq(1, g.GetInt(aResMode), "no button: mode still written");
            }
        }

        [Test] static void Patch_Periodic_Force400OffUnlessHd()
        {
            using (FakeGame g = new FakeGame())
            {
                OptForce400 = false; OptHD = false;
                PatchResGame(g, 0, 1);
                PeriodicFixes(0);
                Eq(5, g.GetInt(aResMode), "neither 320x400 nor HD: nothing written");
                Eq(0, (int)g.Mem[aResFlags], "flags untouched");
                OptHD = true;                           // HD needs 320x400 missions
                PeriodicFixes(0);
                Eq(1, g.GetInt(aResMode), "HD: 320x400 imposed");
            }
        }

        [Test] static void Patch_Periodic_DetailAndCockpitRings()
        {
            using (FakeGame g = new FakeGame())
            {
                haveDetail = true; aTerrain = 0x200000; OptDetail = 1;
                g.Put(aTerrain, PatchMainRings(PatchGameEnds6));
                HdPayload.Use(false, true, true); smallState = 1;
                uint v = PatchSmallCam(g, 0, PatchSmallRings(1));
                PeriodicFixes(0);
                int[] d = DETAIL_RINGS[1];
                for (int k = 0; k < 4; k++) Eq((short)d[k], g.GetShort(aTerrain + 0x5C + 12 * (uint)(k + 2) + 9), "main view ring " + (k + 2));
                Eq((short)16, g.GetShort(v + 0x5C + 9), "cockpit camera: SHARP's 16 cells");
                OptDetail = 0;                          // GAME: the game's rings
                byte[] main = PatchMainRings(PatchGameEnds6), cam = PatchSmallRings(1);
                g.Put(aTerrain, main); g.Put(v, cam);
                PeriodicFixes(0);
                EqBytes(main, g.Get(aTerrain, 0xA8), "GAME: main view untouched");
                EqBytes(cam, g.Get(v, 0xA8), "GAME: cockpit camera untouched");
            }
        }

        static void PatchWideGame(FakeGame g)
        {
            OptWideAttach = true; haveWide = true;     // stretched 16:9 on this game (HD off: not the true 16:9)
            aRatio = 0x300000; aRatioRef = 0x300010; aG3Width = 0x300030; aScaleX = 0x300040; aTerrain = 0x300100;
        }

        [Test] static void Patch_Periodic_StretchedPixelRatioOnce()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchWideGame(g);
                Ok(WideActive(), "stretched 16:9 active");
                g.PutInt(aRatio, 39321);                // 0.6 (320x400)
                g.PutUInt(aRatioRef, 0x300020); g.PutInt(0x300020, 78643);   // its reference: 1.2 (320x200)
                PeriodicFixes(0);
                Eq(29490, g.GetInt(aRatio), "0.6 x 0.75");
                Eq(58982, g.GetInt(0x300020), "1.2 x 0.75 at the reference");
                PeriodicFixes(0);
                Eq(29490, g.GetInt(aRatio), "not narrowed again");
                Eq(58982, g.GetInt(0x300020), "reference not narrowed again");
                g.PutInt(aRatio, 39321); g.PutUInt(aRatioRef, 0x800); g.PutInt(0x800, 39321);
                PeriodicFixes(0);
                Eq(29490, g.GetInt(aRatio), "ratio narrowed");
                Eq(39321, g.GetInt(0x800), "reference below 0x1000 ignored");
                g.PutInt(aRatio, 39321);
                wideHooks = true;                       // 16:9 done by the camera hooks: the ratio stays the game's
                PeriodicFixes(0);
                Eq(39321, g.GetInt(aRatio), "hooks: untouched");
            }
        }

        [Test] static void Patch_Periodic_StretchedTerrainCameraRealigned()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchWideGame(g);
                g.PutInt(aG3Width, 298); g.PutInt(aScaleX, 128000);
                g.PutInt(aTerrain + 4, 32768); g.PutInt(aTerrain + 0x0C, 16384);
                g.PutUInt(aTerrain + 0x1C, 0x300200); g.PutShort(0x300208, 298);   // main view canvas, width 298
                PeriodicFixes(0);
                // k = 2^32 / 128000 / 32768 = 1.024: both cached values x1.024 (truncated)
                Eq(33554, g.GetInt(aTerrain + 4), "1/scale copy");
                Eq(16777, g.GetInt(aTerrain + 0x0C), "99/scale copy");
                PeriodicFixes(0);
                Eq(33554, g.GetInt(aTerrain + 4), "aligned now (k within 2 %): not again");
                g.PutInt(aTerrain + 4, 32768); g.PutShort(0x300208, 320);         // the library draws another view
                PeriodicFixes(0);
                Eq(32768, g.GetInt(aTerrain + 4), "another canvas width: untouched");
                g.PutShort(0x300208, 298); g.PutInt(aScaleX, 65536);              // k = 2: not trusted
                PeriodicFixes(0);
                Eq(32768, g.GetInt(aTerrain + 4), "k out of 0.5..2: untouched");
            }
        }

        // ================================================================ smooth terrain (TrySmooth)
        [Test] static void Patch_Smooth_PreparedExe()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(TERRAIN_SHIFT[0], "C1E307");      // French prepared exe: shl ebx,7
                string said = PatchSaid(TrySmooth);
                Ok(farTerrain, "far terrain");
                Eq(1, smoothState, "state");
                Has(said, "Smooth terrain up to 48 cells (the game: 12)", "said");
                for (int l = 0; l < 2; l++) for (int i = 0; i < 3; i++) Ok(g.AllZero(SMOOTH_AT[l][i], 4), "buffer size " + l + "/" + i + " not written");
            }
            smoothState = 0; farTerrain = false;
            using (FakeGame g = new FakeGame())
            {
                OptDetail = 1;
                g.Put(TERRAIN_SHIFT[1], "C1E307");      // English
                string said = PatchSaid(TrySmooth);
                Ok(farTerrain, "English: far terrain");
                Has(said, "Smooth terrain up to 32 cells", "SHARP: 32 cells");
            }
        }

        [Test] static void Patch_Smooth_OldBuffersEnlarged()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(TERRAIN_SHIFT[0], "C1E306");      // the game's shl ebx,6: not prepared
                for (int i = 0; i < 3; i++) g.Put(SMOOTH_AT[0][i], SMOOTH_OLD[i]);
                string said = PatchSaid(TrySmooth);
                No(farTerrain, "not far");
                Eq(1, smoothState, "state");
                EqBytes(Bytes("40600000"), g.Get(0x2AB0C5, 4), "quad buffer 0x3EC0 -> 0x6040 bytes (500 -> 768 quads)");
                EqBytes(Bytes("00C00000"), g.Get(0x2ADF0F, 4), "triangle buffer 0x7D00 -> 0xC000 bytes");
                EqBytes(Bytes("58980000"), g.Get(0x2ADF00, 4), "vertex buffer 0x7242 -> 0x9858 bytes (750 -> 1000 vertices)");
                Has(said, "Smooth terrain up to 24 cells", "said");
            }
        }

        [Test] static void Patch_Smooth_EnglishPartlyDone()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(SMOOTH_AT[1][0], SMOOTH_NEW[0]); g.Put(SMOOTH_AT[1][1], SMOOTH_OLD[1]); g.Put(SMOOTH_AT[1][2], SMOOTH_NEW[2]);
                TrySmooth();
                Eq(1, smoothState, "state");
                for (int i = 0; i < 3; i++) EqBytes(SMOOTH_NEW[i], g.Get(SMOOTH_AT[1][i], 4), "English size " + i);
            }
        }

        [Test] static void Patch_Smooth_UnknownNothingWritten()
        {
            using (FakeGame g = new FakeGame())
            {
                for (int i = 0; i < 3; i++) g.Put(SMOOTH_AT[0][i], SMOOTH_OLD[i]);
                g.Put(SMOOTH_AT[0][2], "42730000");     // vertices: not the game's 750
                string said = PatchSaid(TrySmooth);
                Eq(-1, smoothState, "state");
                Has(said, "Smooth terrain unavailable: unsupported game version", "said");
                EqBytes(SMOOTH_OLD[0], g.Get(SMOOTH_AT[0][0], 4), "quads untouched");
                EqBytes(SMOOTH_OLD[1], g.Get(SMOOTH_AT[0][1], 4), "triangles untouched");
            }
        }

        // ================================================================ in-place rewrite (TryInPlace), made-up tables
        // checked code: 8 bytes at 0x100100 and 4 at 0x100200 (+ 16 at 0x100110); the second exe's tables match
        static void PatchInPlaceGame(FakeGame g)
        {
            g.Put(0x100100, "1011121314151617");
            g.Put(0x100200, "A0A1A2A3");
            for (int i = 0; i < 16; i++) g.Mem[0x100110 + i] = (byte)(0x20 + i);
        }

        static string PatchInPlaceSha(FakeGame g)
        {
            MemoryStream m = new MemoryStream();
            m.Write(g.Get(0x100100, 8), 0, 8); m.Write(g.Get(0x100200, 4), 0, 4); m.Write(g.Get(0x100110, 16), 0, 16);
            return PatchSha(m.ToArray());
        }

        static int PatchInPlace(string sha, int size1)
        {
            return TryInPlace(
                new[] { new uint[] { 0x100000 }, new uint[] { 0x100100, 0x100300, 0x100400 } },
                new[] { new[] { 1 }, new[] { 6, size1, 16 } },
                new[] {
                    new[] { new[] { "B:00" } },
                    new[] { new[] { "B:9090", "C:100104:4" }, new[] { "C:100100:2", "B:CC" }, new[] { "C:100110:10" } } },
                new[] { new uint[] { 0x100000 }, new uint[] { 0x100100, 0x100200, 0x100110 } },
                new[] { new[] { 4 }, new[] { 8, 4, 16 } },
                new[] { new string('0', 64), sha });
        }

        [Test] static void Patch_InPlace_PiecesCopiedBeforeAnythingIsWritten()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchInPlaceGame(g);
                Eq(1, PatchInPlace(PatchInPlaceSha(g), 3), "result");
                EqBytes(Bytes("9090 14151617"), g.Get(0x100100, 6), "entry 0: ours, then 4 bytes copied from 0x100104");
                // entry 1 copies 0x100100, which entry 0 overwrites: it got the game's bytes, read before any write
                EqBytes(Bytes("1011 CC"), g.Get(0x100300, 3), "entry 1: the game's bytes, then ours");
                EqBytes(g.Get(0x100110, 16), g.Get(0x100400, 16), "entry 2: \"C:100110:10\" = 0x10 bytes (lengths in hex)");
                Ok(g.AllZero(0x100000, 4), "first exe (check mismatch) untouched");
            }
        }

        [Test] static void Patch_InPlace_ShaMismatchNothingWritten()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchInPlaceGame(g);
                string sha = PatchInPlaceSha(g);
                Eq(-1, PatchInPlace(sha.ToUpperInvariant(), 3), "the tables' SHA-256 is lowercase hex");
                g.Mem[0x10011F] ^= 1;                   // one checked byte differs (the code ran, or another version)
                Eq(-1, PatchInPlace(sha, 3), "one byte differs");
                EqBytes(Bytes("1011121314151617"), g.Get(0x100100, 8), "entry 0 untouched");
                Ok(g.AllZero(0x100300, 3) && g.AllZero(0x100400, 16), "other entries untouched");
            }
        }

        [Test] static void Patch_InPlace_SizeMismatchNothingWritten()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchInPlaceGame(g);
                Eq(-1, PatchInPlace(PatchInPlaceSha(g), 4), "entry 1 makes 3 bytes, its table says 4");
                EqBytes(Bytes("1011121314151617"), g.Get(0x100100, 8), "entry 0 (before it) not written either");
                Ok(g.AllZero(0x100300, 4) && g.AllZero(0x100400, 16), "nothing written");
            }
        }

        [Test] static void Patch_InPlace_WrittenBytesChecked()
        {
            using (FakeGame g = new FakeGame())
            {
                g.Put(0x100100, "55AA");
                // two entries over the same bytes: the first one reads back what the second wrote, not its own: refused
                int r = TryInPlace(new[] { new uint[] { 0x100300, 0x100301 } }, new[] { new[] { 3, 2 } },
                    new[] { new[] { new[] { "B:111111" }, new[] { "B:2222" } } },
                    new[] { new uint[] { 0x100100 } }, new[] { new[] { 2 } }, new[] { PatchSha(Bytes("55AA")) });
                Eq(-1, r, "result");
            }
        }

        // ================================================================ zoom fix
        [Test] static void Patch_Zoom_WaitsForTheFreeArea()
        {
            using (FakeGame g = new FakeGame())
            {
                uint hook = PatchZoomSite(g, 0x26BB50, 0x38FB24, 0x38FA70, 0x2AC7A0);
                TryZoomFix();
                Eq(0, zoomFixState, "looked at again later");
                Ok(g.AllZero(ZOOMFIX_CAVE, 12), "cave not written");
                EqBytes(Bytes("E8350C0400"), g.Get(hook, 5), "call not written");
            }
        }

        [Test] static void Patch_Zoom_CaveAndCallEnglishCamera()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, true);
                uint hook = PatchZoomSite(g, 0x26BB50, 0x38FB24, 0x38FA70, 0x2AC7A0);
                EqBytes(Bytes("BA04000000 8B1D70FA3800 B824FB3800 29DA 31DB 31C9 E8350C0400"), g.Get(0x26BB50, 27), "the made-up call site");
                string said = PatchSaid(TryZoomFix);
                Eq(1, zoomFixState, "state");
                // movsx ebx, word [0x38FB24 + 0xBE] / jmp 0x2AC7A0
                EqBytes(Bytes("0FBF1D E2FB3800 E9 E426E4FF"), g.Get(ZOOMFIX_CAVE, 12), "cave");
                EqBytes(Bytes("E8 45E51F00"), g.Get(hook, 5), "call 0x46A0B0");
                Has(said, "Zoom fix ON: the zoom stays after the Options screen", "said");
            }
        }

        [Test] static void Patch_Zoom_FrenchCamera()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                uint hook = PatchZoomSite(g, 0x26BB50, 0x38FBD4, 0x38FB20, 0x2AC7A0);
                TryZoomFix();
                Eq(1, zoomFixState, "state");
                EqBytes(Bytes("0FBF1D 92FC3800 E9 E426E4FF"), g.Get(ZOOMFIX_CAVE, 12), "cave: zoom level of 0x38FBD4");
                EqBytes(Bytes("E845E51F00"), g.Get(hook, 5), "call");
            }
        }

        [Test] static void Patch_Zoom_AlreadyInPlace()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, true);
                PatchZoomSite(g, 0x26BB50, 0x38FB24, 0x38FA70, ZOOMFIX_CAVE);   // the call already goes to the cave
                string said = PatchSaid(TryZoomFix);
                Eq(1, zoomFixState, "state");
                Eq("", said, "nothing said");
                Ok(g.AllZero(ZOOMFIX_CAVE, 12), "cave not written");
            }
        }

        [Test] static void Patch_Zoom_CaveTakenOrAlreadyOurs()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, true);
                uint hook = PatchZoomSite(g, 0x26BB50, 0x38FB24, 0x38FA70, 0x2AC7A0);
                g.Mem[ZOOMFIX_CAVE + 11] = 1;
                string said = PatchSaid(TryZoomFix);
                Eq(-1, zoomFixState, "cave not free: state");
                Has(said, "Zoom fix unavailable: its memory area is not free", "said");
                EqBytes(Bytes("E8350C0400"), g.Get(hook, 5), "call left as the game has it");
                g.Put(ZOOMFIX_CAVE, "0FBF1DE2FB3800E9E426E4FF");   // our own cave (TN+ attached again)
                zoomFixState = 0;
                TryZoomFix();
                Eq(1, zoomFixState, "our cave: state");
                EqBytes(Bytes("E845E51F00"), g.Get(hook, 5), "call written");
            }
        }

        [Test] static void Patch_Zoom_LookalikeCallSitesSkipped()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, true);
                PatchZoomSite(g, 0x250000, 0x38FB00, 0x38FA4C, 0x2AC7A0);     // another camera
                PatchZoomSite(g, 0x250100, 0x38FB24, 0x38FA74, 0x2AC7A0);     // mode not camera - 0xB4
                PatchZoomSite(g, 0x250200, 0x38FB24, 0x38FA70, 0x2AC7A0); g.Mem[0x250200 + 16] = 0x2B;   // not sub edx,ebx
                byte[] before = g.Get(0x250000, 0x300);
                string said = PatchSaid(TryZoomFix);
                Eq(-1, zoomFixState, "no call site: off");
                Eq("", said, "silently");
                Ok(g.AllZero(ZOOMFIX_CAVE, 12), "cave not written");
                uint hook = PatchZoomSite(g, 0x26BB50, 0x38FB24, 0x38FA70, 0x2AC7A0);
                zoomFixState = 0;
                TryZoomFix();
                Eq(1, zoomFixState, "the real one after the lookalikes");
                EqBytes(Bytes("E845E51F00"), g.Get(hook, 5), "its call written");
                EqBytes(before, g.Get(0x250000, 0x300), "lookalikes untouched");
            }
        }

        // ================================================================ cockpit cameras in HD (TrySmallViews)
        [Test] static void Patch_SmallViews_OnlyWithTheHd720Module()
        {
            HdPayload.Use(false, false);
            hdState = 1;
            TrySmallViews();
            Eq(-1, smallState, "HD 640x400: no module");
            smallState = 0;
            HdPayload.Use(true, true, false);
            TrySmallViews();
            Eq(-1, smallState, "HD 848x480: no module");
        }

        [Test] static void Patch_SmallViews_WaitsForHdAndItsBuffer()
        {
            using (FakeGame g = new FakeGame())
            {
                HdPayload.Use(false, true, true);
                g.PutInt(HdPayload.SvOn, 7);
                TrySmallViews();
                Eq(0, smallState, "HD not injected yet");
                hdState = 1;
                TrySmallViews();
                Eq(0, smallState, "no 12 KB buffer yet");
                Eq(7, g.GetInt(HdPayload.SvOn), "nothing written");
            }
        }

        [Test] static void Patch_SmallViews_Installed()
        {
            using (FakeGame g = new FakeGame())
            {
                HdPayload.Use(false, true, true);
                hdState = 1;
                g.PutUInt(HdPayload.XCode, 0x400000);   // page-aligned buffer: the module at +SvOff
                string said = PatchSaid(TrySmallViews);
                Eq(1, smallState, "state");
                uint p = 0x400000 + HdPayload.SvOff;
                EqBytes(HdPayload.SvCode, g.Get(p, HdPayload.SvCode.Length), "module code");
                Eq(p, g.GetUInt(HdPayload.SvPtr), "its address for the HD code");
                Eq(1, g.GetInt(HdPayload.SvOn), "cockpit cameras in HD on");
                Has(said, "Cockpit cameras in HD ON", "said");
            }
        }

        [Test] static void Patch_SmallViews_UnalignedBufferAndOptionOff()
        {
            using (FakeGame g = new FakeGame())
            {
                HdPayload.Use(true, true, true);
                hdState = 1; OptSmallViews = false;
                g.PutUInt(HdPayload.XCode, 0x400010);   // the next page: 0x401000
                g.PutInt(HdPayload.SvOn, 7);
                string said = PatchSaid(TrySmallViews);
                Eq(1, smallState, "state");
                uint p = 0x401000 + HdPayload.SvOff;
                EqBytes(HdPayload.SvCode, g.Get(p, HdPayload.SvCode.Length), "module code in a page of its own");
                Eq(p, g.GetUInt(HdPayload.SvPtr), "pointer");
                Eq(0, g.GetInt(HdPayload.SvOn), "small_views off: the module runs, cameras not in HD");
                HasNot(said, "Cockpit cameras", "nothing said");
            }
        }

        [Test] static void Patch_SmallViews_PointerAlreadySet()
        {
            using (FakeGame g = new FakeGame())
            {
                HdPayload.Use(false, true, true);
                hdState = 1;
                g.PutUInt(HdPayload.XCode, 0x400000);
                uint p = 0x400000 + HdPayload.SvOff;
                g.PutUInt(HdPayload.SvPtr, p);          // ours (TN+ attached again)
                TrySmallViews();
                Eq(1, smallState, "ours: on");
                Ok(g.AllZero(p, HdPayload.SvCode.Length), "code not written again");
                smallState = 0;
                g.PutUInt(HdPayload.SvPtr, 0x123456);   // something else
                TrySmallViews();
                Eq(-1, smallState, "another pointer: off");
                Ok(g.AllZero(p, HdPayload.SvCode.Length), "code not written");
                Eq(0x123456u, g.GetUInt(HdPayload.SvPtr), "pointer kept");
            }
        }

        // ================================================================ HD injection (TryHdInject)
        [Test] static void Patch_Hd_InjectedFrench()
        {
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game");              // no __FF.EXE there: language unknown, the French payload
                HdPayload.Use(false, false);
                PatchHdGame(g);
                string said = PatchSaid(TryHdInject);
                Eq(1, hdState, "state");
                Eq(HdPayloadFr.PoolMax, HdPayload.PoolMax, "French 640x400 payload");
                for (int i = 0; i < HdPayload.PatchAt.Length; i++)
                    EqBytes(HdPayload.PatchNew[i], g.Get(HdPayload.PatchAt[i], HdPayload.PatchNew[i].Length), "patch " + i + " at 0x" + HdPayload.PatchAt[i].ToString("X"));
                EqBytes(HdPayload.CodeBytes, g.Get(HdPayload.Code, HdPayload.CodeBytes.Length), "code");
                byte[] data = (byte[])HdPayload.DataInit.Clone();
                Eq(1, BitConverter.ToInt32(data, (int)(HdPayload.Smoothing - HdPayload.Data)), "the payload's smoothing is on");
                Array.Clear(data, (int)(HdPayload.Smoothing - HdPayload.Data), 4);   // ... and switched off
                Array.Clear(data, (int)(HdPayload.HudFilter - HdPayload.Data), 4);
                EqBytes(data, g.Get(HdPayload.Data, data.Length), "data, smoothing and HUD filter off");
                Has(said, "HD 640x400 ready: missions in 320x400 will be in HD", "said");
            }
        }

        [Test] static void Patch_Hd_InjectedEnglish720()
        {
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game"); exeLangDir = GameDir; exeLang = "English";   // as if its __FF.EXE was English
                OptHD = true; OptWideAttach = true;     // true 16:9 (TRUE 720 by default) on this attached game
                OptSpeedFix = false; OptWideHud = false;
                HdPayload.Use(true, true, true);
                PatchHdGame(g);
                string said = PatchSaid(TryHdInject);
                Eq(1, hdState, "state");
                Eq(HdPayloadEn720.SvPtr, HdPayload.SvPtr, "English 1280x720 payload");
                for (int i = 0; i < HdPayload.PatchAt.Length; i++)
                    EqBytes(i < HdPayload.PatchSpeed ? HdPayload.PatchNew[i] : HdPayload.PatchOld[i], g.Get(HdPayload.PatchAt[i], HdPayload.PatchNew[i].Length), "patch " + i + " (speed_fixes = 0: the far hills stay the game's)");
                EqBytes(HdPayload.CodeBytes, g.Get(HdPayload.Code, HdPayload.CodeBytes.Length), "code");
                Eq(1, BitConverter.ToInt32(HdPayload.DataInit, (int)(HdPayload.HudStretch - HdPayload.Data)), "the payload stretches the HUD");
                Eq(0, g.GetInt(HdPayload.HudStretch), "wide_hud = 0: centred");
                Eq(1, g.GetInt(HdPayload.SpeedDone), "speed fixes off: marked done before the first 3D frame");
                Has(said, "HD 1280x720 ready", "said");
            }
        }

        // for Terra Nova Uplink (ini unseen): the word that says what may be left out, in 848x480 only, and the date the
        // bridge writes left at 0. TN+ closed and opened again on the same game: the word follows its new setting.
        [Test] static void Patch_Hd_UnseenWord()
        {
            for (int l = 0; l < 2; l++)
                using (FakeGame g = new FakeGame())
                {
                    string w = l == 1 ? "English" : "French";
                    GameDir = TestDir("game"); exeLangDir = GameDir; exeLang = w;
                    OptHD = true; OptWide = true; OptWideTrue = true; OptHd720 = false; OptWideAttach = true;
                    HdPayload.Use(l == 1, true, false);
                    PatchHdGame(g);
                    OptUnseen = 1; hdState = 0;
                    PatchSaid(TryHdInject);
                    Eq(1, hdState, w + ": state");
                    Eq(0x4E550040, g.GetInt(HdPayload.Unseen), w + ": unseen = 1, the window");
                    Eq(0, g.GetInt(HdPayload.Until), w + ": nobody said it yet");
                    OptUnseen = 0; hdState = 0;
                    PatchSaid(TryHdInject);
                    Eq(1, hdState, w + ": already active");
                    Eq(0x4E550000, g.GetInt(HdPayload.Unseen), w + ": unseen = 0, nothing may be left out");
                }
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game"); OptWide = OptWideTrue = false; OptUnseen = 1;
                HdPayload.Use(false, false);
                PatchHdGame(g);
                PatchSaid(TryHdInject);
                Eq(1, hdState, "640x400");
                Ok(g.AllZero(HdPayloadFrWide.Until, 8), "640x400: no such word, nothing written there");
            }
        }

        // the speed fixes of 640x400 and 848x480: handed over one group a picture, all of them on; one byte of another patch, a
        // group left alone and named
        [Test] static void Patch_SpeedWide_HandedOverInBothDisplays()
        {
            for (int l = 0; l < 2; l++) for (int v = 0; v < 2; v++)
                foreach (string how in new[] { "all", "no sprites" })
                    using (FakeGame g = new FakeGame())
                    {
                        string w = (l == 0 ? "English" : "French") + (v == 1 ? " 848x480, " : " 640x400, ") + how;
                        HdPayload.Use(l == 0, v == 1, false); hdState = 1; OptSpeedFix = true; SpeedWideReset();
                        g.PutUInt(HdPayload.XCode, 0x470100);
                        int n = SpeedWide.Names.Length, last = HdPayload.PatchAt.Length - 1;
                        for (int k = n - 1; k >= 0; k--) for (int r = 0; r < SpeedWide.At[l][k].Length; r++)
                            { byte[] o = Hex(SpeedWide.Old[l][k][r]), m = Hex(SpeedWide.Mask[l][k][r]); for (int i = 0; i < o.Length; i++) if ((m[i] & 1) != 0) g.Mem[SpeedWide.At[l][k][r] + (uint)i] = o[i]; }
                        if (how != "no sprites") g.Put(HdPayload.PatchAt[last], HdPayload.PatchNew[last]); else g.Put(HdPayload.PatchAt[last], new byte[HdPayload.PatchNew[last].Length]);
                        string said = "";
                        for (int turn = 0; turn < 40 && !swSaid; turn++)
                        {
                            said += PatchSaid(delegate { TrySpeedWide(turn); });
                            uint at = g.GetUInt(HdPayload.SpeedList);                       // (what the game does at the start of its next 3D frame)
                            for (; at != 0 && g.GetUInt(at) != 0; ) { int size = g.GetInt(at + 4); g.Put(g.GetUInt(at), g.Get(at + 8, size)); at += 8 + (uint)size; }
                            g.PutUInt(HdPayload.SpeedList, 0);
                        }
                        Ok(swSaid, w + ": finished");
                        int on = how == "all" ? n : n - 1;
                        if (how == "no sprites") Has(said, "Speed fixes: " + on + " of " + n + " on, unexpected game code for sprites", w); else Has(said, "Speed fixes ON (" + on + " of " + n + ")", w);
                        uint jump = SpeedWide.At[l][n - 2][2];
                        Eq(how == "no sprites" ? 0x8B : 0xE9, (int)g.Mem[jump], w + ": the sprites' jump");
                    }
            SpeedWideReset();
        }

        static string SpeedWideTurns(FakeGame g, int turns)      // the game copies what TN+ hands over, one picture after the other
        {
            string said = "";
            for (int turn = 0; turn < turns; turn++)
            {
                said += PatchSaid(delegate { TrySpeedWide(turn); });
                uint at = g.GetUInt(HdPayload.SpeedList);
                for (; at != 0 && g.GetUInt(at) != 0; ) { int size = g.GetInt(at + 4); g.Put(g.GetUInt(at), g.Get(at + 8, size)); at += 8 + (uint)size; }
                g.PutUInt(HdPayload.SpeedList, 0);
            }
            return said;
        }

        // TN+ opened again on a running game, 640x400 and 848x480: with speed_fixes turned on in between the loops go in then (their
        // place is still the game's own, which nothing calls); unknown bytes there are left alone; a second time, or with a list
        // the closed TN+ had handed over, everything is found and nothing is written
        [Test] static void Patch_SpeedWide_OpenedAgain()
        {
            for (int l = 0; l < 2; l++) for (int v = 0; v < 2; v++)
                foreach (string how in new[] { "turned on", "unknown bytes" })
                    using (FakeGame g = new FakeGame())
                    {
                        string w = (l == 0 ? "English" : "French") + (v == 1 ? " 848x480, " : " 640x400, ") + how;
                        GameDir = TestDir("game"); exeLangDir = GameDir; exeLang = l == 0 ? "English" : "French"; OptHD = true;
                        OptWide = v == 1; OptWideTrue = v == 1; OptHd720 = false; OptWideAttach = true; HdPayload.Use(l == 0, v == 1, false);
                        PatchHdGame(g); int n = SpeedWide.Names.Length, sp = n - 2, last = Array.LastIndexOf(HdPayload.PatchAt, SpeedWide.At[l][sp][0]);
                        for (int k = n - 1; k >= 0; k--) for (int r = k == sp ? 2 : 0; r < SpeedWide.At[l][k].Length; r++)
                            { byte[] o = Hex(SpeedWide.Old[l][k][r]), m = Hex(SpeedWide.Mask[l][k][r]); for (int i = 0; i < o.Length; i++) if ((m[i] & 1) != 0) g.Mem[SpeedWide.At[l][k][r] + (uint)i] = o[i]; }
                        OptSpeedFix = false; hdState = 0; hdEarly = 0; PatchSaid(TryHdInject); Eq(1, hdState, w + ": HD");
                        EqBytes(HdPayload.PatchOld[last], g.Get(HdPayload.PatchAt[last], HdPayload.PatchOld[last].Length), w + ": speed_fixes = 0, the game's own");
                        g.PutUInt(HdPayload.XCode, 0x470100); if (how == "unknown bytes") g.Mem[HdPayload.PatchAt[last] + 300] ^= 1;
                        byte[] was = g.Get(HdPayload.PatchAt[last], HdPayload.PatchNew[last].Length);
                        OptSpeedFix = true; hdState = 0; SpeedWideReset(); string said = PatchSaid(TryHdInject);
                        Eq(1, hdState, w + ": opened again"); Has(said, "already active in this game", w);
                        EqBytes(how == "turned on" ? HdPayload.PatchNew[last] : was, g.Get(HdPayload.PatchAt[last], was.Length), w + ": the loops");
                        said = SpeedWideTurns(g, 40);
                        if (how != "turned on") { Has(said, (n - 1) + " of " + n + " on, unexpected game code for sprites", w); continue; }
                        Has(said, "Speed fixes ON (" + n + " of " + n + ")", w);
                        byte[] game = g.Get(0x200000, 0x260000);
                        SpeedWideReset(); hdState = 0; PatchSaid(TryHdInject); Has(PatchSaid(delegate { TrySpeedWide(50); }), "Speed fixes ON (" + n + " of " + n + ")", w + ", again");
                        EqBytes(game, g.Get(0x200000, 0x260000), w + ": nothing written the second time");
                        // closed while its last list waits: found once the game has copied it
                        byte[] f = Hex(SpeedWide.Old[l][n - 1][0]); g.Put(SpeedWide.At[l][n - 1][0], f); SpeedWideReset();
                        PatchSaid(delegate { TrySpeedWide(60); }); Ok(g.GetUInt(HdPayload.SpeedList) != 0, w + ": handed over");
                        SpeedWideReset(); PatchSaid(delegate { TrySpeedWide(61); }); Ok(!swSaid, w + ": waits for the game");
                        Has(SpeedWideTurns(g, 5), "Speed fixes ON (" + n + " of " + n + ")", w + ", list of the closed one");
                    }
            SpeedWideReset();
        }

        // unseen = 2: the module and the calls of the game that go through it, all or none, copied by the game itself;
        // the bits of the view are only said once it is all there
        [Test] static void Patch_NoDraw_ModuleAndItsCalls()
        {
            for (int l = 0; l < 2; l++)
                foreach (string how in new[] { "asked", "another patch on a call", "another patch on a shot's call", "another patch in the code" })
                    using (FakeGame g = new FakeGame())
                    {
                        string w = (l == 0 ? "English, " : "French, ") + how;
                        HdPayload.Use(l == 0, true, false);
                        hdState = 1; OptSpeedFix = false; noDrawState = 0; noDrawPending = false;
                        g.PutUInt(HdPayload.XCode, 0x470100);
                        uint P = 0x471000 + (uint)NoDraw.Off, L = 0x471000 + (uint)NoDraw.List;
                        int calls = NoDraw.Call[l].Length;
                        for (int i = 0; i < calls; i++) g.Put(NoDraw.Call[l][i], NearCall(NoDraw.Call[l][i], NoDraw.Goal[l][i]));
                        for (int i = 0; i < NoDraw.Known[l].Length; i += 2) g.Put(NoDraw.Known[l][i], new[] { (byte)NoDraw.Known[l][i + 1] });
                        OptUnseen = 1; SetUnseen(); PatchSaid(TryNoDraw);
                        Ok(g.AllZero(P, 0x800), w + ": unseen = 1: no module");
                        Eq(0x4E550040, g.GetInt(HdPayload.Unseen), w + ": unseen = 1: the window alone");
                        OptUnseen = 2; SetUnseen();
                        for (int k = 0; k < 8; k++)                         // hits, walking, jets or armour by the turn: painted
                        {
                            int[] st = { 1, 1, 1, 1 }; st[k / 2] = -(k % 2);
                            hitFixState = st[0]; physFixState = st[1]; jetsState = st[2]; clockFixState = st[3];
                            Eq("", PatchSaid(TryNoDraw), w + ": not all by the clock, " + k); Eq(0, noDrawState, w + ": still to do, " + k);
                            Ok(g.AllZero(P, 0x800) && g.GetInt(HdPayload.Unseen) == 0x4E550040, w + ": the window alone, " + k);
                        }
                        hitFixState = physFixState = jetsState = clockFixState = 1;
                        if (how == "another patch on a call") g.Put(NoDraw.Call[l][2], "9090909090");
                        if (how == "another patch on a shot's call") g.Put(NoDraw.Call[l][calls - 1], "9090909090");
                        if (how == "another patch in the code") g.Put(NoDraw.Known[l][4], "C3");
                        string said = PatchSaid(TryNoDraw);
                        Eq(0x4E550040, g.GetInt(HdPayload.Unseen), w + ": the view not said yet");
                        if (how != "asked")
                        {
                            Eq(-1, noDrawState, w + ": given up"); Has(said, "unexpected game code", w);
                            Ok(g.AllZero(P, 0x800) && g.GetInt(HdPayload.SpeedList) == 0, w + ": nothing written");
                            PatchSaid(TryNoDraw);
                            Eq(0x4E550040, g.GetInt(HdPayload.Unseen), w + ": the window still may be left out");
                            continue;
                        }
                        Eq(L, g.GetUInt(HdPayload.SpeedList), w + ": the list handed over");
                        byte[] code = Hex(NoDraw.Code[l]);
                        BitConverter.GetBytes((int)(NoDraw.Goal[l][0] - (P + (uint)NoDraw.Rel[l] + 4))).CopyTo(code, NoDraw.Rel[l]);
                        EqBytes(code, g.Get(P, code.Length), w + ": the module, its call of the game's own routine set for its place");
                        for (int i = 0; i < calls; i++) EqBytes(NearCall(NoDraw.Call[l][i], NoDraw.Goal[l][i]), g.Get(NoDraw.Call[l][i], 5), w + ": call " + i + " left to the game to write");
                        PatchSaid(TryNoDraw);
                        Eq(0, noDrawState, w + ": waits while the list is not copied");
                        uint at = L; int n = 0;                             // (what the game does at the start of its next 3D frame)
                        for (; g.GetUInt(at) != 0; n++) { int size = g.GetInt(at + 4); g.Put(g.GetUInt(at), g.Get(at + 8, size)); at += 8 + (uint)size; }
                        g.PutUInt(HdPayload.SpeedList, 0);
                        Eq(calls, n, w + ": writes in the list");
                        for (int i = 0; i < calls; i++) EqBytes(NearCall(NoDraw.Call[l][i], P + (uint)NoDraw.Ours[i]), g.Get(NoDraw.Call[l][i], 5), w + ": call " + i + " goes through the module");
                        PatchSaid(TryNoDraw);
                        Eq(1, noDrawState, w + ": in place");
                        Eq(0x4E550040 | NoDraw.View, g.GetInt(HdPayload.Unseen), w + ": now the view may go unpainted");
                        noDrawState = 0; noDrawPending = false; g.PutInt(HdPayload.Unseen, 0); SetUnseen();
                        PatchSaid(TryNoDraw);                               // TN+ opened again on the same game
                        Eq(1, noDrawState, w + ": found again"); Eq(0, g.GetInt(HdPayload.SpeedList), w + ": nothing to copy");
                        Eq(0x4E550040 | NoDraw.View, g.GetInt(HdPayload.Unseen), w + ": found again, said again");
                    }
            hitFixState = physFixState = jetsState = clockFixState = 0;
        }

        [Test] static void Patch_Hd_WaitsForThePool()
        {
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game");
                HdPayload.Use(false, false);
                PatchHdGame(g);
                g.PutUInt(HdPayload.PoolVar, 0);        // the game has not allocated its pool yet
                for (int i = 0; i < 30; i++) TryHdInject();
                Eq(0, hdState, "waiting (no give-up count while the game bytes are there)");
                Ok(g.AllZero(HdPayload.Code, HdPayload.CodeBytes.Length), "code not written");
                g.PutUInt(HdPayload.PoolVar, HdPayload.PoolBase);
                TryHdInject();
                Eq(1, hdState, "injected once the pool is there");
            }
        }

        static string PatchHdRefused(Action<FakeGame> spoil)
        {
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game");
                HdPayload.Use(false, false);
                PatchHdGame(g);
                spoil(g);
                string said = PatchSaid(TryHdInject);
                Eq(-1, hdState, "state");
                Ok(g.AllZero(HdPayload.Code, HdPayload.CodeBytes.Length), "code not written");
                for (int i = 0; i < HdPayload.PatchAt.Length; i++)
                    EqBytes(HdPayload.PatchOld[i], g.Get(HdPayload.PatchAt[i], HdPayload.PatchOld[i].Length), "patch " + i + " not written");
                return said;
            }
        }

        [Test] static void Patch_Hd_RefusedExeNotPrepared()
        {
            string said = PatchHdRefused(delegate(FakeGame g) { g.PutUInt(HdPayload.PoolVar, 0x46B000); });
            Has(said, "HD 640x400 unavailable: __FF.EXE not prepared", "said");
        }

        [Test] static void Patch_Hd_RefusedMissionAlreadyRan()
        {
            string said = PatchHdRefused(delegate(FakeGame g) { g.PutUInt(HdPayload.PoolMax, 0x2000); });
            Has(said, "HD 640x400 unavailable: a mission already ran in this game", "said");
        }

        [Test] static void Patch_Hd_RefusedZoneNotFree()
        {
            string said = PatchHdRefused(delegate(FakeGame g) { g.Mem[HdPayload.End - 1] = 0x90; });
            Has(said, "HD 640x400 unavailable: its memory area is not free", "said");
        }

        [Test] static void Patch_Hd_AlreadyActive()
        {
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game");
                HdPayload.Use(false, false);
                for (int i = 0; i < HdPayload.PatchAt.Length; i++) g.Put(HdPayload.PatchAt[i], HdPayload.PatchNew[i]);
                g.Put(HdPayload.Code, HdPayload.CodeBytes);
                g.PutUInt(HdPayload.PoolMax, 0x2000);   // a mission ran since: no matter, it is ours
                string said = PatchSaid(TryHdInject);
                Eq(1, hdState, "state");
                Has(said, "HD 640x400 already active in this game", "said");
                Ok(g.AllZero(HdPayload.Data, HdPayload.DataInit.Length), "data not written over the running HD code's");
            }
        }

        // the far hills (HdPayload.PatchSpeed and after): with the speed fixes, whole or not at all, never a reason to refuse the HD
        static void PatchFarHills(bool english, bool on, Action<FakeGame> before, Action<FakeGame> after, int mode = 2)      // 0 = 640x400, 1 = 848x480, 2 = 1280x720
        {
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game"); exeLangDir = GameDir; exeLang = english ? "English" : "French";
                OptHD = true; OptWideAttach = mode > 0; OptHd720 = mode == 2; OptSpeedFix = on;
                HdPayload.Use(english, mode > 0, mode == 2);
                PatchHdGame(g); before(g); after(g);
            }
        }
        static void PatchFarHillsAre(FakeGame g, byte[][] bytes, string what)
        {
            for (int i = HdPayload.PatchSpeed; i < HdPayload.PatchAt.Length; i++) EqBytes(bytes[i], g.Get(HdPayload.PatchAt[i], bytes[i].Length), what + ", patch " + i);
        }

        [Test] static void Patch_Hd_FarHillsWithTheSpeedFixes()
        {
            for (int l = 0; l < 2; l++)
                for (int v = 0; v < 3; v++)
                    for (int k = 0; k < 2; k++)
                        PatchFarHills(l == 1, k == 0, delegate { }, delegate(FakeGame g)
                        {
                            hdState = 0; string said = PatchSaid(TryHdInject);
                            Eq(1, hdState, "state"); HasNot(said, "Far hills", "said");
                            Has(said, v == 0 ? "HD 640x400" : v == 1 ? "HD 848x480" : "HD 1280x720", "the display");
                            Ok(HdPayload.PatchAt.Length - HdPayload.PatchSpeed >= 7, "the pieces are there, mode " + v);
                            PatchFarHillsAre(g, k == 0 ? HdPayload.PatchNew : HdPayload.PatchOld, (k == 0 ? "written" : "speed_fixes = 0: left the game's") + ", mode " + v);
                        }, v);
        }

        [Test] static void Patch_Hd_FarHillsUnexpectedCode()
        {
            for (int v = 0; v < 3; v++) PatchFarHills(v != 1, true, delegate(FakeGame g) { g.Mem[HdPayload.PatchAt[HdPayload.PatchSpeed + 3] + 500] ^= 1; }, delegate(FakeGame g)
            {
                hdState = 0; hdEarly = 0;
                for (int i = 1; i < 20; i++) TryHdInject();
                Eq(0, hdState, "19 looks: the game may still be loading");
                string said = PatchSaid(TryHdInject);
                Eq(1, hdState, "the HD goes on without them");
                Has(said, "Far hills and sprites speed fix unavailable: unexpected game code", "said");
                g.Mem[HdPayload.PatchAt[HdPayload.PatchSpeed + 3] + 500] ^= 1;
                PatchFarHillsAre(g, HdPayload.PatchOld, "none written");
                for (int i = 0; i < HdPayload.PatchSpeed; i++) EqBytes(HdPayload.PatchNew[i], g.Get(HdPayload.PatchAt[i], HdPayload.PatchNew[i].Length), "HD patch " + i);
            }, v);
        }

        // the near ground's cells and corners (TNPlusStrips.cs): with the HD 1280x720 and its speed fixes, all of it or nothing
        static void PatchStrips(int l, bool on, Action<FakeGame> before, Action<FakeGame> after)
        {
            PatchFarHills(l == 1, on, delegate(FakeGame g)
            {
                for (int i = 0; i < StripsFast.SeenSize.Length; i++) g.Put(StripsFast.SeenAt[l][i], StripsCode(l, i));
                before(g); hdState = 0; stripsState = 0;
            }, after);
        }
        static byte[][] StripsAre(FakeGame g, int l) { byte[][] r = new byte[4][]; for (int i = 0; i < 4; i++) r[i] = g.Get(StripsFast.At[l][i], StripsFast.New[l][i].Length / 2); return r; }

        [Test] static void Patch_Strips_WrittenWithTheHd()
        {
            for (int l = 0; l < 2; l++)
                PatchStrips(l, true, delegate { }, delegate(FakeGame g)
                {
                    PatchSaid(TryHdInject); Eq(1, hdState, "HD"); Eq(1, stripsState, "strips");
                    byte[][] now = StripsAre(g, l); for (int i = 0; i < 4; i++) EqBytes(Hex(StripsFast.New[l][i]), now[i], "piece " + i);
                });
        }

        [Test] static void Patch_Strips_AllOrNothing()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k <= StripsFast.SeenSize.Length; k++)      // one byte changed in each piece in turn, then speed_fixes = 0
                {
                    byte[][] was = null; bool off = k == StripsFast.SeenSize.Length;
                    PatchStrips(l, !off, delegate(FakeGame g) { if (!off) g.Mem[StripsFast.SeenAt[l][k] + StripsFast.SeenSize[k] - 1] ^= 1; was = StripsAre(g, l); }, delegate(FakeGame g)
                    {
                        string said = PatchSaid(TryHdInject); Eq(1, hdState, "the HD goes on"); Eq(off ? 0 : -1, stripsState, "strips");
                        if (!off) Has(said, "Ground cells speed fix unavailable", "said");
                        byte[][] now = StripsAre(g, l); for (int i = 0; i < 4; i++) EqBytes(was[i], now[i], "piece " + i);
                    });
                }
        }

        // TN+ closed and opened again on a game where a mission ran: the pieces are there, DOSBox has translated them, not one byte is written
        [Test] static void Patch_Strips_NothingWrittenTwice()
        {
            for (int l = 0; l < 2; l++)
                for (int s = 0; s < 2; s++)      // speed_fixes left on, then switched off in between
                    PatchStrips(l, true, delegate { }, delegate(FakeGame g)
                    {
                        PatchSaid(TryHdInject); Eq(1, stripsState, "strips");
                        g.PutUInt(HdPayload.PoolMax, 0x2000); g.Mem[StripsFast.At[l][0] + 100] ^= 1;      // (a byte that writing again would put back)
                        byte[][] was = StripsAre(g, l); hdState = 0; stripsState = 0; OptSpeedFix = s == 0;
                        string said = PatchSaid(TryHdInject);
                        Eq(1, hdState, "HD"); Has(said, "already active in this game", "said"); HasNot(said, "unavailable", "said"); Eq(0, stripsState, "not looked at again");
                        byte[][] now = StripsAre(g, l); for (int i = 0; i < 4; i++) EqBytes(was[i], now[i], "piece " + i);
                    });
        }

        // the other two HD displays (0 = 640x400, 1 = 848x480): the cells and corners as in 1280x720, and the walks of TNPlusWalks.cs
        static void PatchCells(int l, int mode, bool on, Action<FakeGame> before, Action<FakeGame> after)
        {
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game"); exeLangDir = GameDir; exeLang = l == 1 ? "English" : "French";
                OptHD = true; OptWideAttach = mode > 0; OptSpeedFix = on; OptHd720 = mode == 2;
                HdPayload.Use(l == 1, mode > 0, mode == 2); PatchHdGame(g);
                for (int i = 0; i < StripsFast.SeenSize.Length; i++) g.Put(StripsFast.SeenAt[l][i], StripsCode(l, i));
                WalksPut(g, l);
                before(g); hdState = 0; stripsState = walksState = 0;
                after(g);
            }
        }
        static byte[][] WalksAre(FakeGame g, int l) { byte[][] r = new byte[4][]; for (int i = 0; i < 4; i++) r[i] = g.Get(WalksFast.At[l][i], WalksFast.New[l][i].Length / 2); return r; }

        [Test] static void Patch_Cells_InEveryHdDisplay()
        {
            for (int l = 0; l < 2; l++)
                for (int mode = 0; mode < 3; mode++)
                {
                    string w = (l == 1 ? "English" : "French") + ", display " + mode; byte[][] was = null;
                    PatchCells(l, mode, true, delegate(FakeGame g) { was = WalksAre(g, l); }, delegate(FakeGame g)
                    {
                        string said = PatchSaid(TryHdInject); Eq(1, hdState, w + ": HD"); Eq(1, stripsState, w + ": strips"); HasNot(said, "Ground", "said");
                        byte[][] now = StripsAre(g, l); for (int i = 0; i < 4; i++) EqBytes(Hex(StripsFast.New[l][i]), now[i], w + ": cells " + i);
                        Eq(mode == 2 ? 0 : 1, walksState, w + ": walks (1280x720 has its own, with the ground's drawer)");
                        now = WalksAre(g, l); for (int i = 0; i < 4; i++) EqBytes(mode == 2 ? was[i] : Hex(WalksFast.New[l][i]), now[i], w + ": walks " + i);
                    });
                }
        }

        // one byte changed in each thing looked at in turn: none of the walks is written, the player can see it, the rest goes on
        [Test] static void Patch_Walks_AllOrNothing()
        {
            int own = WalksFast.SeenSize.Length, n = own + GroundFast.WalkCut.Length;
            for (int l = 0; l < 2; l++)
                for (int k = 0; k <= n; k++)
                {
                    byte[][] was = null; bool off = k == n;
                    PatchCells(l, k & 1, !off, delegate(FakeGame g)
                    {
                        if (!off) g.Mem[k < own ? WalksFast.SeenAt[l][k] + WalksFast.SeenSize[k] - 1 : WalksPiece(l, k - own) + (GroundFast.WalkCut[k - own][0] > 6 ? 6 : 0)] ^= 1;
                        was = WalksAre(g, l);
                    }, delegate(FakeGame g)
                    {
                        string said = PatchSaid(TryHdInject); Eq(1, hdState, "the HD goes on"); Eq(off ? 0 : -1, walksState, "walks " + k); Eq(off ? 0 : 1, stripsState, "strips");
                        if (off) HasNot(said, "Ground walks", "said"); else Has(said, "Ground walks speed fix unavailable", "said");
                        byte[][] now = WalksAre(g, l); for (int i = 0; i < 4; i++) EqBytes(was[i], now[i], "piece " + i);
                    });
                }
        }

        // a game that closes under TN+ (nothing can be read), then another one, in the other language: looked at again from the start
        [Test] static void Patch_Walks_AnotherGameAfterARefusal()
        {
            for (int l = 0; l < 2; l++)
            {
                PatchCells(l, 1, true, delegate(FakeGame g) { g.Mem[WalksFast.SeenAt[l][0]] ^= 1; }, delegate(FakeGame g) { PatchSaid(TryHdInject); Eq(-1, walksState, "refused"); });
                using (FakeGame g = new FakeGame())
                {
                    GameDir = TestDir("game"); exeLangDir = GameDir; exeLang = l == 1 ? "French" : "English";
                    OptHD = true; OptWideAttach = true; OptSpeedFix = true; OptHd720 = false;
                    HdPayload.Use(l == 0, true, false); PatchHdGame(g); WalksPut(g, 1 - l);
                    hdState = 0;                                    // (all that the main loop puts back when a game is left)
                    string said = PatchSaid(TryHdInject); Eq(1, hdState, "HD"); Eq(1, walksState, "the other game's walks"); HasNot(said, "Ground walks", "said");
                    byte[][] now = WalksAre(g, 1 - l); for (int i = 0; i < 4; i++) EqBytes(Hex(WalksFast.New[1 - l][i]), now[i], "walks " + i);
                }
            }
        }

        // the code we know, but with an address the walks were not made for
        [Test] static void Patch_Walks_OtherAddresses()
        {
            for (int l = 0; l < 2; l++)
                PatchCells(l, 1, true, delegate(FakeGame g)
                {
                    int i = Array.IndexOf(GroundFast.WalkIn, "LINEH"); uint at = WalksPiece(l, i) + (uint)GroundFast.WalkCut[i][0];
                    Eq(WalksFast.Made[l][Array.IndexOf(GroundFast.WalkNames, "LINEH")], g.GetUInt(at), "the line's address"); g.PutUInt(at, g.GetUInt(at) + 4);
                }, delegate(FakeGame g)
                {
                    Has(PatchSaid(TryHdInject), "Ground walks speed fix unavailable", "said"); Eq(-1, walksState, "walks");
                });
        }

        // with reactive smoke the game may have turned the second walk's call for one cell to the clouds before the HD goes in
        [Test] static void Patch_Walks_WithTheCloudsAlreadyThere()
        {
            for (int l = 0; l < 2; l++)
                PatchCells(l, 1, true, delegate(FakeGame g)
                {
                    int s = Array.IndexOf(SmokeCloud.SiteAt[1 - l], WalksFast.Near[l] - GroundFast.WalkAt[1] + GroundFast.CellCall - 1); Ok(s >= 0, "the clouds' place");
                    g.Put(SmokeCloud.SiteAt[1 - l][s], SmokeCloud.SiteNew[1 - l][s]);
                }, delegate(FakeGame g)
                {
                    PatchSaid(TryHdInject); Eq(1, walksState, "walks");
                    int s = Array.IndexOf(SmokeCloud.SiteAt[1 - l], WalksFast.Near[l] - GroundFast.WalkAt[1] + GroundFast.CellCall - 1);
                    EqBytes(Hex(SmokeCloud.SiteNew[1 - l][s]), g.Get(SmokeCloud.SiteAt[1 - l][s], 5), "the clouds' call: left alone");
                });
        }

        // TN+ closed and opened again on a game where a mission ran: not one byte is written over running code
        [Test] static void Patch_Walks_NothingWrittenTwice()
        {
            for (int l = 0; l < 2; l++)
                for (int mode = 0; mode < 2; mode++)
                    PatchCells(l, mode, true, delegate { }, delegate(FakeGame g)
                    {
                        PatchSaid(TryHdInject); Eq(1, walksState, "walks");
                        g.PutUInt(HdPayload.PoolMax, 0x2000); g.Mem[WalksFast.At[l][0] + 100] ^= 1;      // (a byte that writing again would put back)
                        byte[][] was = WalksAre(g, l); hdState = 0;
                        string said = PatchSaid(TryHdInject); Eq(1, hdState, "HD"); Has(said, "already active in this game", "said"); HasNot(said, "unavailable", "said");
                        byte[][] now = WalksAre(g, l); for (int i = 0; i < 4; i++) EqBytes(was[i], now[i], "piece " + i);
                    });
        }

        // where the walks lie and what they look at: nothing else TN+ writes is there, each piece ends inside its room, the jumps go to our walks
        [Test] static void Patch_Walks_NothingElseIsThere()
        {
            for (int l = 0; l < 2; l++)
            {
                List<uint> at = new List<uint>(StripsFast.At[l]); List<int> size = new List<int>(); foreach (string h in StripsFast.New[l]) size.Add(h.Length / 2);
                for (int mode = 0; mode < 3; mode++) { HdPayload.Use(l == 1, mode > 0, mode == 2); for (int i = 0; i < HdPayload.PatchAt.Length; i++) { at.Add(HdPayload.PatchAt[i]); size.Add(HdPayload.PatchNew[i].Length); } }
                for (int i = 0; i < SmokeCloud.At[1 - l].Length; i++) { at.Add(SmokeCloud.At[1 - l][i]); size.Add(SmokeCloud.New[1 - l][i].Length / 2); }
                foreach (uint[] group in SpeedWide.At[1 - l]) foreach (uint a in group) { at.Add(a); size.Add(1); }
                for (int i = 0; i < NoDraw.Call[1 - l].Length; i++) { at.Add(NoDraw.Call[1 - l][i]); size.Add(5); }               // Uplink's view without its pixels
                for (int i = 0; i < NoDraw.Known[1 - l].Length; i += 2) { at.Add(NoDraw.Known[1 - l][i]); size.Add(1); }
                foreach (string[] h in EDGE_HOOKS[l]) { at.Add(Convert.ToUInt32(h[0], 16)); size.Add(h[2].Length / 2); }      // the true 16:9
                for (int i = 0; i < 3; i++) { at.Add(CounterLow.At[1 - l][i]); size.Add(CounterLow.New[1 - l][i].Length / 2); }          // the frame counter without the HD
                at.Add(LowScreen.Hook[1 - l]); size.Add(11); for (int i = 0; i < LowScreen.At[1 - l].Length; i++) { at.Add(LowScreen.At[1 - l][i]); size.Add(LowScreen.New[1 - l][i].Length / 2); }      // 320x400 without the HD
                for (int i = 0; i < at.Count; i++) for (int k = 0; k < WalksFast.SeenSize.Length; k++)
                    No(at[i] < WalksFast.SeenAt[l][k] + WalksFast.SeenSize[k] && at[i] + size[i] > WalksFast.SeenAt[l][k], "0x" + at[i].ToString("X") + " in room " + k);
                for (int i = 0; i < at.Count; i++) for (int k = 2; k < 4; k++) No(at[i] < WalksFast.At[l][k] + 5 && at[i] + size[i] > WalksFast.At[l][k], "0x" + at[i].ToString("X") + " in the head of walk " + (k - 2));
                for (int i = 0; i < 2; i++)
                {
                    Eq(WalksFast.SeenAt[l][i], WalksFast.At[l][i], "in its room " + i); Ok(WalksFast.New[l][i].Length / 2 <= WalksFast.SeenSize[i], "it fits " + i);
                    byte[] j = Hex(WalksFast.New[l][2 + i]); Eq(5, j.Length, "a jump"); Eq(0xE9, (int)j[0], "a jump");
                    Eq(WalksFast.Near[l] - GroundFast.WalkAt[i], WalksFast.At[l][2 + i], "at the head of the game's walk " + i);
                    int o = unchecked((int)(WalksFast.At[l][2 + i] + 5 + (uint)BitConverter.ToInt32(j, 1) - WalksFast.At[l][i]));
                    EqBytes(Hex("53515256575583EC58"), Hex(WalksFast.New[l][i].Substring(2 * o, 18)), "it goes to our walk " + i);
                }
            }
        }

        // checked at the menu: nothing TN+ itself writes later, or wrote before, may lie in what is looked at or replaced, but for the masks of
        // the prepared exe, which are in the file; the jumps go where the code is, and the code is inside what was checked
        [Test] static void Patch_Strips_NothingElseIsThere()
        {
            for (int l = 0; l < 2; l++)
            {
                HdPayload.Use(l == 1, true, true);
                List<uint> at = new List<uint>(HdPayload.PatchAt); at.Add(WEDGE_HOOK[l]); foreach (string[] h in EDGE_HOOKS[l]) at.Add(Convert.ToUInt32(h[0], 16));
                foreach (uint a in at) for (int i = 0; i < StripsFast.SeenSize.Length; i++) No(a + 16 > StripsFast.SeenAt[l][i] && a < StripsFast.SeenAt[l][i] + StripsFast.SeenSize[i] && a + 7 > StripsFast.SeenAt[l][i], "0x" + a.ToString("X") + " in piece " + i);
                for (int i = 0; i < 4; i++)
                {
                    uint a = StripsFast.At[l][i], n = (uint)StripsFast.New[l][i].Length / 2; bool inside = false;
                    for (int k = 0; k < StripsFast.SeenSize.Length; k++) inside |= a >= StripsFast.SeenAt[l][k] && a + n <= StripsFast.SeenAt[l][k] + StripsFast.SeenSize[k];
                    Ok(inside, "piece " + i + " was checked");
                    if (i == 0) continue;
                    byte[] j = Hex(StripsFast.New[l][i]); Eq(5, j.Length, "a jump"); Eq(0xE9, (int)j[0], "a jump"); uint to = unchecked(a + 5 + (uint)BitConverter.ToInt32(j, 1));
                    Ok(to > StripsFast.At[l][0] && to < StripsFast.At[l][0] + StripsFast.New[l][0].Length / 2, "it goes to the code");
                }
                Eq(StripsFast.At[1][0] - (l == 0 ? 0x10u : 0u), StripsFast.At[l][0], "the French game 16 bytes lower"); Eq(StripsFast.New[1][0].Length, StripsFast.New[l][0].Length, "same size");
            }
        }

        // TN+ closed, speed_fixes changed, TN+ opened again on the same game: the HD is found, nothing is written over running code
        [Test] static void Patch_Hd_FarHillsOptionChangedWhileTheGameRuns()
        {
            for (int k = 0; k < 6; k++)
                for (int l = 0; l < 2; l++)
                    PatchFarHills(l == 1, k % 2 == 0, delegate { }, delegate(FakeGame g)
                    {
                        hdState = 0; PatchSaid(TryHdInject); Eq(1, hdState, "first time");
                        g.PutUInt(HdPayload.PoolMax, 0x2000);           // a mission ran
                        hdState = 0; string same = PatchSaid(TryHdInject);
                        Eq(1, hdState, "opened again, nothing changed"); HasNot(same, "Far hills", "nothing to say then");
                        OptSpeedFix = !OptSpeedFix; hdState = 0;
                        string said = PatchSaid(TryHdInject);
                        Eq(1, hdState, "second time"); Has(said, "already active in this game", "said");
                        if (k % 2 == 1) Has(said, "Far hills speed fix not in this game", "said"); else HasNot(said, "Far hills", "said");
                        byte[][] want = (byte[][])(k % 2 == 0 ? HdPayload.PatchNew : HdPayload.PatchOld).Clone(); int last = want.Length - 1;
                        if (k < 4) want[last] = HdPayload.PatchNew[last];        // (640x400 and 848x480: the sprites' loops can still go in, LateSprites)
                        PatchFarHillsAre(g, want, "left as they were, mode " + k / 2);
                    }, k / 2);
        }

        // the update while a game runs: 848x480 started by a TN+ before the far hills (the same HD code, the terrain's return caves after it,
        // three more speed fixes): the HD is found, said without the far hills, and not one byte of code is written
        [Test] static void Patch_Hd_FarHillsGameOfAnOlderVersion()
        {
            for (int l = 0; l < 2; l++)
                PatchFarHills(l == 1, true, delegate { }, delegate(FakeGame g)
                {
                    g.Put(HdPayload.Code, HdPayload.CodeBytes);
                    for (int i = 0; i < HdPayload.PatchSpeed; i++) g.Put(HdPayload.PatchAt[i], HdPayload.PatchNew[i]);
                    uint free = HdPayload.Code + (uint)HdPayload.CodeBytes.Length; byte[] caves = new byte[HdPayload.Data - free]; for (int i = 0; i < caves.Length; i++) caves[i] = (byte)(0x80 + i);
                    g.Put(free, caves); g.Mem[HdPayload.PatchAt[HdPayload.PatchSpeed + 1] + 3] ^= 1;      // (a speed fix inside the old walk)
                    g.PutUInt(HdPayload.PoolMax, 0x2000); byte[] was = (byte[])g.Mem.Clone();
                    hdState = 0; hdEarly = 0; string said = PatchSaid(TryHdInject);
                    Eq(1, hdState, "HD"); Has(said, "already active in this game", "said"); Has(said, "Far hills speed fix not in this game", "said");
                    int last = HdPayload.PatchAt.Length - 1; uint loops = HdPayload.PatchAt[last]; EqBytes(HdPayload.PatchNew[last], g.Get(loops, HdPayload.PatchNew[last].Length), "the sprites' loops, where nothing has run");
                    for (int i = 0; i < was.Length; i++) if (was[i] != g.Mem[i] && !(i >= HdPayload.Unseen && i < HdPayload.Unseen + 4) && !(i >= loops && i < loops + HdPayload.PatchNew[last].Length)) throw new Exception("0x" + i.ToString("X") + " was written");
                }, 1);
        }

        // HD refused (a mission already ran without it): the far hills' code stays the game's too, in every mode
        [Test] static void Patch_Hd_FarHillsNotWithoutTheHd()
        {
            for (int l = 0; l < 2; l++)
                for (int v = 0; v < 3; v++)
                    PatchFarHills(l == 1, true, delegate(FakeGame g) { g.PutUInt(HdPayload.PoolMax, 0x2000); }, delegate(FakeGame g)
                    {
                        hdState = 0; string said = PatchSaid(TryHdInject);
                        Eq(-1, hdState, "state"); Has(said, "a mission already ran in this game", "said");
                        PatchFarHillsAre(g, HdPayload.PatchOld, "the game's, mode " + v);
                    }, v);
        }

        // ================================================================ the speed fixes without the HD (TNPlusLow.cs, TryLow)
        // a made-up game with everything TryLow looks at as the game has it; l = 0 English, 1 French
        static void PatchLow(int l, Action<FakeGame> before, Action<FakeGame> after)
        {
            using (FakeGame g = new FakeGame())
            {
                bool en = l == 0; int s = en ? 1 : 0;
                HdPayload.Use(en, true, true);                      // (its last patches: the far hills, the trees and sprites)
                for (int i = HdPayload.PatchSpeed; i < HdPayload.PatchAt.Length; i++) g.Put(HdPayload.PatchAt[i], HdPayload.PatchOld[i]);
                for (int i = 0; i < StripsFast.SeenSize.Length; i++) g.Put(StripsFast.SeenAt[s][i], StripsCode(s, i));
                WalksPut(g, s);
                g.Put(LowScreen.Hook[l], LowScreen.HookOld);
                PatchPool(g, en);
                OptHD = false; OptSpeedFix = true; lowState = 0; lowHills = false; stripsState = walksState = 0; hdState = 0; swSaid = true;
                before(g); after(g);
            }
        }
        static byte[][] LowNow(FakeGame g, int l)               // every place it may write to
        {
            var r = new List<byte[]>(); uint[] at = l == 0 ? HdPayloadEn720.PatchAt : HdPayloadFr720.PatchAt; byte[][] nw = l == 0 ? HdPayloadEn720.PatchNew : HdPayloadFr720.PatchNew;
            for (int i = l == 0 ? HdPayloadEn720.PatchSpeed : HdPayloadFr720.PatchSpeed; i < at.Length; i++) r.Add(g.Get(at[i], nw[i].Length));
            foreach (byte[] b in StripsAre(g, 1 - l)) r.Add(b);
            foreach (byte[] b in WalksAre(g, 1 - l)) r.Add(b);
            r.Add(g.Get(LowScreen.Hook[l], 11)); r.Add(g.Get(LowScreen.From, (int)(LowScreen.To - LowScreen.From)));
            return r.ToArray();
        }

        [Test] static void Patch_Low_WrittenAtTheMenu()
        {
            for (int l = 0; l < 2; l++)
                PatchLow(l, delegate { }, delegate(FakeGame g)
                {
                    HasNot(PatchSaid(TryLow), "unavailable", "said"); Eq(1, lowState, "in place"); Ok(lowHills, "far hills"); Eq(1, stripsState, "strips"); Eq(1, walksState, "walks"); No(swSaid, "the groups come next");
                    byte[][] w = WalksAre(g, 1 - l); for (int i = 0; i < 4; i++) EqBytes(Hex(WalksFast.New[1 - l][i]), w[i], "walks " + i);
                    Eq(l == 0, HdPayload.English, "language"); Eq(0, hdState, "no HD");
                    EqBytes(Hex(LowScreen.HookNew[l]), g.Get(LowScreen.Hook[l], 11), "hook"); Eq(LowScreen.Page, g.GetUInt(HdPayload.XCode), "room for the rebuilt routines");
                    for (int i = 0; i < LowScreen.At[l].Length; i++) Ok(PatchIs(g, LowScreen.At[l][i], LowScreen.New[l][i]), "piece " + i);
                    uint[] at = l == 0 ? HdPayloadEn720.PatchAt : HdPayloadFr720.PatchAt; byte[][] nw = l == 0 ? HdPayloadEn720.PatchNew : HdPayloadFr720.PatchNew;
                    for (int i = l == 0 ? HdPayloadEn720.PatchSpeed : HdPayloadFr720.PatchSpeed; i < at.Length; i++) EqBytes(nw[i], g.Get(at[i], nw[i].Length), "hills and sprites, patch " + i);
                    byte[] h = g.Get(LowScreen.Hook[l], 5); Eq(LowScreen.At[l][0], unchecked(LowScreen.Hook[l] + 5 + (uint)BitConverter.ToInt32(h, 1)), "the hook calls the first piece");
                });
        }

        // TN+ closed and opened again, a mission ran: found in place, not a byte written
        [Test] static void Patch_Low_FoundAgain()
        {
            for (int l = 0; l < 2; l++)
                PatchLow(l, delegate { }, delegate(FakeGame g)
                {
                    PatchSaid(TryLow); g.PutUInt(l == 0 ? HdPayloadEn.PoolMax : HdPayloadFr.PoolMax, 0x2000);
                    byte[][] was = LowNow(g, l); lowState = 0; lowHills = false; stripsState = walksState = 0;
                    HasNot(PatchSaid(TryLow), "unavailable", "said"); Eq(1, lowState, "in place"); Ok(lowHills, "far hills"); Eq(0, stripsState + walksState, "not looked at again");
                    byte[][] now = LowNow(g, l); for (int i = 0; i < was.Length; i++) EqBytes(was[i], now[i], "place " + i);
                });
        }

        // anything unexpected: said, and not one byte written
        [Test] static void Patch_Low_RefusedNothingWritten()
        {
            string[] want = { "a mission already ran", "memory area is not free", "unexpected game code", "", "", "" };
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < want.Length; k++)
                    PatchLow(l, delegate(FakeGame g)
                    {
                        if (k == 0) g.PutUInt(l == 0 ? HdPayloadEn.PoolMax : HdPayloadFr.PoolMax, 0x2000);
                        if (k == 1) g.Mem[LowScreen.To - 1] = 1;
                        if (k == 2) g.Mem[LowScreen.Hook[l] + 10] ^= 1;
                        if (k == 3) OptSpeedFix = false;
                        if (k == 4) OptHD = true;
                        if (k == 5) g.PutUInt(l == 0 ? HdPayloadEn.PoolVar : HdPayloadFr.PoolVar, 0x480000);       // a demo, or an exe that was not prepared
                    }, delegate(FakeGame g)
                    {
                        byte[][] was = LowNow(g, l); string said = PatchSaid(TryLow);
                        Eq(k == 5 ? 0 : -1, lowState, "case " + k); if (want[k] != "") Has(said, want[k], "said"); else HasNot(said, "Speed", "nothing said");
                        byte[][] now = LowNow(g, l); for (int i = 0; i < was.Length; i++) EqBytes(was[i], now[i], "case " + k + ", place " + i);
                    });
        }

        // far hills that are not the ones we know: the game's stay, the rest goes on
        [Test] static void Patch_Low_WithoutTheHills()
        {
            for (int l = 0; l < 2; l++)
                PatchLow(l, delegate(FakeGame g) { g.Mem[(l == 0 ? HdPayloadEn720.PatchAt : HdPayloadFr720.PatchAt)[(l == 0 ? HdPayloadEn720.PatchSpeed : HdPayloadFr720.PatchSpeed) + 1] + 9] ^= 1; }, delegate(FakeGame g)
                {
                    byte[][] was = LowNow(g, l); string said = PatchSaid(TryLow); byte[][] now = LowNow(g, l);
                    Eq(1, lowState, "in place"); No(lowHills, "far hills"); Has(said, "Far hills and sprites speed fix unavailable", "said"); Eq(1, stripsState, "strips"); Eq(1, walksState, "walks");
                    int n = l == 0 ? HdPayloadEn720.PatchAt.Length - HdPayloadEn720.PatchSpeed : HdPayloadFr720.PatchAt.Length - HdPayloadFr720.PatchSpeed;
                    for (int i = 0; i < n; i++) EqBytes(was[i], now[i], "hills and sprites " + i);
                });
        }

        // the groups: handed over one by one in the list the hook copies
        [Test] static void Patch_Low_GroupsCopiedByTheGame()
        {
            for (int l = 0; l < 2; l++)
                PatchLow(l, delegate(FakeGame g)
                {
                    for (int k = SpeedWide.Names.Length - 1; k >= 0; k--)      // (the last one first: one group starts from what another has written)
                        for (int r = SpeedWide.Names[k] == "sprites" ? 2 : 0; r < SpeedWide.At[l][k].Length; r++)      // (its loops: laid by TryLow)
                            {
                                byte[] o = Hex(SpeedWide.Old[l][k][r]), m = Hex(SpeedWide.Mask[l][k][r]);
                                for (int i = 0; i < o.Length; i++) if ((m[i] & 1) != 0) g.Mem[SpeedWide.At[l][k][r] + (uint)i] = o[i];
                            }
                }, delegate(FakeGame g)
                {
                    PatchSaid(TryLow); Eq(1, lowState, "in place"); Ok(lowHills, "far hills");
                    string said = ""; int copied = 0;
                    for (int turn = 0; turn < 40 && !swSaid; turn++)
                    {
                        said += PatchSaid(delegate { TrySpeedWide(turn); });
                        uint q = g.GetUInt(LowScreen.GpList);
                        if (q == 0) continue;
                        Eq(LowScreen.List, q, "the list's place"); copied++;
                        for (uint a; (a = g.GetUInt(q)) != 0; ) { int n = g.GetInt(q + 4); g.Put(a, g.Get(q + 8, n)); q += 8 + (uint)n; Ok(q < LowScreen.List + 0x800, "inside its room"); }
                        g.PutUInt(LowScreen.GpList, 0);
                    }
                    int all = SpeedWide.Names.Length;
                    Has(said, "Speed fixes ON (" + all + " of " + all + ")", "said"); Eq(all, copied, "one list a group");
                });
        }

        // the display changed while the game stands at its menu, TN+ closed and opened again: neither of the two goes over the other
        [Test] static void Patch_Low_HdAskedInAGameStartedWithout()
        {
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game"); HdPayload.Use(false, false); PatchHdGame(g);
                g.Put(LowScreen.Hook[1], LowScreen.HookNew[1]);
                for (int i = 0; i < LowScreen.At[1].Length; i++) g.Put(LowScreen.At[1][i], LowScreen.New[1][i]);
                byte[] was = g.Get(LowScreen.From, (int)(LowScreen.To - LowScreen.From)); string said = "";
                for (int i = 0; i < 20; i++) said += PatchSaid(TryHdInject);
                Eq(-1, hdState, "HD"); Has(said, "started without it: restart the game", "said");
                EqBytes(was, g.Get(LowScreen.From, was.Length), "its memory"); Ok(PatchIs(g, LowScreen.Hook[1], LowScreen.HookNew[1]), "its hook");
            }
        }
        [Test] static void Patch_Low_NothingInAGameInHd()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < 3; k++)                 // 640x400, 848x480, 1280x720
                    PatchLow(l, delegate(FakeGame g)
                    {
                        HdPayload.Use(l == 0, k > 0, k == 2);
                        for (int i = 0; i < HdPayload.PatchAt.Length; i++) g.Put(HdPayload.PatchAt[i], HdPayload.PatchNew[i]);
                        g.Put(HdPayload.Data, HdPayload.DataInit); g.Put(HdPayload.Code, HdPayload.CodeBytes);
                        HdPayload.Use(false, false);
                    }, delegate(FakeGame g)
                    {
                        byte[][] was = LowNow(g, l); string said = PatchSaid(TryLow); Eq(-1, lowState, "mode " + k); Has(said, "unexpected game code", "said");
                        byte[][] now = LowNow(g, l); for (int i = 0; i < was.Length; i++) EqBytes(was[i], now[i], "mode " + k + ", place " + i);
                        PatchSaid(delegate { TrySpeedWide(1); TryAffineFix(); }); now = LowNow(g, l); for (int i = 0; i < was.Length; i++) EqBytes(was[i], now[i], "mode " + k + " later, place " + i);
                    });
        }

        // without the HD nothing waits for TryLow: what the others may have written before it is not in what it checks
        [Test] static void Patch_Low_ChecksNothingTheOthersWrite()
        {
            for (int l = 0; l < 2; l++)
            {
                bool en = l == 0; int f = en ? 1 : 0;       // (their tables: French first)
                var seen = new List<uint[]> { new[] { LowScreen.Hook[l], LowScreen.Hook[l] + 11 } };
                for (int i = 0; i < StripsFast.SeenSize.Length; i++) seen.Add(new[] { StripsFast.SeenAt[f][i], StripsFast.SeenAt[f][i] + (uint)StripsFast.SeenSize[i] });
                for (int i = 0; i < WalksFast.SeenSize.Length; i++) seen.Add(new[] { WalksFast.SeenAt[f][i], WalksFast.SeenAt[f][i] + (uint)WalksFast.SeenSize[i] });
                for (int i = 0; i < GroundFast.WalkCut.Length; i++) seen.Add(new[] { WalksPiece(f, i), WalksPiece(f, i) + (uint)WalksPieceSize(i) });
                HdPayload.Use(en, true, true);
                for (int i = HdPayload.PatchSpeed; i < HdPayload.PatchAt.Length; i++) seen.Add(new[] { HdPayload.PatchAt[i], HdPayload.PatchAt[i] + (uint)HdPayload.PatchNew[i].Length });
                var other = new List<uint[]> { new[] { FOV_HOOK[f], 7u }, new[] { WIDE_HOOK_B[f], 5u }, new[] { WIDE_HOOK_C[f], 5u }, new[] { WEDGE_HOOK[f], 5u }, new[] { HITFIX_AT[f], 13u }, new[] { UIFIX_AT[f], (uint)UIFIX_NEW.Length } };
                foreach (string[] h in EDGE_HOOKS[f]) other.Add(new[] { Convert.ToUInt32(h[0], 16), (uint)h[1].Length / 2 });
                foreach (CodePatch p in OBJ_PATCHES) other.Add(new[] { en ? p.En : p.Fr, (uint)p.Old.Length / 2 });
                foreach (uint a in SMOOTH_AT[f]) other.Add(new[] { a, 4u });
                for (int i = 0; i < FillerFix.At[l].Length; i++) other.Add(new[] { FillerFix.At[l][i], (uint)FillerFix.New[l][i].Length / 2 });
                for (int i = 0; i < PropsFix.At[l].Length; i++) other.Add(new[] { PropsFix.At[l][i], (uint)PropsFix.New[l][i].Length / 2 });
                for (int i = 0; i < ColumnFix.At[l].Length; i++) other.Add(new[] { ColumnFix.At[l][i], (uint)ColumnFix.New[l][i].Length / 2 });
                foreach (uint[] o in other) foreach (uint[] s in seen) Ok(o[0] + o[1] <= s[0] || o[0] >= s[1], DataKit.LANG[f] + ": 0x" + o[0].ToString("X") + " is in what TryLow checks at 0x" + s[0].ToString("X"));
            }
        }

        // its places: inside what it has checked free, apart from each other, and the affine and column routines fit in theirs
        [Test] static void Patch_Low_RoomsApart()
        {
            for (int l = 0; l < 2; l++)
            {
                var a = new List<uint[]> { new[] { LowScreen.List, LowScreen.List + 0x800 }, new[] { LowScreen.GpList, LowScreen.GpList + 4 }, new[] { IrFix.XCode, IrFix.XCode + 4 },
                    new[] { LowScreen.Affine, LowScreen.Affine + (uint)AffineFix.Size[l] }, new[] { LowScreen.Page, LowScreen.Page + (uint)IrFix.Size[l] }, new[] { LowScreen.Page + (uint)ViewFix.XOff, LowScreen.Page + (uint)(ViewFix.XOff + ViewFix.Size[1 - l]) } };
                for (int i = 0; i < LowScreen.At[l].Length; i++) a.Add(new[] { LowScreen.At[l][i], LowScreen.At[l][i] + (uint)LowScreen.New[l][i].Length / 2 });
                for (int i = 0; i < a.Count; i++)
                {
                    Ok(a[i][0] >= LowScreen.From && a[i][1] <= LowScreen.To, "room " + i + " inside");
                    for (int k = 0; k < i; k++) Ok(a[i][1] <= a[k][0] || a[k][1] <= a[i][0], "rooms " + i + " and " + k);
                }
                foreach (DataKit.Area m in DataKit.FreeMap(1 - l)) if (m.Feature != "HD") Ok(m.B <= LowScreen.From || m.A >= LowScreen.To, m + " is not in it");
            }
        }

        // ================================================================ the frame counter without the HD (TNPlusCounter.cs, TryCounter)
        // a made-up game with what TryCounter looks at: the two calls, and a room of made-up bytes whose SHA-256 is taken for the game's
        static void PatchCounter(int l, Action<FakeGame> before, Action<FakeGame> after)
        {
            string sum = CounterLow.RoomSum[l];
            try
            {
                using (FakeGame g = new FakeGame())
                {
                    int n = CounterLow.New[l][0].Length / 2; byte[] room = new byte[n]; for (int i = 0; i < n; i++) room[i] = (byte)(1 + (i * 37 + l) % 200);
                    CounterLow.RoomSum[l] = Sha256(room); g.Put(CounterLow.At[l][0], room);
                    g.Put(CounterLow.At[l][1], CounterLow.Old[0]); g.Put(CounterLow.At[l][2], CounterLow.Old[1]); g.PutUInt(l == 0 ? HdPayloadEn.PoolVar : HdPayloadFr.PoolVar, 0x480000);      // (an exe that was not prepared)
                    OptHD = false; OptSpeedFix = false; OptFpsCounter = true; hdState = 0; counterState = 0; counterTries = 0; counterLang = 1 - l; fpsT = -1;
                    before(g); after(g);
                }
            }
            finally { CounterLow.RoomSum[l] = sum; }
        }
        static byte[] CounterNow(FakeGame g, int l)
        {
            var r = new List<byte>(); for (int i = 0; i < 3; i++) r.AddRange(g.Get(CounterLow.At[l][i], CounterLow.New[l][i].Length / 2)); return r.ToArray();
        }

        [Test] static void Patch_Counter_WrittenAtTheMenu()
        {
            for (int l = 0; l < 2; l++)
                PatchCounter(l, delegate { }, delegate(FakeGame g)
                {
                    Eq("", PatchSaid(TryCounter), "nothing to say"); Eq(1, counterState, "in place"); Eq(l, counterLang, "language");
                    for (int i = 0; i < 3; i++) Ok(PatchIs(g, CounterLow.At[l][i], CounterLow.New[l][i]), "piece " + i);
                    for (int i = 1; i < 3; i++)
                    {   // the two calls go inside the routine, past its variables and digits
                        uint to = unchecked(CounterLow.At[l][i] + 5 + (uint)g.GetInt(CounterLow.At[l][i] + 1));
                        Eq((byte)0xE8, g.Mem[CounterLow.At[l][i]], "a call"); Ok(to > CounterLow.At[l][0] + CounterLow.Vars && to < CounterLow.At[l][0] + CounterLow.New[l][0].Length / 2, "into it");
                    }
                    Eq(0, g.GetInt(CounterLow.At[l][0]), "no number yet");
                    // TN+ closed and opened again, a mission ran: found, not a byte of code written, the old number taken off
                    g.PutUInt(l == 0 ? HdPayloadEn.PoolMax : HdPayloadFr.PoolMax, 0x2000); g.PutInt(CounterLow.At[l][0], 0x4D01003C); g.PutInt(CounterLow.At[l][0] + 4, 1234); g.PutInt(CounterLow.At[l][0] + 8, 0x4D01003C);
                    byte[] was = CounterNow(g, l); for (int i = 0; i < 4; i++) was[i] = 0;
                    counterState = 0; counterLang = 1 - l; Eq("", PatchSaid(TryCounter), "nothing to say"); Eq(1, counterState, "found"); Eq(l, counterLang, "language"); EqBytes(was, CounterNow(g, l), "as it was");
                });
        }

        // anything unexpected: not one byte written, and the game keeps its own code
        [Test] static void Patch_Counter_RefusedNothingWritten()
        {
            for (int l = 0; l < 2; l++)
                for (int k = 0; k < 8; k++)
                    PatchCounter(l, delegate(FakeGame g)
                    {
                        if (k == 0 || k == 1) g.PutUInt(l == 0 ? HdPayloadEn.PoolMax : HdPayloadFr.PoolMax, 0x2000);
                        if (k == 1) OptFpsCounter = false;
                        if (k == 2) g.Mem[CounterLow.At[l][0] + (uint)CounterLow.New[l][0].Length / 2 - 1] ^= 1;
                        if (k == 3) g.Mem[CounterLow.At[l][1] + 7] ^= 1;
                        if (k == 4) g.Mem[CounterLow.At[l][2]] ^= 1;
                        if (k == 5) OptHD = true;                                                                   // the HD's own is on its way
                        if (k == 6) g.PutUInt(l == 0 ? HdPayloadEn.PoolVar : HdPayloadFr.PoolVar, 0);               // the game is still starting
                        if (k == 7) { g.Put(CounterLow.At[l][1], CounterLow.New[l][1]); g.Put(CounterLow.At[l][2], CounterLow.New[l][2]); }     // calls to a routine that is not ours
                    }, delegate(FakeGame g)
                    {
                        byte[] was = CounterNow(g, l); string said = PatchSaid(TryCounter); int[] want = { -1, -1, 0, 0, 0, 0, 0, -1 };
                        Eq(want[k], counterState, "case " + k); Eq(k == 0 ? "a mission already ran" : "", k == 0 && said.Contains("a mission already ran") ? "a mission already ran" : said, "case " + k + ", said");
                        for (int i = 0; i < 20; i++) said += PatchSaid(TryCounter);
                        Eq(k == 5 || k == 6 ? 0 : -1, counterState, "case " + k + ": looked at for 10 s, then left alone"); EqBytes(was, CounterNow(g, l), "case " + k);
                        FpsCounter(1); FpsCounter(2); EqBytes(was, CounterNow(g, l), "case " + k + ", the counter");
                    });
        }

        // the HD could not go in: the game shows its 320x400, with this counter; the HD asked in a game started without it is told so
        [Test] static void Patch_Counter_AndTheHd()
        {
            for (int l = 0; l < 2; l++) PatchCounter(l, delegate { OptHD = true; hdState = -1; }, delegate(FakeGame g) { PatchSaid(TryCounter); Eq(1, counterState, "in place"); });
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game"); HdPayload.Use(false, false); PatchHdGame(g);
                for (int i = 0; i < 3; i++) g.Put(CounterLow.At[1][i], CounterLow.New[1][i]);
                byte[] was = CounterNow(g, 1); string said = ""; for (int i = 0; i < 20; i++) said += PatchSaid(TryHdInject);
                Eq(-1, hdState, "HD"); Has(said, "started without it: restart the game", "said");
                EqBytes(was, CounterNow(g, 1), "its code");
            }
        }

        // its room and its two calls: nothing TN+ writes or checks anywhere else, with or without the HD, lies in them. (The HD hooks the
        // same copy to the screen: never both, TryCounter waits for the HD)
        [Test] static void Patch_Counter_NothingElseIsThere()
        {
            for (int l = 0; l < 2; l++)
            {
                int f = 1 - l; bool en = l == 0; var o = new List<uint[]>();
                Action<uint, int> add = delegate(uint a, int n) { o.Add(new[] { a, a + (uint)n }); };
                for (int mode = 0; mode < 3; mode++) { HdPayload.Use(en, mode > 0, mode == 2); for (int i = HdPayload.PatchSpeed; i < HdPayload.PatchAt.Length; i++) if (HdPayload.PatchSpeed > 0) add(HdPayload.PatchAt[i], HdPayload.PatchNew[i].Length); }
                add(LowScreen.Hook[l], 11); for (int i = 0; i < LowScreen.At[l].Length; i++) add(LowScreen.At[l][i], LowScreen.New[l][i].Length / 2);
                for (int i = 0; i < StripsFast.SeenSize.Length; i++) add(StripsFast.SeenAt[f][i], StripsFast.SeenSize[i]);
                for (int i = 0; i < WalksFast.SeenSize.Length; i++) add(WalksFast.SeenAt[f][i], WalksFast.SeenSize[i]);
                for (int i = 0; i < SmokeCloud.At[l].Length; i++) add(SmokeCloud.At[l][i], SmokeCloud.New[l][i].Length / 2);
                for (int i = 0; i < FillerFix.At[l].Length; i++) add(FillerFix.At[l][i], FillerFix.New[l][i].Length / 2);
                for (int i = 0; i < PropsFix.At[l].Length; i++) add(PropsFix.At[l][i], PropsFix.New[l][i].Length / 2);
                for (int i = 0; i < ColumnFix.At[l].Length; i++) add(ColumnFix.At[l][i], ColumnFix.New[l][i].Length / 2);
                for (int i = 0; i < NoDraw.Call[l].Length; i++) add(NoDraw.Call[l][i], 5);
                foreach (uint[] group in SpeedWide.At[l]) foreach (uint a in group) add(a, 1);
                foreach (CodePatch p in OBJ_PATCHES) add(en ? p.En : p.Fr, p.Old.Length / 2);
                foreach (string[] h in EDGE_HOOKS[f]) add(Convert.ToUInt32(h[0], 16), h[1].Length / 2);
                foreach (uint a in new[] { FOV_HOOK[f], WIDE_HOOK_B[f], WIDE_HOOK_C[f], WEDGE_HOOK[f], UIFIX_AT[f] }) add(a, 7); add(HITFIX_AT[f], 13); add(SkyPictures.SeenAt[l], SkyPictures.SeenSize);
                Ok(o.Count > 100, "the list is there");
                for (int i = 0; i < 3; i++) foreach (uint[] a in o)
                    Ok(a[1] <= CounterLow.At[l][i] || a[0] >= CounterLow.At[l][i] + (uint)CounterLow.New[l][i].Length / 2, "0x" + a[0].ToString("X") + " in piece " + i);
            }
        }

        [Test] static void Patch_Hd_UnknownCodeAfter20Looks()
        {
            using (FakeGame g = new FakeGame())
            {
                GameDir = TestDir("game");              // no game bytes at the patches (DOS/4GW still relocating, or another exe)
                for (int i = 1; i < 20; i++) TryHdInject();
                Eq(0, hdState, "19 looks: still waiting");
                Eq(19, hdEarly, "looks counted");
                string said = PatchSaid(TryHdInject);
                Eq(-1, hdState, "20th look: unavailable");
                Has(said, "HD 640x400 unavailable: unsupported game version", "said");
            }
        }

        // ================================================================ span fix state machine (TNPlusSpanFix.cs)
        // HD on and injected, French pool there, this DOSBox watched from its start (OptInPlaceAttach: as the tests do)
        static void PatchSpanReady(FakeGame g)
        {
            HdPayload.Use(false, false);
            OptHD = true; hdState = 1; OptInPlaceAttach = true;
            PatchPool(g, false);
            spanKey = gamePid;
        }

        [Test] static void Patch_Span_OffWithoutTheHdCode()
        {
            OptHD = false; hdState = 1;
            TrySpanFix();
            Eq(-1, spanState, "HD off");
            spanState = 0; OptHD = true; hdState = -1;
            TrySpanFix();
            Eq(-1, spanState, "HD unavailable");
        }

        [Test] static void Patch_Span_WaitsForHdAndTheFreeArea()
        {
            using (FakeGame g = new FakeGame())
            {
                OptHD = true; OptInPlaceAttach = true; spanKey = gamePid;
                TrySpanFix();
                Eq(0, spanState, "HD not injected yet");
                hdState = 1;
                TrySpanFix();
                Eq(0, spanState, "game code not relocated yet (no pool)");
            }
        }

        [Test] static void Patch_Span_OnlyInTheDosboxItWatches()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchSpanReady(g);
                OptInPlaceAttach = false;               // a DOSBox found running (attach mode)
                TrySpanFix();
                Eq(-1, spanState, "attached: left as it is");
                No(spanTainted, "not tainted for that");
                spanState = 0; OptInPlaceAttach = true; spanKey = null;   // not the DOSBox the counts are about
                TrySpanFix();
                Eq(-1, spanState, "other DOSBox key");
                spanState = 0; spanKey = gamePid;
                TrySpanFix();
                Eq(0, spanState, "its own DOSBox: module not pristine here, looked at again");
                No(spanTainted, "not tainted");
            }
        }

        [Test] static void Patch_Span_TaintedOrThreeInstalls()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchSpanReady(g);
                spanTainted = true;
                TrySpanFix();
                Eq(-1, spanState, "the game's own module ran in this DOSBox");
                spanState = 0; spanTainted = false; spanInstalls = 2;
                TrySpanFix();
                Eq(0, spanState, "2 installs: may install again");
                spanInstalls = 3;
                TrySpanFix();
                Eq(-1, spanState, "3 installs: never again in this DOSBox");
            }
        }

        [Test] static void Patch_Span_MissionRanFirst()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchSpanReady(g);
                g.PutUInt(HdPayloadFr.PoolMax, 0x1000);
                TrySpanFix();
                Eq(-1, spanState, "state");
                Ok(spanTainted, "the original module may have run: tainted");
            }
        }

        [Test] static void Patch_Span_KeyIsTheProcessItStarted()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchSpanReady(g);
                OptInPlaceAttach = false;
                launched = Process.GetCurrentProcess(); // stands for the DOSBox this TN+ started (no process started)
                Eq(launched.Id, gamePid, "the game runs in it");
                Ok(SpanOwn(), "its own DOSBox");
                Ok(ReferenceEquals(launched, SpanKey()), "its key is the Process object");
                spanKey = Process.GetCurrentProcess();  // another Process object, same pid: another DOSBox start
                TrySpanFix();
                Eq(-1, spanState, "a reused pid is not the same DOSBox");
                spanState = 0; spanKey = launched;
                TrySpanFix();
                Eq(0, spanState, "same DOSBox: looked at");
                launchedDemo = true;
                No(SpanOwn(), "a demo: never");
                launchedDemo = false; gamePid = launched.Id + 1;
                No(SpanOwn(), "a game in another DOSBox: never");
                Eq((object)gamePid, SpanKey(), "its key is then the pid");
            }
        }

        [Test] static void Patch_Span_TickTakesItsDosbox()
        {
            using (FakeGame g = new FakeGame())
            {
                OptInPlaceAttach = true; OptHD = true;  // hdState 0: TrySpanFix waits
                spanKey = "another DOSBox"; spanInstalls = 3; spanTainted = true;
                SpanTick(1.0);
                Eq((object)gamePid, spanKey, "key: this DOSBox");
                Eq(0, spanInstalls, "a new DOSBox: no install yet");
                No(spanTainted, "a new DOSBox: not tainted");
                Ok(spanSeen, "its game start seen");
                Eq(1.0, spanLast, "TrySpanFix ran");
                spanInstalls = 2; spanTainted = true;
                SpanTick(2.0);
                Eq(2, spanInstalls, "same DOSBox: installs kept");
                Ok(spanTainted, "same DOSBox: taint kept");
            }
        }

        [Test] static void Patch_Span_TickNotItsDosbox()
        {
            using (FakeGame g = new FakeGame())
            {
                spanKey = 12345; spanInstalls = 1;      // OptInPlaceAttach off, launched null: not ours
                SpanTick(1.0);
                Eq((object)12345, spanKey, "key kept");
                Eq(1, spanInstalls, "installs kept");
                No(spanSeen, "not seen");
                Eq(-1, spanState, "OptHD off: left as it is");
            }
        }

        [Test] static void Patch_Span_TickEveryHalfSecond()
        {
            spanLast = 5.0;                             // OptHD off: TrySpanFix gives -1 whenever it runs
            SpanTick(5.4);
            Eq(0, spanState, "0.4 s after the last try: not tried");
            SpanTick(5.6);
            Eq(-1, spanState, "0.6 s after: tried");
            spanState = 0; spanLast = 5.6;
            SpanTick(1.0);
            Eq(-1, spanState, "clock earlier than the last try: tried");
            spanState = 0; spanLast = -10; OptSpeedFix = false;
            SpanTick(20.0);
            Eq(0, spanState, "speed_fixes off: never tried");
        }

        [Test] static void Patch_Span_TickChecksOursStaysInPlace()
        {
            using (FakeGame g = new FakeGame())
            {
                OptInPlaceAttach = true; spanKey = gamePid;
                spanState = 1; spanCheck = 2.6;
                SpanTick(3.0);
                Eq(1, spanState, "checked at most once a second");
                SpanTick(3.7);                          // the module is not ours (zeros): the game's code may run
                Eq(-1, spanState, "not in place any more");
                Ok(spanTainted, "tainted");
                Eq(3.7, spanCheck, "checked now");
            }
        }

        [Test] static void Patch_Span_GameLeft()
        {
            spanSeen = true; spanState = 1;
            SpanGameLeft();
            No(spanTainted, "it ran with our module: not tainted");
            No(spanSeen, "seen reset");
            Eq(0, spanState, "state reset");
            spanSeen = true; spanState = 0;
            SpanGameLeft();
            Ok(spanTainted, "it ran without our module: tainted");
            spanTainted = false; spanSeen = true; spanState = -1;
            SpanGameLeft();
            Ok(spanTainted, "left as the game had it: tainted");
            spanTainted = false; spanSeen = false; spanState = -1;
            SpanGameLeft();
            No(spanTainted, "a start TN+ did not see: not counted");
            Eq(0, spanState, "state reset");
        }

        // ================================================================ InPlaceSafe, KeysFollowMission
        [Test] static void Patch_InPlaceSafe_FirstGameStartOnly()
        {
            gamePid = 4242; OptInPlaceAttach = true;
            No(InPlaceSafe(), "no game start counted");
            pidGames[4242] = 1;
            Ok(InPlaceSafe(), "first game start (attach option)");
            pidGames[4242] = 2;
            No(InPlaceSafe(), "second game start in that DOSBox");
            pidGames[4242] = 1; gamePid = 4243;
            No(InPlaceSafe(), "another DOSBox");
        }

        [Test] static void Patch_InPlaceSafe_LaunchedOrAttachOption()
        {
            launched = Process.GetCurrentProcess();     // stands for the DOSBox this TN+ started (no process started)
            gamePid = launched.Id; pidGames[gamePid] = 1;
            Ok(InPlaceSafe(), "the DOSBox it started");
            launchedDemo = true;
            No(InPlaceSafe(), "a demo it started");
            OptInPlaceAttach = true;
            Ok(InPlaceSafe(), "the attach option overrides (tests only)");
            OptInPlaceAttach = false; launchedDemo = false;
            gamePid = launched.Id + 1; pidGames[gamePid] = 1;
            No(InPlaceSafe(), "a game in another DOSBox");
        }

        [Test] static void Patch_KeysFollowMission()
        {
            using (FakeGame g = new FakeGame())
            {
                g.PutInt(KB_ACTIVE, 7);
                KeysFollowMission(true);
                Eq(7, g.GetInt(KB_ACTIVE), "keys not in place: nothing written");
                keysState = 1;
                KeysFollowMission(true);
                Eq(1, g.GetInt(KB_ACTIVE), "mission: our key map on");
                Ok(keysActive, "active");
                g.PutInt(KB_ACTIVE, 7);
                KeysFollowMission(true);
                Eq(7, g.GetInt(KB_ACTIVE), "no change: not written again");
                KeysFollowMission(false);
                Eq(0, g.GetInt(KB_ACTIVE), "menus: the game's keys");
                No(keysActive, "not active");
            }
        }

        // ================================================================ infrared / normal view / affine entries
        [Test] static void Patch_Ir_EntriesSentToStubs()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                g.Put(IrFix.SiteSpan[0], IrFix.OldSpan[0]); g.Put(IrFix.SiteAffine[0], IrFix.OldAffine[0]);
                string said = PatchSaid(TryIrFix);
                Eq(1, irFixState, "entries in place, waiting for the buffer");
                Eq(0, irLang, "French");
                Ok(PatchIs(g, IrFix.StubSpan, IrFix.CodeStubSpan[0]), "span stub");
                Ok(PatchIs(g, IrFix.StubAffine, IrFix.CodeStubAffine[0]), "affine stub");
                Eq(IrFix.StubSpan, g.GetUInt(IrFix.PtrSpan), "span pointer to its stub");
                Eq(IrFix.StubAffine, g.GetUInt(IrFix.PtrAffine), "affine pointer to its stub");
                Ok(PatchIs(g, IrFix.SiteSpan[0], "FF25A8934600"), "span entry: jmp [0x4693A8]");
                Ok(PatchIs(g, IrFix.SiteAffine[0], "FF25AC934600"), "affine entry: jmp [0x4693AC]");
                Eq("", said, "nothing said yet");
            }
        }

        [Test] static void Patch_Ir_InPlaceNotPossibleFallsBackKeepingPointers()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, true);
                OptInPlaceAttach = true; pidGames[gamePid] = 1;   // in place tried first: not pristine (made up)
                g.Put(IrFix.SiteSpan[1], IrFix.OldSpan[1]); g.Put(IrFix.SiteAffine[1], IrFix.OldAffine[1]);
                g.PutUInt(IrFix.PtrSpan, 0x401000);     // already set (the rebuilt routine): kept
                TryIrFix();
                Eq(1, irFixState, "entries");
                Eq(1, irLang, "English");
                Eq(0x401000u, g.GetUInt(IrFix.PtrSpan), "span pointer kept");
                Eq(IrFix.StubAffine, g.GetUInt(IrFix.PtrAffine), "affine pointer set");
            }
        }

        [Test] static void Patch_Ir_UnknownCodeOrTakenStubArea()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                string said = PatchSaid(TryIrFix);
                Eq(-1, irFixState, "unknown entries");
                Has(said, "Infrared speed fix unavailable: unexpected game code", "said");
                irFixState = 0;
                g.Put(IrFix.SiteSpan[0], IrFix.OldSpan[0]); g.Put(IrFix.SiteAffine[0], IrFix.OldAffine[0]);
                g.Mem[IrFix.StubAffine + 3] = 0xCC;
                said = PatchSaid(TryIrFix);
                Eq(-1, irFixState, "stub area taken");
                Has(said, "Infrared speed fix unavailable: its memory area is not free", "said");
                Ok(PatchIs(g, IrFix.SiteSpan[0], IrFix.OldSpan[0]), "span entry left as the game has it");
                Ok(g.AllZero(IrFix.StubSpan, 13), "span stub not written");
            }
        }

        [Test] static void Patch_Ir_RebuildWaitsThenChecksTheGameCode()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, false);
                HdPayload.Use(false, false);
                irFixState = 1; irLang = 0;
                g.PutUInt(IrFix.PtrSpan, IrFix.StubSpan);
                TryIrFix();
                Eq(1, irFixState, "no 12 KB buffer yet");
                g.PutUInt(HdPayload.XCode, 0x400000);
                g.PutUInt(IrFix.PtrSpan, 0x400000 + (uint)IrFix.EntrySpan[0]);
                TryIrFix();
                Eq(2, irFixState, "the rebuilt routine is already the target: on");
                irFixState = 1;
                g.PutUInt(IrFix.PtrSpan, IrFix.StubSpan);
                string said = PatchSaid(TryIrFix);      // the game's routines are made up (zeros): SHA-256 mismatch
                Eq(-1, irFixState, "unexpected game code");
                Has(said, "Infrared speed fix unavailable: unexpected game code", "said");
                Ok(g.AllZero(0x400000, IrFix.Size[0]), "nothing copied into the buffer");
                Eq(IrFix.StubSpan, g.GetUInt(IrFix.PtrSpan), "pointer still to the stub");
            }
        }

        [Test] static void Patch_View_EntriesSentToStubs()
        {
            using (FakeGame g = new FakeGame())
            {
                PatchPool(g, true);
                for (int r = 0; r < 3; r++) g.Put(ViewFix.Site[1][r], ViewFix.Old[1][r]);
                TryViewFix();
                Eq(1, viewFixState, "entries in place");
                Eq(1, viewLang, "English");
                for (int r = 0; r < 3; r++)
                {
                    Ok(PatchIs(g, ViewFix.Stub[r], ViewFix.CodeStub[1][r]), "stub " + r);
                    Eq(ViewFix.Stub[r], g.GetUInt(ViewFix.Ptr[r]), "pointer " + r);
                    Ok(PatchIs(g, ViewFix.Site[1][r], ViewFix.New[r]), "entry " + r);
                }
                viewFixState = 1;
                HdPayload.Use(true, false);
                g.PutUInt(HdPayload.XCode, 0x400000);
                g.PutUInt(ViewFix.Ptr[0], 0x400000 + (uint)ViewFix.XOff + (uint)ViewFix.Entry[1][0]);
                TryViewFix();
                Eq(2, viewFixState, "rebuilt routines already the target: on");
            }
        }

        [Test] static void Patch_Affine_NeedsHdThenChecksTheTable()
        {
            using (FakeGame g = new FakeGame())
            {
                HdPayload.Use(false, false);
                TryAffineFix();
                Eq(0, affineState, "HD not injected");
                hdState = 1;
                TryAffineFix();
                Eq(0, affineState, "no buffer yet");
                g.PutUInt(HdPayload.XCode, 0x400000);
                string said = PatchSaid(TryAffineFix);
                Eq(-1, affineState, "renderer table not the game's");
                Has(said, "Polygon speed fix (affine) unavailable: unexpected game code", "said");
                affineState = 0;
                g.PutUInt(AffineFix.Table[1], 0x400000 + (uint)AffineFix.Off + (uint)AffineFix.Entry[1]);
                TryAffineFix();
                Eq(1, affineState, "already ours: on");
                affineState = 0;
                g.PutUInt(AffineFix.Table[1], 0); g.PutUInt(AffineFix.Table[0], AffineFix.Old[0]);
                said = PatchSaid(TryAffineFix);         // the game's module is made up (zeros): SHA-256 mismatch
                Eq(-1, affineState, "unexpected game code");
                Eq(AffineFix.Old[0], g.GetUInt(AffineFix.Table[0]), "table left as the game has it");
                Ok(g.AllZero(0x401000, AffineFix.Size[0]), "nothing copied");
            }
        }

        // ================================================================ the tables themselves
        [Test] static void Patch_Tables_OldAndNewOfEqualLength()
        {
            // TryFix / TryPieces / TryHdInject read as many bytes as the new ones and compare them with the old ones: a
            // length mismatch would make a fix never apply (or never be seen as done)
            byte[][][] pairs = { new[] { HITFIX_OLD, HITFIX_NEW }, new[] { PHYSFIX_OLD, PHYSFIX_NEW }, new[] { PHYSFIX2_OLD, PHYSFIX2_NEW },
                new[] { LANDFIX_OLD, LANDFIX_NEW }, new[] { IDLEFIX_OLD, IDLEFIX_NEW }, new[] { IDLEFIX2_OLD, IDLEFIX2_NEW }, new[] { UIFIX_OLD, UIFIX_NEW } };
            for (int i = 0; i < pairs.Length; i++) Eq(pairs[i][0].Length, pairs[i][1].Length, "TryFix pair " + i);
            for (int i = 0; i < 3; i++) Eq(SMOOTH_OLD[i].Length, SMOOTH_NEW[i].Length, "smooth " + i);
            foreach (CodePatch p in OBJ_PATCHES)
            {
                Eq(p.Old.Length, p.OldEn.Length, "object distance 0x" + p.Fr.ToString("X") + ": French / English");
                Eq(p.Old.Length / 2, p.New != "" ? p.New.Length / 2 : 6, "object distance 0x" + p.Fr.ToString("X") + ": old / new");
            }
            string[] names = { "turret", "descrambler", "filler", "ashford", "sky", "drone", "sound", "pause", "clock", "column" };
            uint[][][] ats = { TurretFix.At, DescramblerFix.At, FillerFix.At, AshfordFix.At, NativeFixes.SkyAt, NativeFixes.DroneAt, NativeFixes.SoundAt, NativeFixes.PauseAt, NativeFixes.ClockAt, ColumnFix.At };
            string[][][] olds = { TurretFix.Old, DescramblerFix.Old, FillerFix.Old, AshfordFix.Old, NativeFixes.SkyOld, NativeFixes.DroneOld, NativeFixes.SoundOld, NativeFixes.PauseOld, NativeFixes.ClockOld, ColumnFix.Old };
            string[][][] news = { TurretFix.New, DescramblerFix.New, FillerFix.New, AshfordFix.New, NativeFixes.SkyNew, NativeFixes.DroneNew, NativeFixes.SoundNew, NativeFixes.PauseNew, NativeFixes.ClockNew, ColumnFix.New };
            for (int t = 0; t < names.Length; t++)
            {
                Eq(2, ats[t].Length, names[t] + ": two exe");
                for (int l = 0; l < ats[t].Length; l++)
                {
                    Eq(ats[t][l].Length, olds[t][l].Length, names[t] + " exe " + l + ": old pieces");
                    Eq(ats[t][l].Length, news[t][l].Length, names[t] + " exe " + l + ": new pieces");
                    for (int i = 0; i < ats[t][l].Length; i++) Eq(olds[t][l][i].Length, news[t][l][i].Length, names[t] + " exe " + l + " piece " + i);
                }
            }
            for (int l = 0; l < 2; l++)
            {
                Eq(IrFix.OldSpan[l].Length, IrFix.NewSpan[l].Length, "infrared span entry " + l);
                Eq(IrFix.OldAffine[l].Length, IrFix.NewAffine[l].Length, "infrared affine entry " + l);
                for (int r = 0; r < 3; r++) Eq(ViewFix.Old[l][r].Length, ViewFix.New[r].Length, "view entry " + l + "/" + r);
            }
            for (int f = 0; f < 6; f++)
            {
                HdPayload.Use(f % 2 == 1, f >= 2, f >= 4);
                Eq(HdPayload.PatchAt.Length, HdPayload.PatchOld.Length, "HD flavour " + f + ": old patches");
                Eq(HdPayload.PatchAt.Length, HdPayload.PatchNew.Length, "HD flavour " + f + ": new patches");
                for (int i = 0; i < HdPayload.PatchAt.Length; i++)
                {
                    Eq(HdPayload.PatchOld[i].Length, HdPayload.PatchNew[i].Length, "HD flavour " + f + " patch " + i);
                    for (int j = i + 1; j < HdPayload.PatchAt.Length; j++)   // no two patches over the same bytes
                        No(HdPayload.PatchAt[i] < HdPayload.PatchAt[j] + HdPayload.PatchOld[j].Length && HdPayload.PatchAt[j] < HdPayload.PatchAt[i] + HdPayload.PatchOld[i].Length,
                            "HD flavour " + f + ": patches " + i + " and " + j + " overlap");
                }
            }
        }

        [Test] static void Patch_Tables_FreeAreaCavesApart()
        {
            // the 24 KB free area of the prepared exe (HD zone start to pool base): every cave and variable of the fixes in
            // it, per exe, never on top of another one nor of the HD code or data
            for (int l = 0; l < 2; l++)
            {
                List<string> name = new List<string>();
                List<uint> from = new List<uint>(), to = new List<uint>();
                Action<string, uint, int> add = delegate(string n, uint at, int len) { name.Add(n); from.Add(at); to.Add(at + (uint)len); };
                for (int i = 0; i < TurretFix.Zones; i++) add("turret code " + i, TurretFix.At[l][i], TurretFix.New[l][i].Length / 2);
                add("turret variable", 0x469390, 4);
                for (int i = 0; i < DescramblerFix.Zones; i++) add("descrambler code " + i, DescramblerFix.At[l][i], DescramblerFix.New[l][i].Length / 2);
                add("descrambler variables", 0x4693A0, 8);
                add("filler code", FillerFix.At[l][0], FillerFix.New[l][0].Length / 2);
                add("filler variables", 0x4693F8, 8);
                int a = 1 - l;                          // AshfordFix: English then French
                for (int i = 0; i < 2; i++) add("ashford " + i, AshfordFix.At[a][i], AshfordFix.New[a][i].Length / 2);
                add("infrared span stub", IrFix.StubSpan, IrFix.CodeStubSpan[l].Length / 2);
                add("infrared affine stub", IrFix.StubAffine, IrFix.CodeStubAffine[l].Length / 2);
                add("infrared pointers", IrFix.PtrSpan, 4); add("infrared pointers 2", IrFix.PtrAffine, 4);
                for (int r = 0; r < 3; r++) { add("view stub " + r, ViewFix.Stub[r], ViewFix.CodeStub[l][r].Length / 2); add("view pointer " + r, ViewFix.Ptr[r], 4); }
                add("zoom cave", ZOOMFIX_CAVE, 12); add("fades cave", RETRACE_CAVE, RETRACE_CODE.Length / 2); add("fades cave 2", RETRACE_END, RETRACE_CODE2.Length / 2);
                add("ground outline stub", GroundFast.Stub, 12); add("ground outline pointer", GroundFast.Ptr, 4);
                for (int r = 0; r < 2; r++) { add("ground walk stub " + r, GroundFast.WalkStub[r], 11); add("ground walk pointer " + r, GroundFast.WalkPtr[r], 4); }
                add("fov data", FOV_CAVE, 16); add("fov code", FOV_CAVE + 0x10, FOV_CODE[l].Length / 2);
                add("wedge", WEDGE_CAVE, WEDGE_CODE[l].Length / 2);
                add("true 16:9 set-up", TRUE_A, TRUE_A_CODE[l].Length / 2); add("true 16:9 scale", TRUE_B, TRUE_B_CODE[l].Length / 2);
                add("true 16:9 variables", 0x469400, 8);
                add("edge objects data", 0x469410, 0x469A00 - 0x469410);
                foreach (string[] c in EDGE_CAVES[l]) add("edge objects " + c[0], Convert.ToUInt32(c[0], 16), c[1].Length / 2);
                add("game keys data", KB_DATA, (int)(KB_DATA_END - KB_DATA));
                add("game keys code", KB_CODE, KB_CODE_HEX.Length / 2); add("game keys sweep", KB_SWEEP, KB_SWEEP_HEX.Length / 2);
                Ok(EDGE_MODE >= 0x469410 && EDGE_SIN >= 0x469410 && EDGE_SIN + EDGE_SINTAB.Length / 2 <= 0x469A00, "edge objects variables in their data");
                Ok(KB_ACTIVE >= KB_DATA && KB_MAP + 1024 <= KB_DATA_END, "game keys variables in their data");
                int caves = name.Count;
                for (int f = 0; f < 3; f++)
                {
                    HdPayload.Use(l == 1, f > 0, f == 2);
                    add("HD code " + f, HdPayload.Code, HdPayload.CodeBytes.Length);
                    add("HD data " + f, HdPayload.Data, HdPayload.DataInit.Length);
                    Ok(HdPayload.Data + HdPayload.DataInit.Length <= HdPayload.End, "HD " + f + ": data within its zone");
                }
                for (int i = 0; i < name.Count; i++)
                {
                    Ok(from[i] >= HdPayloadFr.Zone && to[i] <= HdPayloadFr.PoolBase, "exe " + l + ": " + name[i] + " (0x" + from[i].ToString("X") + "-0x" + to[i].ToString("X") + ") in the free area");
                    for (int j = i + 1; j < name.Count; j++)
                        if (i < caves || j < caves)     // the HD flavours share the zone with each other, never with a cave
                            No(from[i] < to[j] && from[j] < to[i], "exe " + l + ": " + name[i] + " (0x" + from[i].ToString("X") + "-0x" + to[i].ToString("X") + ") and " + name[j] +
                                " (0x" + from[j].ToString("X") + "-0x" + to[j].ToString("X") + ") overlap");
                }
            }
        }

        [Test] static void Patch_Tables_InPlaceCopiesOnlyCheckedBytes()
        {
            // TryInPlace writes only what the SHA-256 covers and copies only checked bytes; its pieces add up to each size
            string[] names = { "infrared in place", "spans in place" };
            uint[][][] at = { IrInPlace.At, SpanInPlace.At };
            int[][][] size = { IrInPlace.Size, SpanInPlace.Size };
            string[][][][] pieces = { IrInPlace.Pieces, SpanInPlace.Pieces };
            uint[][][] checkAt = { IrInPlace.CheckAt, SpanInPlace.CheckAt };
            int[][][] checkSize = { IrInPlace.CheckSize, SpanInPlace.CheckSize };
            for (int t = 0; t < names.Length; t++)
                for (int l = 0; l < at[t].Length; l++)
                {
                    Func<uint, int, bool> covered = delegate(uint a, int n)
                    {
                        for (uint x = a; x < a + n; x++)
                        {
                            bool c = false;
                            for (int i = 0; i < checkAt[t][l].Length && !c; i++) c = x >= checkAt[t][l][i] && x < checkAt[t][l][i] + checkSize[t][l][i];
                            if (!c) return false;
                        }
                        return true;
                    };
                    Eq(at[t][l].Length, pieces[t][l].Length, names[t] + " " + l + ": entries");
                    for (int e = 0; e < at[t][l].Length; e++)
                    {
                        int n = 0;
                        foreach (string p in pieces[t][l][e])
                        {
                            Ok(p.StartsWith("C:") || p.StartsWith("B:"), names[t] + ": piece " + p);
                            if (p[0] == 'C')
                            {
                                string[] f = p.Split(':');
                                int len = Convert.ToInt32(f[2], 16);
                                Ok(covered(Convert.ToUInt32(f[1], 16), len), names[t] + " " + l + " entry " + e + ": " + p + " copies checked bytes");
                                n += len;
                            }
                            else n += (p.Length - 2) / 2;
                        }
                        Eq(size[t][l][e], n, names[t] + " " + l + " entry " + e + ": pieces add up to its size");
                        Ok(covered(at[t][l][e], size[t][l][e]), names[t] + " " + l + " entry " + e + ": rewrites checked bytes only");
                    }
                }
            // the rebuilt copies (in the HD buffer): pieces add up to their size
            string[][][] rebuilt = { IrFix.Pieces, ViewFix.Pieces, AffineFix.Pieces };
            int[][] rsize = { IrFix.Size, ViewFix.Size, AffineFix.Size };
            for (int t = 0; t < rebuilt.Length; t++)
                for (int l = 0; l < rebuilt[t].Length; l++)
                {
                    int n = 0;
                    foreach (string p in rebuilt[t][l]) n += p[0] == 'V' ? 0 : p[0] == 'C' ? Convert.ToInt32(p.Split(':')[2], 16) : (p.Length - 2) / 2;   // V: verified, not copied
                    Eq(rsize[t][l], n, "rebuilt table " + t + " exe " + l + ": size");
                }
        }

        [Test] static void Patch_Tables_ShaLowercaseHex()
        {
            // the code compares its lowercase hex SHA-256 with these strings as they are
            List<string> all = new List<string>();
            all.AddRange(IrInPlace.Sha); all.AddRange(SpanInPlace.Sha); all.AddRange(SpanInPlace.OnSha); all.AddRange(SpanInPlace.RanSha);
            all.AddRange(IrFix.Sha); all.AddRange(ViewFix.Sha); all.AddRange(AffineFix.Sha);
            foreach (string s in all)
            {
                Eq(64, s.Length, "SHA-256 " + s + ": 64 characters");
                foreach (char c in s) Ok((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'), "SHA-256 " + s + ": lowercase hex");
            }
            Eq(2, SpanInPlace.OnMask.Length, "span masks: two exe");
            for (int l = 0; l < 2; l++)
                foreach (int[] m in new[] { SpanInPlace.OnMask[l], SpanInPlace.RanMask[l] })
                {
                    Eq(0, m.Length % 2, "span mask " + l + ": offset, length pairs");
                    for (int i = 0; i < m.Length; i += 2) Ok(m[i] >= 0 && m[i + 1] > 0 && m[i] + m[i + 1] <= SpanInPlace.Size[l][0], "span mask " + l + " field " + i / 2 + " inside the module");
                }
        }
    }
}
