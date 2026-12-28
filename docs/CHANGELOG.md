# Changes, version by version

The download page of each version is under [Releases](https://github.com/skw-1337/terra-nova-plus/releases).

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

1.2.4 recognizes GOG Galaxy's default build (1.08): the launcher tells you to switch to GOG's Beta branch instead of "GAME NOT FOUND" (see **GOG** under [Install](../README.md#install)). It also fixed small bugs found by the new automatic tests.

1.2.3 added **thicker smoke** (FIXES, now called **Reactive smoke**), Ashford shown as Deceased on the Outfit screen, clouds that no longer jump and a drone damage fix (original bugs fixed by Callemann in [TNova Native](https://github.com/Murplugg/Terra-Nova-SFC-improved)), more second key binds, keys released when the game goes to the background, and the **SAVES** button.

1.2.2 fixed a crash at the first key press in a mission, with Attach or the ORIGINAL preset, on a game never launched from TN+ with HD, terrain detail, field of view or 16:9. Since 1.2.1 the launcher shows when a newer version is out (top right, click to open the download page; `update_check = 0` turns it off):

![Update badge in the launcher](v121_update.png)

The 1.2 launcher, with the BEST preset (the default):

![Terra Nova Plus launcher](launcher_v12.png)

- **HD 1280x720**: the 3D is drawn 1280 pixels wide and 1.5 times taller, in true 16:9. It's the new BEST preset and the default for a new install. A small frame counter sits top right (`fps_counter = 0` hides it).
- **Much faster in DOSBox**: a lot of the game's 3D code rewrote itself while running, which DOSBox handles badly. Those spots are fixed, same picture (all of them in 1280x720, most of them in 848x480 since 1.2.11). The default CPU speed is now 1800000. If your PC can't keep up, try HD 848x480 or a lower CPU speed.
- **No more stair steps on far slopes** (1280x720): the distant ground was shaded in blocks along the terrain grid. It's shaded smoothly now.

![Far terrain, 1.1.0 and 1.2](v12_terrain.png)

- **Cockpit cameras in HD** (1280x720): the squadmate, target and drone views in the cockpit are drawn in HD too, with smoother ground.

![Cockpit camera, 1.1.0 and 1.2](v12_cameras.png)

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

![True 16:9](beta5_true169_small.png)

![Field of view](beta5_fov_small.png)

### Keyboard (beta 5)
- The **KEYBOARD** tab lists every command of the game's key card (movement, view, weapons, squad orders, map, drone, system) and the tool's own keys. Click a key, then press the new one, alone or with Alt, Ctrl or Shift: any command can take any key or combination, squad orders without Alt included. A key already used by another command swaps with it. **RESET ALL KEYS** brings back the defaults.
- Keys are shown as printed on the keyboard of the LAYOUT preset you picked (GAME: your Windows keyboard). Shift + move keys (bound) and Ctrl + move or view keys (drone) follow your move and view keys. **Bound (hold)** is that Shift: put it on another key and that key holds Shift for the game; press Shift for it to put it back. Hold one or the other, not both: letting go of the real Shift ends the bound for the game.
- **LAYOUT** presets: GAME (the game's own keys; Centre view comes without a key since F is freelook), QWERTY (also UK, Spanish, Italian, Nordic...), AZERTY, QWERTZ, DVORAK and COLEMAK. The keyboard presets move on W A S D as in today's games, Z Q S D on AZERTY (the game reads key positions): S moves back and X stops, Q / A and D sidestep (strafe) and Z / C turn (W / C on AZERTY): the game has S stop, X back, A / D turn and Z / C sidestep, and the mouse turns with freelook. Look and number keys keep their place; the letter shortcuts follow the letters printed on your keyboard (M map to HUD, P pause, G full-screen, T target, the Alt + letter squad orders...). A letter that lands on a key already used keeps the game's place: on AZERTY, M and the Alt+A / Alt+M orders move; on QWERTZ only the moves change.
- Only during missions: menus and the names you type keep the keyboard as it is. Options (`O`) and Abort mission (`Ctrl+Esc`) stay where they are, and the extended keys (arrows, Page Up...) can't be picked as new keys.
- Noclip moves on your Forward / Stop / Turn keys.
- If your DOSBox already remaps the keyboard (a key map set with `mapperfile`), the two remaps would stack and the keys end up elsewhere. When TN+ starts the game, DOSBox gets a copy of your map with the keyboard keys back in place (gamepad bindings kept). If you start the game yourself, TN+ warns you: pick the GAME layout then.
- **Mouse binds** (green, next to each key): the middle button, the side buttons (4, 5) and the wheel up / down can also press a command or do a tool action (freelook...). Click the green badge, then the mouse button or a wheel notch; `Del` removes it. One mouse input per command, none by default; the left and right buttons stay the game's (fire, lock target). They work with the game in front, during missions; a wheel notch is a short press. With a bind on the middle button, DOSBox no longer releases the mouse on a middle click (game started from the launcher).

![KEYBOARD tab](beta5_keyboard_small.png)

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
