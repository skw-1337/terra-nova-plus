// Terra Nova Plus tests - the coop build's pieces (TNPlusCoop.cs, CoopFix): an English row and a French row (made from
// it by tools/coop_fr_row.py), each applied on made-up memory holding that executable's bytes, the other's left alone.
using System;

static partial class TNPlus
{
    internal static partial class Tests
    {
        static readonly uint[] COOP_FR_AT = { 0x46B040, 0x2D399B, 0x249EFC, 0x29055D, 0x28F7CA };

        [Test] static void Coop_Rows_EnglishThenFrench()
        {
            Eq(2, CoopFix.At.Length, "CoopFix: two executables");
            Eq(2, CoopFix.Old.Length, "CoopFix: Old per executable");
            Eq(2, CoopFix.New.Length, "CoopFix: New per executable");
            Eq(0x2D390Bu, CoopFix.At[0][1], "the English row first (its control pass hook)");
            Eq(COOP_FR_AT.Length, CoopFix.At[1].Length, "French row: five pieces");
            for (int i = 0; i < COOP_FR_AT.Length; i++) Eq(COOP_FR_AT[i], CoopFix.At[1][i], "French row: piece " + i + " site");
            for (int l = 0; l < 2; l++)
                for (int i = 0; i < CoopFix.At[l].Length; i++)
                {
                    string w = "CoopFix[" + l + "] piece " + i;
                    Ok(DataKit.IsHex(CoopFix.Old[l][i]) && DataKit.IsHex(CoopFix.New[l][i]), w + ": hex");
                    Eq(CoopFix.Old[l][i].Length, CoopFix.New[l][i].Length, w + ": Old and New the same length");
                    Eq(CoopFix.New[0][i].Length, CoopFix.New[l][i].Length, w + ": the same length in both executables");
                    No(CoopFix.Old[l][i] == CoopFix.New[l][i], w + ": New changes something");
                }
            Ok(DataKit.AllZeroHex(CoopFix.Old[1][0]), "French row: the cave expects an empty place");
        }

        // the French cave is the English one with its game addresses moved: only whole 4-byte operands differ
        [Test] static void Coop_Rows_OnlyOperandsDiffer()
        {
            byte[] en = Hex(CoopFix.New[0][0]), fr = Hex(CoopFix.New[1][0]);
            int runs = 0;
            for (int i = 0; i < en.Length; )
            {
                if (en[i] == fr[i]) { i++; continue; }
                int j = i;
                while (j < en.Length && en[j] != fr[j]) j++;
                Ok(j - i <= 4, "cave +0x" + i.ToString("X") + ": " + (j - i) + " bytes differ (an operand is 4)");
                runs++;
                i = j;
            }
            Ok(runs >= 30 && runs <= 40, "the cave's game addresses moved: " + runs);
        }

        // each row applied on memory with its executable's bytes; the other row's places left alone; once on, nothing
        // written again
        [Test] static void Coop_TryCoop_AppliesTheRowOfTheExe()
        {
            using (FakeGame m = new FakeGame())
                for (int g = 0; g < 2; g++)
                {
                    string w = g == 0 ? "English" : "French";
                    Array.Clear(m.Mem, 0, m.Mem.Length);
                    DataKit.PoolReady(m, 1 - g);
                    for (int i = 0; i < CoopFix.At[g].Length; i++) DataKit.Place(m, CoopFix.At[g][i], Hex(CoopFix.Old[g][i]), w + " piece " + i);
                    coopState = 0;
                    TryCoop();
                    Eq(1, coopState, w + ": on");
                    for (int i = 0; i < CoopFix.At[g].Length; i++) EqBytes(Hex(CoopFix.New[g][i]), m.Get(CoopFix.At[g][i], CoopFix.New[g][i].Length / 2), w + " piece " + i);
                    uint other = CoopFix.At[1 - g][1];
                    Ok(m.AllZero(other, 5), w + ": the other executable's control pass place " + DataKit.X(other) + " left alone");
                    byte[] snap = m.Get(0x200000, (int)(DataKit.FreeEnd - 0x200000));
                    coopState = 0;
                    TryCoop();
                    Eq(1, coopState, w + ": already on");
                    Ok(Same(snap, m.Get(0x200000, snap.Length)), w + ": nothing written again");
                }
        }

        // the English row alone (the coop builds up to coop9) is refused on the French exe's bytes
        [Test] static void Coop_EnglishRowRefusedOnTheFrenchExe()
        {
            using (FakeGame m = new FakeGame())
            {
                DataKit.PoolReady(m, 0);
                for (int i = 0; i < CoopFix.At[1].Length; i++) DataKit.Place(m, CoopFix.At[1][i], Hex(CoopFix.Old[1][i]), "French piece " + i);
                Eq(-1, TryPieces(new uint[][] { CoopFix.At[0] }, new string[][] { CoopFix.Old[0] }, new string[][] { CoopFix.New[0] }, "Coop", "test"),
                    "the English row on the French bytes: refused");
                Ok(m.AllZero(CoopFix.At[1][0], CoopFix.New[1][0].Length / 2), "nothing written in the cave");
            }
        }
    }
}
