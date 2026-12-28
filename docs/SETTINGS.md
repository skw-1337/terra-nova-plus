# Settings (`TNPlus.ini`)

The launcher writes this file next to `TNPlus.exe`. You never have to open it, but every setting is here. This list is for 1.2.13 beta 2.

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

## Tips

- **Freelook** switches off by itself in the options screen (`O`), with `Esc` and when the mission ends; press `F` again when you are back. Switch it off to click the cockpit buttons with the mouse.
- **Noclip**: land before switching it off — switching it off in mid-air means a free fall.
- **Widescreen STRETCHED** is anamorphic: the engine draws 320 pixels across, so the cockpit and the menus are stretched a little; the 3D keeps correct proportions. **TRUE** needs HD and the game started from the launcher. The cockpit and HUD are stretched like in STRETCHED (`wide_hud = 0` keeps them at their own proportions in the middle, with black above and below the 3D on the sides), the menus and briefings keep their proportions with black on the sides (`wide_menus = 1` stretches them), and the mouse is captured when you click in the window (DOSBox releases it with its usual key).
- Keys are **physical key positions**: `F`, `U`, `J` are the same keys on QWERTY and AZERTY. To change one, click it on the Controls page and press the new key (`Esc` cancels), or edit `TNPlus.ini`. Freelook is on `F`, so the game's own `F` (Centre view) comes without a key: give it one on the Controls page if you use it. Settings made before keep their keys (freelook on `Y`, previous target on `K`).
