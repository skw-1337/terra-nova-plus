// ============================================================================
//  Terra Nova Plus - quality-of-life pack for Terra Nova: Strike Force Centauri
//  (DOS, 1996) running in DOSBox: Steam, GOG or standalone.
//
//  One small external tool, options chosen in a menu before launching the game:
//    - mouse freelook (F)       : mouse turns / looks up-down, reticle centred
//    - noclip (U)               : free flight (move keys, Space / Left Ctrl, Shift x4)
//    - view distance (J)        : NORMAL / FAR / MAX (fog pushed back)
//    - force 320x400            : the engine's best resolution in every mission
//    - widescreen 16:9          : DOSBox stretches the picture, the tool widens the
//                                 engine's field of view to match (no distortion)
//    - HD 640x400               : the 3D view is rendered with twice the columns (596x199)
//                                 on a VESA 640x400 screen (848x480 and 848 columns in
//                                 true 16:9, 1280x720 and 1280 columns in TRUE 720)
//
//  Every address is found through CODE SIGNATURES (no hard-coded addresses): English /
//  French executables, Steam, GOG and CD versions, any DOSBox memory size. Exception: the
//  HD mode (HdPayload*.cs, generated from the reverse-engineering scripts) carries the
//  addresses of the French (GOG) and English (GOG, Steam) executables. Launched with HD,
//  terrain detail, a field of view, 16:9 or changed game keys, TNOVA\__FF.EXE gets 24 KB
//  more memory (the free area for the HD code, the game keys and the other code caves) and
//  the far smooth terrain patches (TERRAIN_EXE), original kept as __FF.EXE.tnplus-original.
//  The music choice edits TN.CFG (original kept as TN.CFG.tnplus-original).
//
//  Build (no install needed, uses the C# compiler shipped with Windows): run build.bat
//
//  AweBank.cs (AWE32 music) is under the GPL v2 or later, the rest under the MIT license.
// ============================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using System.Reflection;

[assembly: AssemblyTitle("Terra Nova Plus")]
[assembly: AssemblyDescription("Quality-of-life pack for Terra Nova: Strike Force Centauri (HD up to 1280x720, widescreen, mouse freelook, game keys, speed and bug fixes, noclip)")]
[assembly: AssemblyCompany("skw-1337")]
[assembly: AssemblyProduct("Terra Nova Plus")]
[assembly: AssemblyCopyright("Copyright (c) 2026 skw-1337 - MIT License - github.com/skw-1337/terra-nova-plus")]
[assembly: AssemblyVersion("1.2.13.0")]
[assembly: AssemblyFileVersion("1.2.13.0")]
[assembly: AssemblyInformationalVersion("1.2.13-beta.2")]
[assembly: ComVisible(false)]

static partial class TNPlus
{
    const string VERSION = "1.2.13-beta.2";
    const string TITLE = "Terra Nova Plus";

    // ------------------------------------------------------------------ options (TNPlus.ini)
    static bool OptStartAt = false;                 // ini start_at: START AT on the launcher's first page (a cheat, like noclip)
    static bool OptFreelook = true, OptNoclip = false, OptForce400 = true, OptWide = true, OptHD = false;   // defaults = preset BEST
    static int OptDistance = 1;                     // 0 NORMAL, 1 FAR
    static bool OptStereoFix = false;                // DOSBox: swap the Sound Blaster stereo (the game's SB16 driver reverses it)
    // how DOSBox scales the picture to the screen. The editions use Direct3D with nearest pixels: on most screens the
    // factor isn't a whole number (848 columns x 3.02 on 2560, 400 lines x 3.6 on 1440), pixels get uneven sizes and
    // the picture shimmers when the view moves. SHARP: OpenGL with DOSBox's sharp shader (whole-number scaling,
    // then a smooth step for the rest): every pixel the same size, edges still sharp
    static int OptScaling = 1;
    static readonly string[] SCALING_NAMES = { "GAME'S OWN", "SHARP" };
    static bool OptHitFix = true;                   // projectile hit test fixed for high frame rates (see TryHitFix)
    static bool OptPhysFix = true;                  // physics clock fixed for high frame rates (see PHYSFIX_AT)
    static bool OptPauseFix = true;                 // a question answered No leaves a paused game paused (see TryNativeFixes)
    const bool ARMOUR_BACK = false;                 // ini armour_back when nothing is said: this one word (see TryNativeFixes)
    static bool OptArmourBack = ARMOUR_BACK;        // the armour that comes back, by the clock at any frame rate
    static bool OptThickSmoke = false;              // smoke grenades: a wide thick cloud (see TrySmoke)
    static bool OptSkyPictures = true;              // the sky pictures (Earth, moon) at the game's own size (see TryNativeFixes)
    static int OptObjDist = 2;                      // object draw distance: 0 GAME, 1 FAR, 2 MAX (see OBJ_*)
    static readonly string[] OBJDIST_NAMES = { "GAME", "FAR", "MAX" };
    static int OptFov = 0;                          // field of view of the main 3D view: index in FOV_NAMES (see FOV_*)
    static readonly string[] FOV_NAMES = { "GAME", "90", "100", "110" };
    static int OptMusic = 0;                        // 0 Roland GS (General MIDI), 1 FM, 2 the game's own setting, 3 AWE32 (needs awe32.raw)
    static readonly string[] MUSIC_NAMES = { "ROLAND", "FM", "GAME'S OWN", "AWE32" };
    static readonly string[] MUSIC_INFO = { "Roland GS sounds of the Windows MIDI synthesizer (General MIDI)",
        "Sound Blaster FM synthesis, the default of the digital editions", "the game's TN.CFG is left as it is",
        "the game's own AWE32 bank by Eric Brosius (FF.SBK) with the AWE32 ROM samples, played by DOSBox" };
    static bool OptAweExact = false;                // AWE32: the bank as the card played it, nothing completed or tuned (see AweBank.cs)
    // AWE32: the chorus and the reverb DOSBox's FluidSynth adds to the bank (ini awe32_chorus / awe32_reverb, see AweFx):
    // "auto", "on", "off" or DOSBox's custom values. DOSBox's own chorus (a sine at 0.3 Hz) sticks in its FluidSynth 2.3.5 and comes out
    // reversed between left and right, far too loud on the instruments the game's bank sends to it (the combat lead: +12 dB).
    // The default keeps the level the bank counts on, without movement (depth 0): nothing reversed. Checked against a
    // capture of a real AWE32 and in the game itself (December 2026)
    const string AWE_CHORUS = "3 1.2 0.3 0 sine", AWE_REVERB = "auto";
    static string OptAweChorus = AWE_CHORUS, OptAweReverb = AWE_REVERB;
    static int LaunchTarget = 0;                    // 0 game, 1 demo 1, 2 demo 2
    static readonly string[] TARGET_NAMES = { "GAME", "DEMO 1", "DEMO 2" };
    static readonly string[] TARGET_DIRS = { "TNOVA", "TNDEMO1", "TNDEMO2" };
    static bool OptEditionMenu = false;             // ini edition_menu: the full game through the edition's own DOS menu (TNOVA.BAT)
    static bool OptSkipIntro = false;               // ini skip_intro: no Looking Glass logo, no opening film at the game's start (EarlyIntro)
    static int OptDetail = 2;                       // terrain detail: 0 GAME, 1 SHARP, 2 SHARPER
    static int SensX = 12, SensY = 8;               // heading / pitch units per mouse count
    static bool InvertY = false, Sound = true;
    static int ScanFreelook = 0x21, ScanNoclip = 0x16, ScanDistance = 0x24;   // F U J (physical keys; the game's F, Centre view, comes without a key)
    static int ScanStereo = 0x41;                   // F7: swap the stereo of the sound effects in game
    // the in-game keys the launcher can change (click the purple key, press the new one)
    static readonly string[] KEY_WHAT = { "freelook", "noclip", "view distance", "stereo swap" };
    static int GetKey(int i) { return i == 0 ? ScanFreelook : i == 1 ? ScanNoclip : i == 2 ? ScanDistance : ScanStereo; }
    static void SetKey(int i, int s)
    {
        if (i == 0) ScanFreelook = s; else if (i == 1) ScanNoclip = s; else if (i == 2) ScanDistance = s; else ScanStereo = s;
    }
    // keys the tool or the game need for themselves: Esc, O (options), noclip up / down / x4 (Space, Left Ctrl,
    // Left Shift), Right Shift, Alt (the game's own keys are checked against the KEYBOARD tab)
    static readonly int[] KEY_RESERVED = { 0x01, 0x18, 0x39, 0x1D, 0x2A, 0x36, 0x38 };
    static double NoclipSpeed = 15.0;               // game units per second (a walking PBA ~2.5)
    static int CpuCycles = 1800000;                 // DOSBox CPU cycles imposed at launch (0 = the edition's own setting)
    static readonly int[] CYCLE_CHOICES = { 500000, 700000, 1000000, 1400000, 1800000, 2200000, 0 };
    static string GameDir = "";

    static readonly string[] DIST_NAMES = { "NORMAL", "FAR" };
    static readonly string[] DETAIL_NAMES = { "GAME", "SHARP", "SHARPER" };
    // terrain rings (full mesh, 1 point in 2, in 4, in 8) up to these distances; the game's MEDIUM is 30/64/100/240.
    // ULTRA (60/120/240/480) froze the game after a few minutes: the far ring stays close to the original.
    static readonly int[][] DETAIL_RINGS = { null, new[] { 48, 96, 140, 240 }, new[] { 64, 128, 180, 280 } };
    // Smooth terrain: near the camera the game draws the ground as textured polygons (up to 12 cells), farther
    // as columns that turn slopes and cliff edges into stair steps. Its polygon buffers are allocated every
    // frame with fixed sizes (500 quads, 500 quad pairs of triangles, 750 vertices) that a longer polygon ring
    // overflows (crash), so they are enlarged to 768 quads / 1000 vertices first (+35 KB of the render pool,
    // which has 53 KB free at its peak). SHARP: polygons up to 18 cells, SHARPER: 24 (about -10 % fps; the
    // 64x64 vertex map of the engine caps it at 31). Measured turning on mission 12: 484 quads at 24 cells.
    // This in-memory way is the fallback when __FF.EXE could not be prepared.
    static readonly int[] SMOOTH_TO = { 0, 18, 24 };
    // With __FF.EXE prepared (see TERRAIN_EXE) the vertex map is 128x128 and the buffers hold 48 cells (the
    // engine's outline table stops at 49). Mission 12, HD, 500000 cycles, same view: 24 cells 64.7 fps,
    // 32: 59.6, 40: 54.2, 48: 49.1; at most 1870 quads turning at 48 cells, 16:9 included.
    static readonly int[] SMOOTH_FAR = { 0, 32, 48 };
    static int OptSmoothCells = 0;                  // ini only (tests): forced end of the smooth ring, 0 = per detail
    // SHARPER adapts to the frame rate (HD only, its frame counter): the polygon ring is what costs (DOSBox runs on
    // one host core and was already at its limit: more cycles gave the same fps). Measured on Panama, same view:
    // 48 cells ~53 fps, SHARP ~64, the game's own 12 cells ~100. Every second the fps over the last second: below
    // the target the ring gets shorter (down to 24); it grows back (to 48) only after 3 s well above the target
    // and not within 10 s of a slow second: growing back too soon made it swing every 3 s.
    // The ground past the ring is drawn by another routine, with another colour and grain, and it used to change by
    // 8 cells in one picture: a whole hillside changed its look at once (up to 1.2.12). The ring now moves one cell at
    // a time, about as fast as its edge moves over the ground when the player runs: 2 cells a second getting shorter
    // (4 when the fps is under 3/4 of the target), 1 a second growing back.
    // Shorter within 30 s of a growth means that growth could not hold: the wait doubles (up to 160 s); a growth that
    // holds 60 s brings the wait back to 10 s. The near ground is never touched (it changes from 24 cells on).
    static int OptTerrainFps = 60;                  // ini terrain_fps, 0 = fixed SHARPER ring
    static bool OptHd720 = true;                    // true 16:9 in 1280x720 instead of 848x480 (widescreen = 3)
    static int adaptCells = 0;                      // current end of the polygon ring when adapting, 0 = not adapting
    static double adaptT = -1, adaptNoGrow = 0, adaptWait = 10, adaptGrewAt = -1;
    static double adaptPace = 1, adaptStepAt = 0;   // seconds a cell, time of the next one
    static int adaptFrames = 0, adaptGood = 0;
    static int adaptDir = 0;                        // what the last second asks for: -1 shorter, +1 longer, 0 as it is
    static bool farTerrain = false;
    static readonly uint[][] SMOOTH_AT = { new uint[] { 0x2AB0C5, 0x2ADF0F, 0x2ADF00 }, new uint[] { 0x2AB0D5, 0x2ADF1F, 0x2ADF10 } };
    static readonly byte[][] SMOOTH_OLD = { new byte[] { 0xC0, 0x3E, 0, 0 }, new byte[] { 0, 0x7D, 0, 0 }, new byte[] { 0x42, 0x72, 0, 0 } };
    static readonly byte[][] SMOOTH_NEW = { new byte[] { 0x40, 0x60, 0, 0 }, new byte[] { 0, 0xC0, 0, 0 }, new byte[] { 0x58, 0x98, 0, 0 } };
    static int smoothState = 0;                     // 0 to do, 1 buffers enlarged, -1 unavailable

    // Field of view of the main 3D view (cockpit, full view, every zoom level); the small cockpit cameras keep
    // theirs. 0x29E820 sets a camera up from its zoom whenever the canvas or the zoom changes: everything follows
    // from that zoom (focal lengths, culling half-angles, view matrix, the 3D library's projection), and the stock
    // view is 2 atan(1 / (1.1 zoom)) = 84.5 deg wide. The hook gives the main camera (0x38FBD4 / 0x38FB24) an
    // effective zoom = zoom x K, K = 1 / (1.1 tan(FOV / 2)); the ring distances keep the raw zoom. Code in the
    // free end of the HD code area, written at the main menu like the other code patches.
    const uint FOV_CAVE = 0x46A000;                 // data: K, then 12 bytes, code at +0x10 (after the HD zone)
    static readonly string[] FOV_CODE = {
        "51B80000010029C8BA40AF2F00FFD2BF0000020029C7598B1E81FED4FB3800752689C8F72D00A046000FACD0108944240485DB741289D889C2C1FA10C1E010F73D00A0460089C385DB7506BD00000100C3B80000010029D8BA40AF2F00FFD2BD0000020029C5C3F72D04A046000FACD01089C2894604C3B8A5C62E00FFD05052A176233600F72D08A046000FACD010A3762336005A58C3",
        "51B80000010029C8BAB0AC2F00FFD2BF0000020029C7598B1E81FE24FB3800752689C8F72D00A046000FACD0108944240485DB741289D889C2C1FA10C1E010F73D00A0460089C385DB7506BD00000100C3B80000010029D8BAB0AC2F00FFD2BD0000020029C5C3F72D04A046000FACD01089C2894604C3B8C5C42E00FFD05052A1CE223600F72D08A046000FACD010A3CE2236005A58C3" };
    static readonly uint[] FOV_HOOK = { 0x29E833, 0x29E843 };
    static readonly byte[][] FOV_HOOK_NEW = { new byte[] { 0xE8, 0xD8, 0xB7, 0x1C, 0x00, 0xEB, 0x2C }, new byte[] { 0xE8, 0xC8, 0xB7, 0x1C, 0x00, 0xEB, 0x2C } };
    static readonly byte[] FOV_HOOK_OLD = { 0xB8, 0x00, 0x00, 0x01, 0x00, 0x29, 0xC8 };
    // 16:9 (the picture is stretched x4/3 by DOSBox): every camera's vertical scale (camera+4, 0x29EA61) x4/3 and
    // the 3D library's pixel ratio x3/4 right after the renderer loads it (call at 0x29E751): proportions stay right
    // on screen in every view, small cockpit cameras included. The main camera's wider view then comes from its
    // effective zoom like any field of view, so the terrain's culling angles follow it (with the old global pixel
    // ratio the polygon terrain stopped at 45 deg, short of the screen edges).
    static readonly uint[] WIDE_HOOK_B = { 0x29EA61, 0x29EA71 }, WIDE_HOOK_C = { 0x29E751, 0x29E761 };
    static readonly byte[] WIDE_B_OLD = { 0x89, 0xC2, 0x89, 0x46, 0x04 };
    static readonly byte[][] WIDE_B_NEW = { new byte[] { 0xE8, 0x11, 0xB6, 0x1C, 0x00 }, new byte[] { 0xE8, 0x01, 0xB6, 0x1C, 0x00 } };
    static readonly byte[][] WIDE_C_OLD = { new byte[] { 0xE8, 0x4F, 0xDF, 0x04, 0x00 }, new byte[] { 0xE8, 0x5F, 0xDD, 0x04, 0x00 } };
    static readonly byte[][] WIDE_C_NEW = { new byte[] { 0xE8, 0x31, 0xB9, 0x1C, 0x00 }, new byte[] { 0xE8, 0x21, 0xB9, 0x1C, 0x00 } };
    // True 16:9 (HD): the main view is drawn 848 columns wide, and the engine scales its projection on the canvas
    // width (the screen centre doubles as the focal length), so the picture came out stretched x848/(2 x canvas)
    // with the same field of view, while the 3D library (buildings, units, target box) kept its own scale: they
    // slid on the ground. Same cure as stretched 16:9, for the main camera only, with F = 2 x canvas width / 848
    // (298 in the cockpit, 320 in the full view) read by the game code itself: effective zoom x F and vertical
    // scale x1/F at its set-up, the library's pixel ratio x 1/F while the HD view is drawn (its horizontal scale is ratio x canvas height / 2, the canvas width cancels out: objects then match the terrain, measured k = 1 as in 4:3). The middle is the 4:3
    // view again and the sides show more of the world. Code at 0x46A200 (set-up), 0x46A290 (scale), 0x46A2B0 (ratio);
    // 0x469400 = zoom factor of the last set-up, 0x469404 = 2 x its canvas width (a page without code: DOSBox's
    // dynamic core recompiles a code page that gets written, which can crash).
    const uint TRUE_A = 0x46A200, TRUE_B = 0x46A290, TRUE_C = 0x46A2B0;
    static readonly string[] TRUE_A_CODE = {
        "50528B44241001C0A304944600F72D00A04600BB50030000F7FBA3009446005A5851B80000010029C8BA40AF2F00FFD2BF0000020029C7598B1E81FED4FB3800752689C8F72D009446000FACD0108944240485DB741289D889C2C1FA10C1E010F73D0094460089C385DB7506BD00000100C3B80000010029D8BA40AF2F00FFD2BD0000020029C5C3",
        "50528B44241001C0A304944600F72D00A04600BB50030000F7FBA3009446005A5851B80000010029C8BAB0AC2F00FFD2BF0000020029C7598B1E81FE24FB3800752689C8F72D009446000FACD0108944240485DB741289D889C2C1FA10C1E010F73D0094460089C385DB7506BD00000100C3B80000010029D8BAB0AC2F00FFD2BD0000020029C5C3" };
    static readonly string[] TRUE_B_CODE = { "81FED4FB3800750DBA50030000F7EAF73D0494460089C2894604C3", "81FE24FB3800750DBA50030000F7EAF73D0494460089C2894604C3" };
    static readonly string[] TRUE_C_CODE = {
        "B8A5C62E00FFD081FDD4FB38007529833D04614600007420505251A176233600F72D846146008B0D7861460001C9F7F9A376233600595A58C3",
        "B8C5C42E00FFD081FD24FB38007529833D04614600007420505251A1CE223600F72D846146008B0D7861460001C9F7F9A3CE223600595A58C3" };
    static readonly byte[][] TRUE_A_NEW = { new byte[] { 0xE8, 0xC8, 0xB9, 0x1C, 0x00, 0xEB, 0x2C }, new byte[] { 0xE8, 0xB8, 0xB9, 0x1C, 0x00, 0xEB, 0x2C } };
    static readonly byte[][] TRUE_B_NEW = { new byte[] { 0xE8, 0x2A, 0xB8, 0x1C, 0x00 }, new byte[] { 0xE8, 0x1A, 0xB8, 0x1C, 0x00 } };
    static readonly byte[][] TRUE_C_NEW = { new byte[] { 0xE8, 0x5A, 0xBB, 0x1C, 0x00 }, new byte[] { 0xE8, 0x4A, 0xBB, 0x1C, 0x00 } };
    static bool wideHooks = false;                  // 16:9 done by the hooks (else the old pixel ratio way)
    static int fovState = 0;                        // 0 to do, 1 on, -1 off or unavailable

    // The polygon terrain is built in 3 sectors of 45 deg around the heading (a 135 deg window that moves by 45 deg
    // steps), from the culling half-angle at camera+0x18. A wider view facing a diagonal needs a 4th sector: the
    // builder then gave up after a few rows (about 350 polygons, voxel walls on screen). The hook on its call
    // (0x2AA3B2 / 0x2AA3C2) lowers the half-angle it sees to what the window covers at that heading, then puts it
    // back; the strip left at one screen edge near a diagonal (8 deg at most at 100 deg) is drawn by the voxel.
    const uint WEDGE_CAVE = 0x46A100;
    static readonly string[] WEDGE_CODE = {
        "5051560FB74818510FB7720CB900F0000081FE00E000007753B90010000081FE002000007646B90030000081FE004000007239B90050000081FE00600000762CB90070000081FE00800000721FB90090000081FE00A000007612B900B0000081FE00C000007205B900D0000029CE0FBFF685F67D02F7DEF7DE81C600300000393424760466897018B968892A00FFD1598B74240866894E185E5983C404C3",
        "5051560FB74818510FB7720CB900F0000081FE00E000007753B90010000081FE002000007646B90030000081FE004000007239B90050000081FE00600000762CB90070000081FE00800000721FB90090000081FE00A000007612B900B0000081FE00C000007205B900D0000029CE0FBFF685F67D02F7DEF7DE81C600300000393424760466897018B978892A00FFD1598B74240866894E185E5983C404C3" };
    static readonly uint[] WEDGE_HOOK = { 0x2AA3B2, 0x2AA3C2 };
    static readonly byte[] WEDGE_OLD = { 0xE8, 0xB1, 0xE5, 0xFF, 0xFF };
    static readonly byte[][] WEDGE_NEW = { new byte[] { 0xE8, 0x49, 0xFD, 0x1B, 0x00 }, new byte[] { 0xE8, 0x39, 0xFD, 0x1B, 0x00 } };

    // Objects at the screen edges with a field of view wider than the game's (true 16:9, 90-110 degrees): the
    // polygon terrain and every object on it (buildings, units, trees) only exist in the cells the builder makes,
    // in its window of 3 sectors of 45 degrees, so near a diagonal the edge of a wider view had no cells: walls of
    // far terrain and buildings popping in and out. After the game's pass, the builder runs again for the two
    // side strips (a virtual heading, its direction vector, the strip's half-angle); their new cells (not already
    // built, in front, inside the strip, every corner computed) are put in the list with the game's, all by distance, so that no cell comes
    // before one that can hide it, and the vertex numbering goes on from the game's pass (it restarted at 0 and
    // overwrote it). Code at 0x46A300-0x46AA16 (bit masks of the cell bitmap at 0x46A7A0), data 0x469410-0x469A00.
    // A strip cell is kept as soon as its disc (radius 0.75) touches the visible strip in front of the camera: with
    // its centre required inside the strip and 2 units ahead, near walls went missing at the screen edges.
    // Printed by tools/strips_cave.py: the English executable has the same routines 0x10 bytes further and its
    // variables 0xB0 bytes lower.
    const uint EDGE_SIN = 0x469500, EDGE_MODE = 0x4694F0;
    static readonly string[][][] EDGE_CAVES = {
        new[] {   // French
            new[] { "0x46A300",
            "5155565789C589D689DFC7051094460000000000B988A32A00FFD1A114944600A3109446008935B8944600833DF0944600000F84FB0100000FB7460CA3809446000FB74D18890D8494460025FF1F00002D001000007D02F7D8F7D8058030000039C10F86" +
            "CB0100002D80000000A3D4944600813D10944600001900000F83B10100000FB715947E420081FA540B00000F839E01000089158C94460089159894460089CA01C2D1EA89159094460029C1D1E981C100010000890D949446008B15907E42008915889446" +
            "008B560E8915BC9446008B56128915C0944600565789FEBF40944600B910000000F3A55F5EB800080000B9D04F2C00FFD1A3E494460085C0744C5789C731C0B900020000F3AB5F8B1D889446008B0D9894460085C9742F0FB7431283E07FC1E0070FB753" +
            "1083E27F09D089C2C1EA0383E0078A80A0A746000315E4944600080283C3204975D1A1809446000305D49446002D00030000A3CC944600A1809446000305849446000500020000A3D0944600E8C5000000833DF094460005742FA1809446002B05849446" +
            "002D00020000A3CC944600A1809446002B05D49446000500030000A3D0944600E88D000000A1E494460085C07407B974502C00FFD1A1809446006689460CA1BC94460089460EA1C0944600894612A18494460066894518A188944600A3907E4200A18C94" +
            "4600833DF0944600017409833DF0944600057505A19894460066A3947E4200833DF0944600077407B9B0A74600FFD15657BE40944600B910000000F3A55F5EC70510944600000000005F5E5D59C3A1D09446002B05CC944600D1E889C1030DCC94460005" +
            "00020000A39494460089C825FFFF0000A39C9446006689460CBBC4944600E8F2010000A1C494460089460EA1C8944600894612A19494460066894518A18C9446003D540B00000F83C8010000C1E005030588944600A3907E4200833DF0944600040F84AD" +
            "01000089E889F289FBB988A32A00FFD1A114944600A3109446008B06A3B09446008B4604A3B49446000FB705947E4200A3D8944600833DF0944600050F846E010000833DF094460003750E0FB705947E420001058C944600C3A1CC944600BBA0944600E8" +
            "49010000A1D0944600BBA8944600E83A01000055570FB70D947E42008B1D907E420089DF85C90F840F0100008B15E494460085D2742A0FB7431283E07FC1E0070FB76B1083E57F09E889C5C1ED0383E0078A80A0A7460084042A0F85D10000000FBF4310" +
            "C1E01005008000002B06C1F8080FBF5312C1E21081C2008000002B5604C1FA0850525189C10FAF0DBC9446000FAF15C094460001D181F9000040FF595A580F8C8900000050520FAF15A09446000FAF05A494460029C281FA000040FF5A587C6D0FAF05AC" +
            "9446000FAF15A894460029D03D000040FF7C568B15E494460085D274240FB7431283E07FC1E0070FB76B1083E57F09E889C5C1ED0383E0078A80A0A7460008042A89F82B0588944600C1E8053D100E0000731639DF740F565189DEB90800000057F3A55F" +
            "595E83C72083C320490F85F1FEFFFF2B3D907E4200C1EF05013D8C9446005F5DC389C1C1E90881E1FF0000008B148D0095460089530483C14081E1FF0000008B148D009546008913C300000000000000000000000102040810204080" },
            new[] { "0x46A7B0",
            "608B158C9446003B15989446000F86D20000008D04D28D048500280000B9D04F2C00FFD185C00F84B9000000A3E094460089C731C0B9000A0000F3ABA1B89446000FBF70020FBF68068B1D907E42008B0D8C9446000FBF43100FBF531229F029EA0FAFC0" +
            "0FAFD201D03DFF0900007605B8FF090000C1E0020305E0944600890783002083C70483C3204975C98B2D8C94460089E9C1E10389FB8B35907E420089F0F3A58B3DE0944600B9000A00008B17890701D083C7044975F489DE8D14AD0000000029D38B038B" +
            "38830020B908000000F3A583C3044D75ECA1E0944600B974502C00FFD161C3" },
            new[] { "0x46A9C0",
            "8B1D109446006BDB27031DE88C4300C3" },
            new[] { "0x46A9D8",
            "8B0D1094460080FC030F94C0C3" },
            new[] { "0x46A9F0",
            "50515289D82B05E88C430031D2B927000000F7F1A3149446005A595881C4300100005D5F5EC3" }
        },
        new[] {   // English (GOG, Steam)
            new[] { "0x46A300",
            "5155565789C589D689DFC7051094460000000000B998A32A00FFD1A114944600A3109446008935B8944600833DF0944600000F84FB0100000FB7460CA3809446000FB74D18890D8494460025FF1F00002D001000007D02F7D8F7D8058030000039C10F86" +
            "CB0100002D80000000A3D4944600813D10944600001900000F83B10100000FB715E47D420081FA540B00000F839E01000089158C94460089159894460089CA01C2D1EA89159094460029C1D1E981C100010000890D949446008B15E07D42008915889446" +
            "008B560E8915BC9446008B56128915C0944600565789FEBF40944600B910000000F3A55F5EB800080000B9404F2C00FFD1A3E494460085C0744C5789C731C0B900020000F3AB5F8B1D889446008B0D9894460085C9742F0FB7431283E07FC1E0070FB753" +
            "1083E27F09D089C2C1EA0383E0078A80A0A746000315E4944600080283C3204975D1A1809446000305D49446002D00030000A3CC944600A1809446000305849446000500020000A3D0944600E8C5000000833DF094460005742FA1809446002B05849446" +
            "002D00020000A3CC944600A1809446002B05D49446000500030000A3D0944600E88D000000A1E494460085C07407B9E44F2C00FFD1A1809446006689460CA1BC94460089460EA1C0944600894612A18494460066894518A188944600A3E07D4200A18C94" +
            "4600833DF0944600017409833DF0944600057505A19894460066A3E47D4200833DF0944600077407B9B0A74600FFD15657BE40944600B910000000F3A55F5EC70510944600000000005F5E5D59C3A1D09446002B05CC944600D1E889C1030DCC94460005" +
            "00020000A39494460089C825FFFF0000A39C9446006689460CBBC4944600E8F2010000A1C494460089460EA1C8944600894612A19494460066894518A18C9446003D540B00000F83C8010000C1E005030588944600A3E07D4200833DF0944600040F84AD" +
            "01000089E889F289FBB998A32A00FFD1A114944600A3109446008B06A3B09446008B4604A3B49446000FB705E47D4200A3D8944600833DF0944600050F846E010000833DF094460003750E0FB705E47D420001058C944600C3A1CC944600BBA0944600E8" +
            "49010000A1D0944600BBA8944600E83A01000055570FB70DE47D42008B1DE07D420089DF85C90F840F0100008B15E494460085D2742A0FB7431283E07FC1E0070FB76B1083E57F09E889C5C1ED0383E0078A80A0A7460084042A0F85D10000000FBF4310" +
            "C1E01005008000002B06C1F8080FBF5312C1E21081C2008000002B5604C1FA0850525189C10FAF0DBC9446000FAF15C094460001D181F9000040FF595A580F8C8900000050520FAF15A09446000FAF05A494460029C281FA000040FF5A587C6D0FAF05AC" +
            "9446000FAF15A894460029D03D000040FF7C568B15E494460085D274240FB7431283E07FC1E0070FB76B1083E57F09E889C5C1ED0383E0078A80A0A7460008042A89F82B0588944600C1E8053D100E0000731639DF740F565189DEB90800000057F3A55F" +
            "595E83C72083C320490F85F1FEFFFF2B3DE07D4200C1EF05013D8C9446005F5DC389C1C1E90881E1FF0000008B148D0095460089530483C14081E1FF0000008B148D009546008913C300000000000000000000000102040810204080" },
            new[] { "0x46A7B0",
            "608B158C9446003B15989446000F86D20000008D04D28D048500280000B9404F2C00FFD185C00F84B9000000A3E094460089C731C0B9000A0000F3ABA1B89446000FBF70020FBF68068B1DE07D42008B0D8C9446000FBF43100FBF531229F029EA0FAFC0" +
            "0FAFD201D03DFF0900007605B8FF090000C1E0020305E0944600890783002083C70483C3204975C98B2D8C94460089E9C1E10389FB8B35E07D420089F0F3A58B3DE0944600B9000A00008B17890701D083C7044975F489DE8D14AD0000000029D38B038B" +
            "38830020B908000000F3A583C3044D75ECA1E0944600B9E44F2C00FFD161C3" },
            new[] { "0x46A9C0",
            "8B1D109446006BDB27031D388C4300C3" },
            new[] { "0x46A9D8",
            "8B0D1094460080FC030F94C0C3" },
            new[] { "0x46A9F0",
            "50515289D82B05388C430031D2B927000000F7F1A3149446005A595881C4300100005D5F5EC3" }
        },
    };
    static readonly string EDGE_SINTAB =
        "0000000048060000900C0000D512000018190000561F000090250000C42B0000F131000017380000343E000047440000504A00004D5000003E560000225C0000F8610000BE670000746D00001A730000AD7800002F7E00009C830000F68800003A8E0000" +
        "6893000080980000809D000068A2000036A70000EBAB000086B0000005B5000068B90000AFBD0000D8C10000E4C50000D1C900009FCD00004DD10000DBD4000048D8000094DB0000BEDE0000C6E10000AAE400006CE700000AEA000083EC0000D9EE0000" +
        "09F1000014F30000FAF40000BAF6000054F80000C8F9000015FB00003BFC00003BFD000013FE0000C4FE00004EFF0000B1FF0000ECFF000000000100ECFF0000B1FF00004EFF0000C4FE000013FE00003BFD00003BFC000015FB0000C8F9000054F80000" +
        "BAF60000FAF4000014F3000009F10000D9EE000083EC00000AEA00006CE70000AAE40000C6E10000BEDE000094DB000048D80000DBD400004DD100009FCD0000D1C90000E4C50000D8C10000AFBD000068B9000005B5000086B00000EBAB000036A70000" +
        "68A20000809D000080980000689300003A8E0000F68800009C8300002F7E0000AD7800001A730000746D0000BE670000F8610000225C00003E5600004D500000504A000047440000343E000017380000F1310000C42B000090250000561F000018190000" +
        "D5120000900C00004806000000000000B8F9FFFF70F3FFFF2BEDFFFFE8E6FFFFAAE0FFFF70DAFFFF3CD4FFFF0FCEFFFFE9C7FFFFCCC1FFFFB9BBFFFFB0B5FFFFB3AFFFFFC2A9FFFFDEA3FFFF089EFFFF4298FFFF8C92FFFFE68CFFFF5387FFFFD181FFFF" +
        "647CFFFF0A77FFFFC671FFFF986CFFFF8067FFFF8062FFFF985DFFFFCA58FFFF1554FFFF7A4FFFFFFB4AFFFF9846FFFF5142FFFF283EFFFF1C3AFFFF2F36FFFF6132FFFFB32EFFFF252BFFFFB827FFFF6C24FFFF4221FFFF3A1EFFFF561BFFFF9418FFFF" +
        "F615FFFF7D13FFFF2711FFFFF70EFFFFEC0CFFFF060BFFFF4609FFFFAC07FFFF3806FFFFEB04FFFFC503FFFFC502FFFFED01FFFF3C01FFFFB200FFFF4F00FFFF1400FFFF0000FFFF1400FFFF4F00FFFFB200FFFF3C01FFFFED01FFFFC502FFFFC503FFFF" +
        "EB04FFFF3806FFFFAC07FFFF4609FFFF060BFFFFEC0CFFFFF70EFFFF2711FFFF7D13FFFFF615FFFF9418FFFF561BFFFF3A1EFFFF4221FFFF6C24FFFFB827FFFF252BFFFFB32EFFFF6132FFFF2F36FFFF1C3AFFFF283EFFFF5142FFFF9846FFFFFB4AFFFF" +
        "7A4FFFFF1554FFFFCA58FFFF985DFFFF8062FFFF8067FFFF986CFFFFC671FFFF0A77FFFF647CFFFFD181FFFF5387FFFFE68CFFFF8C92FFFF4298FFFF089EFFFFDEA3FFFFC2A9FFFFB3AFFFFFB0B5FFFFB9BBFFFFCCC1FFFFE9C7FFFF0FCEFFFF3CD4FFFF" +
        "70DAFFFFAAE0FFFFE8E6FFFF2BEDFFFF70F3FFFFB8F9FFFF";
    // vertex numbering (3 hooks), vertex buffer 4608 -> 8192 entries, then the call to the builder
    static readonly string[][][] EDGE_HOOKS = {
        new[] {
            new[] { "0x2AE01B", "8B1DE88C4300", "E8A0C91B0090" },
            new[] { "0x2AE033", "31C980FC030F94C0", "E8A0C91B00909090" },
            new[] { "0x2AF4B9", "81C4300100005D5F5EC3", "E932B51B009090909090" },
            new[] { "0x2ADEFF", "B800BE0200", "B800E00400" },
            new[] { "0x29E2F0", "E893C00000", "E80BC01C00" }
        },
        new[] {
            new[] { "0x2AE02B", "8B1D388C4300", "E890C91B0090" },
            new[] { "0x2AE043", "31C980FC030F94C0", "E890C91B00909090" },
            new[] { "0x2AF4C9", "81C4300100005D5F5EC3", "E922B51B009090909090" },
            new[] { "0x2ADF0F", "B800BE0200", "B800E00400" },
            new[] { "0x29E300", "E893C00000", "E8FBBF1C00" }
        },
    };
    static bool OptEdge = true;                     // ini edge_objects
    static int edgeState = 0;                       // 1 on, -1 off or unavailable

    static void TryEdge(int lang)
    {
        edgeState = -1;
        if (!OptEdge) return;
        foreach (string[] h in EDGE_HOOKS[lang])
        {
            byte[] cur = Read(Convert.ToUInt32(h[0], 16), h[1].Length / 2);
            if (!Same(cur, Hex(h[1])) && !Same(cur, Hex(h[2]))) { Say("Edge objects unavailable: unexpected game code", 300, 300); return; }
        }
        foreach (string[] c in EDGE_CAVES[lang])
        {
            uint at = Convert.ToUInt32(c[0], 16); byte[] code = Hex(c[1]), cur = Read(at, code.Length);
            bool free = true;
            foreach (byte x in cur) if (x != 0) { free = false; break; }
            if (!free && !Same(cur, code)) { Say("Edge objects unavailable: its memory area is not free", 300, 300); return; }
        }
        Write(EDGE_SIN, Hex(EDGE_SINTAB));
        WriteInt(EDGE_MODE, 2);
        foreach (string[] c in EDGE_CAVES[lang]) Write(Convert.ToUInt32(c[0], 16), Hex(c[1]));   // code first, then the calls
        foreach (string[] h in EDGE_HOOKS[lang]) Write(Convert.ToUInt32(h[0], 16), Hex(h[2]));
        edgeState = 1;
    }

    static int FovDegrees() { int d; return OptFov > 0 && int.TryParse(FOV_NAMES[OptFov], out d) ? d : 0; }
    static DateTime fovSince = DateTime.MinValue;   // first look at a game whose pool is not there yet
    static double FOV_WAIT = 20;                    // seconds

    static void TryFov()
    {
        bool wide = WideActive(), trueWide = TrueWideActive();
        if (trueWide && hdState == 0) return;      // true 16:9 needs the HD view: wait for it
        // Found right at start-up, the game has not allocated its pool yet (it does about 5 seconds in, at the default
        // CPU speed): wait for it like the other code patches, instead of "unavailable" for the whole session. An
        // executable that was never prepared stays that way: said after a while.
        if (!FreeAreaReady())
        {
            if (fovSince == DateTime.MinValue) fovSince = DateTime.UtcNow;
            if ((DateTime.UtcNow - fovSince).TotalSeconds < FOV_WAIT) return;
        }
        if (hdState != 1) trueWide = false;
        fovState = -1; wideHooks = false;
        int deg = FovDegrees();
        if (deg == 0 && !wide && !trueWide) return;
        // GAME in stretched 16:9 = the view widened x4/3 as before (100.9 deg); in true 16:9 the HD view is simply
        // wider than the cockpit window, the centre keeps the chosen field of view
        double k = deg > 0 ? 1 / (1.1 * Math.Tan(deg * Math.PI / 360)) : (wide ? 0.75 : 1);
        for (int lang = 0; lang < 2; lang++)
        {
            if (lang == 1 ? ReadUInt(HdPayloadEn.PoolVar) != HdPayloadEn.PoolBase : ReadUInt(HdPayloadFr.PoolVar) != HdPayloadFr.PoolBase)
                continue;                                                    // __FF.EXE not prepared (24 KB)
            byte[] code = Hex(FOV_CODE[lang]);
            byte[] h = Read(FOV_HOOK[lang], 7), c = Read(FOV_CAVE + 0x10, code.Length);
            bool free = true;
            foreach (byte x in c) if (x != 0) { free = false; break; }
            if (!(Same(h, FOV_HOOK_OLD) || Same(h, FOV_HOOK_NEW[lang]) || Same(h, TRUE_A_NEW[lang])) || !(free || Same(c, code))) continue;
            byte[] hb = Read(WIDE_HOOK_B[lang], 5), hc = Read(WIDE_HOOK_C[lang], 5);
            bool wideOk = wide && (Same(hb, WIDE_B_OLD) || Same(hb, WIDE_B_NEW[lang])) && (Same(hc, WIDE_C_OLD[lang]) || Same(hc, WIDE_C_NEW[lang]));
            if (wide && !wideOk) { if (deg == 0) return; k /= 0.75; }   // 16:9 left to the old way: plain field of view
            bool trueOk = trueWide && (Same(hb, WIDE_B_OLD) || Same(hb, TRUE_B_NEW[lang])) && (Same(hc, WIDE_C_OLD[lang]) || Same(hc, TRUE_C_NEW[lang]));
            if (trueOk)
            {
                byte[] tc = Read(TRUE_A, (int)(TRUE_B - TRUE_A) + TRUE_B_CODE[lang].Length / 2);   // 0x46A200-0x46A2AB only: the descrambler fix follows
                bool tfree = true;
                foreach (byte x in tc) if (x != 0) { tfree = false; break; }
                trueOk = tfree || Same(Read(TRUE_A, TRUE_A_CODE[lang].Length / 2), Hex(TRUE_A_CODE[lang]));
            }
            // HUD stretched: the cockpit window is 848/640 wider on screen and shows that much more of the 3D, the
            // chosen field of view is the window's (GAME stays the game's zoom: 100.6 deg across, like STRETCHED)
            if (trueOk && deg > 0 && OptWideHud) k *= 848.0 / 640;
            byte[] data = new byte[16];
            BitConverter.GetBytes((int)Math.Round(65536 * (wideOk || trueOk ? k : (deg > 0 ? k : 1)))).CopyTo(data, 0);
            BitConverter.GetBytes(wideOk ? 0x15555 : 0x10000).CopyTo(data, 4);
            BitConverter.GetBytes(wideOk ? 0xC000 : 0x10000).CopyTo(data, 8);
            Write(FOV_CAVE, data);
            Write(FOV_CAVE + 0x10, code);           // the code first, then the call to it
            if (trueOk) Write(TRUE_A, Hex(TRUE_A_CODE[lang]));
            Write(FOV_HOOK[lang], trueOk ? TRUE_A_NEW[lang] : FOV_HOOK_NEW[lang]);
            if (wideOk) { Write(WIDE_HOOK_B[lang], WIDE_B_NEW[lang]); Write(WIDE_HOOK_C[lang], WIDE_C_NEW[lang]); wideHooks = true; }
            if (trueOk)
            {
                // the 3D library's pixel ratio stays the game's: its horizontal object scale is half-width x
                // (height x ratio / width), the canvas width cancels out, so objects already match the terrain
                Write(TRUE_B, Hex(TRUE_B_CODE[lang]));   // before the call to it
                Write(WIDE_HOOK_B[lang], TRUE_B_NEW[lang]);
            }
            if (wideOk)
            {   // the old way may already have changed the global pixel ratio: back to stock, the hooks do it now
                uint rp = ReadUInt(aRatioRef);
                foreach (uint ra in (rp > 0x1000 && rp + 4 < regStart + regSize - guestBase) ? new[] { aRatio, rp } : new[] { aRatio })
                {
                    int v = ReadInt(ra);
                    for (int r = 0; r < 2; r++) if (v == (int)(RATIO_STOCK[r] * WIDE)) WriteInt(ra, RATIO_STOCK[r]);
                }
            }
            byte[] wc = Hex(WEDGE_CODE[lang]), w = Read(WEDGE_HOOK[lang], 5), wcur = Read(WEDGE_CAVE, wc.Length);
            bool wfree = true;
            foreach (byte x in wcur) if (x != 0) { wfree = false; break; }
            if ((Same(w, WEDGE_OLD) || Same(w, WEDGE_NEW[lang])) && (wfree || Same(wcur, wc)))
            {
                Write(WEDGE_CAVE, wc);
                Write(WEDGE_HOOK[lang], WEDGE_NEW[lang]);
            }
            fovState = 1;
            if (deg > 0 || wide || trueWide) TryEdge(lang);
            Say("Field of view " + (deg > 0 ? deg + " degrees" : (wide ? "100.9 degrees (16:9)" : "84.5 degrees")) + (wideHooks ? ", 16:9 camera" : "") +
                (trueOk ? ", true 16:9" : trueWide ? ", true 16:9 UNAVAILABLE (its memory area is not free)" : "") + (edgeState == 1 ? ", edge objects" : "") + " (the game: 84.5)", 0);
            return;
        }
        Say("Field of view unavailable: start the game from this tool (it prepares __FF.EXE)", 300, 300);
    }

    // the far smooth ground brings more trees than the game has room for: not without the trees fix (TN+ opened on a game that
    // has already shown a mission, or an unknown one)
    static bool FarSmooth { get { return farTerrain && propsState >= 0; } }
    static int SmoothCells()
    {
        int n = FarSmooth ? SMOOTH_FAR[OptDetail] : SMOOTH_TO[OptDetail];
        if (OptSmoothCells > 0) n = Math.Min(OptSmoothCells, FarSmooth ? 48 : 24);
        else if (adaptCells > 0) n = Math.Min(n, adaptCells);
        return n;
    }

    // Small frame counter top right: the 3D frames of the last half second, in the palette colour closest to a light green (the
    // palette changes in infrared). Drawn by the HD code (hd720.py, fps_counter.py), or without the HD by TryCounter's routine.
    static bool OptFpsCounter = true;               // ini fps_counter
    static double fpsT = -1;
    static int fpsFrames = 0;
    static bool fpsTurn = false;
    static void FpsCounter(double now)
    {
        bool low = counterState == 1 && hdState != 1;
        uint value = low ? CounterLow.At[counterLang][0] : hdState == 1 ? HdPayload.FpsValue : 0, count = low ? value + 4 : HdPayload.Frames;
        if (value == 0) return;
        if (!OptFpsCounter) { if (fpsT >= 0) { WriteInt(value, 0); fpsT = -1; } return; }
        int frames = ReadInt(count);
        if (fpsT < 0 || now - fpsT > 2.0) { fpsT = now; fpsFrames = frames; return; }
        if (now - fpsT < 0.5) return;
        double fps = (frames - fpsFrames) / (now - fpsT);
        fpsT = now; fpsFrames = frames;
        byte[] pal = Read((low ? counterLang == 0 : HdPayload.English) ? 0x44AE90u : 0x44AF40u, 768);
        if (pal == null) return;
        int best = 1, bd = int.MaxValue;
        for (int i = 1; i < 256; i++)
        {
            int dr = pal[3 * i] - 96, dg = pal[3 * i + 1] - 255, db = pal[3 * i + 2] - 96, dd = dr * dr + dg * dg + db * db;
            if (dd < bd) { bd = dd; best = i; }
        }
        int n = fps >= 1 ? (int)Math.Round(Math.Min(fps, 999)) : 0;
        if (low)
        {   // number, turn, colour in one word: another word each time, so that corner of the screen is copied again
            fpsTurn = !fpsTurn;
            WriteInt(value, n == 0 ? 0 : n | (fpsTurn ? 1 << 16 : 0) | best << 24);
            return;
        }
        Write(HdPayload.FpsColour, new byte[] { (byte)best });
        WriteInt(value, n);
    }

    // The counter without the HD, 320x400 and 320x200 (tools/fps_counter.py): two calls of the game go through a routine of ours, which
    // lies in one of the game's that nothing calls: no prepared executable needed, so the display Original has it too. At the menu,
    // before the first mission (DOSBox has translated none of it yet), all of it or nothing. The demos: another program, nothing.
    internal static int counterState = 0;                    // 0 to do, 1 in place, -1 not in this game
    internal static int counterLang = 0;                     // 0 English, 1 French
    static int counterTries = 0;
    static void TryCounter()
    {
        if (OptHD && hdState != -1) return;                 // the HD has its own; when it cannot go in, this one takes over
        for (int l = 0; l < CounterLow.At.Length; l++)
        {
            uint[] at = CounterLow.At[l];
            byte[] room = Hex(CounterLow.New[l][0]), cur = Read(at[0], room.Length), a = Read(at[1], CounterLow.Old[0].Length / 2), b = Read(at[2], CounterLow.Old[1].Length / 2);
            if (cur == null || a == null || b == null) return;
            if (Same(a, Hex(CounterLow.New[l][1])) && Same(b, Hex(CounterLow.New[l][2])))
            {   // TN+ started again on the same game
                for (int i = 0; i < CounterLow.Vars; i++) cur[i] = room[i];
                counterState = Same(cur, room) ? 1 : -1; counterLang = l;
                if (counterState == 1) { WriteInt(at[0], 0); fpsT = -1; }
                return;
            }
            if (!Same(a, Hex(CounterLow.Old[0])) || !Same(b, Hex(CounterLow.Old[1])) || Sha256(cur) != CounterLow.RoomSum[l]) continue;
            if (ReadUInt(l == 0 ? HdPayloadEn.PoolVar : HdPayloadFr.PoolVar) == 0) return;       // the game is still starting
            counterState = -1; counterLang = l; fpsT = -1;
            if (ReadUInt(l == 0 ? HdPayloadEn.PoolMax : HdPayloadFr.PoolMax) != 0)
            {
                if (OptFpsCounter) Say("Frame counter unavailable: a mission already ran in this game", 0);
                return;
            }
            for (int i = 0; i < at.Length; i++) Write(at[i], Hex(CounterLow.New[l][i]));          // the routine first, then the calls to it
            counterState = 1;
            return;
        }
        if (++counterTries >= 20) counterState = -1;        // (just loaded: DOS/4GW may still be relocating it)
    }

    // Speed fixes of the HD 1280x720 code (tools/speed_fix.py): written by the game itself at its first 3D frame, each
    // group after checking the game's own bytes. Off: the done flag is set before that frame, so nothing is written.
    static bool OptSpeedFix = true;                 // ini speed_fixes
    static bool speedSaid = false;
    static void SpeedFixReport()
    {
        if (speedSaid || HdPayload.SpeedDone == 0 || hdState != 1 || !OptSpeedFix) return;
        if (ReadInt(HdPayload.SpeedDone) == 0) return;
        uint on = ReadUInt(HdPayload.SpeedOn), bad = ReadUInt(HdPayload.SpeedBad);
        if (on == 0 && bad == 0) return;
        speedSaid = true;
        int n = HdPayload.SpeedNames.Length, k = 0;
        var off = new List<string>();
        for (int i = 0; i < n; i++)
            if ((on >> i & 1) != 0) k++;
            else if ((HdPayload.SpeedOptional >> i & 1) == 0) off.Add(HdPayload.SpeedNames[i]);
        if (off.Count == 0) Say("Speed fixes ON (" + k + " of " + n + ")", 0);
        else Say("Speed fixes: " + k + " of " + n + " on, unexpected game code for " + string.Join(", ", off.ToArray()), 300, 300);
    }

    // Speed fixes of the 640x400 and 848x480 HD code (tools/speed_wide.py): the 1280x720 groups that need
    // nothing of the 720 code. TN+ checks each group's bytes here and hands it over as a
    // list of writes (address, length, bytes..., 0) in the HD buffer; the game copies it at the start of its next 3D
    // frame (gcopy in the HD code), so DOSBox drops what it had translated from those bytes. One group at a time, each
    // checked once copied. Off (speed_fixes = 0): nothing is handed over.
    static int swGroup = 0, swOn = 0;               // next group, groups in place
    static bool swPending = false, swSaid = false;
    static double swSince = 0;
    // Terra Nova Uplink shows the missions itself and keeps the game's own window hidden: what the game may leave out
    // while nobody looks at it (ini unseen, off by default; true 16:9 848x480 only, the display Uplink runs it in).
    // 1: that window is not filled (flush in tools/hd_mod.py). By itself it changes nothing: Uplink's bridge says
    // "nobody looks" by moving a date a second ahead of the game's clock (Until), again and again, so that everything
    // comes back by itself when it stops, and it reads here (UNSEEN_MARK) that this TN+ knows the word.
    // 2: nor is the 3D view painted (TryNoDraw below); that part is only said once its code is in the game.
    static int OptUnseen = 0;
    const int UNSEEN_MARK = 0x4E550000, UNSEEN_WINDOW = 64;      // "UN" in the word's high half
    static void SetUnseen()
    {
        if (HdPayload.Unseen == 0 || hdState != 1) return;
        WriteInt(HdPayload.Unseen, UNSEEN_MARK | (OptUnseen > 0 ? UNSEEN_WINDOW : 0) | (OptUnseen > 1 && noDrawState == 1 ? NoDraw.View : 0));
    }

    // unseen = 2: the 3D view goes without its pixels too (tools/nodraw.py): the game works its whole view out as always
    // and only the filling is left out. The module takes the place of one call, put in after the speed fixes, whose place
    // in the HD buffer it takes over; of the two calls that open a question or "Paused": the game draws nothing while
    // those are up, so it draws one whole picture first; of the one that says how far the hills are walked: for nobody
    // no further than the game looks for units and trees; and of the three that draw a shot's streak and its trail, which
    // count the game's turns: the same length in turns shorter than 16 ms. All of them together, or none.
    static int noDrawState = 0;                     // 0 to do, 1 in place, -1 unavailable
    static bool noDrawPending = false;

    // Only where hits, walking, the jump jets and the armour go by the clock (ini hit_fix, phys_fix, jets): the game makes
    // up to twice as many turns when nothing is painted. Without one of them, the window alone, as with unseen = 1.
    static bool AllByTheClock() { return hitFixState == 1 && physFixState == 1 && jetsState == 1 && clockFixState == 1; }

    static void TryNoDraw()
    {
        if (OptUnseen < 2 || noDrawState != 0 || hdState != 1 || !AllByTheClock()) return;
        if (HdPayload.Unseen == 0) { noDrawState = -1; Say("No-picture mode: only in the 848x480 display", 300, 300); return; }
        if (OptSpeedFix && !swSaid) return;                         // the speed fixes still use that place
        uint x = ReadUInt(HdPayload.XCode);
        if (x == 0 || ReadUInt(HdPayload.SpeedList) != 0) return;   // no HD buffer yet, or a list still to be copied
        int L = HdPayload.English ? 0 : 1, there = 0, before = 0;
        uint page = (x + 0xFFF) & ~0xFFFu, P = page + (uint)NoDraw.Off;
        var list = new System.IO.MemoryStream();
        for (int i = 0; i < NoDraw.Call[L].Length; i++)
        {
            uint at = NoDraw.Call[L][i];
            byte[] cur = Read(at, 5), want = NearCall(at, P + (uint)NoDraw.Ours[i]);
            if (cur == null) return;
            if (Same(cur, want)) there++;
            if (Same(cur, NearCall(at, NoDraw.Goal[L][i]))) before++;
            list.Write(BitConverter.GetBytes(at), 0, 4); list.Write(BitConverter.GetBytes(5), 0, 4); list.Write(want, 0, 5);
        }
        if (there == NoDraw.Call[L].Length) { noDrawState = 1; SetUnseen(); Say("No-picture mode ready", 0); return; }
        bool ok = before == NoDraw.Call[L].Length && !noDrawPending;
        for (int i = 0; ok && i < NoDraw.Known[L].Length; i += 2) { byte[] k = Read(NoDraw.Known[L][i], 1); ok = k != null && k[0] == (byte)NoDraw.Known[L][i + 1]; }
        if (!ok) { noDrawState = -1; Say("No-picture mode unavailable: unexpected game code", 300, 300); return; }
        byte[] code = Hex(NoDraw.Code[L]);
        BitConverter.GetBytes((int)(NoDraw.Goal[L][0] - (P + (uint)NoDraw.Rel[L] + 4))).CopyTo(code, NoDraw.Rel[L]);
        Write(P, code);
        list.Write(new byte[4], 0, 4);
        byte[] b = list.ToArray();
        Write(page + (uint)NoDraw.List, b);
        if (!Same(Read(P, code.Length), code) || !Same(Read(page + (uint)NoDraw.List, b.Length), b)) return;
        noDrawPending = true;
        WriteInt(HdPayload.SpeedList, (int)(page + (uint)NoDraw.List));   // the game copies it when its next 3D frame starts
    }

    static byte[] NearCall(uint at, uint to)
    {
        byte[] b = new byte[5]; b[0] = 0xE8;
        BitConverter.GetBytes((int)(to - at - 5)).CopyTo(b, 1);
        return b;
    }

    static void SpeedWideReset() { swGroup = swOn = 0; swPending = swSaid = false; }
    static void TrySpeedWide(double now)
    {
        uint listAt = lowState == 1 ? LowScreen.GpList : hdState == 1 ? HdPayload.SpeedList : 0;
        if (swSaid || listAt == 0 || !OptSpeedFix) return;
        int L = HdPayload.English ? 0 : 1, n = SpeedWide.Names.Length;
        uint x = ReadUInt(HdPayload.XCode);
        if (x == 0) return;                                         // no HD buffer yet
        uint buf = lowState == 1 ? LowScreen.List : ((x + 0xFFF) & ~0xFFFu) + 0x1800;    // free in this mode (the 720 module's place), 2 KB
        for (int guard = 0; guard < 64 && swGroup < n; guard++)
        {
            uint[] at = SpeedWide.At[L][swGroup];
            byte[][] old = new byte[at.Length][], nw = new byte[at.Length][], mask = new byte[at.Length][], cur = new byte[at.Length][];
            bool notNew = false, notOld = false;
            for (int r = 0; r < at.Length; r++)
            {
                old[r] = Hex(SpeedWide.Old[L][swGroup][r]); nw[r] = Hex(SpeedWide.New[L][swGroup][r]); mask[r] = Hex(SpeedWide.Mask[L][swGroup][r]);
                cur[r] = Read(at[r], nw[r].Length);
                if (cur[r] == null) return;
                foreach (uint m in SpeedWide.MmAt[L])                // the filler's transparency byte: as its set-up left it
                    if (m >= at[r] && m < at[r] + nw[r].Length)
                    {
                        byte[] f = Read(SpeedWide.MmFrom[L], 1);
                        if (f == null) return;
                        nw[r][m - at[r]] = (byte)(f[0] == 0x74 ? 1 : 0);
                        mask[r][m - at[r]] = (byte)((mask[r][m - at[r]] & ~4) | 8);   // (it changes as the game runs: never rechecked)
                    }
                for (int k = 0; k < nw[r].Length; k++)
                {
                    if ((mask[r][k] & 1) != 0 && cur[r][k] != old[r][k]) notOld = true;
                    if ((mask[r][k] & 4) != 0 && cur[r][k] != nw[r][k]) notNew = true;
                }
            }
            if (swPending)
            {
                if (ReadUInt(listAt) != 0) return;     // not copied yet (no 3D frame since)
                swPending = false;
                bool there = true;
                for (int r = 0; r < at.Length; r++)
                    for (int k = 0; k < nw[r].Length; k++)
                        if ((mask[r][k] & 2) != 0 && (mask[r][k] & 8) == 0 && cur[r][k] != nw[r][k]) there = false;
                if (there) swOn |= 1 << swGroup;
                swGroup++;
                continue;
            }
            if (!notNew) { swOn |= 1 << swGroup; swGroup++; continue; }   // already in place
            if (notOld) { swGroup++; continue; }                            // not the code we know: left alone
            if (ReadUInt(listAt) != 0) return;
            var list = new System.IO.MemoryStream();
            for (int r = 0; r < at.Length; r++)
                for (int k = 0; k < nw[r].Length; )
                {
                    if ((mask[r][k] & 2) == 0) { k++; continue; }
                    int e = k;
                    while (e < nw[r].Length && (mask[r][e] & 2) != 0) e++;
                    list.Write(BitConverter.GetBytes(at[r] + (uint)k), 0, 4); list.Write(BitConverter.GetBytes(e - k), 0, 4);
                    list.Write(nw[r], k, e - k);
                    k = e;
                }
            list.Write(new byte[4], 0, 4);
            byte[] b = list.ToArray();
            if (b.Length > 0x800) { swGroup++; continue; }
            Write(buf, b);
            if (!Same(Read(buf, b.Length), b)) return;
            WriteInt(listAt, (int)buf);
            swPending = true; swSince = now;
            return;
        }
        if (swGroup < n) return;
        swSaid = true;
        int on = 0;
        var off = new List<string>();
        for (int i = 0; i < n; i++)
            if ((swOn >> i & 1) != 0) on++;
            else if ((SpeedWide.Optional >> i & 1) == 0) off.Add(SpeedWide.Names[i]);
        if (off.Count == 0) Say("Speed fixes ON (" + on + " of " + n + ")", 0);
        else Say("Speed fixes: " + on + " of " + n + " on, unexpected game code for " + string.Join(", ", off.ToArray()), 300, 300);
    }

    static void AdaptTerrain(double now)
    {
        if (OptTerrainFps <= 0 || OptSmoothCells > 0 || OptDetail != 2 || !FarSmooth || smoothState != 1 || hdState != 1 || !haveDetail)
            return;
        if (ringGuardState != 1) return;                // a shorter ring written while the game draws: only with the guard
        int max = SMOOTH_FAR[2], min = SMOOTH_TO[2], cur = adaptCells > 0 ? adaptCells : max;
        AdaptMeasure(now, cur, min, max);
        if (adaptDir == 0 || now < adaptStepAt || cur + adaptDir < min || cur + adaptDir > max) return;
        adaptCells = cur + adaptDir;
        adaptStepAt = now + adaptPace;
        if (adaptDir > 0) adaptGrewAt = now;
        FixDetail(DETAIL_RINGS[OptDetail]);
    }

    // once a second: which way the ring goes until the next measure (adaptDir), and how fast
    static void AdaptMeasure(double now, int cur, int min, int max)
    {
        int frames = ReadInt(HdPayload.Frames);
        if (adaptT < 0 || now - adaptT > 3.0) { adaptT = now; adaptFrames = frames; adaptDir = 0; return; }   // (re)start the window
        if (now - adaptT < 1.0) return;
        double fps = (frames - adaptFrames) / (now - adaptT);
        adaptT = now; adaptFrames = frames;
        adaptDir = 0;
        if (fps < 5) { adaptGood = 0; return; }         // menus, pause
        // (unseen = 2: unpainted pictures come far faster, over 200 a second standing still, and say nothing of what the
        // ground costs once it is painted again: it may get shorter, never longer)
        adaptGood = OptUnseen < 2 && fps * 0.8 > OptTerrainFps + 2 ? adaptGood + 1 : 0;
        if (adaptGrewAt >= 0 && now - adaptGrewAt >= 60) adaptWait = 10;              // the last growth held
        if (fps < OptTerrainFps - 2 && cur > min)
        {
            adaptDir = -1;
            adaptPace = fps < OptTerrainFps * 0.75 ? 0.25 : 0.5;
            if (adaptGrewAt >= 0 && now - adaptGrewAt < 30) adaptWait = Math.Min(160, adaptWait * 2);
            adaptGrewAt = -1;
            adaptNoGrow = now + adaptWait;
        }
        else if (adaptGood >= 3 && now >= adaptNoGrow && cur < max) { adaptDir = 1; adaptPace = 1; }
    }

    // Terrain crash guard. The game draws each cell of its list of polygon cells with the routine of the cell's ring
    // type, and the far rings (type 0) have none: a cell listed in one of them is a call to address 0 and the game is
    // gone (DOSBox's log: "Illegal read from ..., CS:IP 180:11" then "ABORT: CALL:Descriptor type 0x13 unsupported").
    // By itself the game never lists one. It takes how far the list goes from a copy of the camera made when the frame
    // starts, and each cell's ring from the camera itself: a shorter polygon ring written there in between (FixDetail
    // when SHARPER adapts to the frame rate, about one such write in a few hundred lands there) leaves the cells past
    // its new end in the first far ring. Those are whole polygon cells, so the empty entry of type 0 is given the
    // polygons' routine (type 2): they are drawn as they would have been, and the next frame has the new end.
    // The table is found with the drawing loops (RING_SIG); where it is not, the ring is not adapted (AdaptTerrain).
    //
    // Steady ground (HD 1280x720, ini steady_ground). The game draws the ground textures in true perspective only in ring type 1
    // (up to 4 cells around the player); past it type 2's routine bends them, and at every cell he walks a whole arc of
    // cells changes routine: the ground jumped along a circle around him, by up to 30 pixels in 1280x720. With types 0
    // and 2 given type 1's routine there is no such line any more, in the cockpit cameras either. Same arguments, same
    // triangles, more work per pixel: with the game's routine alone about a fifth of the frame rate, with ours (TryGroundFast, 1280x720
    // only) nothing (mission 37). So not in the other displays. It stays as it is until the game is started again.
    static bool OptSteadyGround = true;             // ini steady_ground
    static bool haveRingDraw;
    static uint aRingDraw;                          // the drawing routines by ring type
    static int ringGuardState = 0;                  // 0 to do, 1 in place, -1 unavailable
    static void TryRingGuard()
    {
        ringGuardState = -1;
        if (!haveRingDraw) return;
        byte[] t = Read(aRingDraw, 12);
        uint none = BitConverter.ToUInt32(t, 0), near = BitConverter.ToUInt32(t, 4), poly = BitConverter.ToUInt32(t, 8);
        groundEntry = 0;
        if (none == poly && GroundIsAt(none))                               // TN+ started again: the ground's own drawer is there
        {
            if (near != none) { near = none; WriteInt(aRingDraw + 4, (int)near); }
            groundEntry = near;
        }
        if ((none != 0 && none != poly) || near == 0 || poly == 0 || !Inside(near, 16) || !Inside(poly, 16) || Math.Abs((long)poly - near) > 0x2000) return;
        bool steady = OptSteadyGround && OptHd720 && TrueWideActive();
        if (steady && near == poly && none == 0 && SigAt(GroundFast.SigNear, near - GroundFast.FarAt) != null) near -= GroundFast.FarAt;    // perspective off in the game's options
        uint far = steady ? near : poly;
        if (none != far || poly != far)                                     // else already in place
        {
            t = new byte[12];
            BitConverter.GetBytes(far).CopyTo(t, 0); BitConverter.GetBytes(near).CopyTo(t, 4); BitConverter.GetBytes(far).CopyTo(t, 8);
            Write(aRingDraw, t);
            if (!Same(Read(aRingDraw, 12), t)) return;
        }
        ringGuardState = 1;
        if (steady) Say("Steady ground: its textures in true perspective at every distance", 0);
    }

    static void TrySmooth()
    {
        // prepared exe: map shift "shl ebx,7" at the first key of the quad builder
        farTerrain = false;
        for (int lang = 0; lang < 2; lang++)
            if (Same(Read(TERRAIN_SHIFT[lang], 3), new byte[] { 0xC1, 0xE3, 0x07 })) farTerrain = true;
        if (farTerrain)
        {
            smoothState = 1;
            Say("Smooth terrain up to " + SmoothCells() + " cells (the game: 12)", 0);
            return;
        }
        for (int lang = 0; lang < 2; lang++)
        {
            bool ok = true;
            for (int i = 0; i < 3 && ok; i++)
            {
                byte[] cur = Read(SMOOTH_AT[lang][i], 4);
                ok = Same(cur, SMOOTH_OLD[i]) || Same(cur, SMOOTH_NEW[i]);
            }
            if (!ok) continue;
            for (int i = 0; i < 3; i++) Write(SMOOTH_AT[lang][i], SMOOTH_NEW[i]);
            smoothState = 1;
            Say("Smooth terrain up to " + SmoothCells() + " cells (the game: 12)", 0);
            return;
        }
        smoothState = -1;
        Say("Smooth terrain unavailable: unsupported game version", 300, 300);
    }
    // fog radius (0 = the game's own weather value). MAX (600, no fog in sight) was dropped: the edge of the map
    // showed, which breaks the picture; an old ini's MAX is read as FAR.
    static readonly int[] DIST_R = { 0, 180 };

    // ------------------------------------------------------------------ game constants
    const int PITCH_MIN = -7187, PITCH_MAX = 6127;  // the game's own head pitch limits
    const double CENTRE_Y = 0.36;                   // centre of the 3D view = 36% of the cursor frame
    const int NUDGE = 32;                           // activation test heading offset (camera ignores < 16)
    const double BLIND = 1.5;                       // turned but camera frozen this long -> not in 3D view
    const int PHYS_SCALE = 6 * 65536;               // physics state: x6, 16.16 fixed point
    const double MAP_MIN = 8, MAP_MAX = 504;        // noclip limits (the terrain is 512 wide)
    const double WIDE = 0.75;                       // (4/3) / (16/9)
    static readonly int[] RATIO_STOCK = { 39321, 78643 };   // 0.6 (320x400) and 1.2 (320x200), 16.16

    // ------------------------------------------------------------------ signatures
    // "(....)" = captured absolute address, "...." = wildcard. Literal bytes are hex.
    static readonly Dictionary<string, string> SIGS = new Dictionary<string, string> {
        // camera update from the player: player id, object table, head yaw, camera heading, head pitch, camera pitch
        { "camera",   "8b15 (....) c1fa10 8d04d500000000 01d0 c1e002 01d0 05 (....) 668b15 (....) 668b401b 01d0 66a3 (....) 66a1 (....) 66a3 (....)" },
        // checkHazingOffset: fog table copy, fog table, pushed text "Memory trash: hazeRadius..."
        { "haze",     "5231d2 8a82 (....) 3a82 (....) 740f 68 (....) 6a01 e8" },
        // mouse library: "push cursor to driver" flag, cursor (x,y)
        { "mouse",    "84d2 0f85 .... 803d (....) 00 7423 8b15 (....) a1 (....) c1fa10" },
        // mouse library: where the cursor is drawn
        { "draw",     "8b15 (....) ff15 .... 30c9 880d ...." },
        // mouse library: cursor frame (width, height)
        { "frame",    "8b0424 8b15 (....) a3 (....) a1 ...." },
        // mouse event handler: "cursor frozen" flag (motion events ignored, reticle not redrawn)
        { "freeze",   "f6400401 0f84 .... 803d (....) 00 0f85 .... c605 .... 01" },
        // options 320x200 / 320x400 radio button callback: state byte (bit0 pending, bit1 400 lines), mode
        { "res",      "5352 8a15 (....) 8b1d (....) f6c201 7419 80e2fe" },
        // fog radius imposed by the weather
        { "weather",  "5352 31db 8b15 (....) 89d8 e8" },
        // 3D library: horizontal view scale = canvas height x pixel ratio / canvas width, every frame
        { "aspect",   "a1 (....) f72d (....) f73d (....) 3d00000100" },
        { "scale",    "c705 (....) 00000100 c705 (....) 00000100 c705 (....) 00000100 8b1d" },
        { "ratioref", "8b1d (....) 8b03 a3 (....) 8b1d (....) 0fb74308" },
        // terrain engine camera (its own copy of 1/scale and 99/scale, computed once)
        { "terrain",  "b8 (....) 83c222 31db 8915 (....)" },
        // sound engine: "Stereo Sound: Reversed" byte of the options screen (pan = 127 - pan when set)
        { "stereo",   "803d (....) 00 740d b87f000000 8b55fc 29d0" },
    };
    static readonly byte[] HAZE_TEXT = Encoding.ASCII.GetBytes("Memory trash: hazeRadius");
    // terrain drawing (its three loops): the rings of the camera being drawn (a copy taken when its frame starts) and
    // the drawing routine of each ring type: imul eax,12 / mov al,[rings+eax] / and eax,0xFF / mov eax,[routines+eax*4]
    const string RING_SIG = "6bc00c 8a80 (....) 25ff000000 8b0485 (....) 89";

    // HD mode: __FF.EXE French (GOG) and English (GOG / Steam), original and with object 3 enlarged by 16 KB (room for the HD code)
    const string HD_SHA_ORIGINAL = "5fec09ddcb5803f587b048e9d62ae1f948e69d7137612459a9660ac31e0f82b3";
    const string EN_SHA = "b762c54509f1716282c4d357a72013b8d84ba25f17b0483b733678ff81e63dd1";   // English v1.09, GOG and Steam
    const string HD_SHA_READY = "4e2aa4851bf8cd4832e19660bfcd333fcc9735e94e8b4b6c24b73e0223ccd97a";
    const string EN_SHA_READY = "86fd95cc3ab30929cfaac50b96c1462e331089a931bd4239448e9dbb3c81fbbd";   // English, 16 KB more memory
    // ... plus the far smooth terrain (TERRAIN_EXE); beta 3 left the exe in the READY state above, it is upgraded
    const string HD_SHA_READY2 = "f22a68b97146595fa93ae14aef064654d4b1dd43fc5eac01dd01b85e7380553b";   // first beta 4 builds
    const string EN_SHA_READY2 = "e32cab7c164e1b5334c85e1c2504580856735647e183f9d7b7798794c31e9607";
    const string HD_SHA_READY3 = "7118722688f6df83bbd49e84bfae7c52f906f540b7e76e007830834216ecdafd";   // + zoom clamp
    const string EN_SHA_READY3 = "da65ac1bc7542b4819edb48ed52de4cf23d460072ae5dd7bd8a7bd46d9b1a9c6";
    const string HD_SHA_READY4 = "fcf516dc17b13ff0c5c1931b6a8953d189e80bd49f3f56de5cc2f02ae82e1af9";   // object 3 +24 KB
    const string EN_SHA_READY4 = "63aa6a1d72ed81b18be91e8869b69cdef303e7d0021153f54b21dd953b5764c2";
    const string HD_SHA_READY5 = "40622bfcf3cc486917cd0416ec4c83d96dfbd958ad48be842ce78532415f87b5";   // + 6400 clipping points
    const string EN_SHA_READY5 = "0d3a21ad4159fa86673e66a21d0d34b0b3dd3ae87e6cbb71410dc083c9f36dca";
    static bool KnownSha(string sha)
    {
        return sha == HD_SHA_ORIGINAL || sha == HD_SHA_READY || sha == HD_SHA_READY2 || sha == HD_SHA_READY3 || sha == HD_SHA_READY4 || sha == HD_SHA_READY5 ||
               sha == EN_SHA || sha == EN_SHA_READY || sha == EN_SHA_READY2 || sha == EN_SHA_READY3 || sha == EN_SHA_READY4 || sha == EN_SHA_READY5;
    }
    static bool EnglishSha(string sha) { return sha == EN_SHA || sha == EN_SHA_READY || sha == EN_SHA_READY2 || sha == EN_SHA_READY3 || sha == EN_SHA_READY4 || sha == EN_SHA_READY5; }
    // The French hashes above were taken from a copy of the French CD exe (1.09 f2) with one byte changed: file offset
    // FR_ODD_BYTE is 0x53 on the CD, 0xC3 in that copy. A French exe is hashed with that byte as 0xC3, so both are
    // known. Only for the hash: the byte in the player's exe and in its backup is never changed, it stays as found.
    const int FR_ODD_BYTE = 0xE093C;
    static string ExeSha(byte[] d)
    {
        string sha = Sha256(d);
        if (KnownSha(sha) || d.Length <= FR_ODD_BYTE || d[FR_ODD_BYTE] != 0x53) return sha;
        byte[] c = (byte[])d.Clone();
        c[FR_ODD_BYTE] = 0xC3;
        string fr = Sha256(c);
        return KnownSha(fr) && !EnglishSha(fr) ? fr : sha;   // English exes keep their own hash, byte for byte
    }

    // Far smooth terrain. The polygons of the near ground are joined through a map of shared vertices that the
    // engine indexes with 6 bits per axis (64x64, so 31 cells at most), and its buffers are allocated every
    // frame from a 312 KB render pool. In the exe: the map goes to 7 bits per axis (128x128: masks 0x3F -> 0x7F,
    // shifts 6 -> 7, at all its writers and the quad builder; the rasterizer reads it unmasked), the buffers
    // are sized for 48 cells with a 2x margin (4096 quads, 4608 vertices, 6400 clipping points) and the pool to 1.5 MB (the game
    // runs with 30 MB). The pool has to be set before the game allocates it at start-up, hence the file.
    // Addresses are the game's (file offset = address - 0x1AAB5C), French then English.
    struct ExePatch
    {
        public uint Fr, En; public string Old, New, Prev;   // Prev: what an earlier TNPlus wrote there (upgrade)
        public ExePatch(uint fr, uint en, string o, string n) { Fr = fr; En = en; Old = o; New = n; Prev = null; }
        public ExePatch(uint fr, uint en, string o, string p, string n) { Fr = fr; En = en; Old = o; New = n; Prev = p; }
    }
    static readonly ExePatch[] TERRAIN_EXE = {
        new ExePatch(0x2AA2EB, 0x2AA2FB, "80E33F", "80E37F"), new ExePatch(0x2AA2EE, 0x2AA2FE, "80E13F", "80E17F"), new ExePatch(0x2AA2F5, 0x2AA305, "C1E306", "C1E307"),
        new ExePatch(0x2AA308, 0x2AA318, "80E13F", "80E17F"), new ExePatch(0x2AA30E, 0x2AA31E, "C1E106", "C1E107"), new ExePatch(0x2AA311, 0x2AA321, "80E33F", "80E37F"),
        new ExePatch(0x2AA327, 0x2AA337, "80E33F", "80E37F"), new ExePatch(0x2AA32A, 0x2AA33A, "80E13F", "80E17F"), new ExePatch(0x2AA331, 0x2AA341, "C1E106", "C1E107"),
        new ExePatch(0x2AA346, 0x2AA356, "80E13F", "80E17F"), new ExePatch(0x2AA349, 0x2AA359, "80E33F", "80E37F"), new ExePatch(0x2AA350, 0x2AA360, "C1E106", "C1E107"),
        new ExePatch(0x2AE676, 0x2AE686, "83E23F", "83E27F"), new ExePatch(0x2AE679, 0x2AE689, "83E03F", "83E07F"), new ExePatch(0x2AE67C, 0x2AE68C, "C1E206", "C1E207"),
        new ExePatch(0x2AE788, 0x2AE798, "83E53F", "83E57F"), new ExePatch(0x2AE78B, 0x2AE79B, "83E23F", "83E27F"), new ExePatch(0x2AE792, 0x2AE7A2, "C1E206", "C1E207"),
        new ExePatch(0x2AE9B6, 0x2AE9C6, "83E23F", "83E27F"), new ExePatch(0x2AE9B9, 0x2AE9C9, "83E03F", "83E07F"), new ExePatch(0x2AE9BC, 0x2AE9CC, "C1E206", "C1E207"),
        new ExePatch(0x2AEB7E, 0x2AEB8E, "83E73F", "83E77F"), new ExePatch(0x2AEB83, 0x2AEB93, "C1E706", "C1E707"), new ExePatch(0x2AEB86, 0x2AEB96, "83E03F", "83E07F"),
        new ExePatch(0x2AED99, 0x2AEDA9, "83E03F", "83E07F"), new ExePatch(0x2AED9C, 0x2AEDAC, "C1E006", "C1E007"), new ExePatch(0x2AEDB6, 0x2AEDC6, "83E03F", "83E07F"),
        new ExePatch(0x2AF058, 0x2AF068, "83E03F", "83E07F"), new ExePatch(0x2AF05B, 0x2AF06B, "83E23F", "83E27F"), new ExePatch(0x2AF05E, 0x2AF06E, "C1E006", "C1E007"),
        new ExePatch(0x2AF1A2, 0x2AF1B2, "83E73F", "83E77F"), new ExePatch(0x2AF1AE, 0x2AF1BE, "C1E706", "C1E707"), new ExePatch(0x2AF1B1, 0x2AF1C1, "83E03F", "83E07F"),
        new ExePatch(0x2AF38F, 0x2AF39F, "83E73F", "83E77F"), new ExePatch(0x2AF394, 0x2AF3A4, "C1E706", "C1E707"), new ExePatch(0x2AF397, 0x2AF3A7, "83E03F", "83E07F"),
        new ExePatch(0x2ADEF0, 0x2ADF00, "B800400000", "B800000100"),   // vertex map 16 KB -> 64 KB
        new ExePatch(0x2AB0C4, 0x2AB0D4, "B8C03E0000", "B840000200"),   // quads 500 -> 4096
        new ExePatch(0x2ADEFF, 0x2ADF0F, "B842720000", "B800BE0200"),   // vertices 750 -> 4608
        new ExePatch(0x2ADF0E, 0x2ADF1E, "B8007D0000", "B800000400"),   // triangles 1000 -> 8192
        new ExePatch(0x2B0511, 0x2B0521, "B8E0790000", "B8C0F30000", "B800CF0300"),   // clipping points 800 -> 6400 (*)
        new ExePatch(0x2B0C7C, 0x2B0C8C, "81FB20030000", "81FB40060000", "81FB00190000"),   // its limit
        new ExePatch(0x2B0DC1, 0x2B0DD1, "81FB20030000", "81FB40060000", "81FB00190000"),   // its limit
        new ExePatch(0x2B0EE5, 0x2B0EF5, "81FB20030000", "81FB40060000", "81FB00190000"),   // its limit
        new ExePatch(0x2B1012, 0x2B1022, "81FB20030000", "81FB40060000", "81FB00190000"),   // its limit
        new ExePatch(0x2B1136, 0x2B1146, "81FB20030000", "81FB40060000", "81FB00190000"),   // its limit
        // N (end of the polygon ring) read where the builder takes it, clamped to 48: each zoom step multiplies
        // all the ring distances (x1.29, x1.58, x1.81), 48 became 62-87 and overran the engine's tables at once
        new ExePatch(0x2A8980, 0x2A8990, "8D14850000000029C28B5C243CC1E20201DA31C0668B425F89453C",
                                         "6BD00C0354243C0FB7425F83F8307605B83000000089453C909090"),
        new ExePatch(0x2C4F71, 0x2C4EE1, "B800E00400", "B800001000", "B800001800"),   // render pool 312 KB -> 1.5 MB (malloc)
        new ExePatch(0x2C4F76, 0x2C4EE6, "BA00E00400", "BA00001000", "BA00001800"),   // and its recorded size
    };
    static readonly uint[] TERRAIN_SHIFT = { 0x2AA2F5, 0x2AA305 };   // its first "shl ebx,6", French / English
    const uint EXE_CODE_DELTA = 0x1AAB5C;
    const uint OBJ3_SIZE = 0x10F9B0, OBJ3_HD = 0x10F9B0 + 0x6000;             // French: object 3 virtual size
    const uint OBJ3_SIZE_EN = 0x10F900, OBJ3_HD_EN = 0x10F900 + 0x6000;       // English
    // (24 KB since the true 16:9: the HD tables for 848 columns, then the field of view hooks; 16 KB before)
    static int hdState = 0;                         // 0 waiting, 1 active, -1 unavailable (reason said)
    static int hdEarly = 0;                         // checks that found the code still loading (attach right at start-up)

    // Projectile hits above ~30 fps. Every frame the game casts a ray from each projectile over the distance it
    // travels in that frame, walked in steps of 2.0 (engine units) through the entity grid, and the number of
    // steps is TRUNCATED: distance / 2.0. The pulsar travels less than 2.0 per frame above ~30 fps, so the
    // count is 0, no grid cell is looked at and nothing can be hit - the "multipulsar / drones cannot be hit
    // at high CPU cycles" bug (the game only hits the ground, which uses another test). Rounding the step
    // count UP instead ((distance + step - 1) / step) restores the hits at any frame rate.
    //   __FF.EXE 0x3117D3 (French) / 0x311553 (English): mov edx,eax / sar edx,16 / shl eax,16 / idiv ebx / sar eax,16
    //   becomes                                             lea eax,[eax+ebx-1] / cdq / idiv ebx / nop x6
    static readonly uint[] HITFIX_AT = { 0x3117D3, 0x311553 };
    static readonly byte[] HITFIX_OLD = { 0x89, 0xC2, 0xC1, 0xFA, 0x10, 0xC1, 0xE0, 0x10, 0xF7, 0xFB, 0xC1, 0xF8, 0x10 };
    static readonly byte[] HITFIX_NEW = { 0x8D, 0x44, 0x18, 0xFF, 0x99, 0xF7, 0xFB, 0x90, 0x90, 0x90, 0x90, 0x90, 0x90 };
    static int hitFixState = 0;                     // 0 to do, 1 applied, -1 unavailable (said once)

    // Walking and every physics body ran faster at high frame rates (measured: 2.0 game units per second at
    // 37 fps, 3.3 at 76 fps). The rigid-body engine steps in 30 ms slices and keeps the remainder of each
    // frame below 10 ms for the next one, but after a frame where that remainder was simulated anyway it never
    // cleared it: from then on every frame simulated its own time PLUS the old remainder. The fix clears it.
    //   __FF.EXE 0x3121F7 (French) / 0x311F77 (English): jmp +6 (EB 06) becomes xor ebp,ebp (31 ED), which falls
    //   into the "mov [remainder], ebp" that follows. Measured with the fix: 1.9 units/s at 37 and at 76 fps.
    static readonly uint[] PHYSFIX_AT = { 0x3121F7, 0x311F77 };
    static readonly byte[] PHYSFIX_OLD = { 0xEB, 0x06, 0x89, 0x2D }, PHYSFIX_NEW = { 0x31, 0xED, 0x89, 0x2D };
    // Second part: the engine skipped the physics of any frame shorter than 10 ms (carried to the next one), and
    // above ~80 fps DOSBox gives 8 ms frames: 1 frame in 6 without movement = stutter when walking. The remainder of
    // a frame is now simulated when it is more than 2 ms: cmp ebp,0x28F becomes cmp ebp,0x83 (0x3121DA French /
    // 0x311F5A English; 0x10000 = 1 s). The game's clock goes by 4 ms, so no frame is skipped.
    // It was cmp ebp,0 until 1.2.11, and that could stop the game for good (see the third part): a slice is 1966
    // where 30 ms are 1966.08, so a long turn (390, 420, 450 ms... the game makes one after P, Ctrl+Esc, No, P, P)
    // left a remainder of 1 to 3, and speed / slice no longer fits in 32 bits with such a slice.
    static readonly uint[] PHYSFIX2_AT = { 0x3121DA, 0x311F5A };
    static readonly byte[] PHYSFIX2_OLD = { 0x81, 0xFD, 0x8F, 0x02, 0x00, 0x00 }, PHYSFIX2_NEW = { 0x81, 0xFD, 0x83, 0x00, 0x00, 0x00 };
    // With the jets by the clock (ini jets, below) what is left under 5 ms waits again (cmp ebp,0x137). A jump's kick is played
    // by the next step, which multiplies it by 1 / its length: 150 x 250 in 4 ms, more than the engine's numbers hold (32767),
    // and the suit is kicked down. Such turns only come above some 120 pictures a second. The time that waits is not lost.
    static readonly byte[] PHYSFIX2_JETS = { 0x81, 0xFD, 0x37, 0x01, 0x00, 0x00 };
    // Third part, and the second never goes in without it: for a body on the ground the engine doubles a limit, 32 at
    // first, until it is above speed / slice, on each axis (0x312F43 French / 0x312CC3 English). It compares signed
    // numbers: past 16384 the limit turns negative, then zero, and the loop never ends: the game stands still for good.
    // The 1996 slices are 10 ms or more: that took 164 m/s (6 m = 1 map unit). With shorter ones a suit that lands on a
    // slope at 33 m/s (2 ms) or 66 (4 ms) was enough. As unsigned numbers the loops end whatever the speed, and nothing
    // changes under 16384: setl al (0F 9C C0) becomes setb al (0F 92 C0) in the three loops, same bytes in both exe.
    static readonly uint[] LANDFIX_AT = { 0x312F74, 0x312CF4 };
    static readonly byte[] LANDFIX_OLD = LandLoops("0F9CC0"), LANDFIX_NEW = LandLoops("0F92C0");
    static byte[] LandLoops(string setcc)
    {
        // cmp edx,[esi] / [edi] / [ebx], setcc al, and eax,0xFF, je out; then the limit x 2 (16.16), the count + 1, again
        string loop = setcc + "25FF000000741489D0BA00000200F7EA0FACD01089C2FF0424EBE0";
        return Hex("3B16" + loop + "3B17" + loop + "3B13" + loop);
    }
    static int physFixState = 0;

    // The jump jets count pictures, not time. While the button is held on the ground, the suit gets a kick upwards at every
    // SECOND picture until it is a quarter of a cell up; then the thrust takes over. The more pictures a second, the more
    // kicks before that, the higher the jump. The game's own code, button held 1.2 s: 4.8 cells at 25 pictures a second
    // (3 kicks), 5.5 at 40, 8.0 at 62 (4 kicks), 10.3 at 83 (5 kicks). With `jets` set, a kick comes every so many
    // milliseconds instead: the routine is given the length of its turn, the counter adds it up in place of 1, and what is
    // over at a kick counts for the next one, so their pace is the same at every number of pictures (the first kick at
    // once, the next ones at the first picture past their date less 8 ms, half a picture). Then the height hardly changes
    // either, for the player as for every unit with jets. Off (0): how high one jumps has become a habit, it is not ours to
    // change alone. Same places and bytes in the French and English exe. (What the jets burn and the armour that comes back
    // go with it: the clock fix, see TryNativeFixes; the armour alone: ini armour_back.)
    //   mov al,[edx+3] / cmp al,1 / jb kick / ja kick / mov bx,[edx] / inc ebx / mov [edx],bx / cmp bx,2 (/ jb no kick)   becomes
    //   cmp byte [edx+3],1 / je same / mov word [edx],ms+8 / jmp kick / same: add [edx],bx / cmp word [edx],ms (/ jb no kick)
    //   and after the kick   mov word [edx],0   becomes   sub word [edx],ms / nop
    const int JETS_1996 = 80;                       // two pictures of 40 ms: a calm PC of 1996, 25 pictures a second
    static int OptJets = 0;                         // ini jets: ms between two kicks, 0 = the game's way
    static int jetsState = 0;                       // 0 to do, 1 applied, -1 unavailable
    static readonly uint[] JETS_AT = { 0x288F4A };
    static readonly byte[] JETS_OLD = { 0x8A, 0x42, 0x03, 0x3C, 0x01, 0x72, 0x0F, 0x77, 0x0D, 0x66, 0x8B, 0x1A, 0x43, 0x66, 0x89, 0x1A, 0x66, 0x83, 0xFB, 0x02 };
    static byte[] JetsNew(int ms) { return new byte[] { 0x80, 0x7A, 0x03, 0x01, 0x74, 0x07, 0x66, 0xC7, 0x02, (byte)(ms + 8), 0x00, 0xEB, 0x09, 0x66, 0x01, 0x1A, 0x66, 0x83, 0x3A, (byte)ms }; }
    static readonly uint[] JETS2_AT = { 0x288F68 };
    static readonly byte[] JETS2_OLD = { 0x66, 0xC7, 0x02, 0x00, 0x00 };
    static byte[] Jets2New(int ms) { return new byte[] { 0x66, 0x83, 0x2A, (byte)ms, 0x90 }; }
    // what the ini says, in what the game's compare can hold (one signed byte)
    static int JetsMs(string v)
    {
        int ms;
        return int.TryParse(v, out ms) && ms > 0 ? Math.Max(8, Math.Min(ms, 120)) : 0;
    }

    // Idle gestures of the AI suits ran faster at high frame rates (a soldier standing still: 0.012 game units per
    // second of joint movement at 16 fps, 0.052 at 60). In the soldier animation (0x280A84), at rest, every call (one
    // per frame) rolled a 1 in 32 chance of a new torso direction, then turned the torso by at most 0x222 per call.
    // Both now follow the frame time the routine receives ([esp+0x3C], seconds in 16.16), tuned on 20 fps:
    //   0x280C58: chance = time * 5/16 out of 0x7FFF (was rand % 32 < 1)
    //   0x280CB4: turn step = time * 0x2AA8 >> 16 (was 0x222)
    // Same place in the French and English exe.
    static readonly uint[] IDLEFIX_AT = { 0x280C58 };
    static readonly byte[] IDLEFIX_OLD = { 0x89, 0xC2, 0xBB, 0x20, 0x00, 0x00, 0x00, 0xC1, 0xFA, 0x1F, 0xF7, 0xFB, 0x83, 0xFA, 0x01, 0x7D, 0x2A };
    static readonly byte[] IDLEFIX_NEW = { 0x8B, 0x54, 0x24, 0x3C, 0x8D, 0x14, 0x92, 0xC1, 0xEA, 0x04, 0x39, 0xD0, 0x7D, 0x2D, 0x90, 0x90, 0x90 };
    static readonly uint[] IDLEFIX2_AT = { 0x280CB4 };
    static readonly byte[] IDLEFIX2_OLD = { 0x3D, 0x22, 0x02, 0x00, 0x00, 0x7E, 0x07, 0xB8, 0x22, 0x02, 0x00, 0x00, 0xEB, 0x0C, 0x3D, 0xDE, 0xFD, 0xFF, 0xFF, 0x7D, 0x05, 0xB8, 0xDE, 0xFD, 0xFF, 0xFF };
    static readonly byte[] IDLEFIX2_NEW = { 0x69, 0x5C, 0x24, 0x3C, 0xA8, 0x2A, 0x00, 0x00, 0xC1, 0xFB, 0x10, 0x39, 0xD8, 0x7E, 0x02, 0x89, 0xD8, 0xF7, 0xDB, 0x39, 0xD8, 0x7D, 0x02, 0x89, 0xD8, 0x90 };

    // Black screen at the end of a mission: the game frees the cockpit's click zones but keeps testing the
    // mouse against them for a moment; the routine that walks a zone's shape (a list of spans per row) then
    // follows freed memory and can loop forever. The routine is rewritten in place, same size, to stop after
    // 255 spans of one row (a real shape has 1 to 3). Same bytes and same place in the French and English exe.
    static readonly uint[] UIFIX_AT = { 0x2F268C, 0x2F249C };
    static readonly byte[] UIFIX_OLD = { 0x55, 0x89, 0xE5, 0x83, 0xEC, 0x04, 0x89, 0x5D, 0xFC, 0x8B, 0x5D, 0xFE, 0x66, 0x85, 0xDB, 0x7C, 0x2F, 0x66, 0x39, 0xDA, 0x7E, 0x2A, 0x8B, 0x55, 0xFC, 0xC1, 0xFA, 0x10, 0x8B, 0x00, 0xC1, 0xE2, 0x03, 0x01, 0xD0, 0x74, 0x1B, 0x8B, 0x55, 0xFC, 0x66, 0x3B, 0x10, 0x7C, 0x0C, 0x66, 0x3B, 0x50, 0x02, 0x7F, 0x06, 0xB0, 0x01, 0x89, 0xEC, 0x5D, 0xC3, 0x8B, 0x40, 0x04, 0x85, 0xC0, 0x75, 0xE8, 0x30, 0xC0, 0x89, 0xEC, 0x5D, 0xC3, 0x8B, 0xC0 };
    static readonly byte[] UIFIX_NEW = { 0x55, 0x89, 0xE5, 0x83, 0xEC, 0x04, 0x89, 0x5D, 0xFC, 0x8B, 0x5D, 0xFE, 0x66, 0x85, 0xDB, 0x7C, 0x33, 0x66, 0x39, 0xDA, 0x7E, 0x2E, 0x8B, 0x55, 0xFC, 0xC1, 0xFA, 0x10, 0x8B, 0x00, 0xC1, 0xE2, 0x03, 0x01, 0xD0, 0x74, 0x1F, 0x8B, 0x55, 0xFC, 0xB3, 0xFF, 0x66, 0x3B, 0x10, 0x7C, 0x0A, 0x66, 0x3B, 0x50, 0x02, 0x7F, 0x04, 0xB0, 0x01, 0xEB, 0x0D, 0x8B, 0x40, 0x04, 0x85, 0xC0, 0x74, 0x04, 0xFE, 0xCB, 0x75, 0xE6, 0x30, 0xC0, 0xC9, 0xC3 };
    static int uiFixState = 0;

    // Zoom lost after the Options screen (original bug): back in the mission the view is reset with the camera
    // init 0x2AC7A0 at zoom level 0 (xor ebx, ebx) while the zoom level variable keeps its value, so the view looks
    // unzoomed and the next zoom step jumps. The call (in the view reset at 0x26BB70 EN) is sent to a 12-byte cave
    // that loads the current level first: movsx ebx, word [camera + 0xBE] / jmp 0x2AC7A0. Found by signature
    // (French and English), the camera address tells them apart; the cave sits in our free area.
    static readonly byte[] ZOOMFIX_SIG = { 0xBA, 0x04, 0x00, 0x00, 0x00, 0x8B, 0x1D };   // mov edx, 4 / mov ebx, [mode]
    const uint ZOOMFIX_CAVE = 0x46A0B0;
    static int zoomFixState = 0;

    // Object draw distance. The engine has no model LOD: objects simply pop in and out. Scenery (bushes, trees,
    // rocks) is only collected within 20 terrain cells, whatever the game's detail setting, and units and
    // buildings have a range per type loaded with each mission (20 cells for PBAs and units, up to 90 for some
    // buildings). Before raising them, the fixed limits that more objects would hit are lifted: the per-frame
    // list and numbers (TryPropsFix: nothing here goes in without it), the side buckets of the
    // entity walk (emptied up to 128 instead of the 3rd terrain ring) and the 120-row cap of that walk.
    // Ranges are kept at 120 cells at most (the side buckets hold 128). FAR: scenery 30, ranges x2; MAX: 48, x3.
    // The game also draws every plant that stands on its smooth ground, however far (281 objects on one view with that
    // ring at 48 cells, 244 at 40). With 40 here, the trees between 40 and 48 cells came and went with the ring of
    // SHARPER (AdaptTerrain); with 48, its longest, they no longer depend on it. 64 would hide the line better, but it
    // draws twice as many objects (543) and costs 12 % of the frame rate when the ring is short.
    // Measured (HD, 500000 cycles): 17 -> 48 objects drawn on the same view, 66 -> 63.5 fps.
    struct CodePatch { public uint Fr, En; public string Old, OldEn, New; }
    static readonly CodePatch[] OBJ_PATCHES = {
        new CodePatch { Fr = 0x2B3B16, En = 0x2B3B26, Old = "3B0570CB4300", OldEn = "3B05C0CA4300", New = "3D8000000090" },
        new CodePatch { Fr = 0x2B584C, En = 0x2B585C, Old = "83F978", OldEn = "83F978", New = "83F97F" },
        new CodePatch { Fr = 0x2B55F7, En = 0x2B5607, Old = "66A138CC4300", OldEn = "66A188CB4300", New = "" },   // scenery radius
    };
    static readonly uint[] OBJ_TABLE = { 0x41ED70, 0x41ECC0 };   // ranges, 9 classes x 128 types, French / English
    static int objState = 0, objLang = -1;          // 0 to do, 1 applied, -1 unavailable
    static byte[] objWritten = null;

    static byte[] Hex(string h)
    {
        byte[] b = new byte[h.Length / 2];
        for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(2 * i, 2), 16);
        return b;
    }

    // The game froze in places with a lot of trees: it numbers the props of a picture (trees, bushes, rocks) and keeps two
    // tables of 1024 for them without a check. Past that it wrote over the list of what it draws, then walked that list for
    // ever. Its own distance stays under; Object distance and the smooth ground, which bring many more, do not. Now 8192
    // props and 3400 objects a picture (400 in the game), and nothing written past them (tools/props_fix.py). The picture is
    // the same, but for trees that went missing in such places. Always on, whatever Object distance says: the smooth ground
    // alone can bring that many. All seven places or none, and only where that code has not run yet: DOSBox would keep
    // some of the old one, with other sizes. It takes 59 KB more of the memory the game sets aside for a picture: it needs
    // the prepared exe (1.5 MB; the game's own 312 KB have no such room left).
    static int propsState = 0;                      // 0 to do, 1 on, -1 unavailable
    static readonly uint[] PROPS_LIST = { 0x420140, 0x4201F0 };   // where the game notes each picture's list: 0 until its first 3D picture, English / French
    static readonly uint[] POOL_SIZE = { 0x43E2A8, 0x43E358 };    // that memory's size, 0 until the game has taken it
    static void TryPropsFix()
    {
        for (int l = 0; l < PropsFix.At.Length; l++)
        {
            bool all = true, known = true;
            for (int i = 0; i < PropsFix.At[l].Length; i++)
            {
                byte[] nw = Hex(PropsFix.New[l][i]), cur = Read(PropsFix.At[l][i], nw.Length);
                if (cur == null || cur.Length < nw.Length) return;
                if (Same(cur, nw)) continue;
                all = false;
                if (Sha256(cur) != PropsFix.SeenSum[l][i]) { known = false; break; }
            }
            if (!known) continue;
            if (!all)
            {
                uint pool = ReadUInt(POOL_SIZE[l]);
                if (pool == 0) return;
                if (pool < 0x100000) { propsState = -1; return; }
                int starts; pidGames.TryGetValue(gamePid, out starts);
                if (!InPlaceSafe() && (starts > 1 || ReadUInt(PROPS_LIST[l]) != 0)) break;
                for (int i = 0; i < PropsFix.At[l].Length; i++) Write(PropsFix.At[l][i], Hex(PropsFix.New[l][i]));
                Say("Trees fix ON: no more freeze in places with a lot of trees", 0);
            }
            propsState = 1;
            return;
        }
        propsState = -1;
        Say("Trees fix unavailable: unexpected game code, or a game that was already running", 300, 300);
    }

    // code part, at the main menu (like the other fixes)
    static void TryObjDist()
    {
        if (propsState == 0) TryPropsFix();
        if (propsState == 0) return;                // the game's memory is not ready yet
        if (propsState < 0)
        {
            objState = -1;
            Say("Object distance unavailable: it needs the trees fix and the prepared __FF.EXE", 300, 300);
            return;
        }
        int radius = OptObjDist == 1 ? 30 : SMOOTH_FAR[2];
        for (int lang = 0; lang < 2; lang++)
        {
            bool all = true, done = true;
            foreach (CodePatch p in OBJ_PATCHES)
            {
                byte[] old = Hex(lang == 0 ? p.Old : p.OldEn);
                byte[] nw = p.New != "" ? Hex(p.New) : new byte[] { 0xB8, (byte)radius, 0, 0, 0, 0x90 };
                byte[] cur = Read(lang == 0 ? p.Fr : p.En, old.Length);
                if (!Same(cur, nw)) done = false;
                if (!Same(cur, old) && !Same(cur, nw)) all = false;
            }
            if (!all) continue;
            objLang = lang;
            if (!done)
                foreach (CodePatch p in OBJ_PATCHES)
                    Write(lang == 0 ? p.Fr : p.En, p.New != "" ? Hex(p.New) : new byte[] { 0xB8, (byte)radius, 0, 0, 0, 0x90 });
            objState = 1; objWritten = null;
            Say("Object distance " + OBJDIST_NAMES[OptObjDist] + ": scenery up to " + radius + " cells, unit and building ranges x" + (OptObjDist + 1), 0);
            return;
        }
        objState = -1;
        Say("Object distance unavailable: unsupported game version", 300, 300);
    }

    // data part: each mission loads its own range table; it is scaled once, when it shows up
    static void ObjDistTable()
    {
        uint at = OBJ_TABLE[objLang];
        byte[] cur = Read(at, 9 * 128);
        if (objWritten != null && Same(cur, objWritten)) return;
        bool any = false;
        foreach (byte b in cur) if (b != 0) { any = true; break; }
        if (!any) return;                           // no mission loaded yet
        int f = OptObjDist + 1;
        byte[] nw = new byte[cur.Length];
        for (int i = 0; i < cur.Length; i++) nw[i] = (byte)Math.Min(120, cur[i] * f);
        Write(at, nw);
        objWritten = nw;
    }
    static bool hdExeReady = false;

    // ------------------------------------------------------------------ Win32
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, IntPtr size, out IntPtr read);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, IntPtr size, out IntPtr written);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr VirtualQueryEx(IntPtr h, IntPtr addr, out MBI info, IntPtr len);
    [DllImport("kernel32.dll")] static extern bool SetConsoleCtrlHandler(CtrlHandler h, bool add);
    [DllImport("kernel32.dll")] static extern IntPtr GetConsoleWindow();
    [StructLayout(LayoutKind.Sequential)]
    struct MBI { public IntPtr BaseAddress, AllocationBase; public uint AllocationProtect; public UIntPtr RegionSize; public uint State, Protect, Type; }
    delegate bool CtrlHandler(int ev);

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetKeyNameText(int lParam, StringBuilder name, int size);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref POINT p);
    [DllImport("user32.dll")] static extern bool ClipCursor(ref RECT r);
    [DllImport("user32.dll", EntryPoint = "ClipCursor")] static extern bool ClipCursorOff(IntPtr none);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint exStyle, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devs, uint n, uint size);
    [DllImport("user32.dll")] static extern bool PeekMessage(out MSG msg, IntPtr hwnd, uint min, uint max, uint remove);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG msg);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr hRaw, uint cmd, byte[] data, ref uint size, uint headerSize);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetProcessInformation(IntPtr h, int cls, uint[] info, int size);
    // Windows 11 may stop keeping the promise above for a program whose window is minimized or covered, which is TN+ during the
    // game: the mouse look would then reach the game 64 times a second instead of some 400. These two bits ask it not to
    // (IGNORE_TIMER_RESOLUTION 4, EXECUTION_SPEED 1: named in the mask, off in the state). An older Windows says no: nothing lost.
    static bool KeepShortSleeps()
    {
        try
        {
            foreach (uint mask in new uint[] { 5, 1 })
                if (SetProcessInformation(new IntPtr(-1), 4, new uint[] { 1, mask, 0 }, 12)) return true;   // -1 = this process, 4 = ProcessPowerThrottling
        }
        catch (EntryPointNotFoundException) { }     // Windows 7
        return false;
    }
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

    // ------------------------------------------------------------------ game state
    static IntPtr hProc = IntPtr.Zero;
    static int gamePid = 0;
    static long guestBase, regStart, regSize;       // host address of guest 0, guest RAM region
    static uint aHazeText, aPlayerId, aMaster, aCamHeading, aPitch, aWarp, aCursor, aDraw, aFrame, aFreeze;
    // The game's clock in ms (advances once per mission frame, stops at the end of the mission and in menus).
    // Freelook only writes the cursor once per new game frame: when a mission ends the game frees the cockpit's
    // click zones, and a cursor pushed after that (warp) made the game test a mouse event against freed memory
    // and loop forever (black screen at the end of a mission). Known for the GOG / Steam executables only.
    static uint aClock = 0;
    static int lastClock = int.MinValue;
    static uint aFogTable, aWeather, aResFlags, aResMode, aResCallback, aResButton;
    static uint aRatio, aRatioRef, aScaleX, aTerrain, aG3Width;
    static bool haveFog, have400, haveWide, haveDetail, haveStereo;
    static uint aStereo;
    static bool launchedWide = false;               // DOSBox started by us with the 16:9 overlay
    static bool OptWideAttach = false;              // ini only (tests): 16:9 also on a game we attached to
    static bool OptInPlaceAttach = false;           // ini only, TESTS ONLY (not safe): in-place fixes on a DOSBox TN+ attached to
    static bool OptWideTrue = true;                 // 16:9: false STRETCHED (DOSBox stretches, camera corrected), true TRUE
    static bool launchedTrue = false;               // DOSBox started by us for the true 16:9 (VESA 848x480)
    static readonly string[] WIDE_NAMES = { "OFF", "STRETCHED", "TRUE", "TRUE 720" };
    static int WideMode() { return OptWide ? (OptWideTrue ? (OptHd720 ? 3 : 2) : 1) : 0; }
    static void SetWideMode(int m) { OptWide = m > 0; OptWideTrue = m >= 2; OptHd720 = m == 3; }

    // true 16:9 (HD only): the game's HD screen is a VESA 848x480 mode of DOSBox, the 3D view drawn across the whole
    // width in its own columns (HdPayload*Wide); the cockpit and HUD stretched to the full width (wide_hud = 1) or
    // centred at their own proportions, black above and below the 3D on the sides (wide_hud = 0)
    static bool OptWideHud = true;                  // ini wide_hud
    static bool OptWideMenus = false;               // ini wide_menus: 1 = the 640x480 screens stretched, as before (see PlaceMenuWide)
    static bool TrueWideActive()
    {
        return OptWide && OptWideTrue && OptHD && ((launchedTrue && launched != null && gamePid == launched.Id) || OptWideAttach);
    }

    // the stretched 16:9 camera correction is running on this game
    static bool WideActive()
    {
        return OptWide && haveWide && !TrueWideActive() && ((launchedWide && launched != null && gamePid == launched.Id) || OptWideAttach);
    }
    static bool launchedDemo = false;               // DOSBox started by us on one of the 1996 demos
    static Process launched = null;                 // the DOSBox process started from the menu
    static bool frozen = false, clipped = false;
    static CtrlHandler onClose;

    static string ExeDir { get { return AppDomain.CurrentDomain.BaseDirectory; } }
    static string IniPath { get { return Path.Combine(ExeDir, "TNPlus.ini"); } }

    // ================================================================== entry point
    [STAThread]
    static void Main(string[] args)
    {
        Console.Title = TITLE + " " + VERSION;
        if (L13.Early(args)) return;                // the new window's own check: nothing read, nothing written
        HdPayload.Use(false, false);
        LoadSettings();
        onClose = ev => { Release(); return false; };
        SetConsoleCtrlHandler(onClose, true);
        bool consoleMenu = Array.IndexOf(args, "--console") >= 0;   // the old text menu
        int ip = Array.IndexOf(args, "--pid");                      // tests: attach to this DOSBox only
        if (ip >= 0 && ip + 1 < args.Length) int.TryParse(args[ip + 1], out OnlyPid);
        int ic = Array.IndexOf(args, "--conf");
        if (ic >= 0 && ic + 1 < args.Length && File.Exists(args[ic + 1])) ExtraConf = args[ic + 1];
        KeysOnly = Array.IndexOf(args, "--keys") >= 0;             // launchers: the KEYBOARD page only, then quit
        if (KeysOnly) { GuiMenu(); return; }
        FromLauncher = Array.IndexOf(args, "--launch") >= 0;
        if (FromLauncher)                   // launchers (Terra Nova Uplink, Terra Nova Coop): straight into the game, no menu
        {
            if (Launch()) Run();
            return;
        }
        // the window (Launcher13.cs) starts the game by a second TNPlus.exe: --play, or --attach for a game that runs.
        // --old-window: the one of 1.2
        if (Array.IndexOf(args, "--play") >= 0) { Environment.ExitCode = L13.Child(false, args); return; }
        if (Array.IndexOf(args, "--attach") >= 0) { Environment.ExitCode = L13.Child(true, args); return; }
        if (!consoleMenu && Array.IndexOf(args, "--old-window") < 0) { L13.Window(args); return; }
        while (consoleMenu ? Menu() : GuiMenu()) Run();   // back to the menu when a game started from it closes
    }

    // ------------------------------------------------------------------ pre-launch menu
    // Display is ONE choice (the original resolution, 320x400 or HD 640x400): HD already includes 320x400, so
    // the two can never be combined by mistake. When HD cannot be used (demo, other edition of the game) the
    // menu says why and 320x400 is used instead. Presets set everything at once; any change shows CUSTOM.
    static readonly string[] DISPLAY_NAMES = { "ORIGINAL", "320X400", "HD" };
    static readonly string[] DISPLAY_LABELS = { "Original", "Sharp 320x400", "HD 640x400" };
    static readonly string[] PRESET_NAMES = { "ORIGINAL", "CLASSIC+", "BEST" };
    static readonly string[] PRESET_INFO = {
        "the game as it was",
        "sharper 320x400, freelook, a bit more view and detail",
        "everything on: HD 1280x720 in true 16:9, far view, max detail" };
    static int Display = 2;                         // 0 original, 1 320x400, 2 HD 640x400
    static string DisplayRefused = "";              // the ini's display when it is none of the three: HD is used, the menus say so

    // HD is 640x400, or DOSBox's VESA 848x480 in true 16:9: the labels follow the settings, the messages what runs
    static string HdName() { return WideMode() == 3 ? "HD 1280x720" : WideMode() == 2 ? "HD 848x480" : "HD 640x400"; }
    static string HdNow() { return TrueWideActive() ? (OptHd720 ? "HD 1280x720" : "HD 848x480") : "HD 640x400"; }
    static string[] DisplayLabels() { return new[] { DISPLAY_LABELS[0], DISPLAY_LABELS[1], HdName() }; }
    static string HdHelp()
    {
        return (WideMode() == 3 ? "HD 1280x720 (true 16:9): the 3D view drawn 1280 columns wide and 1.5 x taller, needs a fast PC"
            : WideMode() == 2 ? "HD 848x480 (true 16:9): the 3D view drawn 848 columns wide" : "HD 640x400: the 3D view drawn at twice the width") +
            ", for the English 1.09 game of Steam and GOG, and the French game";
    }
    static string hdCheckedDir = null, hdWhy = "";
    static bool hdOk = false;

    // HD needs the full game's GOG or Steam executable, French or English (the demos are not supported yet)
    static bool HdAvailable(out string why)
    {
        if (LaunchTarget > 0) { why = "not available for the demos yet"; return false; }
        if (GameDir != hdCheckedDir)
        {
            hdCheckedDir = GameDir;
            hdOk = false; hdWhy = "game folder not found";
            try
            {
                string exe = Path.Combine(GameDir, "TNOVA", "__FF.EXE");
                if (File.Exists(exe))
                {
                    string sha = ExeSha(File.ReadAllBytes(exe));
                    hdOk = KnownSha(sha);
                    hdWhy = hdOk ? "" : "not available for this version of the game";
                }
            }
            catch { hdWhy = "cannot read __FF.EXE"; }
        }
        why = hdWhy;
        return hdOk;
    }

    static int EffectiveDisplay()
    {
        string why;
        return Display == 2 && !HdAvailable(out why) ? 1 : Display;
    }

    static void ApplyDisplay()
    {
        int d = EffectiveDisplay();
        OptHD = d == 2;
        OptForce400 = d >= 1;
    }

    static void ApplyPreset(int p)
    {
        Display = p; DisplayRefused = "";           // 0 original, 1 320x400, 2 HD (falls back to 320x400 by itself)
        OptWide = p == 2;
        OptWideTrue = p == 2;
        OptHd720 = p == 2;                          // BEST: true 16:9 in 1280x720
        OptDetail = p;                              // GAME / SHARP / SHARPER (dynamic in HD: terrain_fps)
        OptDistance = Math.Min(p, 1);               // NORMAL / FAR
        OptFreelook = p > 0;                        // noclip is a cheat: left to the player
    }

    static int CurrentPreset()
    {
        for (int p = 0; p < 3; p++)
            if (Display == p && OptWide == (p == 2) && OptWideTrue == (p == 2) && OptHd720 == (p == 2) && OptDetail == p && OptDistance == Math.Min(p, 1)
                && OptFreelook == (p > 0))
                return p;
        return -1;
    }

    static bool Menu()
    {
        List<string> installs = ResolveGameDir();
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }
        while (true)
        {
            string why;
            bool hdOkNow = HdAvailable(out why);
            int preset = CurrentPreset();
            bool demoMissing = LaunchTarget > 0 && !HasDemo(GameDir, LaunchTarget);
            Console.ResetColor();
            try     // the menu is taller than the classic 30-line console
            {
                if (Console.BufferWidth < 92) Console.SetBufferSize(92, Console.BufferHeight);
                if (Console.WindowWidth < 92 || Console.WindowHeight < 30)
                    Console.SetWindowSize(Math.Min(Math.Max(Console.WindowWidth, 92), Console.LargestWindowWidth), Math.Min(Math.Max(Console.WindowHeight, 30), Console.LargestWindowHeight));
            }
            catch { }
            Console.Clear();
            // header
            Console.WriteLine();
            C("  TERRA NOVA PLUS  ", ConsoleColor.Black, ConsoleColor.DarkCyan);
            C(" " + VERSION, ConsoleColor.Cyan);
            C("    Strike Force Centauri quality-of-life pack\n", ConsoleColor.Gray);
            C("  made by ", ConsoleColor.DarkGray); C("skw-1337", ConsoleColor.White);
            C("  ·  github.com/skw-1337/terra-nova-plus\n", ConsoleColor.DarkGray);
            Rule('═');
            // game line
            C("  GAME  ", ConsoleColor.DarkGray);
            if (GameDir == "" && GameDirSet != "")
            {
                C("game_dir refused: " + GameDirWhy[0] + "\n", ConsoleColor.Yellow);
                C("        " + GameDirWhy[1] + WhyMore(GameDirWhy) + "\n", ConsoleColor.Yellow);
                C("        game_dir is kept in TNPlus.ini; or start the game yourself and press A\n", ConsoleColor.DarkGray);
            }
            else if (GameDir == "") C(oldGogDir != "" ? OLD_GOG + "\n" : "not found: start the game yourself and press A\n", ConsoleColor.Yellow);
            else
            {
                string kind = InstallKind(GameDir), lang = ExeLanguage(GameDir);
                ConsoleColor bg = kind == "STEAM" ? ConsoleColor.DarkBlue : kind == "GOG" ? ConsoleColor.DarkMagenta : ConsoleColor.DarkGray;
                C(" " + kind + " ", ConsoleColor.White, bg);
                if (lang != "") C(" " + lang, ConsoleColor.Gray);
                C("  " + Shorten(GameDir, 50), ConsoleColor.Gray);
                if (installs.Count > 1) { C("   G ", ConsoleColor.Cyan); C("switch (" + installs.Count + ")", ConsoleColor.DarkGray); }
                Console.WriteLine();
                if (GameDirSet != "")               // the game above was found by itself, the ini's folder is not used
                {
                    C("        game_dir in TNPlus.ini refused: " + GameDirWhy[0] + "\n", ConsoleColor.Yellow);
                    C("        " + GameDirWhy[1] + WhyMore(GameDirWhy) + "\n", ConsoleColor.Yellow);
                }
            }
            Rule('─');
            // two columns: the settings on the left (one line each, the chosen value only), what will be
            // launched and the in-game keys on the right; the help of an option is shown under the table
            // for the key pressed last
            bool awe = AweRom() != null;
            int music = EffectiveMusic();
            List<List<Seg>> left = new List<List<Seg>>(), right = new List<List<Seg>>();
            left.Add(Sec("PICTURE"));
            left.Add(Opt("1", "Display", Val(DisplayLabels()[EffectiveDisplay()]), "BETA", 0));
            left.Add(Opt("2", "Widescreen 16:9", Val(WIDE_NAMES[WideMode()]), null, 0));
            left.Add(Opt("3", "Terrain detail", Val(DETAIL_NAMES[OptDetail]), null, 0));
            left.Add(Opt("4", "View distance", Val(DIST_NAMES[OptDistance]), null, ScanDistance));
            left.Add(Opt("O", "Object distance", Val(OBJDIST_NAMES[OptObjDist]), null, 0));
            left.Add(Opt("V", "Field of view", Val(FOV_NAMES[OptFov]), null, 0));
            left.Add(Sec("CONTROLS"));
            left.Add(Opt("5", "Mouse freelook", Sw(OptFreelook), null, ScanFreelook));
            left.Add(Opt("6", "Noclip", Sw(OptNoclip), null, ScanNoclip));
            left.Add(Sec("SOUND"));
            left.Add(Opt("7", "Stereo fix", Sw(OptStereoFix), null, ScanStereo));
            left.Add(Opt("8", "Music", Val(MUSIC_NAMES[music]), music == 3 ? "EXPERIMENTAL" : "BETA", 0));
            left.Add(Sec("GAMEPLAY"));
            left.Add(Opt("9", "Projectile hit fix", Sw(OptHitFix), null, 0));
            left.Add(Opt("0", "Physics speed fix", Sw(OptPhysFix), null, 0));
            left.Add(Opt("S", "Reactive smoke", Sw(OptThickSmoke), null, 0));
            right.Add(Sec("LAUNCH"));
            right.Add(Line(S("  "), S(" L ", ConsoleColor.Black, ConsoleColor.Cyan), S(" "), S(" " + TARGET_NAMES[LaunchTarget] + " ", ConsoleColor.Black, ConsoleColor.Yellow),
                S(LaunchTarget > 0 ? "  320x400, no HD" : "  the full game", ConsoleColor.DarkGray)));
            right.Add(Line(S("  "), S(" P ", ConsoleColor.Black, ConsoleColor.Cyan), S(" "),
                preset < 0 ? S(" CUSTOM ", ConsoleColor.Black, ConsoleColor.Yellow) : S(" " + PRESET_NAMES[preset] + " ", ConsoleColor.Black, ConsoleColor.Yellow),
                S(preset < 0 ? "  your own settings" : "  preset", ConsoleColor.DarkGray)));
            foreach (string w in Wrap(preset < 0 ? "P picks a preset again" : PRESET_INFO[preset], 36)) right.Add(Line(S("     " + w, ConsoleColor.DarkGray)));
            right.Add(Line());
            right.Add(Sec("IN GAME"));
            right.Add(Line(S("  "), B(ScanFreelook), S(" freelook  ", ConsoleColor.DarkGray), B(ScanNoclip), S(" noclip  ", ConsoleColor.DarkGray), B(ScanDistance), S(" view", ConsoleColor.DarkGray)));
            right.Add(Line(S("  "), B(ScanStereo), S(" stereo swap", ConsoleColor.DarkGray)));
            right.Add(Line());
            right.Add(Line(S("  "), S(" BETA ", ConsoleColor.Black, ConsoleColor.DarkYellow), S(" new in 1.1.0  ", ConsoleColor.DarkGray), S(" EXPERIMENTAL ", ConsoleColor.White, ConsoleColor.DarkRed), S(" unfinished", ConsoleColor.DarkGray)));
            for (int i = 0; i < Math.Max(left.Count, right.Count); i++)
            {
                int n = i < left.Count ? Put(left[i]) : 0;
                Console.Write(new string(' ', Math.Max(0, 42 - n)));
                if (i < right.Count) Put(right[i]);
                Console.WriteLine();
            }
            Rule('─');
            // help for the key pressed last, and the warnings that matter
            if (DisplayRefused != "") Warn(DisplayWarning());
            if (Display == 2 && !hdOkNow) Warn(HdName() + " " + why + ": 320x400 is used");
            if (demoMissing) Warn("demo " + LaunchTarget + " not found in the game folder (see README)");
            switch (lastKey)
            {
                case '1': Note(HdHelp()); break;
                case '2': Note("widescreen: STRETCHED = DOSBox stretches the picture, camera corrected; TRUE (HD) = 848x480, the 3D in real 16:9, HUD stretched (needs launching from here)"); break;
                case '3': Note("more ground detail far away (steep walls stop looking like a saw); costs 10-20 % fps"); break;
                case '4': Note("view distance at mission start; " + KeyName(ScanDistance) + " cycles it in game"); break;
                case '5': Note("mouse freelook: " + KeyName(ScanFreelook) + " in game; sensitivity and inverted look in TNPlus.ini"); break;
                case '6': Note("noclip: " + KeyName(ScanNoclip) + " in game, fly through everything; speed in TNPlus.ini"); break;
                case '7': Note("DOSBox and the game's SB16 driver swap left and right; " + KeyName(ScanStereo) + " swaps the effects to compare"); break;
                case '8':
                    Note(MUSIC_INFO[music]);
                    if (!awe) Note("optional AWE32 music: put awe32.raw (AWE32 ROM, 1 MB, not included) next to TNPlus.exe, see README");
                    else if (music == 3) Note("AWE32: experimental, checked against the game's own driver, not on a real card");
                    break;
                case '9': Note("above ~30 fps the game cannot hit moving targets (multipulsar, drones): fixed at any speed"); break;
                case 'L': Note("the two 1996 demos shipped with GOG and Steam have missions the full game hasn't; no HD there yet"); break;
                default: Note("presets set 1 to 6 at once; stereo fix, music and the hit fix are yours to choose"); break;
            }
            Rule('─');
            C("  ENTER ", ConsoleColor.Black, ConsoleColor.Green); C(" launch      ", ConsoleColor.Gray);
            Key("A"); C("attach to a running game      ", ConsoleColor.Gray);
            Key("Q"); C("quit\n", ConsoleColor.Gray);
            Rule('═');
            C("  Anti-cheat: this tool edits DOSBox's memory like a game trainer. It never touches other\n", ConsoleColor.DarkGray);
            C("  programs, but QUIT IT (Q) before playing online games protected by an anti-cheat.\n", ConsoleColor.DarkGray);
            Console.ResetColor();
            ConsoleKeyInfo k = Console.ReadKey(true);
            lastKey = char.ToUpperInvariant(k.KeyChar);
            switch (lastKey)
            {
                case 'P': ApplyPreset(preset < 0 ? 2 : (preset + 1) % 3); break;
                case 'L': LaunchTarget = (LaunchTarget + 1) % 3; break;
                case '1': Display = (Display + 1) % 3; DisplayRefused = ""; break;
                case '2': SetWideMode((WideMode() + 1) % 4); break;
                case '3': OptDetail = (OptDetail + 1) % 3; break;
                case '4': OptDistance = (OptDistance + 1) % DIST_NAMES.Length; break;
                case 'O': OptObjDist = (OptObjDist + 1) % 3; break;
                case 'V': OptFov = (OptFov + 1) % FOV_NAMES.Length; break;
                case '5': OptFreelook = !OptFreelook; break;
                case '6': OptNoclip = !OptNoclip; break;
                case '7': OptStereoFix = !OptStereoFix; break;
                case '8': OptMusic = (EffectiveMusic() + 1) % (AweRom() != null ? 4 : 3); break;
                case '9': OptHitFix = !OptHitFix; break;
                case '0': OptPhysFix = !OptPhysFix; break;
                case 'S': OptThickSmoke = !OptThickSmoke; break;
                case 'G':
                    if (installs.Count > 0) { GameDir = installs[(installs.IndexOf(GameDir) + 1) % installs.Count]; if (installs.Count > 1) GameDirSet = ""; }
                    break;
                case 'A': ApplyDisplay(); SaveSettings(); Console.Clear(); return true;
                case 'Q': SaveSettings(); return false;
                default:
                    if (k.Key == ConsoleKey.Enter)
                    {
                        if (demoMissing) break;
                        ApplyDisplay();
                        SaveSettings();
                        Console.Clear();
                        if (!Launch()) { Console.WriteLine("Press a key..."); Console.ReadKey(true); continue; }
                        return true;
                    }
                    break;
            }
            SaveSettings();
        }
    }

    // ---- menu drawing helpers
    static char lastKey = 'P';                      // the help line under the table follows the last key
    struct Seg { public string T; public ConsoleColor Fg, Bg; public bool HasBg; }
    static Seg S(string t) { return new Seg { T = t, Fg = ConsoleColor.Gray }; }
    static Seg S(string t, ConsoleColor fg) { return new Seg { T = t, Fg = fg }; }
    static Seg S(string t, ConsoleColor fg, ConsoleColor bg) { return new Seg { T = t, Fg = fg, Bg = bg, HasBg = true }; }
    static Seg B(int scan) { return S(" " + KeyName(scan) + " ", ConsoleColor.White, ConsoleColor.DarkMagenta); }
    static Seg Val(string v) { return S(" " + v + " ", ConsoleColor.Black, ConsoleColor.Yellow); }
    static Seg Sw(bool on) { return on ? S(" ON ", ConsoleColor.Black, ConsoleColor.Green) : S(" off ", ConsoleColor.DarkGray); }
    static List<Seg> Line(params Seg[] segs) { return new List<Seg>(segs); }
    static List<Seg> Sec(string name) { return Line(S("  " + name, ConsoleColor.DarkCyan)); }
    // one setting: key, label, value, optional badge and in-game key
    static List<Seg> Opt(string key, string label, Seg value, string tag, int scan)
    {
        List<Seg> l = Line(S("   "), S(" " + key + " ", ConsoleColor.Black, ConsoleColor.Cyan), S(" " + label.PadRight(19)), value);
        if (tag != null) { l.Add(S(" ")); l.Add(tag == "EXPERIMENTAL" ? S(" " + tag + " ", ConsoleColor.White, ConsoleColor.DarkRed) : S(" " + tag + " ", ConsoleColor.Black, ConsoleColor.DarkYellow)); }
        if (scan != 0) { l.Add(S(" ")); l.Add(B(scan)); }
        return l;
    }
    static int Put(List<Seg> l)
    {
        int n = 0;
        foreach (Seg g in l) { if (g.HasBg) C(g.T, g.Fg, g.Bg); else C(g.T, g.Fg); n += g.T.Length; }
        return n;
    }
    static List<string> Wrap(string s, int width)
    {
        List<string> o = new List<string>(); string cur = "";
        foreach (string w in s.Split(' '))
        {
            if (cur.Length + w.Length + 1 > width && cur != "") { o.Add(cur); cur = ""; }
            cur = cur == "" ? w : cur + " " + w;
        }
        if (cur != "") o.Add(cur);
        return o;
    }
    static void C(string s, ConsoleColor fg) { Console.ForegroundColor = fg; Console.Write(s); Console.ResetColor(); }
    static void C(string s, ConsoleColor fg, ConsoleColor bg)
    {
        Console.ForegroundColor = fg; Console.BackgroundColor = bg; Console.Write(s); Console.ResetColor();
    }
    static void Rule(char c) { C("  " + new string(c, 88) + "\n", ConsoleColor.DarkCyan); }
    static void Section(string name) { C("  " + name + "\n", ConsoleColor.DarkCyan); }
    static void Key(string k) { C(" " + k + " ", ConsoleColor.Black, ConsoleColor.Cyan); Console.Write(" "); }
    static void Row(string k, string label) { Console.Write("   "); Key(k); C(label.PadRight(34), ConsoleColor.Gray); }
    static void Row(string k, string label, int scan)
    {
        Console.Write("   "); Key(k); C(label + " ", ConsoleColor.Gray);
        string b = KeyName(scan);
        Bind(b);
        Console.Write(new string(' ', Math.Max(1, 34 - label.Length - 1 - (b.Length + 2))));
    }
    // row with a status badge after the label (and a dim word saying what the badge is about)
    static void Row(string k, string label, string tag, string about)
    {
        Console.Write("   "); Key(k); C(label + " ", ConsoleColor.Gray);
        Tag(tag);
        if (about != null) C(" " + about, ConsoleColor.DarkGray);
        Console.Write(new string(' ', Math.Max(1, 34 - label.Length - 1 - (tag.Length + 2) - (about != null ? about.Length + 1 : 0))));
    }
    // status badges: BETA = new in this version (dark yellow), EXPERIMENTAL = unfinished (red)
    static void Tag(string t)
    {
        if (t == "EXPERIMENTAL") C(" " + t + " ", ConsoleColor.White, ConsoleColor.DarkRed);
        else C(" " + t + " ", ConsoleColor.Black, ConsoleColor.DarkYellow);
    }
    // in-game key: magenta, so it is not confused with the menu keys (cyan)
    static void Bind(string key) { C(" " + key + " ", ConsoleColor.White, ConsoleColor.DarkMagenta); }
    static void InGame(int scan1, string what1, int scan2, string what2)
    {
        C("        in game: ", ConsoleColor.DarkGray); Bind(KeyName(scan1)); C(" " + what1, ConsoleColor.DarkGray);
        if (what2 != null) { C(",  ", ConsoleColor.DarkGray); Bind(KeyName(scan2)); C(" " + what2, ConsoleColor.DarkGray); }
        Console.WriteLine();
    }
    static void Note(string s) { C("        " + s + "\n", ConsoleColor.DarkGray); }
    static void Warn(string s) { C("        " + s + "\n", ConsoleColor.Yellow); }
    static void Toggle(bool on)
    {
        if (on) C(" ON ", ConsoleColor.Black, ConsoleColor.Green); else C(" off ", ConsoleColor.DarkGray);
        Console.WriteLine();
    }
    static void Choices(string[] names, int cur)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (i == cur) C(" " + names[i] + " ", ConsoleColor.Black, ConsoleColor.Yellow);
            else C(" " + names[i] + " ", ConsoleColor.DarkGray);
            if (i < names.Length - 1) C("·", ConsoleColor.DarkGray);
        }
    }
    static string Shorten(string s, int n) { return s.Length <= n ? s : "..." + s.Substring(s.Length - n + 3); }

    static string InstallKind(string dir)
    {
        string d = dir.ToLowerInvariant();
        if (d.Contains(Path.DirectorySeparatorChar + "steamapps" + Path.DirectorySeparatorChar)) return "STEAM";
        if (File.Exists(Path.Combine(dir, "goggame-1434984562.info")) || d.Contains("gog galaxy")) return "GOG";
        return "OTHER";
    }

    static string exeLangDir = null, exeLang = "";
    static string ExeLanguage(string dir)
    {
        if (dir == exeLangDir) return exeLang;
        exeLangDir = dir; exeLang = "";
        try
        {
            string sha = ExeSha(File.ReadAllBytes(Path.Combine(dir, "TNOVA", "__FF.EXE")));
            if (KnownSha(sha)) exeLang = EnglishSha(sha) ? "English" : "French";
        }
        catch { }
        return exeLang;
    }

    // Music: AWE32 and Roland = General MIDI on the MPU-401 (DOSBox plays it with FluidSynth and the AWE32 bank,
    // or with the system synthesizer), FM = the original Sound Blaster synthesis. Written in the TN.CFG of the game
    // or demo being launched (original kept once).
    static bool RolandPort(string line) { return line.Trim().StartsWith("midi_io ") && line.Trim().Substring(8).Trim() == "816"; }
    static void ApplyMusic(string dirName)
    {
        int music = EffectiveMusic();
        if (music == 2) return;
        try
        {
            string cfg = Path.Combine(GameDir, dirName, "TN.CFG");
            if (!File.Exists(cfg)) return;
            string[][] want = music != 1
                ? new[] { new[] { "midi_num", "12" }, new[] { "midi_io", "816" }, new[] { "midi_extra", "1" } }
                : new[] { new[] { "midi_num", "3" } };
            List<string> lines = new List<string>(File.ReadAllLines(cfg));
            bool changed = false;
            foreach (string[] w in want)
            {
                int i = lines.FindIndex(l => l.Trim().StartsWith(w[0] + " "));
                string line = w[0] + " " + w[1];
                if (i < 0) { lines.Add(line); changed = true; }
                else if (lines[i].Trim() != line) { lines[i] = line; changed = true; }
            }
            // FM looks for its chip at midi_io only: at Roland's 816 there is none, and the game has no music at all. The port of the
            // first TN.CFG again, or no port (the game then finds the chip by itself).
            int io = music == 1 ? lines.FindIndex(RolandPort) : -1;
            if (io >= 0)
            {
                string kept = cfg + ".tnplus-original";
                string own = File.Exists(kept) ? new List<string>(File.ReadAllLines(kept)).Find(l => l.Trim().StartsWith("midi_io ") && !RolandPort(l)) : null;
                if (own != null) lines[io] = own; else lines.RemoveAt(io);
                changed = true;
            }
            if (!changed) return;
            if (!File.Exists(cfg + ".tnplus-original")) File.Copy(cfg, cfg + ".tnplus-original");
            File.WriteAllLines(cfg, lines.ToArray());
            Console.WriteLine("Music set to " + (music == 1 ? "FM" : "General MIDI") + " (" + dirName + "\\TN.CFG, original kept as TN.CFG.tnplus-original).");
        }
        catch { }
    }

    // "The game's own" picked: the three lines above as they were before TN+ wrote its own (TN.CFG.tnplus-original). Once, when
    // it is picked, and only while they are still what TN+ wrote: what the player set in the game since then is his
    static readonly string[] MUSIC_LINES = { "midi_num", "midi_io", "midi_extra" };
    static void OwnMusicBack(string game)
    {
        if (!IsInstall(game)) return;
        foreach (string d in TARGET_DIRS)
            try
            {
                string cfg = Path.Combine(game, d, "TN.CFG"), kept = cfg + ".tnplus-original";
                if (!File.Exists(cfg) || !File.Exists(kept)) continue;
                List<string> now = new List<string>(File.ReadAllLines(cfg)), first = new List<string>(File.ReadAllLines(kept));
                Func<List<string>, string, int> at = (l, k) => l.FindIndex(x => x.Trim().StartsWith(k + " "));
                Func<string, string> val = k => { int i = at(now, k); return i < 0 ? "" : now[i].Trim().Substring(k.Length).Trim(); };
                bool roland = val("midi_num") == "12" && val("midi_io") == "816" && val("midi_extra") == "1";
                if (!roland && val("midi_num") != "3") continue;
                foreach (string k in MUSIC_LINES)
                {
                    if (!roland && k != "midi_num") continue;      // (FM: only that one was changed)
                    int i = at(now, k), j = at(first, k);
                    if (i >= 0 && j >= 0) now[i] = first[j];
                    else if (i >= 0) now.RemoveAt(i);
                    else if (j >= 0) now.Add(first[j]);
                }
                File.WriteAllLines(cfg, now.ToArray());
            }
            catch { }
    }

    // AWE32: the game's FF.SBK and the AWE32 ROM turned into a SoundFont 2 for DOSBox's FluidSynth (see AweBank.cs),
    // rebuilt at each launch. Without the ROM (awe32.raw next to TNPlus.exe) the choice does not exist.
    static string AweRom()
    {
        string rom = Path.Combine(ExeDir, "awe32.raw");
        try { return File.Exists(rom) && new FileInfo(rom).Length == AweBank.ROM_SIZE ? rom : null; }
        catch { return null; }
    }
    static int EffectiveMusic() { return OptMusic == 3 && AweRom() == null ? 0 : OptMusic; }

    static string PrepareAwe(string dirName)
    {
        try
        {
            string sbk = Path.Combine(GameDir, dirName, "SOUND", "FF.SBK");
            if (!File.Exists(sbk)) sbk = Path.Combine(GameDir, "TNOVA", "SOUND", "FF.SBK");
            if (!File.Exists(sbk)) { Console.WriteLine("AWE32 music: FF.SBK not found, the Windows MIDI synthesizer is used."); return null; }
            string mdi = Path.Combine(Path.GetDirectoryName(sbk), "SBAWE32.MDI"), aweNote;
            byte[] sf2 = AweBank.Build(sbk, mdi, AweBank.DlsPath(), File.ReadAllBytes(AweRom()), !OptAweExact, !OptAweExact, out aweNote);
            Console.WriteLine("AWE32 bank: " + aweNote + ".");
            string path = Path.Combine(ExeDir, "TNPlus_awe32.sf2");
            File.WriteAllBytes(path, sf2);
            string conf = Path.Combine(ExeDir, "TNPlus_music.conf");
            File.WriteAllText(conf, AweMusicConf(path));
            Console.WriteLine("AWE32: DOSBox's chorus " + AweChorus() + ", reverb " + AweReverb() + " (awe32_chorus, awe32_reverb in TNPlus.ini).");
            Console.WriteLine("Music: AWE32 bank with the AWE32 ROM samples.");
            return conf;
        }
        catch (Exception e)
        {
            Console.WriteLine("AWE32 music unavailable (" + e.Message + "), the Windows MIDI synthesizer is used.");
            return null;
        }
    }

    // The music conf of the AWE32 choice: DOSBox's FluidSynth with the soundfont made from the game's bank, its chorus and
    // its reverb as awe32_chorus / awe32_reverb say. Only this choice gets a music conf: Roland (and AWE32 without its
    // ROM) goes to the Windows MIDI synthesizer through the edition's own DOSBox config, no FluidSynth, nothing of this.
    static string AweMusicConf(string soundfont)
    {
        return "# Terra Nova Plus: AWE32 music (the game's FF.SBK bank) played by FluidSynth\r\n" +
            "[midi]\r\nmididevice = fluidsynth\r\n[fluidsynth]\r\nsoundfont = " + soundfont + "\r\n" +
            "fsynth_chorus = " + AweChorus() + "\r\nfsynth_reverb = " + AweReverb() + "\r\n";
    }

    // awe32_chorus / awe32_reverb as DOSBox Staging 0.82 takes them (fsynth_chorus / fsynth_reverb): "auto", "on", "off",
    // or its custom values, "voices level speed depth wave" for the chorus (voices a whole number, wave sine or triangle),
    // "room damping width level" for the reverb, each within the range DOSBox checks (0.82.2 refuses a room above 1).
    // Null when the value is none of these. DOSBox reads the numbers with a decimal point whatever the language of
    // Windows, and quietly takes its own default for one it refuses: here they are plain digits, always written with a
    // point, the words in lower case as DOSBox compares them. A decimal comma typed in the ini (the French and German
    // way) is read as the point it stands for, so that such a line is not dropped for the default.
    static readonly double[][] AWE_CHORUS_RANGE = { new[] { 0.0, 99 }, new[] { 0.0, 10 }, new[] { 0.1, 5 }, new[] { 0.0, 21 } };
    static readonly double[][] AWE_REVERB_RANGE = { new[] { 0.0, 1 }, new[] { 0.0, 1 }, new[] { 0.0, 100 }, new[] { 0.0, 1 } };
    static string AweFx(string value, bool chorus)
    {
        if (value == null) return null;
        string[] t = value.Trim().Trim('"').ToLowerInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        if (t.Length == 1) return t[0] == "auto" || t[0] == "on" || t[0] == "off" ? t[0] : null;
        if (t.Length != (chorus ? 5 : 4)) return null;
        System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
        double[][] range = chorus ? AWE_CHORUS_RANGE : AWE_REVERB_RANGE;
        string[] o = new string[t.Length];
        for (int i = 0; i < 4; i++)
        {
            // digits, and a decimal point (or comma) except for the number of voices: no sign, no exponent, no thousands
            System.Globalization.NumberStyles style = chorus && i == 0 ? System.Globalization.NumberStyles.None : System.Globalization.NumberStyles.AllowDecimalPoint;
            double d;
            if (!double.TryParse(t[i].Replace(',', '.'), style, inv, out d) || !(d >= range[i][0] && d <= range[i][1])) return null;   // (NaN: refused too)
            o[i] = d.ToString("0.######", inv);
        }
        if (chorus)
        {
            if (t[4] != "sine" && t[4] != "triangle") return null;
            o[4] = t[4];
        }
        return string.Join(" ", o);
    }
    // what goes to the music conf and back to the ini: a value that is not valid gives the default
    static string AweChorus() { return AweFx(OptAweChorus, true) ?? AWE_CHORUS; }
    static string AweReverb() { return AweFx(OptAweReverb, false) ?? AWE_REVERB; }
    // from the ini: a value that is not valid gives the default, and LoadSettings' message
    static string AweFxIni(string value, bool chorus, string line)
    {
        string r = AweFx(value, chorus);
        if (r == null) Console.WriteLine("Ignored bad setting: " + line);
        return r ?? (chorus ? AWE_CHORUS : AWE_REVERB);
    }

    // the ini's display: a value that is none of the three is taken as HD, the default, and said (it gave ORIGINAL)
    static int DisplayIni(string value, string line)
    {
        int d = Array.IndexOf(DISPLAY_NAMES, value.ToUpperInvariant());
        DisplayRefused = d < 0 ? "display = " + value : "";
        if (d < 0) Console.WriteLine("Ignored bad setting: " + line);
        return d < 0 ? 2 : d;
    }
    static string DisplayWarning() { return Middle(DisplayRefused, 40).Trim() + " in TNPlus.ini is not known, taken as HD (ORIGINAL, 320X400 or HD)"; }

    static string OnOff(bool b) { return b ? "[ON]" : "[off]"; }
    static string Line(string key, string label, string value) { return "  " + key + "  " + label.PadRight(50) + value; }

    // a character that no path can have (a quote or a < typed in game_dir, a damaged file): the program would fall over it
    static bool BadPath(string dir) { return dir.IndexOfAny(Path.GetInvalidPathChars()) >= 0; }

    static bool IsInstall(string dir)
    {
        return dir != "" && !BadPath(dir) && File.Exists(Path.Combine(dir, "_DOSBOX", "dosbox-staging.exe"))
            && File.Exists(Path.Combine(dir, "_DOSBOX", "dosbox_terranova_windows.conf"));
    }

    // GOG's default build (its "1.08", 2019) runs the same exe in DOSBox 0.74, the game in TN\ and the configs next to
    // it. The tool needs the build Steam ships (DOSBox Staging in _DOSBOX\, the game in TNOVA\), which GOG offers as
    // its Beta branch. Such a folder is not an install, but the tool says what to do with it.
    const string OLD_GOG = "GOG's default build (1.08): in GOG Galaxy switch the game to its Beta branch (see README)";
    static string oldGogDir = "";
    static bool IsOldGog(string dir)
    {
        return dir != "" && !BadPath(dir) && !IsInstall(dir) && (File.Exists(Path.Combine(dir, "TN", "__FF.EXE"))
            || File.Exists(Path.Combine(dir, "dosboxTerraNova.conf")));
    }

    // Why a folder is not a game the tool can launch, null when it is one: [0] the file that is missing and the folder
    // it should be in, [1] what to do. Two cases are known by name: Steam's native Linux edition (its _DOSBOX holds
    // TerraNova.sh and a Linux DOSBox, none of the Windows files the tool starts) and GOG's default build.
    // (#13: "force Proton" was not enough: Steam's box has another name and shows no Proton until it is ticked. The
    // first line fits the window's row, 130 characters; the second goes to the help line, the console and --launch)
    const string LINUX_STEAM = "Steam's Linux edition: Properties > Compatibility, tick \"Force the use of a specific Steam Play compatibility tool\", pick a Proton";
    const string LINUX_STEAM_MORE = "This is done in Steam, on the game (right-click it, Properties). The Linux edition has no Windows DOSBox; with a Proton chosen, Steam downloads the game's Windows files. Then start Terra Nova Plus again";
    // [2] of InstallProblem when there is more to say than the row holds
    static string WhyMore(string[] why) { return why != null && why.Length > 2 ? ". " + why[2] : ""; }
    static string[] InstallProblem(string dir)
    {
        if (IsInstall(dir)) return null;
        if (BadPath(dir)) return new[] { "Windows can't read this as a folder: " + dir.Replace('\0', ' '), "game_dir must be the game's folder, without quotes or anything after it" };
        if (!Directory.Exists(dir)) return new[] { "this folder does not exist: " + dir, "game_dir must be the game's folder, the one that holds TNOVA and _DOSBOX" };
        string db = Path.Combine(dir, "_DOSBOX");
        bool exe = File.Exists(Path.Combine(db, "dosbox-staging.exe"));
        string what = !Directory.Exists(db) ? "the _DOSBOX folder is missing in " + dir
            : (exe ? "dosbox_terranova_windows.conf" : "dosbox-staging.exe") + " is missing in " + db;
        if (!exe && File.Exists(Path.Combine(db, "TerraNova.sh"))) return new[] { what, LINUX_STEAM, LINUX_STEAM_MORE };
        if (IsOldGog(dir)) return new[] { what, OLD_GOG };
        string up = "";
        try { up = Path.GetDirectoryName(dir.TrimEnd('\\', '/')) ?? ""; } catch { }
        if (IsInstall(up)) return new[] { what, "game_dir must be the folder above, the one that holds TNOVA and _DOSBOX: " + up };
        return new[] { what, Directory.Exists(db) ? "the Windows edition has this file: check the game's files in Steam or GOG Galaxy"
            : "game_dir must be the game's folder, the one that holds TNOVA and _DOSBOX (Steam, or GOG's Beta branch)" };
    }

    // The game folder to use: game_dir of the ini when it is a game, else the first one found (GOG, Steam). A game_dir
    // that is refused is never forgotten: it stays in the ini (SaveSettings) with the reason shown, and is taken
    // again as soon as it is a game (files added, Proton forced...).
    static string GameDirSet = "";                  // the ini's game_dir while it is refused
    static string[] GameDirWhy = null;              // InstallProblem of it
    static List<string> ResolveGameDir()
    {
        if (GameDirSet != "" && IsInstall(GameDirSet)) { GameDir = GameDirSet; GameDirSet = ""; }
        if (GameDir != "" && !IsInstall(GameDir)) GameDirSet = GameDir;
        List<string> installs = FindInstalls();
        if (GameDirSet != "" && IsOldGog(GameDirSet)) oldGogDir = GameDirSet;
        if (GameDir == "" || !IsInstall(GameDir)) GameDir = installs.Count > 0 ? installs[0] : "";
        GameDirWhy = GameDirSet != "" ? InstallProblem(GameDirSet) : null;
        return installs;
    }

    static List<string> FindInstalls()
    {
        List<string> res = new List<string>();
        oldGogDir = "";
        Action<string> add = d =>
        {
            if (d == null) return;
            if (IsOldGog(d)) oldGogDir = d;
            if (IsInstall(d) && !res.Exists(x => string.Equals(x, d, StringComparison.OrdinalIgnoreCase))) res.Add(d);
        };
        try   // GOG
        {
            foreach (string root in new[] { @"SOFTWARE\WOW6432Node\GOG.com\Games\1434984562", @"SOFTWARE\GOG.com\Games\1434984562" })
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(root))
                    if (k != null) add(k.GetValue("path") as string);
        }
        catch { }
        try   // Steam libraries
        {
            string steam = null;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                if (k != null) steam = k.GetValue("SteamPath") as string;
            if (steam != null)
            {
                List<string> libs = new List<string> { steam };
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
                foreach (string lib in libs)
                    add(Path.Combine(lib.Replace('/', '\\'), "steamapps", "common", "Terra Nova Strike Force Centauri"));
            }
        }
        catch { }
        if (GameDir != "") add(GameDir);
        return res;
    }

    // The 1996 demos ship ready to run with the GOG and Steam editions (TNDEMO1 / TNDEMO2 next to TNOVA).
    static bool HasDemo(string dir, int n)
    {
        return dir != "" && File.Exists(Path.Combine(dir, TARGET_DIRS[n], "TNDEMO.BAT")) && File.Exists(Path.Combine(dir, TARGET_DIRS[n], "TN.CFG"));
    }

    // DOSBox [autoexec] for the chosen target: the game keeps the edition's own launch file, with the stereo
    // fix inserted before the game starts (an [autoexec] in a later -conf would only run after EXIT) and the game
    // started in place of the edition's menu (SkipEditionMenu).
    // The editions ship DOSBox with few CPU cycles (Steam: 115000) and the game is CPU bound in the emulator, HD
    // even more (measured on the same mission in HD: 14.5 fps at 115000 cycles, 36.5 at 300000). The launch
    // conf imposes cpu_cycles unless the setting is 0, with cpu_throttle: some views cost the host far more per
    // emulated cycle (infrared: 0.55 -> 0.70 core at 700000 in the same scene, the game then runs code it
    // generates in memory), and when the host cannot keep up DOSBox lowers the cycles for a moment instead of
    // falling behind (lag and choppy sound). The game copes with a varying frame rate (hit and physics fixes).
    // 1280x720 on a Ryzen 7 9800X3D, calm mission start: 50 fps at 1000000 (DOSBox at 0.85 core, held back by the
    // cycles), 57-67 at 1400000 (0.95-0.99 core); with the speed fixes, full view ~57 at 1400000, ~63 at 1700000, ~65
    // at 2000000 (0.93 core). cpu_cycles_protected: the game runs in protected mode, where a value
    // from DOSBox's own config (dosbox-staging.conf) would otherwise win.
    static string CpuSection(string db)
    {
        if (CpuCycles <= 0) return "";
        string cur = "?";
        try
        {
            Match m = Regex.Match(File.ReadAllText(Path.Combine(db, "dosbox_terranova_windows.conf")), @"(?m)^\s*cpu_cycles\s*=\s*(\S+)");
            if (m.Success) cur = m.Groups[1].Value;
        }
        catch { }
        if (cur != CpuCycles.ToString()) Console.WriteLine("DOSBox CPU cycles: " + CpuCycles + " (the game's own config says " + cur + "; cpu_cycles in TNPlus.ini, 0 = leave it)");
        return "[cpu]\r\ncpu_cycles = " + CpuCycles + "\r\ncpu_cycles_protected = auto\r\ncpu_throttle = true\r\n";
    }

    // DOSBox shows the DOS screen at the DOS mode's own rate, 70 times a second in every mode of the game. A picture waits for the next
    // of those turns, then DOSBox takes a whole turn to draw it: 21 ms between the game's last pixel and the player's
    // screen, and a game at 75 to 95 pictures a second has pictures nobody sees. Three times that rate (210) makes it 7 ms.
    //   presentation_mode = vfr           only a new picture is handed to the screen; `auto` would hand all 210 of them to a
    //                                     fast screen, and lose new ones on a 60 Hz screen
    //   vga_render_per_scanline = false   DOSBox draws its screen in 4 parts instead of line by line: pays for the 140 turns more
    // The same on a 60, 144 or 240 Hz screen. The game waits for the turns of the screen in its fades only: see RETRACE_AT.
    // Not for the demos (their fades are elsewhere), nor when the player's own config sets a rate, a mode or the vsync
    // (every picture would then wait for the screen), nor in Uplink, whose hidden game shows its screen to nobody.
    const int SCREEN_TURNS = 3;                     // of the emulated screen for one of the 1996 screen
    static bool quickScreen = false;                // the game was started with that rate
    static string ScreenSection(string db, int target)
    {
        quickScreen = false;
        if (target != 0) return "";
        string rate = "dos_rate = " + 70 * SCREEN_TURNS;
        if (ExtraConf != null) { quickScreen = Regex.IsMatch(ReadConf(ExtraConf), @"(?m)^\s*" + rate + @"\s*$"); return ""; }
        string own = ReadConf(Path.Combine(db, "dosbox_terranova_windows.conf"));
        foreach (string s in new[] { "dos_rate:default", "presentation_mode:auto", "vsync:auto|off|false" })
        {
            Match m = Regex.Match(own, @"(?m)^\s*" + s.Split(':')[0] + @"\s*=\s*(\S+)");
            if (m.Success && Array.IndexOf(s.Split(':')[1].Split('|'), m.Groups[1].Value.ToLowerInvariant()) < 0) return "";
        }
        quickScreen = true;
        return "[dosbox]\r\n" + rate + "\r\nvga_render_per_scanline = false\r\n[sdl]\r\npresentation_mode = vfr\r\n";
    }

    static string ReadConf(string path)
    {
        try { return File.ReadAllText(path); }
        catch { return ""; }
    }

    // The digital editions (Steam, GOG) start the full game through a DOS menu of their own, TNOVA.BAT at the game root:
    // it waits for a key (1 = play) and comes back when the game is left (Q closes DOSBox). Its option 1 does
    // CD ..\TNOVA from the root, CLS, CALL TN.BAT and sets nothing else: the same in place of the menu's line starts
    // the game on its own, and the edition's EXIT then closes DOSBox when the game is left. Another layout (no such
    // line, no TNOVA\TN.BAT on the C: the edition mounts) is left as it is. edition_menu = 1 keeps the menu.
    static string SkipEditionMenu(string text, string db)
    {
        int i = text.IndexOf("[autoexec]", StringComparison.OrdinalIgnoreCase);
        if (i < 0 || !File.Exists(Path.Combine(db, "..", "TNOVA", "TN.BAT"))) return text;
        return text.Substring(0, i) +
            Regex.Replace(text.Substring(i), @"(?im)^[ \t]*CALL[ \t]+TNOVA\.BAT[ \t]*(?=\r?$)", "CD \\TNOVA\r\nCALL TN.BAT");
    }

    static string WriteLaunchConf(string db, int target)
    {
        string mixer = OptStereoFix ? "mixer sb reverse /noshow\r\n" : "";
        string text;
        string stock = Path.Combine(db, "dosbox_terranova_windows_launch.conf");
        if (target == 0)
        {
            text = File.ReadAllText(stock);
            int i = text.IndexOf("[autoexec]", StringComparison.OrdinalIgnoreCase);
            if (i >= 0)
            {
                int eol = text.IndexOf('\n', i);
                text = eol < 0 ? text + "\r\n" + mixer : text.Insert(eol + 1, mixer);
            }
            if (!OptEditionMenu) text = SkipEditionMenu(text, db);
        }
        else
            text = "# Terra Nova Plus: " + TARGET_NAMES[target] + "\r\n[autoexec]\r\n" + mixer +
                "mount C \"..\"\r\nC:\r\nCD \\" + TARGET_DIRS[target] + "\r\nCLS\r\nCALL TNDEMO.BAT\r\nEXIT\r\n";
        if (OptKeepDos)                             // tests: the DOS window stays after the game, with its last message
            text = Regex.Replace(text, @"(?im)^\s*EXIT\s*$", "REM EXIT");
        string path = Path.Combine(ExeDir, "TNPlus_launch.conf");
        // a mouse bind on the middle button: DOSBox would release the captured mouse on that click
        bool mid = GameKeys.Exists(g => g.Mouse == 1) || Array.IndexOf(ToolMouse, 1) >= 0;
        string scale = OptScaling == 1 ? "[sdl]\r\noutput = opengl\r\n[render]\r\nglshader = sharp\r\n" : "";
        // the key map copy is for the KEYBOARD tab, which needs the full game's prepared exe (not the demos)
        File.WriteAllText(path, CpuSection(db) + ScreenSection(db, target) + scale + (target == 0 ? LaunchMapper(db) : "") + (mid ? "[mouse]\r\nmouse_middle_release = false\r\n" : "") + text);
        return path;
    }

    static bool Launch()
    {
        if (!IsInstall(GameDir))
        {
            string[] why = GameDir != "" ? InstallProblem(GameDir) : GameDirSet != "" ? GameDirWhy : null;
            if (why != null) Console.WriteLine("Game folder refused (game_dir in TNPlus.ini): " + why[0] + ".\r\n" + why[1] + WhyMore(why) + ".");
            else Console.WriteLine(oldGogDir != "" ? OLD_GOG + "." : "Game folder not found. Set game_dir in TNPlus.ini, or start the game yourself and choose A.");
            return false;
        }
        if (Process.GetProcessesByName("dosbox-staging").Length > 0)
        {
            Console.WriteLine("DOSBox is already running: attaching to it" +
                (OptWide ? " (widescreen needs the game to be started from this tool: restart it from here)." : "."));
            return true;
        }
        bool demo = LaunchTarget > 0;
        if (demo && !HasDemo(GameDir, LaunchTarget))
        {
            Console.WriteLine(TARGET_NAMES[LaunchTarget] + " not found in " + Path.Combine(GameDir, TARGET_DIRS[LaunchTarget]) + ": see README (demos).");
            return false;
        }
        ApplyMusic(TARGET_DIRS[LaunchTarget]);
        hdState = demo ? -1 : 0;                    // HD only knows the full game's executable
        hdExeReady = false;
        // changed game keys too (the default ones as well: Previous target leaves freelook's Y): their code and
        // tables go in the free area of the prepared exe
        if ((OptHD || OptDetail > 0 || OptFov > 0 || OptWide || OptObjDist > 0 || GameKeys.Exists(g => g.Moved)) && !demo)
        {
            string why;
            hdExeReady = PrepareExeForHd(out why);
            Console.WriteLine(hdExeReady ? "__FF.EXE: " + why : "HD, far smooth terrain and game keys unavailable: " + why);
            if (!OptHD) hdExeReady = false;
        }
        string db = Path.Combine(GameDir, "_DOSBOX");
        string args = "-conf dosbox_terranova_windows.conf -conf \"" + WriteLaunchConf(db, LaunchTarget) + "\"";
        if (OptMusic == 3)
            Console.WriteLine(AweRom() != null ? "AWE32: awe32.raw found."
                : "AWE32: awe32.raw (AWE32 ROM, 1 MB) not found next to TNPlus.exe, Roland GS music instead (see README).");
        if (EffectiveMusic() == 3)
        {
            string music = PrepareAwe(TARGET_DIRS[LaunchTarget]);
            if (music != null) args += " -conf \"" + music + "\"";
        }
        if (OptWide)
        {
            string overlay = Path.Combine(ExeDir, "TNPlus_16x9.conf");
            bool trueWide = OptWideTrue && OptHD && hdExeReady;
            File.WriteAllText(overlay, trueWide
                ? "# Terra Nova Plus: true 16:9 (missions in DOSBox's VESA 848x480; the mouse is captured on click so that it\r\n" +
                  "# stays on the game's cursor over the centred cockpit)\r\n" +
                  "[dosbox]\r\nvesa_modes = all\r\n[render]\r\naspect = stretch\r\ninteger_scaling = off\r\n" +
                  "[mouse]\r\nmouse_capture = onclick\r\n"
                : "# Terra Nova Plus: stretch the 4:3 picture to 16:9 (the tool widens the field of view to match)\r\n" +
                  "[render]\r\naspect = stretch\r\ninteger_scaling = off\r\n");
            launchedTrue = trueWide;
            args += " -conf \"" + overlay + "\"";
        }
        if (ExtraConf != null) args += " -conf \"" + ExtraConf + "\"";
        args += " -noconsole";
        ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(db, "dosbox-staging.exe"), args);
        psi.WorkingDirectory = db;
        psi.UseShellExecute = false;
        PruneMstat(Path.Combine(GameDir, TARGET_DIRS[LaunchTarget]));
        launched = Process.Start(psi);
        launchedWide = OptWide;
        if (!OptWide) launchedTrue = false;
        launchedDemo = demo;
        Console.WriteLine((demo ? TARGET_NAMES[LaunchTarget] : "Game") + " started" + (OptWide ? " in widescreen 16:9." : "."));
        if (!demo && OptEditionMenu) Console.WriteLine("edition_menu = 1: the edition's DOS menu comes first, press 1 there to play.");
        return true;
    }

    // The game makes a scratch file MSTATnnn.RES at each start (the first free name, octal 000 to 777) and only removes
    // it when it is left by its own menu: when DOSBox is closed instead the file stays, and with all 512 names taken
    // the game stays on a black screen. No save needs them. Only with no game running (a running game needs its own),
    // and without insisting where Windows refuses (Program Files)
    static void PruneMstat(string dir)
    {
        if (Process.GetProcessesByName("dosbox-staging").Length > 0) return;
        int n = 0;
        try
        {
            foreach (string f in Directory.GetFiles(dir, "MSTAT???.RES"))
                if (Regex.IsMatch(Path.GetFileName(f), @"^MSTAT[0-7]{3}\.RES$", RegexOptions.IgnoreCase))
                    try { File.Delete(f); n++; } catch { }
        }
        catch { }
        if (n > 0) Console.WriteLine("Removed " + n + " leftover MSTAT file(s) of the game.");
    }

    // ------------------------------------------------------------------ main loop
    static void Run()
    {
        Console.WriteLine(TITLE + " " + VERSION + " running - leave this window open (it can stay minimized).");
        Console.WriteLine("In a mission: " +
            (OptFreelook ? KeyName(ScanFreelook) + " freelook   " : "") +
            (OptNoclip ? KeyName(ScanNoclip) + " noclip   " : "") + KeyName(ScanDistance) + " view distance");
        if (OptFreelook) Console.WriteLine("Freelook switches off in menus (O / Esc) and when the mission ends.");
        if (OptRun && !FromLauncher) Console.WriteLine("Shift + a move key: run (no Bound).");
        if (OptNoclip) Console.WriteLine("Noclip: move keys, Space / Left Ctrl up / down, Left Shift x4. Land before switching it off!");
        if (OptHD) Console.WriteLine(HdNow() + ": missions in 320x400 are shown in HD.");
        Console.WriteLine("When you are done playing, close this window (anti-cheat note: see README).");
        Console.WriteLine();
        attached = false;
        if (launched != null)
            ShowWindow(GetConsoleWindow(), 6);      // minimize: never steal the game's focus
        else                                        // attach mode: stay visible until the game is found
            Say("Waiting for Terra Nova: start the game (this window minimizes once it is found).", 0);

        int vkFree = (int)MapVirtualKey((uint)ScanFreelook, 1), vkClip = (int)MapVirtualKey((uint)ScanNoclip, 1);
        int vkDist = (int)MapVirtualKey((uint)ScanDistance, 1), vkOptions = (int)MapVirtualKey(0x18, 1);
        bool prevSt = false;
        int vkStereo = (int)MapVirtualKey((uint)ScanStereo, 1);
        double lastHd = -10, lastHit = -10, lastPhys = -10, lastObj = -10, lastKeys = 0, lastCave = -10, lastMenu = -10, lastRun = 0, lastCounter = -10;
        // mouse binds (by MOUSE_NAMES index): state seen last pass, command pressed, wheel taps
        int nb = MOUSE_NAMES.Length;                // mouse buttons, wheel notches, then the extended keys
        bool[] mbPrev = new bool[nb], mbPulse = new bool[nb];
        GameKey[] mbSent = new GameKey[nb];
        double[] mbUpAt = new double[nb], mbNext = new double[nb];
        int[] mbQ = new int[nb];
        const int VK_MENU = 0x12, VK_CONTROL = 0x11;
        // noclip moves on the game's Forward / Turn left / Turn right keys and the one on S (W A S D unless changed)
        int kBack = PlainKey("back", 0x2D) == 0x1F ? 0x1F : PlainKey("stop", 0x1F);   // the key on S: Stop (game), Back (presets)
        int[] vkFwd = { (int)MapVirtualKey((uint)PlainKey("fwd", 0x11), 1) }, vkBack = { (int)MapVirtualKey((uint)kBack, 1) };
        // noclip sideways on the keys on A / D: Turn (game) or Sidestep (presets)
        int kLeft = PlainKey("sidel", 0x2C) == 0x1E ? 0x1E : PlainKey("turnl", 0x1E), kRight = PlainKey("sider", 0x2E) == 0x20 ? 0x20 : PlainKey("turnr", 0x20);
        int[] vkLeft = { (int)MapVirtualKey((uint)kLeft, 1) }, vkRight = { (int)MapVirtualKey((uint)kRight, 1) };
        const int VK_ESCAPE = 0x1B, VK_SPACE = 0x20, VK_LCONTROL = 0xA2, VK_LSHIFT = 0xA0;
        RawMouse mouse = new RawMouse();
        timeBeginPeriod(1);                         // 1-2 ms sleeps instead of ~15.6 ms: smoother
        KeepShortSleeps();

        int distMode = OptDistance;
        bool freelook = false, noclip = false, prevF = false, prevN = false, prevD = false, gapPrev = false;
        uint entry = 0;
        List<uint> blocks = new List<uint>();
        double x = 0, y = 0, z = 0;
        double lastAttach = -10, lastFix = 0, lastCheck = 0, pendingT = 0, tPrev = 0;
        int pending = 0;
        byte[] camPrev = null;
        Stopwatch clock = Stopwatch.StartNew();

        while (true)
        {
            mouse.Pump();
            double now = clock.Elapsed.TotalSeconds;
            double dt = Math.Min(now - tPrev, 0.05); tPrev = now;
            try
            {
                if (launched != null && launched.HasExited)
                {   // the game started from the menu is closed: back to the menu
                    Release(); Detach(); EarlyClose(); IntroClose(); launched = null; launchedWide = false; launchedTrue = false;
                    ShowWindow(GetConsoleWindow(), 9);
                    return;
                }
                if (hProc == IntPtr.Zero || !GameStillLoaded())
                {
                    if (freelook || noclip) Say("Freelook / noclip OFF (game left)", 500);
                    if (attached && launched == null)
                    {   // attach mode: the game was closed, wait for the next one (no focus stealing)
                        attached = false;
                        ShowWindow(GetConsoleWindow(), 4);
                        Say("Game closed. Waiting for Terra Nova again (close this window to quit).", 0);
                    }
                    gameSeen = false;
                    SpanGameLeft();
                    RunGameLeft();
                    freelook = noclip = false; blocks.Clear(); frozen = false; Unclip();
                    columnState = 0; hitFixState = 0; physFixState = 0; jetsState = 0; smokeState = 0; skyFixState = 0; droneFixState = 0; bracketsState = 0; rainState = 0; soundFixState = 0; pauseFixState = 0; clockFixState = 0; skyPicState = 0; uiFixState = 0; zoomFixState = 0; retraceState = 0; turretFixState = 0; descrFixState = 0; ashfordState = 0; fillerFixState = 0; irFixState = 0; viewFixState = 0; affineState = 0; smallState = 0; presentState = 0; propsState = 0; objState = 0; objWritten = null; smoothState = 0; fovState = 0;
                    ringGuardState = 0; groundState = 0; groundEntry = 0; outlineState = 0; walkState = 0; lowState = 0; lowHills = false; counterState = 0; counterTries = 0;
                    keysState = 0; keysActive = false;
                    hdEarly = 0; menuState = 0; menuTries = 0; fovSince = DateTime.MinValue;
                    if (hdState == 1 || launched == null) hdState = 0;   // game left (back to the edition's menu too, edition_menu = 1):
                                                                          // new attempt when it starts again
                    bool early = EarlyMenus(now);                        // true 16:9 menus: before the game's first screen
                    bool intro = EarlyIntro(now);                        // skip_intro: before the game's first video
                    // (TryAttach's scan of the whole process is held back while either still waits for the game's code:
                    // it would come in their way. Not behind the edition's menu, where the game may never start)
                    if (!early && !(intro && !OptEditionMenu) && now - lastAttach > 2) { lastAttach = now; TryAttach(); }
                    mouse.Take(); Thread.Sleep(early || intro ? 10 : 50); continue;
                }
                if (!gameSeen) { gameSeen = true; int g; pidGames.TryGetValue(gamePid, out g); pidGames[gamePid] = g + 1; }
                bool fg = ForegroundIsGame();
                ReleaseLeftKeys(now, fg);
                SpanTick(now);

                if (ringGuardState == 0) TryRingGuard();            // before anything of ours touches the terrain rings

                // --- HD: injected as soon as the game is loaded, before its first mission
                if (menuState == 0 && MenusFor(gamePid) && now - lastMenu > 0.05) { lastMenu = now; TryMenuWide(); }
                else if (menuState == 1 && now - lastMenu > 1) { lastMenu = now; MenuWideCheck(); }
                if (OptHD && hdState == 0 && now - lastHd > 0.5) { lastHd = now; TryHdInject(); }
                if (!OptHD && lowState == 0 && now - lastHd > 0.5) { lastHd = now; TryLow(); }
                if (counterState == 0 && now - lastCounter > 0.5) { lastCounter = now; TryCounter(); }
                if (OptHitFix && hitFixState == 0 && now - lastHit > 0.5) { lastHit = now; TryHitFix(); }
                if (OptJets > 0 && jetsState == 0 && now - lastPhys > 0.5) TryJets();
                if (OptPhysFix && physFixState == 0 && now - lastPhys > 0.5) { lastPhys = now; TryPhysFix(); }
                if ((OptThickSmoke ? smokeState == 0 || smokeState == 2 : smokeState == 0 || smokeState == 1) && now - lastPhys > 0.5) TrySmoke();
                if (OptThickSmoke && smokeState == 1 && now - lastSmoke > 0.05) { lastSmoke = now; SmokeBlend.Look(Read, Write, smokeLang, Environment.TickCount); }     // its colours
                if (propsState == 0 && now - lastPhys > 0.5) TryPropsFix();
                if (OptObjDist > 0 && objState == 0 && now - lastPhys > 0.5) TryObjDist();
                if (OptDetail > 0 && smoothState == 0 && now - lastPhys > 0.5) TrySmooth();
                if ((OptFov > 0 || WideActive() || TrueWideActive()) && fovState == 0 && now - lastPhys > 0.5) TryFov();
                if (objState == 1 && now - lastObj > 0.5) { lastObj = now; ObjDistTable(); }
                if (keysState == 0 && now - lastPhys > 0.5) TryKeys();
                if (keysState == 1 && now - lastKeys > 0.25) { lastKeys = now; KeysFollowMission(InMission(PlayerEntry())); }
                if (OptRun && now - lastRun > 0.01) { lastRun = now; RunTick(); }
                if (uiFixState == 0 && now - lastPhys > 0.5)
                    uiFixState = TryFix(UIFIX_AT, UIFIX_OLD, UIFIX_NEW, "End-of-mission freeze guard", "no more black screen when a mission ends");
                if (now - lastCave > 0.5 && (!OptHD || hdState != 0) && ((ClockPieces() > 0 && clockFixState == 0) || zoomFixState == 0 || (quickScreen && retraceState == 0) || (OptHitFix && turretFixState == 0) ||
                    (OptPhysFix && descrFixState == 0) || columnState == 0 || fillerFixState == 0 || irFixState == 0 || irFixState == 1 || viewFixState == 0 || viewFixState == 1 ||
                    (OptSpeedFix && affineState == 0) || smallState == 0 || presentState == 0 || groundState == 0 || ashfordState == 0 || skyFixState == 0 || droneFixState == 0 || bracketsState == 0 || rainState == 0 || soundFixState == 0 || (OptPauseFix && pauseFixState == 0) || (OptSkyPictures && skyPicState == 0)))
                {
                    lastCave = now;
                    if (quickScreen && retraceState == 0) TryRetrace();
                    if (zoomFixState == 0) TryZoomFix();
                    if (OptHitFix && turretFixState == 0) TryTurretFix();
                    if (OptPhysFix && descrFixState == 0) TryDescramblerFix();
                    if (columnState == 0) TryColumnFix();
                    if (fillerFixState == 0) TryFillerFix();
                    if (irFixState == 0 || irFixState == 1) TryIrFix();
                    if (viewFixState == 0 || viewFixState == 1) TryViewFix();
                    if (OptSpeedFix && affineState == 0) TryAffineFix();
                    if (smallState == 0) TrySmallViews();
                    if (presentState == 0) TryPresent();
                    if (groundState == 0) TryGroundFast();
                    if (ashfordState == 0) TryAshfordFix();
                    if (skyFixState == 0 || droneFixState == 0 || bracketsState == 0 || rainState == 0 || soundFixState == 0 || (OptPauseFix && pauseFixState == 0) || (ClockPieces() > 0 && clockFixState == 0) || (OptSkyPictures && skyPicState == 0)) TryNativeFixes();
                }
                bool plain = !Down(VK_MENU) && !Down(VK_CONTROL);   // Alt / Ctrl + key: the game's (Alt+H = hold fire)

                // --- second binds: middle / side buttons and extended keys held, wheel notches as short presses (one at a time)
                mbQ[4] += mouse.WheelUp; mbQ[5] += mouse.WheelDown; mouse.WheelUp = mouse.WheelDown = 0;
                if (!fg) mbQ[4] = mbQ[5] = 0;
                for (int b = 4; b <= 5; b++)
                {
                    mbPulse[b] = mbSent[b] == null && mbQ[b] > 0 && now >= mbNext[b];
                    if (mbPulse[b]) mbQ[b]--;
                }
                for (int b = 1; b < nb; b++)
                {
                    bool wheel = b == 4 || b == 5;
                    bool on = b <= 3 ? mouse.Held[b] : wheel ? mbPulse[b] : fg && Down(BIND_VK[b]);
                    GameKey gk = GameKeys.Find(gq => gq.Mouse == b);
                    if (gk != null && on && !mbPrev[b] && mbSent[b] == null && fg && InMission(PlayerEntry()))
                    {
                        SendChord(gk, true); mbSent[b] = gk;
                        if (wheel) mbUpAt[b] = now + 0.05;
                    }
                    if (mbSent[b] != null && (!wheel ? !on : now >= mbUpAt[b]))
                    {
                        SendChord(mbSent[b], false); mbSent[b] = null;
                        if (wheel) mbNext[b] = now + 0.03;
                    }
                    mbPrev[b] = on;
                }
                Func<int, bool> toolMouse = t => ToolMouse[t] >= 1 && ToolMouse[t] <= 3 ? mouse.Held[ToolMouse[t]] :
                    ToolMouse[t] >= BIND_KEYS ? fg && Down(BIND_VK[ToolMouse[t]]) : ToolMouse[t] >= 4 && mbPulse[ToolMouse[t]];
                bool stk = haveStereo && fg && ((plain && Down(vkStereo)) || toolMouse(3));
                if (stk && !prevSt)
                {
                    bool rev = Read(aStereo, 1)[0] == 0;
                    Write(aStereo, new byte[] { (byte)(rev ? 1 : 0) });
                    Say("Sound effects stereo: " + (rev ? "swapped" : "normal"), rev ? 600 : 1000);
                }
                prevSt = stk;

                // --- view distance key + periodic fixes (fog, 320x400, widescreen)
                bool d = fg && ((plain && Down(vkDist)) || toolMouse(2));
                bool changed = d && !prevD; prevD = d;
                if (changed) { distMode = (distMode + 1) % DIST_NAMES.Length; Say("View distance: " + DIST_NAMES[distMode], 700 + 250 * distMode, 90); }
                if (changed || now - lastFix > 1.0) { lastFix = now; PeriodicFixes(distMode); }
                AdaptTerrain(now);
                KeepGround(now);
                FpsCounter(now);
                SpeedFixReport();
                TrySpeedWide(now);
                TryNoDraw();

                // --- toggles (rising edges, game in the foreground only)
                bool f = OptFreelook && fg && ((plain && Down(vkFree)) || toolMouse(0));
                bool n = OptNoclip && fg && ((plain && Down(vkClip)) || toolMouse(1));
                if (f && !prevF)
                {
                    if (freelook) { freelook = false; Say("Freelook OFF", 500); }
                    else
                    {
                        entry = PlayerEntry();
                        if (InMission(entry) && CameraAlive(entry))
                        {
                            freelook = true; mouse.Take(); camPrev = Read(aCamHeading, 2); pending = 0;
                            Say("Freelook ON", 1200);
                        }
                        else Say("Not in a mission (3D view) - freelook refused", 300, 300);
                    }
                }
                if (n && !prevN)
                {
                    if (noclip) { noclip = false; Say("Noclip OFF", 500); }
                    else
                    {
                        entry = PlayerEntry();
                        blocks = InMission(entry) ? PhysicsBlocks(entry) : new List<uint>();
                        if (blocks.Count > 0 && CameraAlive(entry))
                        {
                            x = ReadInt(blocks[0]) / (double)PHYS_SCALE;
                            y = ReadInt(blocks[0] + 16) / (double)PHYS_SCALE;
                            z = ReadInt(blocks[0] + 32) / (double)PHYS_SCALE;
                            noclip = true; gapPrev = false;
                            Say(string.Format("Noclip ON ({0:0}, {1:0}, altitude {2:0.0})", x, y, z), 1200);
                        }
                        else Say("Not in a mission (3D view) - noclip refused", 300, 300);
                    }
                }
                prevF = f; prevN = n;

                // --- safety: mission end (checked 4 times a second)
                if ((freelook || noclip) && now - lastCheck > 0.25)
                {
                    lastCheck = now;
                    if (!InMission(entry)) { freelook = noclip = false; Say("Freelook / noclip OFF (mission ended)", 500); }
                    else if (noclip)
                    {   // the object table copies OUR position; it drops to 0 when the mission ends
                        double mx = ReadInt(entry + 0x0f) / 65536.0, my = ReadInt(entry + 0x13) / 65536.0;
                        double bx = ReadInt(blocks[0]) / (double)PHYS_SCALE, by = ReadInt(blocks[0] + 16) / (double)PHYS_SCALE;
                        bool gap = Math.Abs(mx - x) > 5 || Math.Abs(my - y) > 5 || Math.Abs(bx - x) > 5 || Math.Abs(by - y) > 5;
                        if (gap && gapPrev) { noclip = false; freelook = false; Say("Noclip OFF (mission ended)", 500); }
                        gapPrev = gap;
                    }
                }
                // --- freelook passive safety (no periodic nudge: it made the view shake)
                if (freelook)
                {
                    if (fg && (Down(vkOptions) || Down(VK_ESCAPE))) { freelook = false; Say("Freelook OFF (menu)", 500); }
                    else
                    {
                        byte[] cam = Read(aCamHeading, 2);
                        if (cam[0] != camPrev[0] || cam[1] != camPrev[1]) { camPrev = cam; pending = 0; }
                        else if (pending != 0 && now - pendingT > BLIND && Math.Abs(pending) > 64)
                        {
                            AddHeading(entry, -pending); pending = 0;
                            freelook = false; Say("Freelook OFF (left the 3D view)", 500);
                        }
                    }
                }

                // --- freelook
                int mdx, mdy; mouse.Take(out mdx, out mdy);
                bool newFrame = true;                       // a game frame went by since the last cursor write
                if (aClock != 0)
                {
                    int clk = ReadInt(aClock);
                    newFrame = clk != lastClock;
                    if (newFrame) lastClock = clk;
                }
                if (freelook && fg)
                {
                    if (mdx != 0)
                    {
                        AddHeading(entry, mdx * SensX);
                        if (pending == 0) pendingT = now;
                        pending += mdx * SensX;
                    }
                    if (mdy != 0)
                    {
                        int p = BitConverter.ToInt16(Read(aPitch, 2), 0) + (InvertY ? -mdy : mdy) * SensY;
                        Write(aPitch, BitConverter.GetBytes((short)Math.Max(PITCH_MIN, Math.Min(PITCH_MAX, p))));
                    }
                    byte[] fr = Read(aFrame, 4);
                    int w = BitConverter.ToInt16(fr, 0), h = BitConverter.ToInt16(fr, 2);
                    int cy = ViewCentreY(w, h);
                    if (newFrame && w >= 200 && w <= 640 && h >= 200 && h <= 480)
                    {
                        byte[] c = new byte[4];
                        BitConverter.GetBytes((short)(w / 2)).CopyTo(c, 0);
                        BitConverter.GetBytes((short)cy).CopyTo(c, 2);
                        Write(aCursor, c);                      // cursor used for aiming
                        Write(aDraw, c);                        // where the reticle is drawn
                        Write(aWarp, new byte[] { 1 });         // mouse lib: push cursor to driver, skip reading
                    }
                    if (newFrame) { Write(aFreeze, new byte[] { 1 }); frozen = true; }   // no reticle trails on the cockpit
                    Clip();                                     // keep the Windows pointer in the game window
                }
                else
                {
                    if (frozen) { Write(aFreeze, new byte[] { 0 }); frozen = false; }
                    Unclip();
                }

                // --- noclip
                if (noclip)
                {
                    if (fg)
                    {
                        double hd = BitConverter.ToUInt16(Read(entry + 0x1b, 2), 0) / 65536.0 * 2 * Math.PI;
                        double v = NoclipSpeed * (Down(VK_LSHIFT) ? 4 : 1) * dt;
                        int av = (DownAny(vkFwd) ? 1 : 0) - (DownAny(vkBack) ? 1 : 0);
                        int lat = (DownAny(vkRight) ? 1 : 0) - (DownAny(vkLeft) ? 1 : 0);
                        int mt = (Down(VK_SPACE) ? 1 : 0) - (Down(VK_LCONTROL) ? 1 : 0);
                        x += (av * Math.Cos(hd) - lat * Math.Sin(hd)) * v;   // engine Y axis points south
                        y += (av * Math.Sin(hd) + lat * Math.Cos(hd)) * v;
                        z += mt * v;
                        x = Math.Max(MAP_MIN, Math.Min(MAP_MAX, x));
                        y = Math.Max(MAP_MIN, Math.Min(MAP_MAX, y));
                    }
                    byte[] st = new byte[40];
                    BitConverter.GetBytes((int)(x * PHYS_SCALE)).CopyTo(st, 0);     // +4, +8 speeds stay 0
                    BitConverter.GetBytes((int)(y * PHYS_SCALE)).CopyTo(st, 16);
                    BitConverter.GetBytes((int)(z * PHYS_SCALE)).CopyTo(st, 32);
                    foreach (uint b in blocks)
                    {   // position + zero speed only (x,+4 / y,+20 / z,+36), the rest untouched
                        Write(b, Slice(st, 0, 8)); Write(b + 16, Slice(st, 16, 8)); Write(b + 32, Slice(st, 32, 8));
                    }
                }
            }
            catch (Exception e)
            {
                if (freelook || noclip) Say("Freelook / noclip OFF (" + e.Message + ")", 500);
                freelook = noclip = false; blocks.Clear(); frozen = false; Unclip(); Detach(); Thread.Sleep(500);
            }
            Thread.Sleep(2);
        }
    }

    // Freelook holds the reticle, which is also the point the shots go to, in the middle of the 3D view. That middle is not
    // at one height: the cockpits' windows are not all alike and the full view (G) is much taller (its middle is at about
    // 52% of the screen, the first cockpit's at 35%). So it is read from the main view's own canvas: where it starts in the
    // game's screen, and its height. While a picture is being drawn in HD the canvas points to the HD buffer for a
    // moment: such a reading is left out and the last good one stays. An unknown program: CENTRE_Y, as before.
    static readonly uint[] VIEW_CANVAS = { 0x38FBF0, 0x38FB40 }, SCREEN_BITS = { 0x447028, 0x446F78 };   // French, English
    static int centreY, centreH;                    // the last good reading, and the screen height it was for
    static int ViewCentreY(int w, int h)
    {
        for (int l = 0; l < 2; l++)
        {
            uint p = Inside(VIEW_CANVAS[l], 4) ? (uint)ReadInt(VIEW_CANVAS[l]) : 0;
            if (p < 0x100000 || !Inside(p, 60) || !Inside(SCREEN_BITS[l], 16)) continue;
            byte[] c = Read(p, 60), s = Read(SCREEN_BITS[l], 16);
            int row = BitConverter.ToUInt16(c, 12), cw = BitConverter.ToUInt16(c, 8), ch = BitConverter.ToUInt16(c, 10);
            long at = (long)BitConverter.ToUInt32(c, 0) - BitConverter.ToUInt32(s, 0);
            if (row < w || row != BitConverter.ToUInt16(s, 12) || at < 0 || cw < w / 2 || cw > w || ch < h / 4) continue;
            if (BitConverter.ToInt32(c, 0x34) != cw << 16 || BitConverter.ToInt32(c, 0x38) != ch << 16) continue;   // half changed
            if (at % row + cw > w || at / row + ch > h) continue;
            centreY = (int)(at / row) + ch / 2; centreH = h;
            break;
        }
        return centreH == h ? centreY : (int)Math.Round(h * CENTRE_Y);
    }

    static byte[] Slice(byte[] b, int from, int n) { byte[] r = new byte[n]; Array.Copy(b, from, r, 0, n); return r; }
    static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }
    static bool DownAny(int[] vks) { foreach (int v in vks) if (Down(v)) return true; return false; }

    // ------------------------------------------------------------------ periodic fixes
    // Rings of the terrain camera (copied there from RESSIM.RES 925/926 by the game at each mission start):
    // +0x30 7 words (first three = ring distances), +0x58 index of the first type-0 ring, +0x5A ring count,
    // +0x5C rings of 12 bytes: type, (from, to), step, (from, to). Only the usual 6-ring layout is touched.
    static void FixDetail(int[] d)
    {
        byte[] b = Read(aTerrain, 0xA8);
        if (BitConverter.ToInt16(b, 0x5A) != 6 || BitConverter.ToInt16(b, 0x58) != 2) return;
        int[] types = { 1, 2, 0, 0, 0, 0 }, steps = { 1, 1, 1, 2, 4, 8 };
        for (int k = 0; k < 6; k++)
            if (b[0x5C + 12 * k] != types[k] || BitConverter.ToInt16(b, 0x5C + 12 * k + 5) != steps[k]) return;
        int near = smoothState == 1 ? SmoothCells() : BitConverter.ToInt16(b, 0x5C + 12 + 9);
        int[] to = { BitConverter.ToInt16(b, 0x5C + 9), near, d[0], d[1], d[2], d[3] };
        bool same = true;
        for (int k = 1; k < 6 && same; k++) same = BitConverter.ToInt16(b, 0x5C + 12 * k + 9) == to[k];
        if (same) return;
        byte[] r = new byte[72];
        int from = 0;
        for (int k = 0; k < 6; k++)
        {
            r[12 * k] = (byte)types[k];
            BitConverter.GetBytes((short)from).CopyTo(r, 12 * k + 1);
            BitConverter.GetBytes((short)to[k]).CopyTo(r, 12 * k + 3);
            BitConverter.GetBytes((short)steps[k]).CopyTo(r, 12 * k + 5);
            BitConverter.GetBytes((short)from).CopyTo(r, 12 * k + 7);
            BitConverter.GetBytes((short)to[k]).CopyTo(r, 12 * k + 9);
            from = to[k];
        }
        Write(aTerrain + 0x30, new byte[] { (byte)d[0], (byte)(d[0] >> 8), (byte)d[1], (byte)(d[1] >> 8), (byte)d[2], (byte)(d[2] >> 8) });
        Write(aTerrain + 0x5C, r);
    }

    // The cockpit cameras (MFD views) have rings of their own: polygons up to 9 cells, columns 1 point in 2 from 20 cells:
    // drawn in HD (small_views) that shows as stair steps and blurred ground. With SHARP / SHARPER they get polygons up
    // to 16 / 24 cells, full columns to 40 / 48, then 1 in 2, 4, 8 (about -2 % / -5 % fps while a camera is shown; the
    // main view's rings cost -8 %). Only over the game's own 5-ring layout. The game keeps a zoomed copy of the
    // distances (from, to x the camera's zoom scale, target camera): written with the scale it has now, and once ours
    // are in place (types, steps, unscaled distances) nothing more is written.
    static readonly int[][] SMALL_ENDS = { null, new[] { 16, 40, 80, 150, 256 }, new[] { 24, 48, 96, 160, 256 } };
    static readonly int[] SMALL_STEPS_GAME = { 1, 1, 2, 2, 4 }, SMALL_STEPS = { 1, 1, 2, 4, 8 };
    static void FixSmallRings()
    {
        if (!OptSmallViews) return;
        int[] ends = SMALL_ENDS[OptDetail];
        for (int s = 0; s < 3; s++)
        {
            uint blk = ReadUInt(HdPayload.SvPtr + 4 + 4 * (uint)s);
            if (blk == 0 || !Inside(blk, 4)) continue;
            uint v = ReadUInt(blk);
            if (v == 0 || !Inside(v, 0xA8)) continue;
            byte[] b = Read(v, 0xA8);
            if (b == null || BitConverter.ToInt16(b, 0x5A) != 5 || BitConverter.ToInt16(b, 0x58) != 1) continue;
            bool game = true, ours = true;
            int from = 0;
            for (int k = 0; k < 5; k++)
            {
                int o = 0x5C + 12 * k;
                if (b[o] != (k == 0 ? 2 : 0)) { game = ours = false; break; }
                int st = BitConverter.ToInt16(b, o + 5);
                game &= st == SMALL_STEPS_GAME[k];
                ours &= st == SMALL_STEPS[k] && BitConverter.ToInt16(b, o + 7) == from && BitConverter.ToInt16(b, o + 9) == ends[k];
                from = ends[k];
            }
            if (ours || !game) continue;
            int p1 = BitConverter.ToInt16(b, 0x5C + 48 + 3), p2 = BitConverter.ToInt16(b, 0x5C + 48 + 9);
            double sc = p1 > 0 && p2 > 0 ? (double)p1 / p2 : 1.0;       // the game's zoom scale on this camera now
            byte[] r = new byte[60];
            from = 0;
            for (int k = 0; k < 5; k++)
            {
                r[12 * k] = (byte)(k == 0 ? 2 : 0);
                BitConverter.GetBytes((short)Math.Round(from * sc)).CopyTo(r, 12 * k + 1);
                BitConverter.GetBytes((short)Math.Round(ends[k] * sc)).CopyTo(r, 12 * k + 3);
                BitConverter.GetBytes((short)SMALL_STEPS[k]).CopyTo(r, 12 * k + 5);
                BitConverter.GetBytes((short)from).CopyTo(r, 12 * k + 7);
                BitConverter.GetBytes((short)ends[k]).CopyTo(r, 12 * k + 9);
                from = ends[k];
            }
            Write(v + 0x5C, r);
            byte[] d = new byte[6];
            for (int k = 0; k < 3; k++) BitConverter.GetBytes((short)Math.Round(ends[k + 1] * sc)).CopyTo(d, 2 * k);
            Write(v + 0x30, d);
        }
    }

    static void PeriodicFixes(int distMode)
    {
        // view distance: rewrite the fog table AND its check copy in one write (they are contiguous;
        // the game compares them: "Memory trash" if they differ). The weather radius itself is not
        // touched (the game re-imposes it), only the table used for drawing.
        if (haveFog)
        {
            int r = ReadInt(aWeather);
            if (r >= 20 && r <= 2000)
            {
                byte[] t = FogTable(DIST_R[distMode] > 0 ? DIST_R[distMode] : r);
                if (DIST_R[distMode] > 0) FogPastSmooth(t, SmoothReach());
                byte[] cur = Read(aFogTable, 2048);
                bool same = true;
                for (int i = 0; i < 2048 && same; i++) same = cur[i] == t[i & 1023];
                if (!same) { byte[] both = new byte[2048]; t.CopyTo(both, 0); t.CopyTo(both, 1024); Write(aFogTable, both); }
            }
        }
        // terrain detail: rewrite the main view's rings when the game has (re)loaded its own preset
        if (OptDetail > 0 && haveDetail) FixDetail(DETAIL_RINGS[OptDetail]);
        if (OptDetail > 0 && smallState == 1) FixSmallRings();
        // 320x400: same path as the options "Accept" button; applied by the game on the next mission frame
        // (the HD mode only kicks in for 320x400 missions)
        if ((OptForce400 || OptHD) && have400)
        {
            byte fl = Read(aResFlags, 1)[0];
            if ((fl & 2) == 0)
            {
                WriteInt(aResMode, 1);
                Write(aResFlags, new byte[] { (byte)(fl | 3) });
                if (aResButton != 0 && ReadUInt(aResButton) == aResCallback)
                {
                    byte cur = Read(aResButton + 8, 1)[0];
                    if (cur == 1 || cur == 2) Write(aResButton + 8, new byte[] { 2 });   // keep the radio button consistent
                }
            }
        }
        // widescreen: pixel ratio x0.75 (the 3D library rescales the view every frame, before clipping),
        // and the terrain engine's two cached values realigned (otherwise objects slide on the ground)
        if (WideActive() && !wideHooks)
        {
            uint rp = ReadUInt(aRatioRef);
            foreach (uint a in (rp > 0x1000 && rp + 4 < regStart + regSize - guestBase) ? new[] { aRatio, rp } : new[] { aRatio })
            {
                int v = ReadInt(a);
                if (v == RATIO_STOCK[0] || v == RATIO_STOCK[1]) WriteInt(a, (int)(v * WIDE));
            }
            // the 3D library may be rendering another view (e.g. the locked target in a cockpit screen):
            // only trust its scale while it is drawing the main view (same canvas width before and after)
            int w1 = ReadInt(aG3Width);
            int sx = ReadInt(aScaleX), v4 = ReadInt(aTerrain + 4), vc = ReadInt(aTerrain + 0x0C);
            int w2 = ReadInt(aG3Width);
            uint canvas = ReadUInt(aTerrain + 0x1C);
            int mainW = Inside(canvas, 0x10) ? BitConverter.ToInt16(Read(canvas + 8, 2), 0) : -1;
            if (w1 == w2 && w1 == mainW && sx > 0 && v4 > 0 && vc > 0)
            {
                double k = 65536.0 * 65536.0 / sx / v4;   // (1 / scale) / terrain value
                if (Math.Abs(k - 1) > 0.02 && k > 0.5 && k < 2)
                {
                    WriteInt(aTerrain + 4, (int)(v4 * k));
                    WriteInt(aTerrain + 0x0C, (int)(vc * k));
                }
            }
        }
    }

    // ------------------------------------------------------------------ HD 640x400
    // __FF.EXE: object 3 (data + BSS + stack) gets 24 KB more virtual size. The loader zero-fills them
    // above the stack top (the stack grows down from the old end), the heap starts 24 KB higher, and
    // nothing in the game ever writes there: that is where the HD code and its tables live.
    static bool PrepareExeForHd(out string msg)
    {
        string exe = Path.Combine(GameDir, "TNOVA", "__FF.EXE");
        if (!File.Exists(exe)) { msg = "TNOVA\\__FF.EXE not found"; return false; }
        byte[] d = File.ReadAllBytes(exe);
        string sha = ExeSha(d);
        if (sha == HD_SHA_READY5 || sha == EN_SHA_READY5) { msg = "ready"; return true; }
        if (!KnownSha(sha)) { msg = "unknown __FF.EXE (supported: the English 1.09 game of Steam and GOG, and the French game)"; return false; }
        bool english = EnglishSha(sha);
        uint size = english ? OBJ3_SIZE_EN : OBJ3_SIZE, hd = english ? OBJ3_HD_EN : OBJ3_HD;
        int le = IndexOf(d, new byte[] { (byte)'L', (byte)'E', 0, 0 }, 0);
        int at = le + BitConverter.ToInt32(d, le + 0x40) + 24 * 2;        // object table, object 3: virtual size
        uint cur = le < 0 ? 0 : BitConverter.ToUInt32(d, at);
        if (cur != size && cur != size + 0x4000 && cur != hd) { msg = "unexpected executable layout"; return false; }
        // the backup is always the untouched exe (a beta 3 READY exe without backup is turned back first)
        byte[] orig = (byte[])d.Clone();
        BitConverter.GetBytes(size).CopyTo(orig, at);
        BitConverter.GetBytes(hd).CopyTo(d, at);
        foreach (ExePatch p in TERRAIN_EXE)
        {
            byte[] old = Hex(p.Old), nw = Hex(p.New);
            int o = (int)((english ? p.En : p.Fr) - EXE_CODE_DELTA);
            byte[] c = new byte[old.Length];
            Array.Copy(d, o, c, 0, c.Length);
            if (!Same(c, old) && !Same(c, nw) && !(p.Prev != null && Same(c, Hex(p.Prev))))
            { msg = "unexpected bytes in __FF.EXE"; return false; }   // new / Prev: earlier betas
            nw.CopyTo(d, o);
            old.CopyTo(orig, o);
        }
        if (ExeSha(orig) != (english ? EN_SHA : HD_SHA_ORIGINAL)) { msg = "unexpected __FF.EXE content"; return false; }
        if (ExeSha(d) != (english ? EN_SHA_READY5 : HD_SHA_READY5)) { msg = "__FF.EXE update failed"; return false; }
        string backup = exe + ".tnplus-original";
        try
        {
            if (!File.Exists(backup)) File.WriteAllBytes(backup, orig);
            File.WriteAllBytes(exe, d);
        }
        catch (Exception e) { msg = "cannot update __FF.EXE (" + e.Message + ")"; return false; }
        if (ExeSha(File.ReadAllBytes(exe)) != (english ? EN_SHA_READY5 : HD_SHA_READY5)) { msg = "__FF.EXE update failed"; return false; }
        msg = "prepared (HD memory, far smooth terrain; original kept as __FF.EXE.tnplus-original)";
        return true;
    }

    static string Sha256(byte[] d)
    {
        using (var h = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(d)).Replace("-", "").ToLowerInvariant();
    }

    // as early as possible too (same DOSBox code cache remark as the HD below); the French and the English
    // executables are told apart by the bytes found at the two addresses
    static void TryHitFix()
    {
        hitFixState = TryFix(HITFIX_AT, HITFIX_OLD, HITFIX_NEW, "Projectile hit fix", "weapons hit at any frame rate");
    }

    static void TryPhysFix()
    {
        physFixState = TryFix(PHYSFIX_AT, PHYSFIX_OLD, PHYSFIX_NEW, "Physics speed fix", "walking speed no longer depends on the frame rate");
        // (the landing fix first: without it the smoothing's short slices can stop the game)
        if (physFixState == 1 && TryFix(LANDFIX_AT, LANDFIX_OLD, LANDFIX_NEW, "Landing fix", "a hard landing cannot stop the game") == 1)
            TryFix(PHYSFIX2_AT, PHYSFIX2_OLD, Smoothing(), "Physics smoothing", "movement on every frame");
        if (physFixState == 1 && TryFix(IDLEFIX2_AT, IDLEFIX2_OLD, IDLEFIX2_NEW, "Idle turn speed", "soldiers turn at the original pace") == 1)
            TryFix(IDLEFIX_AT, IDLEFIX_OLD, IDLEFIX_NEW, "Idle animation fix", "soldiers fidget at the original pace");
    }

    // the smoothing that goes with the ini's jets; TN+ opened again: this game keeps the one it has
    static byte[] Smoothing()
    {
        byte[] ours = OptJets > 0 ? PHYSFIX2_JETS : PHYSFIX2_NEW, other = OptJets > 0 ? PHYSFIX2_NEW : PHYSFIX2_JETS;
        foreach (uint at in PHYSFIX2_AT)
            if (Same(Read(at, other.Length), other)) return other;
        return ours;
    }

    static void TryJets()
    {
        byte[] a = Read(JETS_AT[0], JETS_OLD.Length), b = Read(JETS2_AT[0], JETS2_OLD.Length);
        int ms = a != null && a.Length == JETS_OLD.Length ? a[19] : 0;
        if (Same(a, JetsNew(ms)) && Same(b, Jets2New(ms))) { jetsState = 1; return; }     // TN+ opened again: this game keeps its number
        // two places that go together: the second first, and only when both are the game's own
        bool own = Same(a, JETS_OLD) && Same(b, JETS2_OLD);
        if (own) { Write(JETS2_AT[0], Jets2New(OptJets)); own = Same(Read(JETS2_AT[0], JETS2_OLD.Length), Jets2New(OptJets)); }
        jetsState = TryFix(own ? JETS_AT : new uint[0], JETS_OLD, JetsNew(OptJets), "Jump jets", "the same height at any frame rate (a kick every " + OptJets + " ms)");
    }

    // The game waits for the turn of the screen in one routine: before each step of its fades, and once when the view or the
    // video mode changes. With DOSBox's screen three times faster (ScreenSection) it waits three turns: same fades.
    //   0x2E435C (French) / 0x2E421C (English): mov eax,[driver] becomes jmp to a cave, in two holes between our other ones (this
    //   page holds code only: nothing written there makes DOSBox translate it again)
    //   edx = port 3DA, ah = 3 / until its bit 3 falls, then until it rises / three times / eax = 1, what the game's routine gave
    const uint RETRACE_CAVE = 0x46A0ED, RETRACE_END = 0x46A0A7;
    static readonly uint[][] RETRACE_AT = { new uint[] { RETRACE_CAVE, RETRACE_END, 0x2E421C }, new uint[] { RETRACE_CAVE, RETRACE_END, 0x2E435C } };
    const string RETRACE_CODE = "5266BADA03B403ECA80875FBECA80874FBEBA7", RETRACE_CODE2 = "FECC75495A6A0158C3";
    static readonly string[][] RETRACE_OLD = { new string[] { "00000000000000000000000000000000000000", "000000000000000000", "A19CB14400" }, new string[] { "00000000000000000000000000000000000000", "000000000000000000", "A14CB24400" } };
    static readonly string[][] RETRACE_NEW = { new string[] { RETRACE_CODE, RETRACE_CODE2, "E9CC5E1800" }, new string[] { RETRACE_CODE, RETRACE_CODE2, "E98C5D1800" } };
    static int retraceState = 0;
    static void TryRetrace()
    {
        retraceState = TryPieces(RETRACE_AT, RETRACE_OLD, RETRACE_NEW, "Fades", "at the original pace");
    }

    static void TryZoomFix()
    {
        if (!FreeAreaReady()) return;                                       // zoomFixState stays 0: look again
        zoomFixState = -1;
        byte[] mem = Read(0x240000, 0x40000);
        if (mem == null) return;
        for (int i = IndexOf(mem, ZOOMFIX_SIG, 0); i >= 0; i = IndexOf(mem, ZOOMFIX_SIG, i + 1))
        {
            // mov edx,4 / mov ebx,[mode] / mov eax,camera / sub edx,ebx / xor ebx,ebx / xor ecx,ecx / call init
            if (i + 27 > mem.Length || mem[i + 11] != 0xB8 || mem[i + 16] != 0x29 || mem[i + 18] != 0x31 || mem[i + 20] != 0x31 || mem[i + 22] != 0xE8) continue;
            uint cam = BitConverter.ToUInt32(mem, i + 12), mode = BitConverter.ToUInt32(mem, i + 7);
            if ((cam != 0x38FB24 && cam != 0x38FBD4) || mode != cam - 0xB4) continue;
            uint hook = 0x240000 + (uint)i + 22;
            uint init = (uint)((int)hook + 5 + BitConverter.ToInt32(mem, i + 23));
            if (init == ZOOMFIX_CAVE) { zoomFixState = 1; return; }        // already in place
            byte[] cave = new byte[12];
            cave[0] = 0x0F; cave[1] = 0xBF; cave[2] = 0x1D; BitConverter.GetBytes(cam + 0xBE).CopyTo(cave, 3);
            cave[7] = 0xE9; BitConverter.GetBytes((int)init - (int)(ZOOMFIX_CAVE + 12)).CopyTo(cave, 8);
            byte[] cur = Read(ZOOMFIX_CAVE, 12);
            if (!AllZero(cur) && !Same(cur, cave)) { Say("Zoom fix unavailable: its memory area is not free", 300, 300); return; }
            Write(ZOOMFIX_CAVE, cave);
            byte[] call = new byte[5]; call[0] = 0xE8; BitConverter.GetBytes((int)ZOOMFIX_CAVE - (int)(hook + 5)).CopyTo(call, 1);
            Write(hook, call);
            if (!Same(Read(hook, 5), call)) return;
            Say("Zoom fix ON: the zoom stays after the Options screen", 0);
            zoomFixState = 1;
            return;
        }
    }

    // Shots through turrets: three original bugs (a stale "object to ignore" slot, shots falling almost vertically,
    // short segments against cylinders), found and fixed by Callemann in TNova Native and ported to the
    // DOSBox game by tools/turret_fix.py. Code in two free areas of the prepared exe first, then three hooks; English
    // or French told apart by the bytes at the hooks.
    static int turretFixState = 0;
    static void TryTurretFix()
    {
        turretFixState = TryPieces(TurretFix.At, TurretFix.Old, TurretFix.New, "Turret fix", "shots no longer go through turrets");
    }

    // Descrambler text (mission 26): the panel scrolled one character per frame and redrew its noise every frame,
    // 3 to 5 times too fast at today's frame rates. Both now step every 50 ms on the game's timer, the pace of the
    // original game. After TNova Native (Callemann); generated by tools/descrambler_fix.py. Part of the physics fix.
    static int descrFixState = 0;
    static void TryDescramblerFix()
    {
        descrFixState = TryPieces(DescramblerFix.At, DescramblerFix.Old, DescramblerFix.New, "Descrambler fix", "its text scrolls at the original pace");
    }

    // Ashford "Deceased": the Outfit screen kept him "Away on Mission" after he left the SFC (original bug). Found and
    // fixed by Callemann in TNova Native, ported by tools/ashford_fix.py. English and French exe ("Décédé"): on another
    // exe the call it hooks is not there and the fix stays off without a word.
    static int ashfordState = 0;

    // Reactive smoke (option; "Thicker smoke" up to 1.2.12): the game draws each of the 192 particles of a smoke grenade as a disc 40 / distance pixels
    // wide, one pixel beyond 10 units, whatever the display: a thin dark column. Here a cloud about 7 units wide and 3
    // high, drawn by a routine of ours (tools/smoke_cloud.py). It sits in code the game never runs and in a record its
    // particle engine never uses, so it can be written while the game runs; the two effects of the grenade then name
    // that record in place of the one it shares with trees and explosions (11, untouched): one byte each, on and off
    // at any time. A cloud already there ends as it began, and stops shots and looks by the game's own rule once it is off.
    // What it stops: in the game a cloud is an object 1 unit wide that stops a look or a shot with a chance of particles / 4 %,
    // drawn at every ray, so an enemy soon saw through it and whoever stood beside its middle was never hidden. With the
    // option on, the solid part of what one sees stops them, for the grenade's cloud only (COVER in the tool). A shot that
    // enters it opens a hole there for two seconds, an explosion a wide one (HOLE in the tool): one sees and shoots through.
    // And when the engine has no particle left, the other effects give way before the clouds. Five calls
    // that the game has run long before change for all this: TN+ only points the engine's random numbers at our routine, which
    // rewrites them from inside the game (DOSBox would not see it done from outside), and that pointer is the switch.
    // The cloud is thick for 15 seconds, then clears; nothing is seen of it nor stopped by it after 26 (LIFE in the tool).
    // It is transparent: each pixel is mixed with what is behind it, by a table of the mission's colours that TN+ makes and
    // keeps in a block of memory that our drawer asks the game for (TNPlusBlend.cs).
    // The option off is looked at once too: an earlier TN+ may have left the big cloud on in this same game.
    static int smokeState = 0;          // 0 to look at, 1 on, 2 off, -1 unavailable
    static int smokeLang = 0; static double lastSmoke = 0;
    static void TrySmoke()
    {
        if (!OptThickSmoke)
        {
            for (int l = 0; l < 2; l++)
                if (SmokeOurs(l)) for (int i = SmokeCloud.At[l].Length - SmokeCloud.Switches; i < SmokeCloud.At[l].Length; i++) Write(SmokeCloud.At[l][i], Hex(SmokeCloud.Off[l][i - SmokeCloud.At[l].Length + SmokeCloud.Switches]));
            smokeState = 2;
            return;
        }
        if (!FreeAreaReady()) return;
        for (int l = 0; l < 2; l++)
        {
            int n = SmokeCloud.At[l].Length, ready = 0;
            for (int i = 0; i < n; i++)
            {
                byte[] nw = Hex(SmokeCloud.New[l][i]), cur = Read(SmokeCloud.At[l][i], nw.Length);
                if (cur == null) return;
                if (Same(cur, nw) || Sha256(cur) == SmokeCloud.Sha[l][i]) ready++;
            }
            for (int i = 0; i < SmokeCloud.SiteAt[l].Length; i++)
            {   // the calls the game will rewrite
                byte[] cur = Read(SmokeCloud.SiteAt[l][i], 5);
                if (cur == null) return;
                if (!Same(cur, Hex(SmokeCloud.SiteOld[l][i])) && !Same(cur, Hex(SmokeCloud.SiteNew[l][i]))) ready = -1;
            }
            if (ready < n) continue;
            for (int i = 0; i < n; i++)
            {   // the code and the record first; the effects only once all of it is there
                if (i == n - SmokeCloud.Switches && !SmokeOurs(l)) return;
                Write(SmokeCloud.At[l][i], Hex(SmokeCloud.New[l][i]));
            }
            smokeState = 1; smokeLang = l; SmokeBlend.Forget();
            Say("Reactive smoke ON: smoke grenades make a wide, thick cloud that hides, and shots open holes in it", 0);
            return;
        }
        smokeState = -1;
        Say("Reactive smoke unavailable: unexpected game code or memory", 300, 300);
    }

    // our code and record in the game of language l (0 English, 1 French)?
    static bool SmokeOurs(int l)
    {
        for (int i = 0; i < SmokeCloud.At[l].Length - SmokeCloud.Switches; i++)
        {
            byte[] nw = Hex(SmokeCloud.New[l][i]);
            byte[] cur = Read(SmokeCloud.At[l][i], nw.Length);
            if (cur == null || !Same(cur, nw)) return false;
        }
        return true;
    }

    // Clouds jumping while walking, drone damage reading a null energy record: two original bugs found and fixed by
    // Callemann in TNova Native, rewritten in place (tools/native_fixes.py). Mission code: only in a game TN+ started
    // in a fresh DOSBox (InPlaceSafe), where it has not run yet; attached to a running game they stay off.
    // Sound fix: an original bug that closed the game in a heavy fight, a stereo sound linked to a sound slot that does
    // not exist when the 16 are taken (tools/native_fixes.py), same rules.
    // Sky pictures (option, on by default): the Earth over the moon base and the night planet's moon slid against
    // the land and the stars as the view turned, and kept the pixel count they have in 320x400 whatever the display; now
    // held at their place, at the size they have there (tools/sky_pictures_fix.py), same rules as the two above.
    // Pause fix (pause_fix, on by default): the game's questions ("Abort mission?") started its clock again once answered,
    // even over a pause: after a No the units stood still, then made up for all that time at once (same tool, same rules).
    // Clock fix: the armour that comes back to a suit, the health that comes back to a tank and what the jets burn are whole
    // points a frame, the rest is lost: above 55 frames a second no armour comes back to anybody, where a PC of 1996 gave 25
    // to 50 points a second, and the jets last longer. Now the points a second of the game's own tables, at any frame rate
    // (same tool, same rules). Armour and health: ini armour_back, off for now, it changes the fights people have today.
    // With the jets by the clock (ini jets) all three, whatever armour_back says.
    static int skyFixState = 0, droneFixState = 0, soundFixState = 0, pauseFixState = 0, clockFixState = 0, skyPicState = 0, bracketsState = 0, rainState = 0;

    // How many of the clock fix's three pieces are asked for, in their order: the suits' armour, the tanks' health, then what
    // the jets burn, which goes with the jets by the clock only: burning by the clock but kicking by the picture, they would
    // just last less long than today. (That one is the same code in both executables, the first two tell them apart: it
    // never goes in alone)
    static int ClockPieces() { return OptJets > 0 ? 3 : OptArmourBack ? 2 : 0; }
    static T[][] ClockAsked<T>(T[][] all) { return Array.ConvertAll(all, p => { T[] q = new T[ClockPieces()]; Array.Copy(p, q, q.Length); return q; }); }

    static void TryNativeFixes()
    {
        if (!FreeAreaReady()) return;
        if (!InPlaceSafe()) { skyFixState = droneFixState = bracketsState = rainState = soundFixState = pauseFixState = clockFixState = -1; if (OptSkyPictures) skyPicState = -1; return; }
        if (OptSkyPictures && skyPicState == 0) skyPicState = TrySkyPictures();
        if (skyFixState == 0) skyFixState = TryPieces(NativeFixes.SkyAt, NativeFixes.SkyOld, NativeFixes.SkyNew, "Sky fix", "the clouds no longer jump while walking");
        if (droneFixState == 0) droneFixState = TryPieces(NativeFixes.DroneAt, NativeFixes.DroneOld, NativeFixes.DroneNew, "Drone damage fix", "no more null record read when a drone is hit");
        if (bracketsState == 0) bracketsState = TryBrackets();
        if (rainState == 0) rainState = TryRain();
        if (soundFixState == 0) soundFixState = TryPieces(NativeFixes.SoundAt, NativeFixes.SoundOld, NativeFixes.SoundNew, "Sound fix", "no more crash when too many sounds play at once");
        if (OptPauseFix && pauseFixState == 0) pauseFixState = TryPieces(NativeFixes.PauseAt, NativeFixes.PauseOld, NativeFixes.PauseNew, "Pause fix", "a question answered No leaves the game paused");
        if (ClockPieces() > 0 && clockFixState == 0)
            clockFixState = TryPieces(ClockAsked(NativeFixes.ClockAt), ClockAsked(NativeFixes.ClockOld), ClockAsked(NativeFixes.ClockNew), "Clock fix",
                "armour comes back " + (OptJets > 0 ? "and jets burn " : "") + "at the same pace at any frame rate");
    }

    // The game placed a sky picture with a focal length 1.1 times shorter than its 3D view's (1.56 times in TN+'s true 16:9), so
    // it slid against the land and the stars when the view turned, and gave it a fixed number of pixels. The code written
    // over the first part of its routine (tools/sky_pictures_fix.py) puts it where the 3D view's own matrix has it, at the
    // size that view gives it: the same code in every display, at every field of view and zoom, nothing to work out here.
    static int TrySkyPictures()
    {
        if (!FreeAreaReady()) return 0;
        for (int l = 0; l < SkyPictures.At.Length; l++)
        {
            byte[] nw = Hex(SkyPictures.New[l]), cur = Read(SkyPictures.At[l], nw.Length), was = Read(SkyPictures.SeenAt[l], SkyPictures.SeenSize);
            if (cur == null || was == null) return 0;
            if (Same(cur, nw)) return 1;
            if (Sha256(was) != SkyPictures.SeenSum[l]) continue;
            Write(SkyPictures.At[l], nw);
            Say("Sky pictures fix ON: the Earth and the moon stay with the land and the stars, at their 320x400 size", 0);
            return 1;
        }
        Say("Sky pictures fix unavailable: unexpected game code or memory", 300, 300);
        return -1;
    }

    // The brackets of the whole squad vanished in front of many buildings and trees: the game notes the units it draws in a
    // list of 64 places, the far ones first, and the trees took them all, though nothing is ever done with them. Object
    // distance MAX, which shows them three times further, made it a common sight. Now only what can carry a bracket, be
    // clicked or be picked with the target keys is noted, and should 64 not be enough the oldest building goes, never a soldier
    // nor the target locked (tools/brackets_fix.py). The list stays where it is, as it is: its readers need nothing. Mission
    // code, same rules as the fixes above. The room first, then the routine that calls it.
    static int TryBrackets()
    {
        for (int l = 0; l < BracketsFix.At.Length; l++)
        {
            bool all = true, known = true;
            for (int i = 0; i < 2; i++)
            {
                byte[] nw = Hex(BracketsFix.New[l][i]), was = Read(BracketsFix.At[l][i], BracketsFix.SeenSize[i]);
                if (was == null || was.Length < BracketsFix.SeenSize[i]) return 0;
                byte[] cur = new byte[nw.Length]; Array.Copy(was, cur, cur.Length);
                bool ours = Same(cur, nw);
                if (!ours) all = false;
                if (!ours && Sha256(was) != BracketsFix.SeenSum[l][i]) known = false;
            }
            if (all) return 1;
            if (!known) continue;
            for (int i = 0; i < 2; i++) Write(BracketsFix.At[l][i], Hex(BracketsFix.New[l][i]));
            Say("Brackets fix ON: the squad keeps its brackets in front of many buildings and trees", 0);
            return 1;
        }
        Say("Brackets fix unavailable: unexpected game code or memory", 300, 300);
        return -1;
    }

    // The rain and the snow in HD: the game draws a drop as one point, which in HD was one of ours, too small to be seen, and
    // nothing at all in infrared. Now each takes the room it has at 320x400, over the whole width and height of the picture, in
    // infrared too (tools/rain_fix.py). HD only: at 320x400 the game's own drops are right. The room first, then the jump of a
    // drop, then the one of the infrared.
    static int TryRain()
    {
        if (!OptHD || hdState != 1) return -1;
        int l = HdPayload.English ? 0 : 1;
        string[] nw = RainFix.New[l][OptHd720 && TrueWideActive() ? 1 : 0];
        bool all = true;
        for (int i = 0; i < nw.Length; i++)
        {
            byte[] want = Hex(nw[i]), was = Read(RainFix.At[l][i], i == 0 ? RainFix.SeenSize : want.Length);
            if (was == null) return 0;
            byte[] cur = new byte[want.Length]; Array.Copy(was, cur, cur.Length);
            if (Same(cur, want)) continue;
            all = false;
            if (i == 0 ? Sha256(was) == RainFix.SeenSum[l] : Same(was, Hex(RainFix.Old[i]))) continue;
            Say("Rain in HD unavailable: unexpected game code or memory", 300, 300);
            return -1;
        }
        if (all) return 1;
        for (int i = 0; i < nw.Length; i++) Write(RainFix.At[l][i], Hex(nw[i]));
        Say("Rain and snow in HD ON: as large as at 320x400, in infrared too", 0);
        return 1;
    }

    static void TryAshfordFix()
    {
        bool known = false;
        for (int l = 0; l < AshfordFix.At.Length; l++)
        {
            uint[] at = AshfordFix.At[l];
            byte[] hook = Read(at[at.Length - 1], 5);
            if (hook == null) return;
            if (Same(hook, Hex(AshfordFix.Old[l][at.Length - 1])) || Same(hook, Hex(AshfordFix.New[l][at.Length - 1]))) known = true;
        }
        if (!known) { ashfordState = -1; return; }
        ashfordState = TryPieces(AshfordFix.At, AshfordFix.Old, AshfordFix.New, "Ashford fix", "the Outfit screen lists him as deceased after he left");
    }

    // The game no longer freezes when the ground is seen from high up (the dropship's landing), an original bug: a sum past
    // 2^31 in the drawing of the distant ground put a column 16128 rows above the picture, and the painter that starts from
    // it wrote over the game's own program (tools/column_fix.py). Always on, in every display. Same length, no jump and no
    // field the game rewrites: a block DOSBox translated before only does what the game always did, so it needs no fresh
    // DOSBox. On an exe where one of the three places is something else, nothing is written and nothing said.
    static int columnState = 0;
    static void TryColumnFix()
    {
        if (!FreeAreaReady()) return;
        for (int l = 0; l < ColumnFix.At.Length; l++)
        {
            bool known = true;
            for (int i = 0; i < ColumnFix.At[l].Length; i++)
            {
                byte[] old = Hex(ColumnFix.Old[l][i]), cur = Read(ColumnFix.At[l][i], old.Length);
                if (cur == null) return;
                if (!Same(cur, old) && !Same(cur, Hex(ColumnFix.New[l][i]))) known = false;
            }
            if (!known) continue;
            columnState = TryPieces(ColumnFix.At, ColumnFix.Old, ColumnFix.New, "Landing freeze fix", "no more freeze when the ground is seen from high up");
            return;
        }
        columnState = -1;
    }

    // Polygon filler of the 3D library: DOSBox runs two of its habits through the interpreter, an opcode rewritten
    // per line inside the pixel loop and the inc/dec rewritten per edge. A cave and in-place rewrites remove both
    // (tools/filler_fix.py). Only while that code is still as loaded (main menu, before the first mission): once
    // DOSBox has translated it, writes from outside would not reach the translated copy.
    static int fillerFixState = 0;
    static void TryFillerFix()
    {
        fillerFixState = TryPieces(FillerFix.At, FillerFix.Old, FillerFix.New, "Polygon speed fix", "the 3D models draw faster");
    }

    // (With HD on they also wait for the HD injection: the turret fix code sits at the start of the HD zone, which
    // the injection wants empty.)
    // The code patches with a cave need the free area of the prepared exe (24 KB after object 3, where the game then
    // puts its pool) and the game code relocated: both are true once the game has allocated its pool there. Attached
    // right at start-up (the tool launches DOSBox), DOS/4GW may still be relocating the code and the pool is not there
    // yet: they wait instead of giving up for the whole session. With an exe that is not prepared they keep waiting.
    static bool FreeAreaReady()
    {
        return ReadUInt(HdPayloadFr.PoolVar) == HdPayloadFr.PoolBase || ReadUInt(HdPayloadEn.PoolVar) == HdPayloadEn.PoolBase;
    }

    // Infrared view: the game writes texture steps, masks and table addresses into the instructions of its two IR
    // terrain routines (spans, affine rows) many times a frame, so DOSBox's dynamic core translates them again and
    // again (turning fast in IR: 62 -> 35 fps, uneven). After TNova Native (Callemann): rebuilt routines read those
    // slots as data. TN+ ships no game code: they are put together at run time from the game's own instructions
    // (checked by SHA-256) and our edits (tools/ir_fix.py), in a 12 KB buffer the HD code allocates (XCode). Until
    // then each entry (a 6-byte jmp [pointer]) goes to a stub that runs the original routine.
    static int irFixState = 0;          // 0 to do, 1 entries in place (waiting for the buffer), 2 on, 3 on in place, -1 unavailable
    static int irLang = -1;
    static void TryIrFix()
    {
        if (!FreeAreaReady()) return;
        if (irFixState == 0)
        {
            int ip = InPlaceSafe() ? TryIrInPlace() : -1;
            if (ip == 0) return;                                    // memory not readable yet
            if (ip == 1) { irFixState = 3; Say("Infrared speed fix ON (in place)", 0); return; }
            irFixState = -1;
            for (int l = 0; l < 2; l++)
            {
                byte[] s = Read(IrFix.SiteSpan[l], 6), a = Read(IrFix.SiteAffine[l], 6);
                if (s == null || a == null) { irFixState = 0; return; }
                byte[] ns = Hex(IrFix.NewSpan[l]), na = Hex(IrFix.NewAffine[l]);
                if (!(Same(s, Hex(IrFix.OldSpan[l])) || Same(s, ns)) || !(Same(a, Hex(IrFix.OldAffine[l])) || Same(a, na))) continue;
                byte[] ss = Hex(IrFix.CodeStubSpan[l]), sa = Hex(IrFix.CodeStubAffine[l]);
                byte[] cs = Read(IrFix.StubSpan, ss.Length), ca = Read(IrFix.StubAffine, sa.Length);
                if (!(AllZero(cs) || Same(cs, ss)) || !(AllZero(ca) || Same(ca, sa)))
                { Say("Infrared speed fix unavailable: its memory area is not free", 300, 300); return; }
                Write(IrFix.StubSpan, ss); Write(IrFix.StubAffine, sa);            // the stubs, then where to go,
                if (ReadUInt(IrFix.PtrSpan) == 0) WriteInt(IrFix.PtrSpan, (int)IrFix.StubSpan);
                if (ReadUInt(IrFix.PtrAffine) == 0) WriteInt(IrFix.PtrAffine, (int)IrFix.StubAffine);
                Write(IrFix.SiteSpan[l], ns); Write(IrFix.SiteAffine[l], na);      // then the entries
                irLang = l; irFixState = 1;
                return;
            }
            Say("Infrared speed fix unavailable: unexpected game code", 300, 300);
            return;
        }
        if (irFixState != 1 || (OptHD && hdState != 1)) return;     // TN+ started again on a game in another HD display: not its buffer
        uint x = ReadUInt(HdPayload.XCode);
        if (x == 0) return;                                         // no HD buffer yet (or no HD)
        int L = irLang;
        uint b = (x + 0xFFF) & ~0xFFFu;                             // a page of its own in the 12 KB buffer
        if (ReadUInt(IrFix.PtrSpan) == b + (uint)IrFix.EntrySpan[L]) { irFixState = 2; return; }
        var block = new System.IO.MemoryStream(); var copied = new System.IO.MemoryStream();
        foreach (string piece in IrFix.Pieces[L])
        {
            byte[] part;
            if (piece[0] == 'C')
            {
                string[] f = piece.Split(':');
                part = Read(Convert.ToUInt32(f[1], 16), Convert.ToInt32(f[2], 16));
                if (part == null) return;
                copied.Write(part, 0, part.Length);
            }
            else part = Hex(piece.Substring(2));
            block.Write(part, 0, part.Length);
        }
        byte[] code = block.ToArray(), sum;
        using (var h = System.Security.Cryptography.SHA256.Create()) sum = h.ComputeHash(copied.ToArray());
        if (code.Length != IrFix.Size[L] || BitConverter.ToString(sum).Replace("-", "").ToLowerInvariant() != IrFix.Sha[L])
        { irFixState = -1; Say("Infrared speed fix unavailable: unexpected game code", 300, 300); return; }
        Write(b, code);
        if (!Same(Read(b, code.Length), code)) return;
        WriteInt(IrFix.PtrSpan, (int)(b + (uint)IrFix.EntrySpan[L]));
        WriteInt(IrFix.PtrAffine, (int)(b + (uint)IrFix.EntryAffine[L]));
        irFixState = 2;
        Say("Infrared speed fix ON: no more slowdown in the infrared view", 0);
    }

    // Better when the infrared routines never ran yet (fresh game, the usual case: TN+ starts it): the six fields that
    // really force DOSBox to translate again are re-encoded IN the game's own loops (tools/ir_inplace.py), which stay
    // twice as fast per pixel as the rebuilt copies. Checked through a SHA-256 of the pristine bytes (slot
    // placeholders, entries without ir_fix's jmp); moved instructions are copied from memory before anything is
    // written. 1 = done, 0 = memory not readable yet, -1 = not pristine (ir_fix then).
    // IR in place (rewritten from outside) only on the first game start of the DOSBox this TN+ started (watched from its
    // start to its exit): DOSBox keeps the code it translated while it runs, even across game starts, and a block
    // translated from the original code before the rewrite would keep running against the new bytes (a crash). Every
    // detach / attach counts as a start. Spans: TNPlusSpanFix.cs (same rule, a few starts, checked all along).
    static readonly Dictionary<int, int> pidGames = new Dictionary<int, int>();   // game starts seen per DOSBox
    static bool gameSeen = false;
    static bool InPlaceSafe()
    {
        int n;
        pidGames.TryGetValue(gamePid, out n);
        if (n != 1) return false;
        return (launched != null && gamePid == launched.Id && !launchedDemo) || OptInPlaceAttach;
    }

    static int TryIrInPlace()
    {
        return TryInPlace(IrInPlace.At, IrInPlace.Size, IrInPlace.Pieces, IrInPlace.CheckAt, IrInPlace.CheckSize, IrInPlace.Sha);
    }

    // In-place rewrite of game code from pieces (tools/ir_inplace.py and the like), per exe: only if the SHA-256 of the
    // bytes at check* matches (the pristine code, slot placeholders included); every C piece is read before anything
    // is written. 1 = done, 0 = memory not readable yet, -1 = not as expected.
    static int TryInPlace(uint[][] at, int[][] size, string[][][] pieces, uint[][] checkAt, int[][] checkSize, string[] sha)
    {
        for (int l = 0; l < sha.Length; l++)
        {
            var old = new System.IO.MemoryStream();
            for (int i = 0; i < checkAt[l].Length; i++)
            {
                byte[] b = Read(checkAt[l][i], checkSize[l][i]);
                if (b == null) return 0;
                old.Write(b, 0, b.Length);
            }
            byte[] sum;
            using (var h = System.Security.Cryptography.SHA256.Create()) sum = h.ComputeHash(old.ToArray());
            if (BitConverter.ToString(sum).Replace("-", "").ToLowerInvariant() != sha[l]) continue;
            int n = at[l].Length;
            var news = new byte[n][];
            for (int e = 0; e < n; e++)                             // everything read first
            {
                var nb = new System.IO.MemoryStream();
                foreach (string piece in pieces[l][e])
                {
                    byte[] part;
                    if (piece[0] == 'C')
                    {
                        string[] f = piece.Split(':');
                        part = Read(Convert.ToUInt32(f[1], 16), Convert.ToInt32(f[2], 16));
                        if (part == null) return 0;
                    }
                    else part = Hex(piece.Substring(2));
                    nb.Write(part, 0, part.Length);
                }
                news[e] = nb.ToArray();
                if (news[e].Length != size[l][e]) return -1;
            }
            for (int e = 0; e < n; e++) Write(at[l][e], news[e]);
            for (int e = 0; e < n; e++) if (!Same(Read(at[l][e], news[e].Length), news[e])) return -1;
            return 1;
        }
        return -1;
    }

    // Normal-view affine polygons (tools/affine_fix.py): the module rebuilt with a branch-free pixel loop in a page of
    // its own in the HD buffer (XCode), the game's gradient and scan driver copied from memory into it; the renderer
    // table dword then points to it (data: safe at any time, the next polygon uses it). Needs the HD buffer.
    static int affineState = 0;         // 0 to do, 1 on, -1 unavailable
    static void TryAffineFix()
    {
        if (HdPayload.XCode == 0 || (hdState != 1 && lowState != 1)) return;
        uint x = ReadUInt(HdPayload.XCode);
        if (x == 0) return;                                         // no HD buffer yet
        uint P = lowState == 1 ? LowScreen.Affine : ((x + 0xFFF) & ~0xFFFu) + (uint)AffineFix.Off;
        int L = -1;
        for (int l = 0; l < AffineFix.Table.Length; l++)
        {
            uint v = ReadUInt(AffineFix.Table[l]);
            if (v == P + (uint)AffineFix.Entry[l]) { affineState = 1; return; }
            if (v == AffineFix.Old[l]) L = l;
        }
        if (L < 0) { affineState = -1; Say("Polygon speed fix (affine) unavailable: unexpected game code", 300, 300); return; }
        var block = new System.IO.MemoryStream(); var copied = new System.IO.MemoryStream();
        foreach (string piece in AffineFix.Pieces[L])
        {
            byte[] part;
            if (piece[0] == 'C')
            {
                string[] f = piece.Split(':');
                part = Read(Convert.ToUInt32(f[1], 16), Convert.ToInt32(f[2], 16));
                if (part == null) return;
                copied.Write(part, 0, part.Length);
            }
            else part = Hex(piece.Substring(2));
            block.Write(part, 0, part.Length);
        }
        byte[] code = block.ToArray(), sum;
        using (var h = System.Security.Cryptography.SHA256.Create()) sum = h.ComputeHash(copied.ToArray());
        if (code.Length != AffineFix.Size[L] || BitConverter.ToString(sum).Replace("-", "").ToLowerInvariant() != AffineFix.Sha[L])
        { affineState = -1; Say("Polygon speed fix (affine) unavailable: unexpected game code", 300, 300); return; }
        foreach (int o in AffineFix.Abs[L])
            Array.Copy(BitConverter.GetBytes(BitConverter.ToUInt32(code, o) + P), 0, code, o, 4);
        Write(P, code);
        if (!Same(Read(P, code.Length), code)) return;
        WriteInt(AffineFix.Table[L], (int)(P + (uint)AffineFix.Entry[L]));
        affineState = 1;
        Say("Polygon speed fix (affine) ON", 0);
    }

    // HD 1280x720 module (tools/hd720.py, SV_ASM): the cockpit cameras (MFD views) drawn in HD (ini small_views) and the
    // main view's pick fix (squad orders by clicking a unit in the 3D view). Our code only (no game code in it),
    // position independent, copied into the HD buffer (XCode) after the affine block, in a page the game never ran code
    // from; then its address goes to the HD code's pointer, which calls it around every view render and at the screen copy.
    static bool OptSmallViews = true;               // ini small_views
    static bool OptUpdateCheck = true;              // ini update_check: the launcher asks GitHub for the latest release
    static int smallState = 0;          // 0 to do, 1 on, -1 not for this display
    static void TrySmallViews()
    {
        if (HdPayload.SvCode == null || HdPayload.SvPtr == 0) { smallState = -1; return; }
        if (hdState != 1) return;
        uint x = ReadUInt(HdPayload.XCode);
        if (x == 0) return;                                         // no HD buffer yet
        uint page = (x + 0xFFF) & ~0xFFFu, P = page + HdPayload.SvOff;
        if (P + HdPayload.SvCode.Length > page + 0x2000 || P + HdPayload.SvCode.Length > x + 12288) { smallState = -1; return; }
        WriteInt(HdPayload.SvOn, OptSmallViews ? 1 : 0);
        uint cur = ReadUInt(HdPayload.SvPtr);
        if (cur == P) { smallState = 1; return; }
        if (cur != 0) { smallState = -1; return; }
        Write(P, HdPayload.SvCode);
        if (!Same(Read(P, HdPayload.SvCode.Length), HdPayload.SvCode)) return;
        WriteInt(HdPayload.SvPtr, (int)P);
        smallState = 1;
        if (OptSmallViews) Say("Cockpit cameras in HD ON", 0);
    }

    // HD 1280x720 without tearing (tools/hd720.py, PG_ASM). The HD code composes each picture straight into the screen
    // DOSBox shows, and DOSBox reads that screen line by line while the game runs: a copy still going on gives a
    // picture made of two of the game's frames (a tear, the near ground jumping when walking with the head down, about
    // 3 to 14 % of the pictures). The module composes off screen in video memory and shows each picture by moving
    // the screen's start to a page DOSBox is not reading (the way the game flips its own 320x400 pages), never
    // waiting for the retrace: a picture that would land on the page being read is skipped instead. Our code only,
    // position independent, in the HD buffer (XCode) after the cockpit camera module, which calls it at the end of
    // each screen copy. It times the retrace with RDTSC: DOSBox's cputype auto or pentium (386 / 486 do not have it).
    static bool OptTearFree = true;                 // ini tear_free
    static int presentState = 0;        // 0 to do, 1 on, -1 not for this display (or off)
    static void TryPresent()
    {
        if (HdPayload.PgCode == null || HdPayload.PgPtr == 0 || !OptTearFree || !DosboxHasTsc()) { presentState = -1; return; }
        if (smallState == -1) { presentState = -1; return; }
        if (smallState != 1) return;                                // the camera module calls this one
        uint x = ReadUInt(HdPayload.XCode);
        if (x == 0) return;
        uint page = (x + 0xFFF) & ~0xFFFu, P = page + HdPayload.PgOff;
        if (HdPayload.PgCode.Length > 0x1000 || P + 0x2000 > x + HdPayload.XCodeSize) { presentState = -1; return; }
        uint cur = ReadUInt(HdPayload.PgPtr);
        if (cur == P) { presentState = 1; return; }
        if (cur != 0) { presentState = -1; return; }
        Write(P + 0x1000, new byte[0x1000]);                         // its data: zero = start from scratch
        Write(P, HdPayload.PgCode);
        if (!Same(Read(P, HdPayload.PgCode.Length), HdPayload.PgCode) || !AllZero(Read(P + 0x1000, 0x1000))) return;
        WriteInt(HdPayload.PgPtr, (int)P);
        presentState = 1;
        Say("HD without tearing ON", 0);
    }

    // The ground's own drawer (tools/ground_fast.py), for steady_ground in HD 1280x720. Steady ground gives every cell the game's
    // true-perspective routine, which works most of its set-up out again on every row of every triangle: about a fifth of the frame
    // rate. This one draws the same triangles, points and light from one set of planes a triangle, exact every 32 points (16 close
    // by) and straight in between. It goes back to the game's routine for what it does not know: another kind of canvas,
    // a texture that is not 64x64, a point outside the view, a view for which the library changes its own drawer or its light. Our code only (nothing of the game's in it), after the presentation's
    // data in the HD buffer (XCode), in pages the game never ran code from; then the table of drawing routines points to it, which
    // is data: the next cell uses it. Its addresses are read in the game's own code, from the routine it takes the place of.
    static int groundState = 0;         // 0 to do, 1 on, -1 not for this display (or off, or unavailable)
    static uint groundEntry = 0;        // the drawer in this game, 0 = not there
    static double lastGround = 0;

    static bool GroundIsAt(uint a)
    {
        byte[] first = new byte[7];                                 // its first instructions: no address in them
        Array.Copy(Hex(GroundFast.Code), GroundFast.Entry, first, 0, first.Length);
        return Inside(a, first.Length) && Same(Read(a, first.Length), first);
    }

    // The game writes its own routine for ring type 1 again at every mission and after its Options screen (0x29E185 with
    // perspective, 0x29E190 without, by its detail setting): the cells close by went back to the slow routine.
    static void KeepGround(double now)
    {
        if (groundEntry == 0 || now - lastGround < 0.5) return;
        lastGround = now;
        byte[] t = Read(aRingDraw, 12);
        if (BitConverter.ToUInt32(t, 0) == groundEntry && BitConverter.ToUInt32(t, 8) == groundEntry && BitConverter.ToUInt32(t, 4) != groundEntry)
            WriteInt(aRingDraw + 4, (int)groundEntry);
    }

    static void TryGroundFast()
    {
        if (hdState != 1 || ringGuardState == 0) return;
        if (!OptSteadyGround || ringGuardState != 1 || HdPayload.XCodeSize < GroundFast.State + 4) { groundState = -1; return; }
        // the game's own routine: type 0's since TryRingGuard. Type 1's is the game's to write: with perspective off in its
        // options it is the other one by the time the first mission is there, and the drawer was given up for good
        uint near = ReadUInt(aRingDraw), x = ReadUInt(HdPayload.XCode);
        if (outlineState == 0) TryOutlineEntry(near);               // at the menu, before the first mission
        if (walkState == 0) TryWalkEntries(near);
        if (x == 0) return;                                         // no HD buffer yet
        uint page = (x + 0xFFF) & ~0xFFFu, P = page + (uint)GroundFast.Off, E = P + (uint)GroundFast.Entry;
        if (page + (uint)GroundFast.State + 4 > x + HdPayload.XCodeSize) { groundState = -1; return; }
        if (near == E) { groundEntry = E; groundState = 1; return; }                 // TN+ started again on the same game
        uint[] at = new uint[GroundFast.Names.Length];
        int found = GroundAddresses(near, at);
        if (found == 0) return;                                     // the 3D library has not been set up yet
        if (found < 0) { groundState = -1; Say("Steady ground speed fix unavailable: unexpected game code", 300, 300); return; }
        at[Array.IndexOf(GroundFast.Names, "STATE")] = page + (uint)GroundFast.State;
        if (walkState == 1 && !WalkAddresses(near, at)) walkState = -1;     // (the entries are there: they go on to the game's own)
        byte[] code = GroundCode(P, at);
        Write(page + (uint)GroundFast.State, new byte[4]);
        Write(P, code);
        if (!Same(Read(P, code.Length), code)) return;
        if (outlineState == 1) WriteInt(GroundFast.Ptr, (int)(P + (uint)GroundFast.Line));
        if (walkState == 1) for (int i = 0; i < 2; i++) WriteInt(GroundFast.WalkPtr[i], (int)(P + (uint)GroundFast.Walks[i]));
        byte[] t = new byte[12];
        for (int i = 0; i < 12; i += 4) BitConverter.GetBytes(E).CopyTo(t, i);
        Write(aRingDraw, t);
        groundEntry = E; groundState = 1;
        Say("Steady ground speed fix ON", 0);
    }

    // The line of the near ground (tools/ground_fast.py, LINE). The game keeps, column by column, how high the ground it has
    // already drawn reaches, and leaves out the cells and the far hills behind it. A cell whose edge missed that line by one row,
    // a matter of rounding, was drawn without being added to it: from there on the line stayed at the bottom of the picture,
    // and everything behind the hill in front was drawn for nothing. Ours takes one row of play, and looks a second time at a half
    // cell that had to wait for the other one. The game's routine starts with a jmp [pointer] put there at the menu, before it
    // ever ran (DOSBox does not see a change made from outside in code it has already translated); the pointer goes to a stub that
    // runs the game's own until the module is there.
    static int outlineState = 0;        // 0 to do, 1 entry in place, -1 unavailable
    static void TryOutlineEntry(uint near)
    {
        outlineState = -1;
        uint line = OutlineAt(near);
        if (line == 0) return;
        byte[] first = Read(line, 7), stub = new byte[12], jmp = new byte[6];
        if (first[0] == 0xFF) { outlineState = 1; return; }         // ours (OutlineAt has checked it)
        first.CopyTo(stub, 0); stub[7] = 0xE9;
        BitConverter.GetBytes(unchecked((int)(line + 7 - GroundFast.Stub - 12))).CopyTo(stub, 8);
        jmp[0] = 0xFF; jmp[1] = 0x25; BitConverter.GetBytes(GroundFast.Ptr).CopyTo(jmp, 2);
        if (!AllZero(Read(GroundFast.Stub, 12)) || ReadUInt(GroundFast.Ptr) != 0) return;
        Write(GroundFast.Stub, stub);
        WriteInt(GroundFast.Ptr, (int)GroundFast.Stub);
        if (!Same(Read(GroundFast.Stub, 12), stub) || ReadUInt(GroundFast.Ptr) != GroundFast.Stub) return;
        Write(line, jmp);
        outlineState = 1;
    }

    // The walks of the cells (tools/ground_fast.py, WALK). Twice a picture the game goes over the 2,400 cells of the near ground, and
    // for each it lays its corners in the texture, looks for things on it, cuts its triangles at the edge of the view and calls a
    // routine to draw it, though four cells in five are not drawn. Ours does only what is needed, in the same order: same picture.
    // Entries at the menu, like the outline test's.
    static int walkState = 0;           // 0 to do, 1 entries in place, -1 unavailable
    static readonly byte[] walkFirst = { 0x53, 0x51, 0x52, 0x56, 0x57, 0x55 };      // what the jmp takes the place of
    static byte[] WalkJump(int i) { byte[] b = { 0xFF, 0x25, 0, 0, 0, 0 }; BitConverter.GetBytes(GroundFast.WalkPtr[i]).CopyTo(b, 2); return b; }
    static void TryWalkEntries(uint near)
    {
        walkState = -1;
        if (!WalkAddresses(near, new uint[GroundFast.Names.Length])) return;
        byte[][] stub = new byte[2][];
        int ours = 0;
        for (int i = 0; i < 2; i++)
        {
            uint walk = near - GroundFast.WalkAt[i];
            stub[i] = new byte[11];
            walkFirst.CopyTo(stub[i], 0); stub[i][6] = 0xE9;
            BitConverter.GetBytes(unchecked((int)(walk + 6 - GroundFast.WalkStub[i] - 11))).CopyTo(stub[i], 7);
            byte[] now = Read(GroundFast.WalkStub[i], 11);
            if (Same(Read(walk, 6), WalkJump(i)) && Same(now, stub[i])) { ours++; continue; }      // TN+ started again
            if (!AllZero(now) || ReadUInt(GroundFast.WalkPtr[i]) != 0) return;
        }
        if (ours == 2) { walkState = 1; return; }
        if (ours != 0) return;
        for (int i = 0; i < 2; i++)
        {
            Write(GroundFast.WalkStub[i], stub[i]);
            WriteInt(GroundFast.WalkPtr[i], (int)GroundFast.WalkStub[i]);
            if (!Same(Read(GroundFast.WalkStub[i], 11), stub[i]) || ReadUInt(GroundFast.WalkPtr[i]) != GroundFast.WalkStub[i]) return;
        }
        for (int i = 0; i < 2; i++) Write(near - GroundFast.WalkAt[i], WalkJump(i));
        walkState = 1;
    }

    // With reactive smoke the game itself turns the second walk's call for one cell to the clouds' routine, as soon as it draws a
    // random number: often before the module goes in. In b, read at a: the game's own call again (ours looks at the real one each time)
    static void WalkWithoutClouds(uint a, byte[] b)
    {
        for (int l = 0; l < SmokeCloud.SiteAt.Length; l++)
            for (int i = 0; i < SmokeCloud.SiteAt[l].Length; i++)
            {
                uint at = SmokeCloud.SiteAt[l][i];
                if (at < a || at + 5 > a + b.Length) continue;
                byte[] cur = new byte[5]; Array.Copy(b, (int)(at - a), cur, 0, 5);
                if (Same(cur, Hex(SmokeCloud.SiteNew[l][i]))) Hex(SmokeCloud.SiteOld[l][i]).CopyTo(b, (int)(at - a));
            }
    }

    // What the walks need, read in the game's code: false if a piece of it is not the one we know, or if two pieces disagree.
    static bool WalkAddresses(uint near, uint[] at)
    {
        var c = new Dictionary<string, uint>();
        c["PER"] = near;
        for (int i = 0; i < GroundFast.WalkCut.Length; i++)
        {
            int[] cut = GroundFast.WalkCut[i];
            uint a = unchecked(c[GroundFast.WalkFrom[i]] + (uint)GroundFast.WalkOff[i]);
            int n = 4 * (cut.Length - 1), at0 = 0, code = 0;
            foreach (int k in cut) n += k;
            if (!Inside(a, n)) return false;
            byte[] b = Read(a, n), own = new byte[n - 4 * (cut.Length - 1)];
            if (b == null) return false;
            for (int k = 0; k < 2; k++)                             // our jmp: the bytes it took the place of
                if (a == near - GroundFast.WalkAt[k] && b[0] == 0xFF && Same(Read(a, 6), WalkJump(k))) walkFirst.CopyTo(b, 0);
            WalkWithoutClouds(a, b);
            string[] names = GroundFast.WalkIn[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int k = 0; k < cut.Length; k++)
            {
                Array.Copy(b, at0, own, code, cut[k]); at0 += cut[k]; code += cut[k];
                if (k == names.Length) break;
                uint v = BitConverter.ToUInt32(b, at0), was;
                if (Array.IndexOf(GroundFast.WalkRel, names[k]) >= 0) v = unchecked(v + a + (uint)at0 + 4);
                if (c.TryGetValue(names[k], out was) && was != v) return false;
                c[names[k]] = v; at0 += 4;
            }
            if (Sha256(own) != GroundFast.WalkSum[i]) return false;
        }
        foreach (string pair in GroundFast.WalkPairs)
        {
            string[] p = pair.Split(' ');
            if (c[p[0]] != unchecked(c[p[1]] + (uint)int.Parse(p[2]))) return false;
        }
        c["ATONE"] = near - GroundFast.WalkAt[1] + GroundFast.CellCall;
        foreach (string name in GroundFast.WalkNames) at[Array.IndexOf(GroundFast.Names, name)] = c[name];
        return true;
    }

    // The module as it must be at P: every dword of it that holds an address moved by what separates this game from the one it
    // was made for (Fix), its own tables by its place (Up), its calls to the game the other way (Down).
    static byte[] GroundCode(uint P, uint[] at)
    {
        byte[] b = Hex(GroundFast.Code);
        for (int n = 0; n < at.Length; n++) GroundMove(b, GroundFast.Fix[n], unchecked(at[n] - GroundFast.Made[n]));
        GroundMove(b, GroundFast.Up, unchecked(P - GroundFast.MadeAt));
        GroundMove(b, GroundFast.Down, unchecked(GroundFast.MadeAt - P));
        return b;
    }

    static void GroundMove(byte[] b, int[] where, uint d)
    {
        foreach (int o in where) BitConverter.GetBytes(unchecked(BitConverter.ToUInt32(b, o) + d)).CopyTo(b, o);
    }

    // What the module needs, in the order of GroundFast.Names, from near, the game's routine of ring type 1. 1 = found, 0 = the
    // library's pointers are still empty, -1 = not the code we know.
    static int GroundAddresses(uint near, uint[] at)
    {
        Match m = SigAt(GroundFast.SigNear, near);
        if (m == null) return -1;
        Action<string, uint> put = delegate(string name, uint v) { at[Array.IndexOf(GroundFast.Names, name)] = v; };
        for (int i = 0; i < GroundFast.Near.Length; i++)
        {
            uint v = Cap(m, i + 1);
            string name = GroundFast.Near[i];
            put(name, name == "SMALL" || name == "ANIM" ? unchecked(near + (uint)m.Groups[i + 1].Index + 4 + v) : v);     // the two calls
        }
        put("PER", near);
        Match f = SigAt(GroundFast.SigFar, near + GroundFast.FarAt);
        if (f == null || Cap(f, 1) != Cap(m, 1)) return -1;
        put("FAR", near + GroundFast.FarAt);
        // the library's routine for these pictures: [[table] + 2 * 8 + 0x1A0]
        byte[] c = Read(near + 0xB4, 26);
        if (c[0] != 0x8B || c[1] != 0x0D || !Same(new byte[] { c[20], c[21], c[22], c[23], c[24], c[25] }, new byte[] { 0xFF, 0x91, 0xA0, 1, 0, 0 })) return -1;
        uint p = BitConverter.ToUInt32(c, 2);
        if (!Inside(p, 4)) return -1;
        put("TABLE", p);
        p = ReadUInt(p);
        if (p == 0) return 0;
        if (!Inside(p, 0x1B4)) return -1;
        uint draw = ReadUInt(p + 0x1B0);
        if (draw == 0) return 0;
        put("DRAW", draw);
        m = SigAt(GroundFast.SigDrawer, draw);
        if (m == null) return -1;
        uint light = unchecked(draw + (uint)m.Groups[1].Index + 4 + Cap(m, 1));
        c = Read(draw + (uint)GroundFast.Setup, 5);
        if (c[0] != 0xE8) return -1;
        uint setup = unchecked(draw + (uint)GroundFast.Setup + 5 + BitConverter.ToUInt32(c, 1));
        if (SigAt(GroundFast.SigLight, light) == null || SigAt(GroundFast.SigSetup, setup) == null) return -1;
        c = Read(light + 0x48, 6);
        byte[] s = Read(setup + 0x6A, 6);
        if (c[0] != 0x8B || c[1] != 0x15 || s[0] != 0x80 || s[1] != 0x3D) return -1;
        uint shade = BitConverter.ToUInt32(c, 2);
        if (!Inside(shade, 4)) return -1;
        put("SHADE", shade); put("TINY", BitConverter.ToUInt32(s, 2));
        p = ReadUInt(shade);
        if (p == 0) return 0;
        if (!Inside(p, 0x24)) return -1;
        uint lit = ReadUInt(p + 0x20);
        if (lit == 0) return 0;
        if (!Inside(lit, 0x1000)) return -1;
        put("LIT", lit);
        uint line = OutlineAt(near);
        if (line == 0) return -1;
        put("LINE", line);
        for (int i = 0; i < 4; i++) put(GroundFast.Back[i], near - GroundFast.BackAt[i]);
        return 1;
    }

    // The game's test of a cell against the line of the near ground: called from four places of the routine just before near, and
    // from nowhere else. Its address, 0 if this is not the code we know.
    static uint OutlineAt(uint near)
    {
        uint line = 0;
        for (int i = 0; i < 4; i++)
        {
            byte[] c = Read(near - GroundFast.BackAt[i] - 5, 5);
            uint to = unchecked(near - GroundFast.BackAt[i] + BitConverter.ToUInt32(c, 1));
            if (c[0] != 0xE8 || (i > 0 && to != line) || !Inside(to, 64)) return 0;
            line = to;
        }
        byte[] all = Read(line, 64);
        if (all[0] == 0xFF && all[1] == 0x25 && BitConverter.ToUInt32(all, 2) == GroundFast.Ptr)       // our jump: the bytes it took the place of
            Read(GroundFast.Stub, 7).CopyTo(all, 0);
        return SigIn(GroundFast.SigLine, all) == null ? 0 : line;
    }

    // a signature at one address (null: something else is there)
    static Match SigAt(string sig, uint a)
    {
        int n = 0;
        foreach (string tok in sig.Split(' ')) n += tok == "(....)" || tok == "...." ? 4 : tok.Length / 2;
        if (!Inside(a, n)) return null;
        return SigIn(sig, Read(a, n));
    }

    static Match SigIn(string sig, byte[] b)
    {
        Match m = Sig(sig).Match(Latin1(b));
        return m.Success && m.Index == 0 ? m : null;
    }

    // RDTSC in DOSBox: cputype auto (the default) and the pentium types have it, 386 and 486 stop the game on it.
    static bool DosboxHasTsc()
    {
        string t = "auto";
        try
        {
            Match m = Regex.Match(File.ReadAllText(Path.Combine(Path.Combine(GameDir, "_DOSBOX"), "dosbox_terranova_windows.conf")), @"(?m)^\s*cputype\s*=\s*(\S+)");
            if (m.Success) t = m.Groups[1].Value.ToLowerInvariant();
        }
        catch { }
        return !(t.StartsWith("386") || t.StartsWith("486"));
    }

    // Normal view: the same trouble in the two per-column routines the 3D library runs for each polygon edge: they
    // write their buffer's end, return value and a jump target into their own loops at every call. Rebuilt the same
    // way as the infrared ones (tools/view_fix.py), after the infrared block in XCode.
    static int viewFixState = 0;        // 0 to do, 1 entries in place (waiting for the buffer), 2 on, -1 unavailable
    static int viewLang = -1;
    static void TryViewFix()
    {
        if (!FreeAreaReady()) return;
        int n = ViewFix.Stub.Length;
        if (viewFixState == 0)
        {
            viewFixState = -1;
            for (int l = 0; l < 2; l++)
            {
                bool match = true;
                for (int r = 0; r < n && match; r++)
                {
                    byte[] s = Read(ViewFix.Site[l][r], 6);
                    if (s == null) { viewFixState = 0; return; }
                    match = Same(s, Hex(ViewFix.Old[l][r])) || Same(s, Hex(ViewFix.New[r]));
                }
                if (!match) continue;
                for (int r = 0; r < n; r++)
                {
                    byte[] st = Hex(ViewFix.CodeStub[l][r]), cur = Read(ViewFix.Stub[r], st.Length);
                    if (cur == null) { viewFixState = 0; return; }
                    if (!(AllZero(cur) || Same(cur, st)))
                    { Say("Normal view speed fix unavailable: its memory area is not free", 300, 300); return; }
                }
                for (int r = 0; r < n; r++)                         // the stubs, then where to go,
                {
                    Write(ViewFix.Stub[r], Hex(ViewFix.CodeStub[l][r]));
                    if (ReadUInt(ViewFix.Ptr[r]) == 0) WriteInt(ViewFix.Ptr[r], (int)ViewFix.Stub[r]);
                }
                for (int r = 0; r < n; r++) Write(ViewFix.Site[l][r], Hex(ViewFix.New[r]));     // then the entries
                viewLang = l; viewFixState = 1;
                return;
            }
            Say("Normal view speed fix unavailable: unexpected game code", 300, 300);
            return;
        }
        if (viewFixState != 1 || (OptHD && hdState != 1)) return;   // (the same)
        uint x = ReadUInt(HdPayload.XCode);
        if (x == 0) return;                                         // no HD buffer yet (or no HD)
        int L = viewLang;
        uint b = ((x + 0xFFF) & ~0xFFFu) + (uint)ViewFix.XOff;
        if (ReadUInt(ViewFix.Ptr[0]) == b + (uint)ViewFix.Entry[L][0]) { viewFixState = 2; return; }
        var block = new System.IO.MemoryStream(); var copied = new System.IO.MemoryStream();
        foreach (string piece in ViewFix.Pieces[L])
        {
            byte[] part;
            if (piece[0] == 'C' || piece[0] == 'V')             // V: the game's routine, verified (hashed) but not copied
            {
                string[] f = piece.Split(':');
                part = Read(Convert.ToUInt32(f[1], 16), Convert.ToInt32(f[2], 16));
                if (part == null) return;
                copied.Write(part, 0, part.Length);
                if (piece[0] == 'V') continue;
            }
            else part = Hex(piece.Substring(2));
            block.Write(part, 0, part.Length);
        }
        byte[] code = block.ToArray(), sum;
        using (var h = System.Security.Cryptography.SHA256.Create()) sum = h.ComputeHash(copied.ToArray());
        if (code.Length != ViewFix.Size[L] || BitConverter.ToString(sum).Replace("-", "").ToLowerInvariant() != ViewFix.Sha[L])
        { viewFixState = -1; Say("Normal view speed fix unavailable: unexpected game code", 300, 300); return; }
        Write(b, code);
        if (!Same(Read(b, code.Length), code)) return;
        for (int r = 0; r < n; r++) WriteInt(ViewFix.Ptr[r], (int)(b + (uint)ViewFix.Entry[L][r]));
        viewFixState = 2;
        Say("Normal view speed fix ON", 0);
    }

    // Code pieces for the English or the French exe (told apart by the bytes): all applied, the code in free areas
    // first and the hooks last, or none. 1 = on, 0 = memory not readable yet (try again), -1 = unavailable.
    static int TryPieces(uint[][] ats, string[][] olds, string[][] news, string name, string what)
    {
        if (!FreeAreaReady()) return 0;
        for (int l = 0; l < ats.Length; l++)
        {
            uint[] at = ats[l];
            bool allNew = true, ready = true;
            for (int i = 0; i < at.Length; i++)
            {
                byte[] nw = Hex(news[l][i]), cur = Read(at[i], nw.Length);
                if (cur == null) return 0;
                bool isNew = Same(cur, nw), isOld = Same(cur, Hex(olds[l][i]));
                if (!isNew) allNew = false;
                if (!isNew && !isOld) ready = false;
            }
            if (allNew) return 1;
            if (!ready) continue;
            for (int i = 0; i < at.Length; i++) Write(at[i], Hex(news[l][i]));
            Say(name + " ON: " + what, 0);
            return 1;
        }
        Say(name + " unavailable: unexpected game code or memory", 300, 300);
        return -1;
    }

    static int TryFix(uint[] ats, byte[] old, byte[] nw, string name, string what)
    {
        foreach (uint at in ats)
        {
            byte[] cur = Read(at, old.Length);
            if (Same(cur, nw)) return 1;
            if (!Same(cur, old)) continue;
            Write(at, nw);
            if (!Same(Read(at, nw.Length), nw)) break;
            Say(name + " ON: " + what, 0);              // silent: one beep for the whole start-up is enough (HD)
            return 1;
        }
        Say(name + " unavailable: unsupported game version", 300, 300);
        return -1;
    }

    // the HD code must be in place before the first mission runs: DOSBox caches the game code it has
    // translated, later writes to that code would be ignored (the temporary pool is still unused until then)
    static void TryHdInject()
    {
        HdPayload.Use(ExeLanguage(GameDir) == "English", TrueWideActive(), OptHd720);   // the code and its addresses depend on the executable
        int n = HdPayload.PatchSpeed, all = OptSpeedFix ? HdPayload.PatchAt.Length : n;   // the last ones are speed fixes: left out without them
        bool allNew = true, allOld = true, speedOld = true;
        for (int i = 0; i < all; i++)
        {
            byte[] cur = Read(HdPayload.PatchAt[i], HdPayload.PatchNew[i].Length);
            if (i >= n) { string was = HdPayload.PatchWas[i - n]; speedOld &= was == null ? Same(cur, HdPayload.PatchOld[i]) : cur != null && Sha256(cur) == was; continue; }
            allNew &= Same(cur, HdPayload.PatchNew[i]);
            allOld &= Same(cur, HdPayload.PatchOld[i]);
        }
        if (allNew && Same(Read(HdPayload.Code, HdPayload.CodeBytes.Length), HdPayload.CodeBytes))
        {
            if (OptSpeedFix && HdPayload.SpeedList != 0) LateSprites(n);
            hdState = 1; SetUnseen(); Say(HdNow() + " already active in this game", 0);
            if (all > n && !Same(Read(HdPayload.PatchAt[n], HdPayload.PatchNew[n].Length), HdPayload.PatchNew[n]))      // (they go in all together: the first one tells)
                Say("Far hills speed fix not in this game: it was started without it; restart the game from this tool to have it", 0);
            return;
        }
        string why = null;
        uint pool = allOld ? ReadUInt(HdPayload.PoolVar) : 0;
        if (allOld && pool == 0) return;               // the game has not allocated its pool yet: wait
        if (!(allOld && speedOld) && ++hdEarly < 20) return;         // just loaded: DOS/4GW may still be relocating it, look again
        int low = HdPayload.English ? 0 : 1;                // the game was started without the HD, its speed fixes (TryLow) or its frame counter are in
        if (!allOld && (Same(Read(LowScreen.Hook[low], 11), Hex(LowScreen.HookNew[low])) || Same(Read(CounterLow.At[low][2], 5), Hex(CounterLow.New[low][2])))) why = "this game was started without it: restart the game from this tool";
        else if (!allOld) why = "unsupported game version";
        else if (pool != HdPayload.PoolBase)
            why = "__FF.EXE not prepared (launch the game from this tool with an HD display)";
        else if (ReadUInt(HdPayload.PoolMax) != 0)
            why = "a mission already ran in this game: restart the game from this tool";
        else
        {
            byte[] zone = Read(HdPayload.Zone, (int)(HdPayload.End - HdPayload.Zone));
            foreach (byte zb in zone) if (zb != 0) { why = "its memory area is not free"; break; }
        }
        if (why != null) { hdState = -1; Say(HdNow() + " unavailable: " + why, 300, 300); return; }
        Write(HdPayload.Data, HdPayload.DataInit);
        Write(HdPayload.Code, HdPayload.CodeBytes);
        if (!speedOld) { all = n; Say("Far hills and sprites speed fix unavailable: unexpected game code", 0); }      // all of them or none, the HD without them
        for (int i = 0; i < all; i++) Write(HdPayload.PatchAt[i], HdPayload.PatchNew[i]);
        if (OptSpeedFix) TryCells(HdPayload.English ? 1 : 0, OptHd720 && TrueWideActive());
        WriteInt(HdPayload.Smoothing, 0);               // the HD smoothing: left in the payload, no longer offered
        WriteInt(HdPayload.HudFilter, 0);              // Scale2x HUD: left in the payload, no longer offered
        if (HdPayload.HudStretch != 0) WriteInt(HdPayload.HudStretch, OptWideHud ? 1 : 0);
        if (HdPayload.SpeedDone != 0 && !OptSpeedFix) WriteInt(HdPayload.SpeedDone, 1);
        speedSaid = false;
        SpeedWideReset();
        noDrawState = 0; noDrawPending = false;
        hdState = 1;
        SetUnseen();
        Say(HdNow() + " ready: missions in 320x400 will be in HD", 1000);
    }

    // 640x400 and 848x480, TN+ opened again with speed_fixes turned on in between: the loops of trees and sprites were left out at
    // the menu. Their place is a routine nothing calls, so it can still take them: DOSBox has translated nothing there. Only
    // that one (the other patches of the list may be over code that has run), and only over the bytes we know.
    static void LateSprites(int from)
    {
        int k = Array.IndexOf(SpeedWide.Names, "sprites");
        int i = k < 0 ? -1 : Array.IndexOf(HdPayload.PatchAt, SpeedWide.At[HdPayload.English ? 0 : 1][k][0]);
        if (i < from) return;
        byte[] cur = Read(HdPayload.PatchAt[i], HdPayload.PatchNew[i].Length);
        if (cur != null && Sha256(cur) == HdPayload.PatchWas[i - from]) Write(HdPayload.PatchAt[i], HdPayload.PatchNew[i]);
    }

    // The speed fixes on the game's own 320x400 screen (displays Original and Sharp), without the HD (tools/low_screen.py): the same
    // rewrites and routines as with it, each checked in its own way, so the same picture. Two things were missing: somebody to copy the
    // groups of TrySpeedWide into the game's code (a call where the game draws a 3D view, at the place the HD hooks) and room for the
    // rebuilt routines (the HD's own, empty here). At the menu, before the first mission, like the HD. Only the full game whose
    // executable was prepared has that room: nothing for the demos, for another executable, or with speed_fixes = 0.
    internal static int lowState = 0;                        // 0 to do, 1 in place, -1 unavailable
    static bool lowHills = false;                           // the far hills' walk and the sprites' loops are ours
    static void TryLow()
    {
        if (OptHD || !OptSpeedFix) { lowState = -1; return; }
        if (!FreeAreaReady()) return;
        bool english = ReadUInt(HdPayloadEn.PoolVar) == HdPayloadEn.PoolBase;
        int L = english ? 0 : 1;
        uint[] at = english ? HdPayloadEn720.PatchAt : HdPayloadFr720.PatchAt;      // the far hills, the trees and sprites: the same bytes in every display
        byte[][] was = english ? HdPayloadEn720.PatchOld : HdPayloadFr720.PatchOld, nw = english ? HdPayloadEn720.PatchNew : HdPayloadFr720.PatchNew;
        string[] sum = english ? HdPayloadEn720.PatchWas : HdPayloadFr720.PatchWas;
        int from = english ? HdPayloadEn720.PatchSpeed : HdPayloadFr720.PatchSpeed;
        byte[] hook = Read(LowScreen.Hook[L], LowScreen.HookOld.Length / 2);
        if (hook == null) return;
        bool there = Same(hook, Hex(LowScreen.HookNew[L]));
        lowState = -1;
        if (there)                                          // TN+ started again on the same game
        {
            for (int i = 0; i < LowScreen.At[L].Length; i++)
            {
                byte[] c = Hex(LowScreen.New[L][i]);
                there &= Same(Read(LowScreen.At[L][i], c.Length), c);
            }
            if (!there || ReadUInt(IrFix.XCode) != LowScreen.Page) { Say("Speed fixes unavailable: unexpected game code", 0); return; }
            lowHills = Same(Read(at[from], nw[from].Length), nw[from]);
        }
        else
        {
            if (!Same(hook, Hex(LowScreen.HookOld))) { Say("Speed fixes unavailable: unexpected game code", 0); return; }
            if (ReadUInt(english ? HdPayloadEn.PoolMax : HdPayloadFr.PoolMax) != 0) { Say("Speed fixes unavailable: a mission already ran in this game", 0); return; }
            if (!AllZero(Read(LowScreen.From, (int)(LowScreen.To - LowScreen.From)))) { Say("Speed fixes unavailable: their memory area is not free", 0); return; }
            lowHills = true;
            for (int i = from; i < at.Length; i++)
            {
                byte[] cur = Read(at[i], nw[i].Length);
                lowHills &= sum[i - from] == null ? Same(cur, was[i]) : cur != null && Sha256(cur) == sum[i - from];
            }
            for (int i = 0; i < LowScreen.At[L].Length; i++) Write(LowScreen.At[L][i], Hex(LowScreen.New[L][i]));
            if (lowHills) for (int i = from; i < at.Length; i++) Write(at[i], nw[i]);
            else Say("Far hills and sprites speed fix unavailable: unexpected game code", 0);      // all of them or none
            TryCells(english ? 1 : 0, false);
            WriteInt(IrFix.XCode, (int)LowScreen.Page);     // TryIrFix, TryViewFix and TryAffineFix find their room there
            Write(LowScreen.Hook[L], Hex(LowScreen.HookNew[L]));
        }
        HdPayload.Use(english, false);                      // (the addresses that do not depend on the display)
        SpeedWideReset();
        lowState = 1;
    }

    // The near ground's cells, in every display (320x400 without the HD: TryLow). own: 1280x720, where the walks come with the ground's own drawer (TryGroundFast)
    static void TryCells(int lang, bool own)
    {
        TryStrips(lang);
        walksState = 0;
        if (!own) TryWalks(lang);
    }

    // The two walks over those cells and the outline test (every display but 1280x720, tools/walks_fast.py): the same as in 1280x720,
    // without what changes a point there, in two routines of the game that nothing calls. The game's two walks begin with a jump to them.
    // What they rely on is checked as for 1280x720 (WalkAddresses), and must be where the code was made for; else the game's own go on.
    internal static int walksState = 0;                      // 0 not looked at, 1 on, -1 unavailable
    static void TryWalks(int lang)
    {
        walksState = -1;
        uint[] at = new uint[GroundFast.Names.Length];
        bool ok = WalkAddresses(WalksFast.Near[lang], at);
        for (int i = 0; ok && i < GroundFast.WalkNames.Length; i++)
            ok = at[Array.IndexOf(GroundFast.Names, GroundFast.WalkNames[i])] == WalksFast.Made[lang][i];
        for (int i = 0; ok && i < WalksFast.SeenSize.Length; i++)
        {
            byte[] cur = Read(WalksFast.SeenAt[lang][i], WalksFast.SeenSize[i]);
            ok = cur != null && Sha256(cur) == WalksFast.SeenSum[lang][i];
        }
        if (!ok) { Say("Ground walks speed fix unavailable: unexpected game code", 0); return; }
        for (int i = 0; i < WalksFast.New[lang].Length; i++) Write(WalksFast.At[lang][i], Hex(WalksFast.New[lang][i]));      // the code first, then the jumps to it
        walksState = 1;
    }

    // The near ground's cells and corners, the same work in every view (every display, tools/strips_fast.py): written with the HD patches or TryLow,
    // before the first mission, over the game's own spans. The code there is known by its SHA-256 (as the prepared exe has it):
    // anything else and none of it is written, the game's own goes on.
    internal static int stripsState = 0;                     // 0 not looked at, 1 on, -1 unavailable
    static void TryStrips(int lang)
    {
        stripsState = -1;
        for (int i = 0; i < StripsFast.SeenSize.Length; i++)
        {
            byte[] cur = Read(StripsFast.SeenAt[lang][i], StripsFast.SeenSize[i]);
            if (cur == null || Sha256(cur) != StripsFast.SeenSum[lang][i]) { Say("Ground cells speed fix unavailable: unexpected game code", 0); return; }
        }
        for (int i = 0; i < StripsFast.New[lang].Length; i++) Write(StripsFast.At[lang][i], Hex(StripsFast.New[lang][i]));      // the code first, then the jumps to it
        stripsState = 1;
    }

    // ------------------------------------------------------------------ true 16:9: menus at their proportions
    // The game draws its menus, briefings and 640x480 videos in VESA 0x101, which the true 16:9 set-up of DOSBox
    // (aspect = stretch, needed by the missions) shows a third too wide. A routine put in a free slot of the game's
    // video driver table, called after every mode change, turns that mode into DOSBox's 848x480 with the game's
    // screen centred in it, and gives the video player's own mode table the same (tools/menu_wide.py). Only the
    // game's data is changed, none of its code; the routine sits in the unused end of its last code page.
    // It has to be there before the game's first 640x480 screen, about 2 seconds after it starts, sooner than
    // TryAttach's signature scan can find the game. So in the DOSBox started from here the guest RAM is found by
    // its BIOS (date at F000:FFF5, interrupt table) and the routine is written as soon as the game's code and its
    // driver table are loaded. Written later (attached to a running game), it takes effect at the game's next mode
    // change: the next briefing or mission.
    static int menuState = 0;                       // 0 to do, 1 in place, -1 unavailable (said)
    static int menuTries = 0, menuLang = 0;
    static IntPtr earlyProc = IntPtr.Zero;          // the DOSBox started from here, before the game is found in it
    static int earlyPid = 0;
    static long earlyBase = 0;
    static bool earlyOff = false;
    static double earlySince = 0;
    static readonly byte[] BIOS_DATE = Encoding.ASCII.GetBytes("01/01/92");

    static bool MenusFor(int pid)
    {
        return !OptWideMenus && OptWide && OptWideTrue && OptHD && ((launchedTrue && launched != null && pid == launched.Id) || OptWideAttach);
    }

    // 1 = in place, 0 = not there yet (the game still loading), -1 = unavailable: memory that is not what we know,
    // or the routine took itself out (DOSBox refused the 848x480 mode)
    static int PlaceMenuWide()
    {
        byte[] sig = Hex(MenuWide.SiteSig);
        for (int l = 0; l < MenuWide.Site.Length; l++)
        {
            byte[] site = RawRead(guestBase + MenuWide.Site[l], sig.Length);
            if (site == null) return 0;
            if (!Same(site, sig)) continue;
            byte[] tab = RawRead(guestBase + MenuWide.Slot[l], 12);
            if (tab == null || BitConverter.ToUInt32(tab, 8) != MenuWide.SetMode[l]) return 0;   // driver table not loaded or not relocated yet
            menuLang = l;
            uint slot = BitConverter.ToUInt32(tab, 0);
            byte[] code = Hex(MenuWide.CodeHex[l]), there = Read(MenuWide.Code, code.Length);
            bool empty = true;
            foreach (byte b in there) if (b != 0) empty = false;
            if (slot == MenuWide.Code && Same(there, code)) return 1;
            if (!empty || (slot != 0 && slot != MenuWide.Code)) return -1;
            Write(MenuWide.Code, code);
            if (!Same(Read(MenuWide.Code, code.Length), code)) return 0;
            Write(MenuWide.Slot[l], BitConverter.GetBytes(MenuWide.Code));
            return 1;
        }
        return 0;
    }

    // the game is found (TryAttach): the routine is already there (EarlyMenus), or goes in now
    static void TryMenuWide()
    {
        int r = PlaceMenuWide();
        if (r == 0 && ++menuTries < 40) return;        // just loaded: DOS/4GW may still be relocating it, look again
        menuState = r == 1 ? 1 : -1;
        if (r == 1)
        {
            // the game is already on a 640x480 screen in its own mode: nothing changes before its next mode change
            bool late = BitConverter.ToUInt16(Read(MenuWide.Vbe[menuLang], 2), 0) != MenuWide.VbeWide && ReadInt(MenuWide.Mode[menuLang]) == MenuWide.Menus;
            Say("16:9 menus ON: menus and briefings keep their proportions" + (late ? " (from the next briefing or mission on)" : ""), 0);
        }
        else if (r == 0) Say("16:9 menus unavailable: unsupported game version", 300, 300);
        else if (ReadUInt(MenuWide.Slot[menuLang]) == 0 && Same(Read(MenuWide.Code, 4), Hex(MenuWide.CodeHex[menuLang].Substring(0, 8))))
            Say("16:9 menus unavailable: DOSBox refused its 848x480 mode (vesa_modes = all)", 300, 300);
        else Say("16:9 menus unavailable: unexpected game memory", 300, 300);
    }

    // now and then afterwards: the routine takes itself out of its slot when DOSBox refuses the 848x480 mode (a
    // DOSBox without "vesa_modes = all"); the menus are then stretched as before
    static void MenuWideCheck()
    {
        if (ReadUInt(MenuWide.Slot[menuLang]) != 0) return;
        menuState = -1;
        Say("16:9 menus OFF: DOSBox refused its 848x480 mode (vesa_modes = all)", 300, 300);
    }

    // Before the game is found: true while the routine still waits for the game's code in the DOSBox started from
    // here (the caller then holds TryAttach back: its scan of the whole process would come in the way).
    static bool EarlyMenus(double now)
    {
        int pid = launched != null ? launched.Id : OnlyPid;
        if (pid == 0 || !MenusFor(pid)) return false;
        if (pid != earlyPid)
        {
            EarlyClose();
            earlyPid = pid; earlySince = now;
            earlyProc = OpenProcess(0x0010 | 0x0020 | 0x0008 | 0x0400, false, pid);
        }
        if (earlyProc == IntPtr.Zero) { earlyPid = 0; return false; }
        if (earlyOff) return false;
        int r = 0;
        IntPtr h0 = hProc; long b0 = guestBase;
        hProc = earlyProc;
        try
        {
            if (earlyBase == 0) earlyBase = FindGuestRam();
            if (earlyBase != 0) { guestBase = earlyBase; r = PlaceMenuWide(); }
        }
        catch { }
        finally { hProc = h0; guestBase = b0; }
        if (r < 0) earlyOff = true;
        return r == 0 && now - earlySince < 20;        // (a DOSBox that never loads the game: TryAttach gets its turn)
    }

    static void EarlyClose()
    {
        if (earlyProc != IntPtr.Zero) CloseHandle(earlyProc);
        earlyProc = IntPtr.Zero; earlyPid = 0; earlyBase = 0; earlyOff = false;
    }

    // ------------------------------------------------------------------ skip the intro videos (ini skip_intro = 1)
    // The game's start sequence plays the Looking Glass logo (video 0x59 of its table), then the opening film (0x57),
    // then goes on to the main menu. When the logo cannot be played it goes straight on by itself (the jne after the
    // first call). With skip_intro the sequence always takes that way: a short jump over both videos, in place of
    // the first "mov eax, 59h". It has to be written before the game runs that code (DOSBox keeps what it has
    // translated): the code is in memory more than a second before the logo (measured 03/12/2026: 1.4 to 1.8 s at
    // 300000 cycles), and the DOSBox started from here is looked at every 10 ms from its start. French and English:
    // found by its bytes. A game that was already running, or another exe: nothing is written, the videos play.
    //   mov eax,59h / mov edx,1 / call play / test eax,eax / jne +19h / mov eax,7Dh / mov edx,1 / call /
    //   mov eax,57h / call play / cmp byte [..],0  (the jump's target, 2Ch bytes after the first mov)
    const string INTRO_SIG = "B859000000BA01000000E8????????85C07519B87D000000BA01000000E8????????B857000000E8????????803D";
    static readonly byte[] INTRO_SKIP = { 0xEB, 0x2A };
    const uint INTRO_FROM = 0x2C0000;
    const int INTRO_SPAN = 0x40000;
    static IntPtr introProc = IntPtr.Zero;
    static int introPid = 0, introState = 0;        // 0 looking, 1 written, -1 given up
    static long introBase = 0;
    static double introSince = 0;

    // where the start sequence's two videos begin in this piece of the game's code (-1: not there, or there twice)
    static int IntroSite(byte[] mem)
    {
        int n = INTRO_SIG.Length / 2, found = -1;
        for (int i = 0; i + n <= mem.Length; i++)
        {
            if (mem[i] != 0xB8 || mem[i + 1] != 0x59) continue;
            int j = 0;
            for (; j < n; j++)
            {
                string h = INTRO_SIG.Substring(2 * j, 2);
                if (h != "??" && mem[i + j] != Convert.ToByte(h, 16)) break;
            }
            if (j < n) continue;
            if (found >= 0) return -1;
            found = i;
        }
        return found;
    }

    // true while it still looks for the game's code (the caller then keeps its 10 ms pace)
    static bool EarlyIntro(double now)
    {
        if (!OptSkipIntro || launched == null || launchedDemo) return false;
        int pid;
        try { pid = launched.Id; } catch { return false; }
        if (pid != introPid)
        {
            IntroClose();
            introPid = pid; introSince = now;
            introProc = OpenProcess(0x0010 | 0x0020 | 0x0008 | 0x0400, false, pid);
        }
        if (introState != 0 || introProc == IntPtr.Zero) return false;
        // (through the edition's menu the game starts when the player says so)
        if (now - introSince > (OptEditionMenu ? 600 : 20)) { introState = -1; return false; }
        IntPtr h0 = hProc; long b0 = guestBase;
        hProc = introProc;
        try
        {
            if (introBase == 0) introBase = FindGuestRam();
            if (introBase != 0)
            {
                guestBase = introBase;
                byte[] mem = RawRead(guestBase + INTRO_FROM, INTRO_SPAN);
                int at = mem == null ? -1 : IntroSite(mem);
                if (at >= 0)
                {
                    Write(INTRO_FROM + (uint)at, INTRO_SKIP);
                    introState = 1;
                    Say("Intro videos skipped (skip_intro = 1)", 0);
                }
            }
        }
        catch { }
        finally { hProc = h0; guestBase = b0; }
        return introState == 0;
    }

    static void IntroClose()
    {
        if (introProc != IntPtr.Zero) CloseHandle(introProc);
        introProc = IntPtr.Zero; introPid = 0; introState = 0; introBase = 0;
    }

    // DOSBox's guest RAM in the process hProc: its BIOS date at F000:FFF5 and a real-mode interrupt table at 0
    static long FindGuestRam()
    {
        long addr = 0;
        MBI mbi;
        while (VirtualQueryEx(hProc, new IntPtr(addr), out mbi, new IntPtr(Marshal.SizeOf(typeof(MBI)))) != IntPtr.Zero)
        {
            long size = (long)mbi.RegionSize.ToUInt64();
            long start = mbi.BaseAddress.ToInt64();
            bool rw = (mbi.Protect & 0x04) != 0 || (mbi.Protect & 0x40) != 0;
            if (mbi.State == 0x1000 && rw && size >= 4L << 20 && size <= 1L << 30)
            {
                byte[] b = RawRead(start + 0xFFFF5, 0x10000);
                for (int i = b == null ? -1 : IndexOf(b, BIOS_DATE, 0); i >= 0; i = IndexOf(b, BIOS_DATE, i + 1))
                    if (PlausibleIvt(start + i)) return start + i;
            }
            addr = start + size;
            if (addr <= start) break;
        }
        return 0;
    }

    static bool Same(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    static byte[] FogTable(double r)
    {
        byte[] t = new byte[1024];
        for (int i = 0; i < 1024; i++)
        {
            double v = 1 - Math.Exp(-(i - 20) / r);
            t[i] = v < 0 ? (byte)0 : (byte)Math.Min(15, (int)(v * 16));
        }
        return t;
    }

    // The game puts the fog on the far ground (its columns) and none on the smooth ground, which ended at 12 cells, well
    // before the fog. With SHARP / SHARPER it ends at 32 or 48: there the hills went from no fog to the 1st or 2nd
    // level of it along one line, and a slope changed colour when that line moved. FAR's fog (TN+'s own) now starts
    // 4 cells past the smooth ground's longest reach, a level every 5 cells until it is the usual one again.
    static void FogPastSmooth(byte[] t, int reach)
    {
        if (reach <= 0) return;
        for (int i = 0; i < t.Length; i++) t[i] = (byte)Math.Min(t[i], Math.Max(0, (i - reach + 1) / 5));
    }

    // the most cells the smooth ground can have with these settings, 0 = the game's own ring
    static int SmoothReach()
    {
        if (OptDetail <= 0 || smoothState != 1) return 0;
        return OptSmoothCells > 0 ? SmoothCells() : FarSmooth ? SMOOTH_FAR[OptDetail] : SMOOTH_TO[OptDetail];
    }

    // ------------------------------------------------------------------ game helpers
    static uint PlayerEntry()
    {
        ushort id = BitConverter.ToUInt16(Read(aPlayerId + 2, 2), 0);
        return aMaster + (uint)id * 0x25;
    }

    static bool InMission(uint entry)
    {
        double x = ReadInt(entry + 0x0f) / 65536.0, y = ReadInt(entry + 0x13) / 65536.0;
        return x >= 2 && x <= 510 && y >= 2 && y <= 510;      // 0 outside a mission
    }

    static void AddHeading(uint entry, int delta)
    {
        ushort cap = BitConverter.ToUInt16(Read(entry + 0x1b, 2), 0);
        Write(entry + 0x1b, BitConverter.GetBytes((ushort)((cap + delta) & 0xFFFF)));
    }

    static bool CameraAlive(uint entry)
    {   // one-time check that the 3D view is live: the camera must follow a tiny heading nudge
        byte[] cam0 = Read(aCamHeading, 2);
        AddHeading(entry, NUDGE);
        bool ok = false;
        Stopwatch t = Stopwatch.StartNew();
        while (t.Elapsed.TotalSeconds < 1.0)
        {
            Thread.Sleep(10);
            byte[] cam = Read(aCamHeading, 2);
            if (cam[0] != cam0[0] || cam[1] != cam0[1]) { ok = true; break; }
        }
        AddHeading(entry, -NUDGE);
        return ok;
    }

    // the player's physics state (the real position: the object table is a copy of it), found
    // WITHOUT writing: x, y AND altitude must match the object table, speeds must be small
    static List<uint> PhysicsBlocks(uint entry)
    {
        List<uint> res = new List<uint>();
        byte[] ram = RawRead(regStart, (int)regSize);
        if (ram == null) return res;
        long e = guestBase + entry - regStart;
        int mx = BitConverter.ToInt32(ram, (int)e + 0x0f), my = BitConverter.ToInt32(ram, (int)e + 0x13), mz = BitConverter.ToInt32(ram, (int)e + 0x17);
        long tx = 6L * mx, ty = 6L * my;
        for (int i = 0; i + 48 <= ram.Length; i++)
        {
            int vx = BitConverter.ToInt32(ram, i);
            if (Math.Abs(vx - tx) >= PHYS_SCALE / 2) continue;
            int vy = BitConverter.ToInt32(ram, i + 16);
            if (Math.Abs(vy - ty) >= PHYS_SCALE) continue;
            int vz = BitConverter.ToInt32(ram, i + 32);
            if (Math.Abs(vx / (double)PHYS_SCALE - mx / 65536.0) >= 0.15) continue;
            if (Math.Abs(vy / (double)PHYS_SCALE - my / 65536.0) >= 0.15) continue;
            if (Math.Abs(vz / (double)PHYS_SCALE - mz / 65536.0) >= 12) continue;
            bool slow = true;
            foreach (int o in new[] { 4, 8, 20, 24, 36, 40 })
                if (Math.Abs(BitConverter.ToInt32(ram, i + o) / 65536.0) >= 100) { slow = false; break; }
            if (slow) res.Add((uint)(regStart + i - guestBase));
        }
        return res;
    }

    static bool GameStillLoaded()
    {
        try
        {
            // (asked at every turn: the memory of a closed DOSBox cannot be read any more, no need for Windows' list of programs)
            byte[] b = Read(aHazeText, HAZE_TEXT.Length);
            for (int i = 0; i < b.Length; i++) if (b[i] != HAZE_TEXT[i]) { Detach(); return false; }
            return true;
        }
        catch { Detach(); return false; }
    }

    static bool ForegroundIsGame()
    {
        int pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        return pid == gamePid;
    }

    // ------------------------------------------------------------------ cursor helpers
    static void Clip()
    {
        IntPtr hwnd = GetForegroundWindow();        // the game window (checked by the caller)
        RECT r; POINT p = new POINT();
        if (!GetClientRect(hwnd, out r) || !ClientToScreen(hwnd, ref p)) return;
        RECT zone = new RECT { Left = p.X, Top = p.Y, Right = p.X + r.Right, Bottom = p.Y + r.Bottom };
        ClipCursor(ref zone); clipped = true;       // re-applied every loop (Windows may drop it)
    }

    static void Unclip()
    {
        if (clipped) { ClipCursorOff(IntPtr.Zero); clipped = false; }
    }

    static void Release()
    {
        try { if (frozen && hProc != IntPtr.Zero) Write(aFreeze, new byte[] { 0 }); } catch { }
        try { if (keysState == 1 && hProc != IntPtr.Zero) { WriteInt(KB_ACTIVE, 0); keysActive = false; } } catch { }   // the game's keys back as they are
        try { if (hProc != IntPtr.Zero && fpsT >= 0) { if (hdState == 1) WriteInt(HdPayload.FpsValue, 0); else if (counterState == 1) WriteInt(CounterLow.At[counterLang][0], 0); fpsT = -1; } } catch { }   // no number that stands still
        try { RunEnd(); } catch { }                                                                                     // its own pace and its Bound
        frozen = false; ClipCursorOff(IntPtr.Zero); clipped = false;
    }

    // ------------------------------------------------------------------ attach / signature scan
    static bool attached;                          // a game was found (attach mode messages)

    static bool OptKeepDos = false;                // ini keep_dos (tests): no EXIT after the game
    static int OnlyPid = 0;                         // --pid N: attach to that DOSBox only (tests next to a game)
    static bool FromLauncher = false;               // --launch: the game behind Uplink's window, its keys sent by Uplink
    static bool KeysOnly = false;                   // --keys: the window shows its KEYBOARD page only (DONE saves)
    static string ExtraConf = null;                 // --conf FILE: one more DOSBox config, last (the launchers: the game windowed)

    static void TryAttach()
    {
        foreach (Process p in Process.GetProcesses())
        {
            if (!p.ProcessName.ToLowerInvariant().Contains("dosbox")) continue;
            if (launched != null && p.Id != launched.Id) continue;   // started from here: that DOSBox only
            if (OnlyPid != 0 && p.Id != OnlyPid) continue;
            IntPtr h = OpenProcess(0x0010 | 0x0020 | 0x0008 | 0x0400, false, p.Id);
            if (h == IntPtr.Zero) continue;
            hProc = h; gamePid = p.Id;
            if (Scan())
            {
                string lang = ExeLanguage(GameDir);
                aClock = lang == "French" ? 0x446B98u : lang == "English" ? 0x446AE8u : 0;
                lastClock = int.MinValue;
                Say("Game found in " + p.ProcessName + " (pid " + p.Id + ")" +
                    (haveFog ? "" : " - view distance unavailable") +
                    (have400 ? "" : " - 320x400 unavailable") +
                    (OptWide && !haveWide ? " - widescreen unavailable" : "") +
                    (OptWide && haveWide && (launched == null || p.Id != launched.Id) ? " - widescreen off (game not started from this tool)" : ""), 0);
                attached = true;
                if (launched == null || p.Id != launched.Id) WarnAttachedMapper(h);   // started elsewhere: its key map
                ShowWindow(GetConsoleWindow(), 6);  // minimize: never steal the game's focus
                return;
            }
            CloseHandle(h); hProc = IntPtr.Zero; gamePid = 0;
        }
    }

    static void Detach()
    {
        if (hProc != IntPtr.Zero) CloseHandle(hProc);
        hProc = IntPtr.Zero; gamePid = 0;
    }

    static Regex Sig(string s)
    {
        StringBuilder sb = new StringBuilder();
        foreach (string tok in s.Split(' '))
        {
            if (tok == "(....)") sb.Append("(....)");
            else if (tok == "....") sb.Append("....");
            else for (int i = 0; i < tok.Length; i += 2)
                    sb.Append(Regex.Escape(((char)Convert.ToByte(tok.Substring(i, 2), 16)).ToString()));
        }
        return new Regex(sb.ToString(), RegexOptions.Singleline | RegexOptions.CultureInvariant);
    }

    static string Latin1(byte[] b) { return Encoding.GetEncoding(28591).GetString(b); }

    static uint Cap(Match m, int i)
    {
        string g = m.Groups[i].Value;
        return (uint)(g[0] | (g[1] << 8) | (g[2] << 16) | (g[3] << 24));
    }

    // best = highest captured addresses (relocated code, not a raw copy of the exe left in memory)
    static Match Best(string name, string mem) { return BestSig(SIGS[name], mem); }

    static Match BestSig(string sig, string mem)
    {
        Regex r = Sig(sig);
        Match best = null; uint bestMin = 0;
        for (Match m = r.Match(mem); m.Success; m = m.NextMatch())
        {
            uint mn = uint.MaxValue;
            for (int i = 1; i < m.Groups.Count; i++) mn = Math.Min(mn, Cap(m, i));
            if (best == null || mn > bestMin) { best = m; bestMin = mn; }
        }
        return best;
    }

    static bool Scan()
    {
        long addr = 0;
        MBI mbi;
        while (VirtualQueryEx(hProc, new IntPtr(addr), out mbi, new IntPtr(Marshal.SizeOf(typeof(MBI)))) != IntPtr.Zero)
        {
            long size = (long)mbi.RegionSize.ToUInt64();
            long start = mbi.BaseAddress.ToInt64();
            bool rw = (mbi.Protect & 0x04) != 0 || (mbi.Protect & 0x40) != 0;
            if (mbi.State == 0x1000 && rw && size >= 4L << 20 && size <= 1L << 30 && ScanRegion(start, size)) return true;
            addr = start + size;
            if (addr <= start) break;
        }
        return false;
    }

    static bool ScanRegion(long start, long size)
    {
        byte[] buf = RawRead(start, (int)size);
        if (buf == null) return false;
        string mem = Latin1(buf);
        Regex haze = Sig(SIGS["haze"]);
        for (Match m = haze.Match(mem); m.Success; m = m.NextMatch())
        {
            uint strGuest = Cap(m, 3);
            if (strGuest < 0x100000) continue;                  // raw exe copy: not relocated
            int idx = IndexOf(buf, HAZE_TEXT, 0);
            while (idx >= 0)
            {
                long baseCand = start + idx - strGuest;
                if (baseCand >= start - 0x100000 && PlausibleIvt(baseCand))
                {
                    guestBase = baseCand; regStart = start; regSize = size;
                    if (ResolveAll(buf, mem, m)) return true;
                }
                idx = IndexOf(buf, HAZE_TEXT, idx + 1);
            }
        }
        return false;
    }

    // DOSBox fills the real-mode interrupt table with F000:xxxx (BIOS) vectors
    static bool PlausibleIvt(long baseHost)
    {
        byte[] ivt = RawRead(baseHost, 1024);
        if (ivt == null) return false;
        int bios = 0;
        for (int i = 0; i < 256; i++) if (BitConverter.ToUInt16(ivt, i * 4 + 2) == 0xF000) bios++;
        return bios >= 32;
    }

    static bool Inside(uint a, int n) { long host = guestBase + a; return host >= regStart && host + n <= regStart + regSize; }

    static bool ResolveAll(byte[] buf, string mem, Match hazeM)
    {
        Match cam = Best("camera", mem), mou = Best("mouse", mem), drw = Best("draw", mem);
        Match frm = Best("frame", mem), frz = Best("freeze", mem);
        if (cam == null || mou == null || drw == null || frm == null || frz == null) return false;
        aHazeText = Cap(hazeM, 3);
        aPlayerId = Cap(cam, 1); aMaster = Cap(cam, 2); aCamHeading = Cap(cam, 4); aPitch = Cap(cam, 5);
        aWarp = Cap(mou, 1); aCursor = Cap(mou, 2);
        aDraw = Cap(drw, 1);
        aFrame = Cap(frm, 2);
        aFreeze = Cap(frz, 1);
        if (aFreeze != aWarp - 1) return false;         // same layout in every known version
        foreach (uint a in new[] { aPlayerId, aMaster, aCamHeading, aPitch, aWarp, aCursor, aDraw, aFrame, aFreeze })
            if (!Inside(a, 64)) return false;

        // view distance: fog table + its check copy right after it, weather radius
        uint copy = Cap(hazeM, 1), table = Cap(hazeM, 2);
        Match wea = Best("weather", mem);
        haveFog = copy == table + 1024 && wea != null && Inside(table, 2048) && Inside(Cap(wea, 1), 4);
        if (haveFog) { aFogTable = table; aWeather = Cap(wea, 1); }

        // 320x400: radio button callback, its state byte and mode; the button data points to the callback
        Match res = Best("res", mem);
        have400 = res != null && Inside(Cap(res, 1), 1) && Inside(Cap(res, 2), 4);
        if (have400)
        {
            aResFlags = Cap(res, 1); aResMode = Cap(res, 2);
            aResCallback = (uint)(regStart + res.Index - guestBase);
            byte[] ptr = BitConverter.GetBytes(aResCallback);
            List<uint> found = new List<uint>();
            for (int i = IndexOf(buf, ptr, 0); i >= 0 && i + 9 < buf.Length; i = IndexOf(buf, ptr, i + 1))
            {
                uint g = (uint)(regStart + i - guestBase);
                if (g > aResCallback && (buf[i + 8] == 1 || buf[i + 8] == 2)) found.Add(g);
            }
            aResButton = found.Count == 1 ? found[0] : 0;
        }

        // widescreen: pixel ratio (+ its reference), horizontal view scale, terrain camera
        Match asp = Best("aspect", mem), sca = Best("scale", mem), rrf = Best("ratioref", mem), ter = Best("terrain", mem);
        haveWide = asp != null && sca != null && rrf != null && ter != null
            && Cap(rrf, 2) == Cap(asp, 2)                                   // same pixel ratio variable
            && Cap(sca, 2) == Cap(sca, 1) + 4 && Cap(sca, 3) == Cap(sca, 1) + 8
            && Cap(ter, 2) == Cap(ter, 1) + 0x1c;                            // terrain camera layout
        Match ste = Best("stereo", mem);
        haveStereo = ste != null && Inside(Cap(ste, 1), 1);
        if (haveStereo) aStereo = Cap(ste, 1);
        haveDetail = ter != null && Cap(ter, 2) == Cap(ter, 1) + 0x1c && Inside(Cap(ter, 1), 0xA8);
        if (haveDetail) aTerrain = Cap(ter, 1);
        Match rng = BestSig(RING_SIG, mem);
        haveRingDraw = rng != null && Inside(Cap(rng, 2), 12);
        if (haveRingDraw) aRingDraw = Cap(rng, 2);
        if (haveWide)
        {
            aRatio = Cap(asp, 2); aRatioRef = Cap(rrf, 1); aScaleX = Cap(sca, 1); aTerrain = Cap(ter, 1);
            aG3Width = Cap(asp, 3);                                         // canvas width of the current 3D frame
            haveWide = Inside(aRatio, 4) && Inside(aRatioRef, 4) && Inside(aScaleX, 4) && Inside(aTerrain, 0x20)
                && Inside(aG3Width, 4);
        }
        return true;
    }

    static int IndexOf(byte[] hay, byte[] needle, int from)
    {
        for (int i = from; i <= hay.Length - needle.Length; i++)
        {
            if (hay[i] != needle[0]) continue;
            int j = 1;
            while (j < needle.Length && hay[i + j] == needle[j]) j++;
            if (j == needle.Length) return i;
        }
        return -1;
    }

    // ------------------------------------------------------------------ memory
    static byte[] RawRead(long host, int n)
    {
        byte[] b = new byte[n];
        IntPtr got;
        if (!ReadProcessMemory(hProc, new IntPtr(host), b, new IntPtr(n), out got) || got.ToInt64() != n) return null;
        return b;
    }

    static byte[] Read(uint guest, int n)
    {
        byte[] b = RawRead(guestBase + guest, n);
        if (b == null) throw new Exception("read failed");
        return b;
    }

    static int ReadInt(uint guest) { return BitConverter.ToInt32(Read(guest, 4), 0); }
    static uint ReadUInt(uint guest) { return BitConverter.ToUInt32(Read(guest, 4), 0); }
    static void WriteInt(uint guest, int v) { Write(guest, BitConverter.GetBytes(v)); }

    static void Write(uint guest, byte[] data)
    {
        IntPtr w;
        if (!WriteProcessMemory(hProc, new IntPtr(guestBase + guest), data, new IntPtr(data.Length), out w))
            throw new Exception("write failed");
    }

    // ------------------------------------------------------------------ raw mouse
    class RawMouse
    {
        IntPtr hwnd;
        int dx, dy;
        byte[] buf = new byte[64];
        public int WheelUp, WheelDown;              // wheel notches not handled yet
        public readonly bool[] Held = new bool[6];  // by MOUSE_NAMES index: 1 middle, 2 side 4, 3 side 5

        public RawMouse()
        {
            hwnd = CreateWindowEx(0, "STATIC", "TNPlusRaw", 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            RAWINPUTDEVICE[] d = { new RAWINPUTDEVICE { UsagePage = 1, Usage = 2, Flags = 0x100, Target = hwnd } };  // RIDEV_INPUTSINK
            if (!RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE))))
                throw new Exception("RegisterRawInputDevices failed");
        }

        public void Pump()
        {
            MSG m;
            int header = IntPtr.Size == 8 ? 24 : 16;
            while (PeekMessage(out m, hwnd, 0, 0, 1))
            {
                if (m.message == 0x00FF)          // WM_INPUT
                {
                    uint size = (uint)buf.Length;
                    if (GetRawInputData(m.lParam, 0x10000003, buf, ref size, (uint)header) != 0xFFFFFFFF
                        && BitConverter.ToUInt32(buf, 0) == 0)                  // RIM_TYPEMOUSE
                    {
                        ushort flags = BitConverter.ToUInt16(buf, header);
                        ushort bf = BitConverter.ToUInt16(buf, header + 4);     // button flags
                        if ((bf & 0x0400) != 0)                                 // wheel
                        {
                            short wd = BitConverter.ToInt16(buf, header + 6);
                            if (wd > 0) WheelUp += Math.Max(1, wd / 120); else if (wd < 0) WheelDown += Math.Max(1, -wd / 120);
                        }
                        if ((bf & 0x0010) != 0) Held[1] = true; if ((bf & 0x0020) != 0) Held[1] = false;
                        if ((bf & 0x0040) != 0) Held[2] = true; if ((bf & 0x0080) != 0) Held[2] = false;
                        if ((bf & 0x0100) != 0) Held[3] = true; if ((bf & 0x0200) != 0) Held[3] = false;
                        if ((flags & 1) == 0)                                   // relative movement
                        {
                            dx += BitConverter.ToInt32(buf, header + 12);
                            dy += BitConverter.ToInt32(buf, header + 16);
                        }
                    }
                }
                TranslateMessage(ref m);
                DispatchMessage(ref m);
            }
        }

        public void Take() { dx = dy = 0; }
        public void Take(out int x, out int y) { x = dx; y = dy; dx = dy = 0; }
    }

    // ------------------------------------------------------------------ misc
    static void Say(string msg, int freq, int dur = 100)
    {
        Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + msg);
        if (Sound && freq > 0) { try { Console.Beep(freq, dur); } catch { } }
    }

    static string KeyName(int scan)
    {
        int dl = DisplayLayout();
        if (dl > 0) { string n = LayoutKeyName(dl, scan); if (n != null) return n; }
        uint vk = MapVirtualKey((uint)scan, 1);
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
        if (vk >= 0x30 && vk <= 0x5A) return ((char)vk).ToString();
        StringBuilder sb = new StringBuilder(32);
        if (GetKeyNameText(scan << 16, sb, 32) > 0 && sb.Length <= 8) return sb.ToString().ToUpperInvariant();
        return "scancode 0x" + scan.ToString("X2");
    }

    // the ini's lines that this version does not know (written by a newer one, or by hand): kept, at the end of the file
    static readonly List<string> UnknownIni = new List<string>();
    static bool IniSaveFailed = false;              // the last SaveSettings could not write the file (the window says so)

    // TNPlus.ini is there and could not be read (another program holds it, Windows refuses): the settings are not the player's,
    // so nothing is written over his (SaveSettings) until it could be read
    static bool IniUnread = false;
    static int IniTries = 10;                       // (a program that saves it holds it for a moment only)
    static string[] ReadIni()
    {
        for (int i = 1; ; i++)
            try
            {
                List<string> l = new List<string>();
                using (StreamReader r = new StreamReader(new FileStream(IniPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                    for (string s; (s = r.ReadLine()) != null; ) l.Add(s);
                return l.ToArray();
            }
            catch (Exception e)
            {
                if (i < IniTries && e is IOException) { Thread.Sleep(100); continue; }
                Console.WriteLine("TNPlus.ini could not be read, the default settings are used: " + e.Message);
                return null;
            }
    }

    static void LoadSettings()
    {
        IniUnread = false;
        if (!File.Exists(IniPath)) { UnknownIni.Clear(); ResolveToolClashes(); SaveSettings(); return; }
        string[] ini = ReadIni();
        if (ini == null) { IniUnread = true; ResolveToolClashes(); ApplyDisplay(); return; }
        UnknownIni.Clear();
        bool haveDisplay = false, oldForce = false, oldHd = false, oldDisplay = false;
        int speedVer = 0, keysVer = 0;
        bool sawKeys = false, sawFreelook = false, sawCentre = false;      // (see the keys' version 4, below)
        foreach (string line in ini)
        {
            string l = line.Trim();
            if (l.StartsWith(";") || !l.Contains("=")) continue;
            string k = l.Substring(0, l.IndexOf('=')).Trim().ToLowerInvariant();
            string v = l.Substring(l.IndexOf('=') + 1).Trim();
            try
            {
                if (k.StartsWith("key_") || k.StartsWith("keys_")) sawKeys = true;
                if (k == "key_freelook") sawFreelook = true;
                if (k == "key_game_centre") sawCentre = true;
                if (k.StartsWith("key_game_")) { if (FindGameKey(k.Substring(9)) == null) UnknownIni.Add(l); ParseGameKey(k.Substring(9), v); continue; }
                if (k.StartsWith("mouse_")) { if (FindGameKey(k.Substring(6)) == null && Array.IndexOf(TOOL_IDS, k.Substring(6)) < 0) UnknownIni.Add(l); ParseMouse(k.Substring(6), v); continue; }
                switch (k)
                {
                    case "freelook": OptFreelook = v != "0"; break;
                    case "noclip": OptNoclip = v != "0"; break;
                    case "start_at": OptStartAt = v != "0"; break;
                    case "view_distance": OptDistance = v.ToUpperInvariant() == "MAX" ? 1 : Math.Max(0, Array.IndexOf(DIST_NAMES, v.ToUpperInvariant())); break;
                    case "terrain_detail": OptDetail = Math.Max(0, Array.IndexOf(DETAIL_NAMES, v.ToUpperInvariant())); break;
                    case "force_320x400": oldForce = v != "0"; oldDisplay = true; break;
                    case "display": Display = DisplayIni(v, l); haveDisplay = true; break;
                    case "launch": LaunchTarget = Math.Max(0, Array.IndexOf(TARGET_NAMES, v.ToUpperInvariant())); break;
                    case "edition_menu": OptEditionMenu = v != "0"; break;
                    case "skip_intro": OptSkipIntro = v != "0"; break;
                    case "widescreen": SetWideMode(v == "3" ? 3 : v == "2" || v.ToUpperInvariant() == "TRUE" ? 2 : v == "0" ? 0 : 1); break;
                    case "stereo_fix": OptStereoFix = v != "0"; break;
                    case "scaling": OptScaling = Math.Max(0, Array.IndexOf(SCALING_NAMES, v.ToUpperInvariant())); break;
                    case "music": OptMusic = Math.Max(0, Array.IndexOf(MUSIC_NAMES, v.ToUpperInvariant())); break;
                    case "awe32_exact": OptAweExact = v != "0"; break;
                    case "awe32_chorus": OptAweChorus = AweFxIni(v, true, l); break;
                    case "awe32_reverb": OptAweReverb = AweFxIni(v, false, l); break;
                    case "hd": oldHd = v != "0"; oldDisplay = true; break;
                    case "hit_fix": OptHitFix = v != "0"; break;
                    case "phys_fix": OptPhysFix = v != "0"; break;
                    case "jets": OptJets = JetsMs(v); break;
                    case "armour_back": OptArmourBack = v != "0"; break;
                    case "pause_fix": OptPauseFix = v != "0"; break;
                    case "thick_smoke": OptThickSmoke = v != "0"; break;
                    case "sky_pictures": OptSkyPictures = v != "0"; break;
                    case "smooth_cells": int.TryParse(v, out OptSmoothCells); break;
                    case "terrain_fps": OptTerrainFps = int.Parse(v); break;
                    case "hd_720": if (v == "1" && OptWideTrue) OptHd720 = true; break;   // first test builds
                    case "fps_counter": OptFpsCounter = v != "0"; break;
                    case "speed_fixes": OptSpeedFix = v != "0"; break;
                    case "unseen": OptUnseen = v == "1" ? 1 : v == "2" ? 2 : 0; break;
                    case "update_check": OptUpdateCheck = v != "0"; break;
                    case "small_views": OptSmallViews = v != "0"; break;
                    case "tear_free": OptTearFree = v != "0"; break;
                    case "steady_ground": OptSteadyGround = v != "0"; break;
                    case "wide_attach": OptWideAttach = v != "0"; break;
                    case "inplace_attach": OptInPlaceAttach = v != "0"; break;
                    case "wide_hud": OptWideHud = v != "0"; break;
                    case "wide_menus": OptWideMenus = v != "0"; break;
                    case "shift_run": OptRun = v != "0"; break;
                    case "keep_dos": OptKeepDos = v != "0"; break;
                    case "edge_objects": OptEdge = v != "0"; break;
                    case "field_of_view": OptFov = Math.Max(0, Array.IndexOf(FOV_NAMES, v.ToUpperInvariant())); break;
                    case "object_distance": OptObjDist = Math.Max(0, Array.IndexOf(OBJDIST_NAMES, v.ToUpperInvariant())); break;
                    case "key_stereo": ScanStereo = Convert.ToInt32(v, 16); break;
                    case "sensitivity_x": SensX = int.Parse(v); break;
                    case "sensitivity_y": SensY = int.Parse(v); break;
                    case "invert_y": InvertY = v == "1"; break;
                    case "noclip_speed": NoclipSpeed = double.Parse(v, System.Globalization.CultureInfo.InvariantCulture); break;
                    case "cpu_cycles": CpuCycles = int.Parse(v); break;
                    case "speed_version": int.TryParse(v, out speedVer); break;
                    case "keys_version": int.TryParse(v, out keysVer); break;
                    case "keys_layout": ChosenLayout = Array.IndexOf(LAYOUT_NAMES, v.ToUpperInvariant()); if (ChosenLayout >= LAYOUT_COUNT) ChosenLayout = -1; break;
                    case "key_freelook": ScanFreelook = Convert.ToInt32(v, 16); break;
                    case "key_noclip": ScanNoclip = Convert.ToInt32(v, 16); break;
                    case "key_distance": ScanDistance = Convert.ToInt32(v, 16); break;
                    case "sound": Sound = v != "0"; break;
                    case "game_dir": GameDir = v.Trim('"').Trim(); break;   // quotes (Explorer's "Copy as path"): a Windows path has none
                    default: if (k != "") UnknownIni.Add(l); break;
                }
            }
            catch { Console.WriteLine("Ignored bad setting: " + l); }
        }
        if (!haveDisplay && oldDisplay) Display = oldHd ? 2 : oldForce ? 1 : 0;   // ini of v1.0.x
        // old defaults (300000 before beta 3, 500000 before the 48-cell terrain): the game is limited by the
        // cycles, not by the PC (DOSBox used 0.6 core at 700000 in HD on the test PC)
        if (speedVer < 3 && (CpuCycles == 300000 || CpuCycles == 500000)) CpuCycles = 700000;
        if (speedVer < 4 && CpuCycles == 700000) CpuCycles = 1000000;   // the default before the true 16:9 measurements
        if (speedVer < 6 && (CpuCycles == 1000000 || CpuCycles == 1400000)) CpuCycles = 1800000;   // defaults before the speed fixes
        // freelook was on H in beta 5 (Y before): back on Y, the game's previous target moves to K.
        if (keysVer < 3 && ScanFreelook == 0x23) ScanFreelook = 0x15;
        if (keysVer < 3 && ScanDistance == 0x17) ScanDistance = 0x24;   // view distance was on I (the game's infrared) in v1.0
        // Version 4 of the keys: freelook comes on F, and the game's Centre view (its F) without a key. An ini with
        // keys from before keeps what it had: freelook on Y unless it says otherwise, Centre view on F (and the
        // game's previous target off Y, as ResolveToolClashes does). Nobody's keys change by themselves.
        if (sawKeys && keysVer < 4)
        {
            if (!sawFreelook) ScanFreelook = 0x15;
            GameKey centre = FindGameKey("centre");
            if (!sawCentre && centre != null) { centre.Sc = centre.OwnSc; centre.Mod = centre.OwnMod; }
        }
        ResolveToolClashes();
        ApplyDisplay();
    }

    // written beside the file, then put in its place in one move: a full disk or a power cut never leaves half of the player's
    // settings and keys (the window writes them at every change). A folder that takes no new file: written in place, as before
    static void WriteIni(string text)
    {
        if (File.Exists(IniPath) && (File.GetAttributes(IniPath) & FileAttributes.ReadOnly) != 0) throw new UnauthorizedAccessException();
        string part = IniPath + ".new";
        try { File.WriteAllText(part, text); }
        catch (UnauthorizedAccessException) { File.WriteAllText(IniPath, text); return; }
        catch { try { File.Delete(part); } catch { } throw; }
        try { L13.MoveOne(part, IniPath, true, false); }
        catch { try { File.Delete(part); } catch { } throw; }
    }

    static void SaveSettings()
    {
        if (IniUnread) { IniSaveFailed = true; return; }
        try
        {
            WriteIni(
                "; Terra Nova Plus settings (the menu at start-up edits the first part)\r\n" +
                "; ORIGINAL, 320X400 or HD (640x400, 848x480 with widescreen = 2, 1280x720 with widescreen = 3; falls back to 320x400 where it is not available)\r\ndisplay = " + DISPLAY_NAMES[Display] + "\r\n" +
                "; GAME, DEMO 1 or DEMO 2\r\nlaunch = " + TARGET_NAMES[LaunchTarget] + "\r\n" +
                "; full game: 0 = straight into the game (DOSBox closes when you leave it), 1 = through the edition's own DOS menu (press 1 to play)\r\nedition_menu = " + (OptEditionMenu ? 1 : 0) + "\r\n" +
                "; full game: 1 = no Looking Glass logo and no opening film at the start, straight to the main menu\r\nskip_intro = " + (OptSkipIntro ? 1 : 0) + "\r\n" +
                "freelook = " + (OptFreelook ? 1 : 0) + "\r\n" +
                "noclip = " + (OptNoclip ? 1 : 0) + "\r\n" +
                "; 1 = START AT on the launcher's first page: any mission of the campaign, and the 1996 demos (a cheat)\r\nstart_at = " + (OptStartAt ? 1 : 0) + "\r\n" +
                "; Shift + a move key: 0 = the game's Bound (a leap every four strides), 1 = a run at about the same pace, no leap\r\nshift_run = " + (OptRun ? 1 : 0) + "\r\n" +
                "; NORMAL or FAR (the fog pushed back)\r\nview_distance = " + DIST_NAMES[OptDistance] + "\r\n" +
                "; GAME, SHARP or SHARPER (more terrain detail in the distance)\r\nterrain_detail = " + DETAIL_NAMES[OptDetail] + "\r\n" +
                "; SHARPER with HD: frame rate kept by drawing the smooth terrain less far when needed (24 to 48 cells), 0 = always 48\r\nterrain_fps = " + OptTerrainFps + "\r\n" +
                "; 0 off, 1 stretched (DOSBox stretches the picture), 2 true 16:9 (HD only: the 3D drawn in 848 columns),\r\n" +
                "; 3 true 16:9 in 1280x720 (3D in 1280 columns and 1.5 x the lines, needs a fast PC)\r\nwidescreen = " + WideMode() + "\r\n" +
                "; true 16:9: 1 = cockpit and HUD stretched to the full width, 0 = centred at their proportions (black on the sides)\r\nwide_hud = " + (OptWideHud ? 1 : 0) + "\r\n" +
                "; true 16:9: 0 = menus, briefings and their videos at their own proportions (black on the sides), 1 = stretched to the full width\r\nwide_menus = " + (OptWideMenus ? 1 : 0) + "\r\n" +
                "; 1 = small frame counter top right, in every resolution (the full game, not the demos)\r\nfps_counter = " + (OptFpsCounter ? 1 : 0) + "\r\n" +
                "; 1 = speed fixes in the game's 3D code (same picture, fewer slow spots for DOSBox; the most in 1280x720)\r\nspeed_fixes = " + (OptSpeedFix ? 1 : 0) + "\r\n" +
                (OptUnseen == 0 ? "" : "; for Terra Nova Uplink, which hides the game's own window: 1 = the game may leave that window as it is while nobody looks at it, 2 = it may also leave its 3D view unpainted (only with jets below, hit_fix and phys_fix: it then makes more turns a second)\r\nunseen = " + OptUnseen + "\r\n") +
                "; HD 1280x720: 1 = the two cockpit cameras (MFD views) drawn in HD too\r\nsmall_views = " + (OptSmallViews ? 1 : 0) + "\r\n" +
                "; HD 1280x720: 1 = no tearing (each picture shown whole, the way the game flips its own pages)\r\ntear_free = " + (OptTearFree ? 1 : 0) + "\r\n" +
                "; HD 1280x720: 1 = ground textures in true perspective at every distance (they no longer jump close around you as you walk; in infrared only close by), 0 = the game's way\r\nsteady_ground = " + (OptSteadyGround ? 1 : 0) + "\r\n" +
                "; 1 = the launcher checks GitHub for a newer release at start-up (it only asks for the latest version number)\r\nupdate_check = " + (OptUpdateCheck ? 1 : 0) + "\r\n" +
                "; 1 = swap the Sound Blaster stereo in DOSBox (the game's SB16 driver reverses left and right)\r\nstereo_fix = " + (OptStereoFix ? 1 : 0) + "\r\n" +
                "; SHARP (DOSBox in OpenGL with its sharp shader: every pixel the same size, less shimmer) or GAME'S OWN\r\n" +
                "scaling = " + SCALING_NAMES[OptScaling] + "\r\n" +
                "; ROLAND, FM, GAME'S OWN or AWE32 (music of the game and demos; AWE32 needs awe32.raw, an AWE32 ROM dump,\r\n" +
                "; next to TNPlus.exe, otherwise ROLAND is used)\r\nmusic = " + MUSIC_NAMES[OptMusic] + "\r\n" +
                "; AWE32: 0 = the bank completed and tuned (missing instruments and drums from the card's own set), 1 = as the real card played it\r\nawe32_exact = " + (OptAweExact ? 1 : 0) + "\r\n" +
                "; AWE32: DOSBox's chorus on the music: auto, on, off, or 5 values: voices (0-99) level (0-10) speed (0.1-5) depth (0-21) sine|triangle\r\nawe32_chorus = " + AweChorus() + "\r\n" +
                "; AWE32: DOSBox's reverb on the music: auto, on, off, or 4 values: room (0-1) damping (0-1) width (0-100) level (0-1)\r\nawe32_reverb = " + AweReverb() + "\r\n" +
                "; 1 = projectiles hit at any frame rate (the game misses moving targets above ~30 fps: multipulsar, drones)\r\nhit_fix = " + (OptHitFix ? 1 : 0) + "\r\n" +
                "; 1 = physics (walking, jumps, falls), the soldiers' idle gestures and the descrambler text at the same speed whatever the frame rate\r\nphys_fix = " + (OptPhysFix ? 1 : 0) + "\r\n" +
                (OptJets == 0 ? "" : "; the jump jets by the clock instead of by the frames, the same height at any frame rate, and with them what they burn and the armour that comes back: milliseconds between two kicks (" + JETS_1996 + " = a calm PC of 1996, 0 = the game's way)\r\njets = " + OptJets + "\r\n") +
                (OptArmourBack == ARMOUR_BACK ? "" : "; the armour that comes back to every suit and tank: 1 = as fast as on a PC of 1996 whatever the frame rate, 0 = the game's way, none above 55 frames a second (jets above: always 1)\r\narmour_back = " + (OptArmourBack ? 1 : 0) + "\r\n") +
                "; 1 = the game stays paused when you answer No to one of its questions (its clock ran on, and the units made up for it at once)\r\npause_fix = " + (OptPauseFix ? 1 : 0) + "\r\n" +
                "; 1 = smoke grenades make a wide, thick cloud that hides whoever is behind or inside it; shots go through and open holes in it for a moment\r\nthick_smoke = " + (OptThickSmoke ? 1 : 0) + "\r\n" +
                "; 1 = the Earth and the moon stay in place in the sky, with the land and the stars, when the view turns (the game lets them slide), at the size and shape of its own 320x400 display\r\nsky_pictures = " + (OptSkyPictures ? 1 : 0) + "\r\n" +
                "; GAME, 90, 100 or 110: horizontal field of view of the 3D view in degrees (the game: 84.5)\r\nfield_of_view = " + FOV_NAMES[OptFov] + "\r\n" +
                "; GAME, FAR or MAX: how far bushes, trees, units and buildings are drawn\r\nobject_distance = " + OBJDIST_NAMES[OptObjDist] + "\r\n" +
                "; 1 = terrain and objects up to the screen edges with a wider field of view or true 16:9 (beta)\r\nedge_objects = " + (OptEdge ? 1 : 0) + "\r\n" +
                (OptWideAttach ? "wide_attach = 1\r\n" : "") +
                (OptInPlaceAttach ? "inplace_attach = 1\r\n" : "") +
                (OptKeepDos ? "keep_dos = 1\r\n" : "") +
                (OptSmoothCells > 0 ? "; tests: forced end of the smooth terrain (cells)\r\nsmooth_cells = " + OptSmoothCells + "\r\n" : "") +
                "; mouse sensitivity (heading / pitch units per mouse count), 1 = inverted vertical look\r\n" +
                "sensitivity_x = " + SensX + "\r\nsensitivity_y = " + SensY + "\r\ninvert_y = " + (InvertY ? 1 : 0) + "\r\n" +
                "; noclip speed in game units per second\r\nnoclip_speed = " + NoclipSpeed.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\r\n" +
                "; DOSBox CPU cycles imposed at launch (the editions ship 115000, too slow for HD), 0 = leave the game's own setting.\r\n" +
                "; raise it if the game feels slow, DOSBox lowers it for a moment when your PC cannot keep up\r\ncpu_cycles = " + CpuCycles + "\r\nspeed_version = 6\r\n" +
                "; keys as PHYSICAL key scancodes (hex): 21 = F, 15 = Y, 16 = U, 24 = J (QWERTY/AZERTY),\r\n" +
                "; 29 = key left of 1, 3B..44 = F1..F10 (40 = F6, 41 = F7), 57 = F11, 58 = F12\r\n" +
                "key_freelook = " + ScanFreelook.ToString("X2") + "\r\nkey_noclip = " + ScanNoclip.ToString("X2") + "\r\n" +
                "key_distance = " + ScanDistance.ToString("X2") + "\r\n" +
                "key_stereo = " + ScanStereo.ToString("X2") + "\r\nkeys_version = 4\r\n" +
                (ChosenLayout >= 0 ? "keys_layout = " + LAYOUT_NAMES[ChosenLayout] + "\r\n" : "") +
                "; the game's commands changed in the KEYBOARD tab (missions only): [SHIFT+|CTRL+|ALT+]scancode\r\n" +
                GameKeysIni() +
                "; mouse binds (middle button, side buttons, wheel), a second bind: MID, M4, M5, WHEELUP, WHEELDOWN\r\n" +
                MouseIni() +
                "; 0 = no beeps\r\nsound = " + (Sound ? 1 : 0) + "\r\n" +
                "; game folder (empty = auto-detect GOG / Steam)\r\ngame_dir = " + (GameDirSet != "" ? GameDirSet : GameDir) + "\r\n" +
                (UnknownIni.Count == 0 ? "" : "; lines this version does not know, kept as they are\r\n" + string.Join("\r\n", UnknownIni.ToArray()) + "\r\n"));
            IniSaveFailed = false;
        }
        catch { IniSaveFailed = true; }
    }
}
