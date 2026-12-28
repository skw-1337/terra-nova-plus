# Terra Nova Plus

[![download](https://img.shields.io/github/v/release/skw-1337/terra-nova-plus?label=download&color=00aabb)](https://github.com/skw-1337/terra-nova-plus/releases/latest)
[![downloads](https://img.shields.io/github/downloads/skw-1337/terra-nova-plus/total?label=downloads)](https://github.com/skw-1337/terra-nova-plus/releases)
[![CI](https://github.com/skw-1337/terra-nova-plus/actions/workflows/stable.yml/badge.svg?branch=main)](https://github.com/skw-1337/terra-nova-plus/actions/workflows/stable.yml)
[![license](https://img.shields.io/github/license/skw-1337/terra-nova-plus)](LICENSE)

**Play *Terra Nova: Strike Force Centauri* (Looking Glass, 1996) in HD, with mouse look and modern keys.** It's still the original game, running in DOSBox. You need your own copy, from Steam or GOG, in English or French.

> Screenshots and menus on this page show the [1.2.13 beta](https://github.com/skw-1337/terra-nova-plus/releases/tag/v1.2.13-beta.2). The new launcher and the reactive smoke are only in the beta for now.

![The game in 1280x720](docs/game_hd.jpg)

## What you get

- **HD 1280x720 in true 16:9**, or 848x480 and 640x400 for older PCs
- **Mouse look**: you aim where you look
- **Your own keys**: WASD, ZQSD or anything else, mouse buttons included
- **More to see**: smoother ground, trees and buildings drawn further away, wider field of view
- **Fixes**: shots that missed moving targets, walking speed tied to the frame rate, freezes and crashes
- **Reactive smoke** (optional): thick clouds that hide you, and shots open holes in them
- **Better music**: Roland, Sound Blaster FM, or AWE32 if you have its ROM

Every option can be turned off, and the **Original** preset gives you the 1996 picture back.

## Before and after

![320x400 and HD 1280x720](docs/compare_hd.jpg)

![The ground, before and after](docs/compare_terrain.jpg)

![The smoke, before and after](docs/compare_smoke.jpg)

## Install

1. Download the zip from the [Releases](https://github.com/skw-1337/terra-nova-plus/releases) page and unzip it anywhere.
2. Run `TNPlus.exe`. It finds your Steam or GOG game by itself.
3. Click **PLAY**.

![The launcher](docs/launcher_v1213.png)

**On GOG:** Galaxy installs an old version of the game that doesn't work with Terra Nova Plus. In GOG Galaxy, click the gear next to **Play**, then **Manage installation** > **Configure...** > **Beta channels**, and pick **Beta**.

**To update:** put the new `TNPlus.exe` over the old one. Your settings and saves stay.

## Keys in a mission

| Key | What it does |
|---|---|
| `F` | Mouse look on / off |
| `J` | View distance, near / far |
| `U` | Noclip, if you turned it on in Settings |

You can change them, and all the game's own keys, on the **Controls** page.

## Something wrong?

- **The game is slow:** pick the **Light** preset on the Display page.
- **The game isn't found:** click **Change** and show its folder.
- **Your antivirus complains:** it's a false alarm. Terra Nova Plus changes the game's memory while you play, like a game trainer does. The full source is here, you can build it yourself.
- **Before an online game with an anti-cheat:** close Terra Nova and Terra Nova Plus.
- **Anything else:** open an [issue](https://github.com/skw-1337/terra-nova-plus/issues). **Report a bug** in Settings prepares the text for you.

Your saves are copied before each game, in the `save backups` folder. The game files it changes are kept too, as `*.tnplus-original`.

## Want more?

[**Terra Nova Uplink**](https://github.com/skw-1337/terra-nova-uplink) redraws the game in modern 3D, with co-op for two players.

## For the curious

- [What changed in each version](docs/CHANGELOG.md)
- [Every setting of `TNPlus.ini`](docs/SETTINGS.md)
- [How it works, and how to build it](docs/TECHNICAL.md)
- [Modding notes](modding/): addresses, patches and bugs of the 1996 game

## Thanks

- **zjorz**, for the ideas and all the feedback on TTLG, AWE32 music included
- **Callemann**, for [TNova Native](https://github.com/Murplugg/Terra-Nova-SFC-improved) (MIT): the turret, descrambler, infrared, drone damage and Ashford fixes come from there
- **rfnagel** and **ripsaw8080**, for the reversed stereo fix
- **trevorbonas**, **MinnieTheMoocher** and **Dabaman**, for reporting bugs
- **Takashi Iwai**, for [awesfx](https://github.com/tiwai/awesfx), which the AWE32 music conversion is based on
- the [DOSBox Staging](https://www.dosbox-staging.org) team

## Credits

Made by skw-1337, with the help of Claude Code (an AI coding tool) for the reverse engineering and the code.

The game belongs to its owners (Looking Glass Technologies / Night Dive Studios). No game files are included.

MIT license, except `src/AweBank.cs` (AWE32 music), which follows [awesfx](https://github.com/tiwai/awesfx) by Takashi Iwai and is under the GPL v2 or later. `TNPlus.exe` includes it, so the program as a whole is under the GPL.
