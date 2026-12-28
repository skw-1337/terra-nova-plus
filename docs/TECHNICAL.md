# How Terra Nova Plus works

## Every option in detail

| Option | Key in game | What it does |
|---|---|---|
| **Mouse freelook** | `F` | Mouse left/right turns your PBA, up/down looks up/down, the aiming reticle stays centred: you fire where you look. Smooth (~500 updates per second), no screen shake, no reticle trails on the cockpit. |
| **Noclip** | `U` | Free flight: your usual move keys, `Space` / `Left Ctrl` up/down, `Left Shift` ×4 speed. Great to explore the maps and look at the scenery. |
| **View distance** | `J` | `NORMAL` / `FAR`: the fog is pushed back, the horizon opens up. |
| **Display** | — | `ORIGINAL`, `320x400` (the engine's best resolution, applied in every mission: the game normally only keeps it in save files), or HD: `640x400` (the 3D drawn at twice the width), `848x480` or `1280x720` (true 16:9). |
| **Widescreen 16:9** | — | `STRETCHED`: DOSBox stretches the picture to 16:9 and the tool widens the field of view to match (correct proportions in the 3D, the cockpit is stretched). `TRUE` (HD): the 3D is drawn in a real 16:9 picture (848 columns, sharper than STRETCHED), the cockpit and HUD are stretched to the full width like in STRETCHED, the menus and briefings keep their own proportions. `TRUE 720`: the same in 1280x720. |
| **Scaling** | — | `SHARP` (default): DOSBox draws with OpenGL and its sharp shader, every pixel the same size on screen, less shimmer when the view moves. `GAME'S OWN`: the edition's setting. |
| **Field of view** | — | `GAME` / `90` / `100` / `110` degrees for the 3D view, cockpit and full view, at every zoom level (the game: 84.5, about 101 in 16:9). The small cockpit cameras keep theirs. Works in 4:3 and in 16:9. |
| **Terrain detail** | — | `GAME` / `SHARP` / `SHARPER`: smooth ground up to 32 or 48 cells instead of 12 (no stair steps on near slopes), more detail far away. |
| **Object distance** | — | `GAME` / `FAR` / `MAX`: scenery, units and buildings drawn farther. |
| **Keyboard** | — | Every game command on the key you want, layout presets (WASD, ZQSD...), mouse buttons and wheel. |
| **Run on Shift** | — | Shift + a move key is the game's Bound: a leap every four strides, its only fast pace. `ON`: a run at about the same pace, without the leap. Off by default. |
| **Fixes** | `F7` | Projectiles hit at any frame rate (and no longer go through turrets), physics at the same speed at any frame rate, a smooth infrared view, the zoom kept after the Options screen, no black screen at the end of a mission, reversed stereo under DOSBox (`F7` compares). |
| **Music** | — | Roland / General MIDI, Sound Blaster FM, or the game's own AWE32 bank (you bring the AWE32 ROM). |

Everything happens in memory while you play, except two files: for HD, terrain detail, field of view, 16:9 and changed game keys TNPlus patches `TNOVA\__FF.EXE` once, and Music is written in the game's `TN.CFG`. The untouched files are kept as `*.tnplus-original`.

## How it works (short)

| Feature | What the tool does |
|---|---|
| Freelook | writes the player's heading and head pitch, keeps the game's cursor centred and frozen (the game's own "cursor frozen" flag: no reticle trails) |
| Noclip | finds the player's physics state (position ×6 in 16.16 fixed point, matched against the object table without writing anything) and drives it directly |
| Game keys | the game reads the keyboard in one interrupt handler (an event queue and a key state array). A call to a routine of ours replaces 11 bytes of it and turns each key into the game's own, adding or hiding Alt / Ctrl / Shift events in the queue (the game follows the modifiers from it). That handler runs from the start, so DOSBox keeps it compiled and a patch from outside would not be seen: the call is written by the game itself, from a hook in the camera set-up of the first mission. Off outside missions. |
| View distance | rewrites the 1024-entry fog table and its check copy in one go (the game compares them) with a larger fog radius |
| 320×400 | goes through the same path as the options screen's "Accept" button; the game applies it on the next mission frame |
| Field of view | every camera is set up by one routine from its zoom (focal lengths, culling angles, view matrix, the 3D library's projection); the stock view is 2·atan(1 / 1.1·zoom) = 84.5°. A hook gives the main camera an effective zoom = zoom × 1 / (1.1·tan(FOV/2)), so every zoom level follows; the terrain rings keep the raw zoom. The polygon terrain is built in 3 sectors of 45° around the heading: a second hook lowers the angle that builder sees to what its window covers, otherwise views wider than 90° facing a diagonal lost most of the ground. |
| Widescreen | DOSBox is started with `aspect = stretch`. Every camera's vertical scale ×4/3 and the 3D library's pixel ratio ×3/4 (hooks in the camera setup and the renderer): correct proportions in every view, small cockpit cameras included. The main view gets 33 % more width through its effective zoom, so the terrain culling follows the screen edges (the old way, a global pixel ratio, left the polygon terrain short of the edges; it is kept as a fallback). |
| 1280x720 | the driver's 640x400 entry is switched to DOSBox's VESA 1280x960 mode, cut to 600 lines, which DOSBox shows stretched to 1280x720. The 3D is drawn at 3 times the game's columns (1280 with the sides) and 1.5 times its rows; its buffers and the engine's per-column tables are allocated in the game's heap at the first frame. The cockpit cameras get the same, in slots of their own. |
| Boxes in a mission (HD) | while "Abort Mission?", "Exit Terra Nova?" or "Paused" is up, the game's main loop skips its frame routine. TN+ copied the game's screen into the HD picture from that routine only, so the box was drawn but never copied. Each turn of the loop ends with a wait of up to 50 ms: it is replaced by one that also copies the screen, about 60 times a second. After a box is answered while the game is paused, the loop skips that wait too, so the copy is also done at the end of the turn. Between two copies the game sleeps instead of going round in circles, which kept a processor core busy. The game writes both hooks itself, at its first HD picture. |
| Speed fixes (17 in 1280x720, 12 in the other displays) | DOSBox runs some instructions through its slow interpreter (SETcc, REPE CMPSB, an opcode the game rewrites at every line), and some loops cost several translated blocks per pixel. The game rewrites those spots itself at its first 3D frame, each group checked first. In every display TN+ also writes its own walk over the far hills over the game's (`tools/hills_fast.py`), bytes checked first. Same pixels. |
| Far terrain shading (1280x720) | beyond the polygon ring the ground is drawn in columns, shaded across but flat down each column, so the shade jumped at each ring edge. It is now interpolated down each column too. |
| Steady ground (1280x720) | the game draws the ground's polygons in true perspective only up to 4 cells away; farther, a faster routine bends their textures, so the ground jumped along a circle around the player as he walked. TN+ draws them with a routine of its own: one set of planes for each triangle, exact every 32 pixels (16 close by), at every distance. In infrared the game's own rule stays. A second repair keeps the line of the ground already drawn up to date, so what a near hill hides is no longer drawn behind it. The two walks over the ground's cells are replaced as well: same cells, same order, without the work nobody uses (`tools/ground_fast.py`). |
| No tearing (1280x720) | each picture is composed off screen in video memory, then shown by moving the start of the screen to it, the way the game flips its own 320x400 pages. |
| Screen refresh | DOSBox showed the game 70 times a second whatever the monitor, so a finished picture waited for its turn. When TN+ starts the full game it now asks DOSBox for 210 (`dos_rate = 210`, `presentation_mode = vfr`, `vga_render_per_scanline = false`). If your `dosbox_terranova_windows.conf` sets a refresh rate, a presentation mode or vsync itself, yours is kept. The game's fades keep their speed. |
| True 16:9 (848x480) | the game's driver sets its 640x400 mode through a table of VESA modes: that entry is switched to DOSBox's 848x480 (`vesa_modes = all`), and the scan line set to 848 right after the game switches (its own call asks for 640). The HD composition stretches the 320x400 game screen to 848 columns (one row in five doubled, 400 to 480 rows) and, wherever the game shows the 3D, takes the pixel of the main view, drawn 848 columns wide, at the same column (`wide_hud = 0`: game screen in the middle at x2, black above and below the 3D on the sides). The engine takes its horizontal scale from the drawing width, so on its own that only stretched the picture (and buildings, drawn by the 3D library with their own scale, slid on the ground); the main camera gets the same correction as stretched 16:9 with F = 2 x its canvas width / 848 (298 in the cockpit, 320 in the full view): vertical scale x1/F at its set-up and zoom x F, while the library's pixel ratio stays the game's (its horizontal object scale works out from the canvas height, so objects sit right on the terrain), so the centre is the usual HD view and the sides show more of the world (the polygon terrain builder is limited to its 135° window). The engine's per-column tables are enlarged to 848 columns, which is why `__FF.EXE` gets 24 KB of extra memory now (16 KB before). |
| Menus in true 16:9 | the game's 2D library calls an optional routine of its video driver after every mode change, an empty slot in the driver's table. A routine of ours goes there. For the 640x480 mode of the menus it switches the driver's VESA number to DOSBox's 848x480, has the driver set the mode again, sets the scan line to 848 and gives the library a screen that starts 104 pixels in, so the game draws its 640x480 picture in the middle. The video player has its own small mode table, which gets the same, and colour 0 is kept black on those screens (the bars are made of it, and a few menu palettes have a dark blue there). Only the game's data is changed, none of its code; the routine sits in the unused end of the last code page and is written before the game's first screen. |

## Compatibility

Freelook, noclip, view distance and 320x400 find the game inside the emulator through **code signatures** (instruction patterns with wildcarded addresses), so they work with any DOSBox-family emulator and any memory setting. HD, true 16:9, field of view, terrain and object distance, the keyboard and the fixes patch known places of the v1.09 executables and check the original bytes before writing. Launching uses the DOSBox Staging bundled with the Steam and GOG releases (needed for HD, 16:9, field of view, terrain detail, the keyboard, CPU speed, scaling, stereo fix and music, see **Attach** above).

- **Tested live:** Steam (English v1.09, the same exe as GOG) and French v1.09, every option.
- **GOG's default build (1.08)** ships the same English exe but runs it in DOSBox 0.74, where the patches at known places say "unsupported game version" with **Attach**. Use GOG's Beta branch (see **GOG** above).
- **All signatures verified** (exactly one match each, consistent with each other) in: English v1.09 (Steam and GOG executables), French v1.09, English v1.08 (CD image).
- Modding notes for the English v1.09 exe (addresses, every patch, bugs found on the way): [modding/](../modding/).
- The freelook core is the same as [Terra Nova Mouse Freelook](https://github.com/skw-1337/terra-nova-freelook) v1.1, tested live on the Steam version.

Feedback welcome, especially from Steam players and DOSBox-X users: [discussions](https://github.com/skw-1337/terra-nova-plus/discussions) or [issues](https://github.com/skw-1337/terra-nova-plus/issues).

## Finding the game

The game folder is detected automatically (**GOG** registry and **Steam** libraries). If you have both, **Change** goes from one to the other. For any other install, start the game yourself, then click **Join a running game** in Settings: freelook, noclip, view distance, 320x400 and the hit and physics fixes work. HD, 16:9, object distance, field of view, terrain detail, changed game keys, CPU speed, scaling, stereo fix and music need the tool to start DOSBox. If your GOG or Steam folder isn't found, set `game_dir` in `TNPlus.ini`. A `game_dir` the launcher can't use stays in the file, and the launcher says which file is missing and where (Steam's Linux edition has no Windows DOSBox: force Proton in the game's Steam properties).

**GOG:** Galaxy installs its old **1.08** build by default (DOSBox 0.74, the game in a `TN` folder). The tool needs the newer build, the same one Steam has, which GOG offers as a beta: in GOG Galaxy, open the game's settings (the gear next to **Play**) > **Manage installation** > **Configure...** > **Beta channels**, pick **Beta** and let it update. Saves from the old build are in `cloud_saves\TN`: copy the `SAVE*.RES` files into `TNOVA` afterwards.

## Safety

- It only opens DOSBox processes. In the running game it writes values and code at places found from the game's own code or checked byte for byte first. On disk it only changes `TNOVA\__FF.EXE` (once, for HD, terrain detail, field of view, 16:9 and changed game keys) and `TN.CFG` (music), and keeps the originals as `*.tnplus-original`. Next to itself it writes `TNPlus.ini` and the DOSBox settings it starts the game with (`TNPlus_*.conf`, plus `TNPlus_keys.map` and `TNPlus_awe32.sf2` when needed).
- Its only network access: when its window opens, the launcher asks GitHub for the list of releases (`update_check = 0` turns it off).
- Freelook and noclip only start inside the 3D view of a mission and switch off by themselves when you leave it, so nothing is written into stale memory.
- Because it reads/writes another program's memory, some antivirus software may flag it, like any game trainer: see below.

## Antivirus warnings

A few antivirus programs may flag the exe, mostly with "AI" or generic detections (Microsoft Defender finds nothing). It's a false positive: the tool reads and writes the game's memory and reads your keyboard and mouse, which is also what cheats and keyloggers do, and it's a small unsigned program that few people have run yet.

The full source is in `src/`: you can read it and build the exe yourself with `build.bat` (nothing to install).

## Anti-cheat note

The tool only opens DOSBox processes and never touches any other program. Still, it edits another process's memory, which is what game trainers do, and some anti-cheat systems (especially kernel-level ones) watch the whole PC. **Quit Terra Nova Plus (close the game and its window) before playing online games protected by an anti-cheat.**

## Build from source

No install needed — Windows ships the C# compiler (.NET Framework 4):

```bat
cd src
build.bat
```

or manually:

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /optimize /win32manifest:app.manifest /win32icon:icon.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:TNPlus.exe TNPlus.cs TNPlusGui.cs TNPlusKeys.cs TNPlusMapper.cs TNPlusTurret.cs TNPlusDescrambler.cs TNPlusAshford.cs TNPlusColumn.cs TNPlusProps.cs TNPlusNative.cs TNPlusSkyPictures.cs TNPlusBrackets.cs TNPlusRain.cs TNPlusMenu.cs TNPlusIr.cs TNPlusIrInPlace.cs TNPlusAffine.cs TNPlusSpanInPlace.cs TNPlusSpanFix.cs TNPlusView.cs TNPlusFiller.cs TNPlusGround.cs TNPlusStrips.cs TNPlusSpeedWide.cs TNPlusNoDraw.cs TNPlusSmoke.cs TNPlusBlend.cs HdPayload.cs HdPayloadFr.cs HdPayloadEn.cs HdPayloadFrWide.cs HdPayloadEnWide.cs HdPayloadFr720.cs HdPayloadEn720.cs AweBank.cs Launcher13.cs Launcher13Draw.cs Launcher13Pages.cs Launcher13StartAt.cs Launcher13Keys.cs Launcher13Tools.cs Launcher13Copies.cs Launcher13Report.cs Launcher13Check.cs /resource:pics\l13_play.jpg,l13_play.jpg /resource:pics\l13_res_a.jpg,l13_res_a.jpg /resource:pics\l13_res_b.jpg,l13_res_b.jpg /resource:pics\l13_fov_a.jpg,l13_fov_a.jpg /resource:pics\l13_fov_b.jpg,l13_fov_b.jpg /resource:pics\l13_ter_a.jpg,l13_ter_a.jpg /resource:pics\l13_ter_b.jpg,l13_ter_b.jpg /resource:pics\l13_obj_a.jpg,l13_obj_a.jpg /resource:pics\l13_obj_b.jpg,l13_obj_b.jpg /resource:pics\l13_smk_a.jpg,l13_smk_a.jpg /resource:pics\l13_smk_b.jpg,l13_smk_b.jpg /resource:pics\l13_uplink1.jpg,l13_uplink1.jpg /resource:pics\l13_uplink2.jpg,l13_uplink2.jpg /resource:pics\l13_uplink3.jpg,l13_uplink3.jpg /resource:pics\l13_uplink4.jpg,l13_uplink4.jpg TNPlusWalks.cs TNPlusLow.cs TNPlusCounter.cs
```

### Tests

What can be checked without the game is tested automatically: settings (`TNPlus.ini`), keys and keyboard layouts, save files and the SAVES button, the update check, code signatures, the DOSBox launch configuration, the AWE32 bank conversion, the consistency of the patch data and the patch logic on made-up game memory. Nothing to install and no game files needed (they are made up by the tests):

```bat
tests\run_tests.bat
```

It builds `tests\TNPlusTests.exe` from the same sources as `TNPlus.exe` (the ones of `build.bat`'s compiler line) and runs every test; `tests\run_tests.bat Keys` runs only the tests whose name contains `Keys`. GitHub runs them after each build (`.github/workflows/stable.yml`): the `stable` branch the launchers download only moves when they pass.
