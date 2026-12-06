// Terra Nova Plus tests - the terrain crash guard (TNPlus.cs: RING_SIG, BestSig, TryRingGuard): the table of the game's
// terrain drawing routines found with its drawing loops, its empty entry (ring type 0) given the polygons' routine.
using System;
using System.Collections.Generic;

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
    }
}
