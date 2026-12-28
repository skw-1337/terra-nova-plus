# Tools

The Python scripts that generate the machine code in `src/` (each C# payload says which one made it). Comments are in French.

- `hd_mod.py`: the HD mode (640x400, and true 16:9 at 848x480 with `--wide`). `python hd_mod.py export [--en] [--wide]` writes `src/HdPayload*.cs`; without `export` it injects into a running game (through `tnre.py`).
- `box_fix.py`: the game's question boxes and its pause shown in HD during a mission. Included by `hd_mod.py` and `hd720.py`, `test` runs it in unicorn in the three HD sizes of both games.
- `port_en.py`, `port_en.json`: the French to English address table used by `hd_mod.py --en`. The table is included. Rebuilding it needs RAM snapshots of both games (`tnre.py snap`) and a disassembly, which aren't shipped.
- `le.py`: reads the LE executable (`__FF.EXE`) and maps it to the emulated RAM.
- `kb_cave.py`: the key remapping routine (KEYBOARD tab). Assembles it, tests it in unicorn, writes `kb_cave.json`.
- `strips_cave.py`: extra terrain strips outside the game's 3 octants (edge objects, wider field of view). Prints the `EDGE_CAVES` array of `src/TNPlus.cs`.
- `turret_fix.py`: shots through turrets (Callemann's three fixes, ported). Writes `src/TNPlusTurret.cs`, `test` checks the cylinder code in unicorn.
- `descrambler_fix.py`: descrambler text at the original pace. Writes `src/TNPlusDescrambler.cs`, `test` runs it in unicorn at several frame rates.
- `native_fixes.py`: original bugs fixed in place: clouds, drone damage, stereo sounds without a free slot, the pause lost after a No, the armour that comes back and what the jets burn by the clock (with the ini's `jets`; the armour alone with `armour_back`, off by default). Writes `src/TNPlusNative.cs`, `test` runs the last three in unicorn.
- `ir_fix.py`: infrared terrain routines without self-modifying code (Callemann's edits). Needs two memory images taken at the main menu (English and French game); writes `src/TNPlusIr.cs`, which holds no game code: TN+ rebuilds the routines from the player's own memory.
- `view_fix.py`: the same for the two per-column routines of the normal view. Same images, writes `src/TNPlusView.cs`.
- `column_fix.py`: no more freeze when the ground is seen from high up (an original bug: a sum past 2^31 in the distant ground), in place. Writes `src/TNPlusColumn.cs`, `test` runs the code of both games in unicorn, from memory images.
- `filler_fix.py`: polygon filler without rewritten opcodes (pixel loop cave, edge roundings). Same images, writes `src/TNPlusFiller.cs`.
- `pages_test.py`: runs the 1280x720 presentation module of `hd720.py` (pictures shown whole, in pages) in unicorn against a made-up VGA, clock and VESA: the page it copies is never the one being shown, and every page it shows matches the composed picture.
- `walks_fast.py`: the two walks over the near ground's cells and the outline test in every display but 1280x720, from the source of `ground_fast.py`;
  `python walks_fast.py cs` writes `src/TNPlusWalks.cs`.
- `strips_fast.py`: the cells and corners of the near ground, written over the game's own spans at the menu; `python
  strips_fast.py cs` writes `src/TNPlusStrips.cs`. The game's code is only known by its SHA-256.
- `fps_counter.py`: the small frame counter where the 1280x720 code is not: HD 640x400 and 848x480 (included by `hd_mod.py`), and 320x400 / 320x200 without the HD; `python fps_counter.py cs` writes `src/TNPlusCounter.cs`, `fps_counter_test.py` runs it in unicorn.
- `low_screen.py`: the speed fixes on the game's own 320x400 screen, without the HD: the call that copies them into the game's code and the places of the rebuilt routines. Writes `src/TNPlusLow.cs`.
- `ground_fast.py`: for `steady_ground` in 1280x720, our own drawer of the ground's triangles and our own test of the line of the near ground, in place of the game's; `python ground_fast.py cs` writes `src/TNPlusGround.cs`. Ours only: the addresses are read in the player's game.
- `hills_fast.py`: the walk over the far hills, written again, the same in every display (used by `hd720.py` and `hd_mod.py`). It knows the game's routines by their SHA-256; `python hills_fast.py EN_IMAGE FR_IMAGE` checks them.
- `sprite_fast.py`: the loops that draw trees, soldiers and see-through sprites, a few points at a time, the same in every display (used by `hd720.py`, `hd_mod.py` and `speed_wide.py`). `python sprite_fast.py EN_IMAGE FR_IMAGE test` compares them with the game's in unicorn.
- `ground_check.py`: that drawer alone in an emulator (needs `unicorn`, no game), on random and extreme triangles: reads and writes out of place, divisions, registers, points outside.
- `smoke_cloud.py`: the drawing of a smoke grenade's cloud (`thick_smoke`): puffs added up at points a few pixels apart, smooth between them, each pixel mixed with what is behind it (`blend`; the table of colours is made by `src/TNPlusBlend.cs`), in code and a record the game never uses. Its look is set at the top of the file; what it stops (looks and shots, for that cloud only), at `COVER`; the holes that shots and explosions open in it, at `HOLE`; how it keeps its particles when the engine runs out of them, at `POOL`. Writes `src/TNPlusSmoke.cs`.
- `nodraw.py`: for Terra Nova Uplink, the 3D view worked out as always but without its pixels while nobody can see it (ini `unseen = 2`, off by default), and a shot's streak and trail as long in the short turns this gives as in turns of 16 ms. Writes `src/TNPlusNoDraw.cs`; `nodraw_test.py` runs it in unicorn in both games.
- `unseen_test.py`: the same for the window alone (`unseen = 1`, in `hd_mod.py`): nothing written to it while nobody looks, all of it with the first picture somebody can see.
- `sky_pictures_fix.py`: the Earth and the moon held in the sky with the land and the stars, in place. `cs` writes `src/TNPlusSkyPictures.cs`; `sky_pictures_test.py` runs it in unicorn in the four displays of both games.
- `brackets_fix.py`: the brackets of the squad that vanished in front of many buildings and trees, the list they come from being full of trees. `cs` writes `src/TNPlusBrackets.cs`, `test` runs it in unicorn in both games, with up to 1200 units (and side by side with the game's own routine, given two memory images).
- `rain_fix.py`: the rain and the snow in HD as large as at 320x400, over the whole picture, and in infrared. `cs` writes `src/TNPlusRain.cs`, `test` runs it in unicorn in every HD size of both games.
- `jets_test.py`: the jump jets by the clock (ini `jets`, off by default): how often they push at every length of the game's turn.
- `menu_wide.py`: true 16:9, the 640x480 screens (menus, briefings, their videos) centred in DOSBox's 848x480 mode. Writes `src/TNPlusMenu.cs`, `test` runs the routine in unicorn against a made-up driver.
- `tnre.py`: reads and writes DOSBox Staging's emulated RAM, sends keys, captures the window. Used for live tests.

Python 3 with `pip install keystone-engine numpy pillow psutil`, plus `unicorn` for the kb_cave tests and `capstone` for `port_en.py` / `le.py`.
