# Terra Nova Plus

**An all-in-one quality-of-life pack for *Terra Nova: Strike Force Centauri*** (Looking Glass Technologies, 1996), running in DOSBox — **the English 1.09 game of Steam and GOG, and the French game**.

*Made with the help of Claude Code (an AI coding tool), mostly for reverse engineering the game and writing the code. Every change is tested in the real game before release.*

One small external tool. Pick your options in its window, click PLAY, and the game starts with them:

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

## 1.2

**Beta: [1.2.13 beta 2](https://github.com/skw-1337/terra-nova-plus/releases)**, a new launcher and more speed for the smaller displays:
- HD 848x480, HD 640x400 and Sharp 320x400 run faster, with the same picture. Good for older PCs.
- The frame counter works in every resolution. It is on by default, you can turn it off on the Display page.
- Improved moon and Earth in the sky.
- Your squad's brackets stay visible in places with many buildings and trees.
- Improved rain and snow in HD, in infrared too.
- With freelook, the crosshair is in the middle of the full view (`G`) too, and shots go there.
- Improved buildings near the edges of the screen in 16:9.
- Cleaner drone camera in HD 1280x720.
- Fixed a freeze in places with a lot of trees, with Object distance on `MAX` or Terrain detail on `SHARPER`.
- One window with real pictures of what each option does, and a page for the keys with a search and an undo.
- **START AT**, a cheat that is off by default (turn it on in Settings, next to Noclip): begin at any mission of the campaign, from one of your saves. Yours are never written over.
- **Saves**: your nine saves with their mission and date, copied before each game. A copy can be put back.
- A **Light** preset for older PCs, help for a CD copy, and **Report a bug**.
- `TNPlus.exe --old-window` opens the window of 1.2.

1.2.13 beta 1, a faster game and a new smoke:
- HD 1280x720 runs faster, with the same view distance, trees and resolution.
- The launcher shows two lights: is your stable version up to date, and is there a newer beta.
- **Reactive smoke** (off by default, on the Display page): smoke grenades make a wide, thick cloud that really hides you for about 15 seconds. Shots go through it and open holes that close again.
- Fixed a rare freeze during the dropship landing, or when looking down from high up.
- Smoother ground in HD 1280x720: its textures stay in place as you walk instead of jumping in a circle around you.
- Far hills no longer change colour and lose their trees all at once when the frame rate drops.
- The view follows the mouse sooner: DOSBox refreshes the game 210 times a second instead of 70.
- HD 1280x720 no longer shows half-drawn pictures when you turn (tearing).
- Trees and rocks are drawn a little further with Object distance on MAX.
- After a No to "Abort Mission?", a paused game stays paused. One press of `P` resumes it.
- HD 1280x720: the drone's view in the cockpit stays in HD while its help text is over it.
- Fixed Sound Blaster FM playing no music once Roland had been used.

1.2.12, bugfixes:
- Fixed a freeze on hard landings at a low frame rate, and when unpausing after answering No to "Abort Mission?". Present since 1.1.0 beta 4.
- Fixed a crash in big fights when all 16 sound slots were in use. This bug was already in the 1996 game.
- Fixed "Abort Mission?", "Exit Terra Nova?" and "Paused" not showing during a mission in HD.

1.2.11: 13 of the 18 speed fixes of HD 1280x720 also apply to HD 848x480, HD works with the unmodified exe of the French CD, and the message for an unknown exe lists the supported versions.

1.2.10: fixed a crash in the middle of a mission in HD with SHARPER terrain (every version since 1.2.0 had it). The game starts without the Steam / GOG DOS menu (`edition_menu = 1` in TNPlus.ini keeps it), and `skip_intro = 1` skips the Looking Glass logo and the opening film.

1.2.9 made the turrets fire again (since 1.1.0 most of them turned toward you but never fired) and fixed the AWE32 combat music's synth lead, far too loud and reversed between left and right (`awe32_chorus` and `awe32_reverb` in TNPlus.ini).

1.2.8 gave the Earth over the moon base and the moon in the night sky their real size and shape in HD and 16:9, and made the hint for Steam's Linux edition name Steam's box the way Steam does (#13).

1.2.7 fixed Alt or Ctrl+Shift with a moved key turning your suit, kept a game folder TN+ can't use in TNPlus.ini (saying which file is missing), made the window fit small screens, cleared the game's leftover MSTAT files before it starts, and put freelook on F for new settings.

1.2.6 added **Run on Shift** (CONTROLS, off by default: Shift + a move key runs at about the Bound's pace, without its leap) and **Bound (hold)** on the KEYBOARD page (the game's Shift + move key leap as a command of its own).

1.2.5: in true 16:9 the menus, briefings and their videos keep their 4:3 proportions (`wide_menus = 1` stretches them again), the AWE32 music fills what the game's bank doesn't have from the card's own sounds, and the field of view no longer comes up "unavailable" at start.

1.2.4 recognizes GOG Galaxy's default build (1.08): the launcher tells you to switch to GOG's Beta branch instead of "GAME NOT FOUND" (see **GOG** under [Download & use](#download--use)). It also fixed small bugs found by the new automatic tests.

1.2.3 added **thicker smoke** (FIXES, now called **Reactive smoke**), Ashford shown as Deceased on the Outfit screen, clouds that no longer jump and a drone damage fix (original bugs fixed by Callemann in [TNova Native](https://github.com/Murplugg/Terra-Nova-SFC-improved)), more second key binds, keys released when the game goes to the background, and the **SAVES** button.

1.2.2 fixed a crash at the first key press in a mission, with Attach or the ORIGINAL preset, on a game never launched from TN+ with HD, terrain detail, field of view or 16:9. Since 1.2.1 the launcher shows when a newer version is out (top right, click to open the download page; `update_check = 0` turns it off):

![Update badge in the launcher](docs/v121_update.png)

The 1.2 launcher, with the BEST preset (the default):

![Terra Nova Plus launcher](docs/launcher_v12.png)

- **HD 1280x720**: the 3D is drawn 1280 pixels wide and 1.5 times taller, in true 16:9. It's the new BEST preset and the default for a new install. A small frame counter sits top right (`fps_counter = 0` hides it).
- **Much faster in DOSBox**: a lot of the game's 3D code rewrote itself while running, which DOSBox handles badly. Those spots are fixed, same picture (all of them in 1280x720, most of them in 848x480 since 1.2.11). The default CPU speed is now 1800000. If your PC can't keep up, try HD 848x480 or a lower CPU speed.
- **No more stair steps on far slopes** (1280x720): the distant ground was shaded in blocks along the terrain grid. It's shaded smoothly now.

![Far terrain, 1.1.0 and 1.2](docs/v12_terrain.png)

- **Cockpit cameras in HD** (1280x720): the squadmate, target and drone views in the cockpit are drawn in HD too, with smoother ground.

![Cockpit camera, 1.1.0 and 1.2](docs/v12_cameras.png)

- **Walls near the screen edges** no longer disappear with a wide field of view (first missions, close to walls).
- **Infrared** no longer breaks far away after using the full view (`G`) in 1280x720.
- **Clicking a unit in the 3D view** (squad orders) now works in 1280x720.
- **View distance**: FAR is now the farthest. MAX showed the edge of the map.
- **Launcher**: Display lists every resolution, Widescreen follows.

## 1.1.0

Everything from the five betas, plus the fixes below.

This is a big one. I rewrote the launcher and added a bunch of things people asked for on TTLG, thanks to [![zjorz](https://img.shields.io/badge/zjorz-ff8c00?style=flat-square)](https://www.ttlg.com/forums/member.php?u=77813). Tell me what breaks.

### Since beta 5
- **Infrared view**: as smooth as the normal view (it slowed down a lot when turning fast).
- **Shots no longer go through turrets** (particle beam in mission 26, sometimes the multipulsar).
- **The zoom stays** after the Options screen.
- **Mission 26**: the descrambler text scrolls at the original pace, readable again, and in true 16:9 the pirate cockpit no longer lets bits of the 3D through its frame.
- **Soldiers standing still** fidget at the original pace, not 4 times faster.
- **Key maps**: if your DOSBox already remaps the keyboard, it no longer stacks with the KEYBOARD tab.

The turret, descrambler and infrared fixes come from Callemann's [TNova Native](https://github.com/Murplugg/Terra-Nova-SFC-improved), ported to the DOSBox game.

### New launcher
- Since beta 3 it's a real window, in the colours of the game's cockpit. Hover a setting to read what it does at the bottom. `TNPlus.exe --console` keeps the old text menu.
- A badge shows which copy of the game you're launching: **GOG**, **STEAM** or **OTHER**, plus its language. If you have more than one install, **Switch** goes to the next one.
- **Presets**: ORIGINAL, CLASSIC+ and BEST. Change anything yourself and it shows CUSTOM.
- Display is a single choice (Original / Sharp 320x400 / HD 640x400 / HD 848x480 / HD 1280x720, the last two set Widescreen TRUE or TRUE 720), so you can't mix incompatible modes by accident. Click a selector to cycle its choices, right-click to go back.
- Settings are grouped: Picture, Sound, Controls, Fixes (things that are only needed if you have the problem), Cheats and Launch. In-game keys are shown in purple next to each option.
- A yellow **BETA** badge marks the newer options.

### True 16:9 and field of view (beta 5)
- **Widescreen TRUE** (with HD): the game runs in an 848x480 mode and the 3D is drawn 848 pixels wide, so you see more on the sides, not a stretched picture. The cockpit and HUD are stretched to the full width (`wide_hud = 0` keeps them centred).
- Menus, briefings and their videos keep their 4:3 proportions, in the middle with black on the sides (`wide_menus = 1` stretches them like before). The small 320x200 videos (intro, cutscenes) are still stretched.
- **Field of view** 90, 100 or 110 degrees, in 4:3 and 16:9, at every zoom level.

![True 16:9](docs/beta5_true169_small.png)

![Field of view](docs/beta5_fov_small.png)

### Keyboard (beta 5)
- The **KEYBOARD** tab lists every command of the game's key card (movement, view, weapons, squad orders, map, drone, system) and the tool's own keys. Click a key, then press the new one, alone or with Alt, Ctrl or Shift: any command can take any key or combination, squad orders without Alt included. A key already used by another command swaps with it. **RESET ALL KEYS** brings back the defaults.
- Keys are shown as printed on the keyboard of the LAYOUT preset you picked (GAME: your Windows keyboard). Shift + move keys (bound) and Ctrl + move or view keys (drone) follow your move and view keys. **Bound (hold)** is that Shift: put it on another key and that key holds Shift for the game; press Shift for it to put it back. Hold one or the other, not both: letting go of the real Shift ends the bound for the game.
- **LAYOUT** presets: GAME (the game's own keys; Centre view comes without a key since F is freelook), QWERTY (also UK, Spanish, Italian, Nordic...), AZERTY, QWERTZ, DVORAK and COLEMAK. The keyboard presets move on W A S D as in today's games, Z Q S D on AZERTY (the game reads key positions): S moves back and X stops, Q / A and D sidestep (strafe) and Z / C turn (W / C on AZERTY): the game has S stop, X back, A / D turn and Z / C sidestep, and the mouse turns with freelook. Look and number keys keep their place; the letter shortcuts follow the letters printed on your keyboard (M map to HUD, P pause, G full-screen, T target, the Alt + letter squad orders...). A letter that lands on a key already used keeps the game's place: on AZERTY, M and the Alt+A / Alt+M orders move; on QWERTZ only the moves change.
- Only during missions: menus and the names you type keep the keyboard as it is. Options (`O`) and Abort mission (`Ctrl+Esc`) stay where they are, and the extended keys (arrows, Page Up...) can't be picked as new keys.
- Noclip moves on your Forward / Stop / Turn keys.
- If your DOSBox already remaps the keyboard (a key map set with `mapperfile`), the two remaps would stack and the keys end up elsewhere. When TN+ starts the game, DOSBox gets a copy of your map with the keyboard keys back in place (gamepad bindings kept). If you start the game yourself, TN+ warns you: pick the GAME layout then.
- **Mouse binds** (green, next to each key): the middle button, the side buttons (4, 5) and the wheel up / down can also press a command or do a tool action (freelook...). Click the green badge, then the mouse button or a wheel notch; `Del` removes it. One mouse input per command, none by default; the left and right buttons stay the game's (fire, lock target). They work with the game in front, during missions; a wheel notch is a short press. With a bind on the middle button, DOSBox no longer releases the mouse on a middle click (game started from the launcher).

![KEYBOARD tab](docs/beta5_keyboard_small.png)

### HD 640x400
- The 3D view is drawn at twice the width, in the cockpit and in the full-screen view (`G` in game).
- With Widescreen TRUE the screen is 848x480 and the 3D view 848 columns wide (still 199 rows in the cockpit: the height is the game's 400-line screen, one row in five doubled to reach 480).
- "Abort Mission?", "Exit Terra Nova?" and "Paused" (`P`) show during a mission in every HD mode.
- Works with the English game (GOG and Steam) and the French game. Not in the demos yet.

### Terrain detail
- More ground detail far away. Steep walls in the distance no longer turn into a saw blade.
- Since beta 4, smoother ground too. Near the camera the game draws the terrain as textured polygons, but only up to 12 cells; farther it uses columns that turn slopes and cliff edges into stair steps. SHARP extends the polygons to 32 cells and SHARPER to 48. In HD, SHARPER draws them less far (down to 24 cells) when the frame rate drops below 60, and back to 48 when it can, one cell at a time.
- With View distance FAR, the fog starts past the smooth ground, so the hills keep the same colour where it ends.
- The engine could not go past 31 cells: its vertex grid is 64x64 and its polygon buffers are small. TNPlus patches `TNOVA\__FF.EXE` once (128x128 grid, bigger buffers, 1.5 MB render memory) and keeps the untouched file as `__FF.EXE.tnplus-original`.

### Sound
- **Fix reversed stereo** (off by default): under DOSBox the game's Sound Blaster 16 driver swaps left and right, cutscenes included. The tool can start DOSBox with the channels swapped back.
- `F7` in game swaps the sound effects left/right on the fly, handy to compare.
- **Music**: Roland / General MIDI by default, or the original Sound Blaster FM, or whatever your config already says. Applied to the game and the demos when you launch them (the original `TN.CFG` is kept as `TN.CFG.tnplus-original`). "Roland" is the game's own *General MIDI / Roland SCC-1* setting, played by the Windows MIDI synth.

### AWE32 music (beta 2, experimental)

The game ships its own Sound Blaster AWE32 bank, `SOUND\FF.SBK`, made by its composer Eric Brosius, and the music it plays in General MIDI only uses the instruments of that bank. DOSBox can't emulate an AWE32, so the tool reads the bank, rebuilds it as a soundfont and lets DOSBox Staging play it with its built-in synth. Idea from [![zjorz](https://img.shields.io/badge/zjorz-ff8c00?style=flat-square)](https://www.ttlg.com/forums/member.php?u=77813).

The catch: nine sounds out of ten in that bank live in the ROM chip of the real card. That ROM belongs to Creative, so it is **not included** and the tool doesn't download it. To use the option:

1. Get `awe32.raw` (1 MB), the AWE32 ROM dump used by the 86Box emulator: go to [86Box/roms, sound/creative](https://github.com/86Box/roms/tree/master/sound/creative), click `awe32.raw`, then the download button on the right ("Download raw file").
2. Put it in the same folder as `TNPlus.exe` (keep the tool in its own folder, it writes a few files next to itself).
3. Start the launcher and pick AWE32 in Music: the notice line under the settings says if the ROM was found.

The launcher looks for the file again whenever you change a setting and when you click Launch, no need to restart it. It looks for the exact name `awe32.raw`, in its own folder only (not the game's), and the file must be exactly 1 048 576 bytes, a truncated or different dump counts as not found. Without the file, AWE32 stays selectable but the notice says the ROM wasn't found and music plays on Roland (same for a `music = AWE32` in `TNPlus.ini`, the console says it too).

I have no real card, so what it played was checked by running the game's own AWE32 driver (`SOUND\SBAWE32.MDI`) in an emulator. The bank has a few flaws of its own: the music asks for a bird tweet, two dulcimer keys and four percussion keys (the maracas among them) that it doesn't have, and the card stayed silent there (a piano note for the bird). About a dozen of its instruments are also slightly out of tune, by 6 to 21 cents (whistle, low recorder, piano bass, basses...). By default the tool fills the gaps with the AWE32's own General MIDI sounds, read from that driver file in your game folder, and tunes those instruments. `awe32_exact = 1` in `TNPlus.ini` gives the card as it was. Still experimental.

### Demos

**Run** picks the full game, demo 1 or demo 2. Both demos have missions that aren't in the full game. GOG and Steam already ship them (`TNDEMO1` and `TNDEMO2` next to `TNOVA`), so there's nothing to download. Freelook, noclip, view distance and 320x400 work in them too. HD doesn't yet.

If your install has no `TNDEMO1` / `TNDEMO2` folder (CD version): get the demos from the Internet Archive (Demo 2: [archive.org](https://archive.org/details/TerraNovaStrikeForceCentauriDemo), both are listed in [zjorz's setup guide on TTLG](https://www.ttlg.com/forums/showthread.php?t=149972)), install each one in DOSBox into `C:\TNDEMO1` and `C:\TNDEMO2` where `C:` is your game folder, and run their setup once. The tool looks for `TNDEMO.BAT` and `TN.CFG` in those folders. Demo files are not included here: they belong to the game's rights holders.

Stereo fix and demos need the tool to start DOSBox (Launch). With **Attach**, add `mixer sb reverse /noshow` at the top of your DOSBox `[autoexec]` instead, or use ripsaw8080's `SB16.DIG` patch (thanks to rfnagel and zjorz for pointing it out).

### Gameplay
- **Projectile hit fix** (on by default). Known bug since the 90s: with fast CPU cycles the multipulsar can't hit moving targets and drones become nearly immortal. Nightdive even dropped the Steam config to 115000 cycles because of it. Cause found in the game code: every frame a projectile checks the distance it just travelled against the entity grid, in steps of a fixed size, and the number of steps is rounded *down*. Above ~30 fps a pulsar bolt travels less than one step per frame, so the count is 0 and the bolt tests nothing: it can only hit the ground. The fix rounds the count up, and projectiles hit at any frame rate, yours and the enemies' alike (yes, the game gets a bit harder: that's how it was meant to play). Needed at the CPU speed the tool sets. It also fixes shots going through turrets (three original bugs found by Callemann for [TNova Native](https://github.com/Murplugg/Terra-Nova-SFC-improved), ported here).
- **Physics speed fix** (beta 4, on by default). The game also walked faster the higher the frame rate: 2.0 game units per second at 37 fps, 3.3 at 76 fps, jumps and falls too. The physics engine kept a few milliseconds of leftover time that it added again on every frame. Cleared now: about 1.9 units per second at any frame rate. The soldiers' idle gestures and the descrambler text (mission 26) also keep their original pace.
- **End-of-mission freeze guard** (beta 4, always on). The game frees the cockpit's click zones when a mission ends but keeps testing the mouse against them for a moment, and could get stuck there forever on a black screen. The routine that walks those zones now gives up after 255 steps, and freelook stops writing the cursor as soon as the game stops running frames.
- **Zoom fix** (1.1, always on). Back from the Options screen the view came back unzoomed while the game kept its zoom level, so the next zoom step jumped. The view is now set up at the current level.
- **Infrared speed fix** (1.1). In infrared the game writes texture steps into the code of its terrain routines many times a frame, and DOSBox has to translate that code again each time: turning fast in IR dropped to about 35 fps, uneven. Those two routines now read the values as data (Callemann's fix for [TNova Native](https://github.com/Murplugg/Terra-Nova-SFC-improved), ported here): IR runs as fast as the normal view. When TN+ starts DOSBox the fix goes into the game's own routines (otherwise, in HD, into copies rebuilt from your own game files at run time): nothing of the game is shipped.
- **Normal view speed fix** (with HD). Same trouble in the normal view: the two routines the game runs for every polygon edge rewrite their own code at each call. TN+ runs its own versions of them instead, placed the same way.
- **Polygon speed fix** (prepared exe). The routine that fills textured polygons (models, buildings) rewrites an instruction of its pixel loop line after line, and DOSBox ends up running that instruction through its slow interpreter at every pixel. Same for a rounding in the edge set-up. Both are fixed code now: about 5 % more fps where models fill the screen.
- **Smoother walking** (beta 4, part of the physics fix). The physics skipped any frame shorter than 10 ms; above ~80 fps DOSBox gives 8 ms frames, so one frame in six had no movement and walking stuttered. No frame is skipped now.
- **Landing freeze fix** (part of the physics fix). TN+ could run physics steps of 2 ms or less. On a hard landing at a low frame rate, or when unpausing after answering No to "Abort Mission?", a value overflowed and left the game in an infinite loop. The loop now always ends, and steps of 2 ms or less are added to the next frame instead.
- **Sound crash fix** (always on, when TN+ starts the game). The game has 16 sound slots. With all of them in use, in a big fight, a stereo sound was linked to a slot that doesn't exist and corrupted memory, which could crash the game. This bug was already in the 1996 game. A stereo sound takes two slots: if it only gets one, it now plays from that one.
- **Pause fix** (on by default, when TN+ starts the game). Pause with `P`, press Ctrl+Esc, answer No: "Paused" stayed on the screen but the game's clock ran on, `P` had to be pressed twice, and then everybody caught up on all that time at once. The game now stays paused after a No, and one `P` lets it go. Same thing for the questions of the options screen. `pause_fix = 0` turns it off.
- **Object distance** (beta 4, GAME / FAR / MAX, MAX by default). Bushes, trees and rocks were only drawn within 20 terrain cells whatever the detail setting, and units and buildings within a range per type (20 cells for PBAs). FAR draws scenery up to 30 cells and doubles the ranges, MAX goes to 48 cells and triples them (120 cells at most). The engine's fixed-size object list and the limits of its entity walk are raised first so the extra objects fit. The game has no model LOD to improve: objects are always drawn with the same model.

### Small stuff
- The tool starts DOSBox with 1800000 CPU cycles (**CPU speed** in the launcher, `cpu_cycles` in `TNPlus.ini`, 0 to keep the edition's setting; an ini still on an older default is moved up on its own). The Steam and GOG configs ship with 115000, which makes the game crawl. If the game feels slow, try a higher speed; if your PC can't keep up, DOSBox lowers the cycles for a moment instead of lagging. Higher speeds are safe for the gameplay thanks to the two fixes above.
- View distance moved from `I` to `J`: `I` is the game's infrared. Old settings files are updated on their own.

## Download & use

1. Download the latest zip from the [Releases](../../releases) page and unzip it anywhere.
2. Run **`TNPlus.exe`**. A window opens:

   ![Terra Nova Plus launcher](docs/launcher_v1213.png)

   Pick a preset on the Display page or set things one by one, then click **PLAY**. Your choices are saved in `TNPlus.ini`.
3. The window goes to the taskbar while you play and comes back when the game closes. You can also close it: Terra Nova Plus stays with the game.

The game folder is detected automatically (**GOG** registry and **Steam** libraries). If you have both, **Change** goes from one to the other. For any other install, start the game yourself, then click **Join a running game** in Settings: freelook, noclip, view distance, 320x400 and the hit and physics fixes work. HD, 16:9, object distance, field of view, terrain detail, changed game keys, CPU speed, scaling, stereo fix and music need the tool to start DOSBox. If your GOG or Steam folder isn't found, set `game_dir` in `TNPlus.ini`. A `game_dir` the launcher can't use stays in the file, and the launcher says which file is missing and where (Steam's Linux edition has no Windows DOSBox: force Proton in the game's Steam properties).

**GOG:** Galaxy installs its old **1.08** build by default (DOSBox 0.74, the game in a `TN` folder). The tool needs the newer build, the same one Steam has, which GOG offers as a beta: in GOG Galaxy, open the game's settings (the gear next to **Play**) > **Manage installation** > **Configure...** > **Beta channels**, pick **Beta** and let it update. Saves from the old build are in `cloud_saves\TN`: copy the `SAVE*.RES` files into `TNOVA` afterwards.

## Tips

- **Freelook** switches off by itself in the options screen (`O`), with `Esc` and when the mission ends; press `F` again when you are back. Switch it off to click the cockpit buttons with the mouse.
- **Noclip**: land before switching it off — switching it off in mid-air means a free fall.
- **Widescreen STRETCHED** is anamorphic: the engine draws 320 pixels across, so the cockpit and the menus are stretched a little; the 3D keeps correct proportions. **TRUE** needs HD and the game started from the launcher. The cockpit and HUD are stretched like in STRETCHED (`wide_hud = 0` keeps them at their own proportions in the middle, with black above and below the 3D on the sides), the menus and briefings keep their proportions with black on the sides (`wide_menus = 1` stretches them), and the mouse is captured when you click in the window (DOSBox releases it with its usual key).
- Keys are **physical key positions**: `F`, `U`, `J` are the same keys on QWERTY and AZERTY. To change one, click it on the Controls page and press the new key (`Esc` cancels), or edit `TNPlus.ini`. Freelook is on `F`, so the game's own `F` (Centre view) comes without a key: give it one on the Controls page if you use it. Settings made before keep their keys (freelook on `Y`, previous target on `K`).

## Settings (`TNPlus.ini`)

| Key | Default | Meaning |
|---|---|---|
| `display` | `HD` | `ORIGINAL`, `320X400` or `HD` (640x400, 848x480 or 1280x720 with `widescreen`); an unknown value falls back to `HD`, with a warning in the launcher |
| `freelook`, `noclip` | `1`, `0` | the launcher options |
| `start_at` | `0` | `1` = START AT on the launcher's first page: any mission of the campaign, and the 1996 demos |
| `shift_run` | `0` | `1` = Shift + a move key runs, without the Bound's leap (Run on Shift) |
| `terrain_detail` | `SHARPER` | `GAME`, `SHARP` or `SHARPER` |
| `terrain_fps` | `60` | SHARPER in HD: frame rate it keeps by drawing the smooth terrain less far, `0` = always 48 cells |
| `widescreen` | `3` | `0` off, `1` stretched, `2` true 16:9 in 848x480 (HD), `3` true 16:9 in 1280x720 (HD) |
| `fps_counter` | `1` | small frame counter top right, in every resolution (the full game, not the demos) |
| `speed_fixes` | `1` | HD: the speed fixes in the game's 3D code (the polygon ones and the near ground's cells in every HD mode, the far hills and 12 others in 640x400 and 848x480, 17 others and the smooth far slopes in 1280x720). In 320x400 without the HD too, once the game's executable has its 24 KB more (terrain detail, a field of view, 16:9, object distance or changed game keys). `0` = leave the game's code as it is |
| `small_views` | `1` | 1280x720: the cockpit cameras drawn in HD |
| `tear_free` | `1` | 1280x720: each picture shown whole (no tearing when the ground moves fast), `0` = drawn straight to the screen as before |
| `steady_ground` | `1` | 1280x720: ground textures in true perspective at every distance, so they no longer jump in a circle around you as you walk (in infrared, only close to you), `0` = the game's way (restart the game after a change) |
| `update_check` | `1` | the launcher asks GitHub for the list of releases at start-up. Two lights show if your stable version is up to date and if there is a beta newer than it (a click opens the download page), `0` = no check |
| `wide_hud` | `1` | true 16:9: `1` cockpit and HUD stretched to the full width, `0` centred at their own proportions |
| `wide_menus` | `0` | true 16:9: `0` menus, briefings and their videos at their own proportions (black on the sides), `1` stretched to the full width |
| `edge_objects` | `1` | with a wider field of view or true 16:9, terrain and objects are built up to the screen edges (beta) |
| `view_distance` | `FAR` | `NORMAL` or `FAR` at start |
| `sensitivity_x`, `sensitivity_y` | `12`, `8` | mouse speed (heading / pitch units per mouse count) |
| `invert_y` | `0` | `1` = inverted vertical look |
| `noclip_speed` | `15` | game units per second (a walking PBA does about 2) |
| `key_freelook`, `key_noclip`, `key_distance` | `21`, `16`, `24` | **physical key scancodes** (hex): `21` = F, `15` = Y, `16` = U, `24` = J, `29` = key left of 1, `3B`–`44` = F1–F10 |
| `key_stereo` | `41` | F7 |
| `keys_layout` | — | the LAYOUT preset picked last |
| `mouse_<command>` | — | mouse binds: `MID`, `M4`, `M5`, `WHEELUP`, `WHEELDOWN` (e.g. `mouse_tnext = WHEELUP`, `mouse_freelook = MID`) |
| `key_game_<command>` | — | written by the KEYBOARD tab for the game's commands you changed: `[SHIFT+\|CTRL+\|ALT+]scancode`, e.g. `key_game_fwd = 25` |
| `hit_fix` | `1` | `0` = leave the game's projectile hit test as it is (misses above ~30 fps) |
| `phys_fix` | `1` | `0` = leave the game's physics clock as it is (walks faster above ~30 fps, idle gestures and descrambler text too fast) |
| `pause_fix` | `1` | `0` = after a No to one of its questions, a paused game runs its clock on as it always did |
| `thick_smoke` | `0` | `1` = **Reactive smoke**: smoke grenades make a wide, thick cloud instead of a thin column. It is thick for about 15 seconds and gone after about 25, and hides whoever is behind or inside it. Shots go through and open holes in it, explosions blow it away, and it closes again after a moment |
| `sky_pictures` | `1` | `1` = the Earth and the moon stay in place in the sky, with the land and the stars, when you turn, look up or down and zoom, at the size and shape of the game's own 320x400 display, in every display; `0` = as the game has them: they slide against the land, and HD draws them small and narrow |
| `field_of_view` | `GAME` | `GAME`, `90`, `100` or `110`: horizontal field of view in degrees (GAME = 84.5, or 100.9 in 16:9) |
| `object_distance` | `MAX` | `GAME`, `FAR` or `MAX`: how far scenery, units and buildings are drawn |
| `cpu_cycles` | `1800000` | DOSBox CPU cycles set at launch, `0` = keep the edition's own setting |
| `music` | `ROLAND` | `ROLAND`, `FM`, `GAME'S OWN` or `AWE32` (needs `awe32.raw`) |
| `awe32_exact` | `0` | AWE32: `1` = the bank as the real card played it, gaps and tuning included |
| `awe32_chorus` | `3 1.2 0.3 0 sine` | AWE32: the chorus of DOSBox's synth: `auto`, `on`, `off`, or voices, level, speed, depth and `sine` or `triangle` |
| `awe32_reverb` | `auto` | AWE32: the reverb of DOSBox's synth: `auto`, `on`, `off`, or room, damping, width and level |
| `stereo_fix` | `0` | `1` = swap the Sound Blaster stereo back in DOSBox |
| `scaling` | `SHARP` | `SHARP` (OpenGL, sharp shader: pixels of equal size) or `GAME'S OWN` |
| `launch` | `GAME` | `GAME`, `DEMO 1` or `DEMO 2` |
| `edition_menu` | `0` | full game: `0` = straight into the game, DOSBox closes when you leave it; `1` = through the Steam / GOG edition's own DOS menu (press 1 to play) |
| `skip_intro` | `0` | full game: `1` = no Looking Glass logo and no opening film at the start, straight to the main menu (Play Intro still plays the film) |
| `sound` | `1` | `0` = no beeps |
| `game_dir` | *(auto)* | game folder, if auto-detection does not find it |

## Compatibility

Freelook, noclip, view distance and 320x400 find the game inside the emulator through **code signatures** (instruction patterns with wildcarded addresses), so they work with any DOSBox-family emulator and any memory setting. HD, true 16:9, field of view, terrain and object distance, the keyboard and the fixes patch known places of the v1.09 executables and check the original bytes before writing. Launching uses the DOSBox Staging bundled with the Steam and GOG releases (needed for HD, 16:9, field of view, terrain detail, the keyboard, CPU speed, scaling, stereo fix and music, see **Attach** above).

- **Tested live:** Steam (English v1.09, the same exe as GOG) and French v1.09, every option.
- **GOG's default build (1.08)** ships the same English exe but runs it in DOSBox 0.74, where the patches at known places say "unsupported game version" with **Attach**. Use GOG's Beta branch (see **GOG** above).
- **All signatures verified** (exactly one match each, consistent with each other) in: English v1.09 (Steam and GOG executables), French v1.09, English v1.08 (CD image).
- Modding notes for the English v1.09 exe (addresses, every patch, bugs found on the way): [modding/](modding/).
- The freelook core is the same as [Terra Nova Mouse Freelook](https://github.com/skw-1337/terra-nova-freelook) v1.1, tested live on the Steam version.

Feedback welcome, especially from Steam players and DOSBox-X users: [discussions](https://github.com/skw-1337/terra-nova-plus/discussions) or [issues](https://github.com/skw-1337/terra-nova-plus/issues).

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

## Credits

Made by skw-1337. The game is © its respective owners (Looking Glass Technologies / Night Dive Studios); this tool contains no game data.
The turret, descrambler and infrared fixes are ported from Callemann's [TNova Native](https://github.com/Murplugg/Terra-Nova-SFC-improved) (MIT); the infrared routines are rebuilt at run time from your own copy of the game.
Released under the MIT license, except `src/AweBank.cs` (AWE32 music), whose SoundFont 1 conversion follows [awesfx](https://github.com/tiwai/awesfx) by Takashi Iwai and is under the GPL v2 or later (`GPL-2.0.txt`). `TNPlus.exe` includes that file, so the program as a whole is distributed under the GPL; the source is in the zip and in this repository.
