# PKForge for Switch 2

[![GPL-3.0 Licensed](https://img.shields.io/badge/license-GPL--3.0-brightgreen.svg?style=flat-square)](LICENSE)

This is [PKForge](https://github.com/sofianeelhor/PKForge), the Pokémon save editor built on PKHeX.Core, running as
Switch 2 homebrew under kaiHEN. It opens the Pokémon saves stored on the console itself, so there is nothing to export
first, and you edit them with the touch screen or a controller. It saves to Legends: Z-A, Violet, Legends: Arceus and
Let's Go Pikachu, and each of these was read, saved, loaded in the game and restored on a Switch 2 (see the
[games table](#games)). It draws with the console's GPU, so it looks and moves like PKForge on Android: the Poképark
runs at about 100 fps.

> [!WARNING]
> Editing a save can go wrong, and using edited Pokémon online (trades, battles, Pokémon HOME) can get your Nintendo
> Account banned. PKForge refuses to save a Pokémon that PKHeX calls illegal unless you turn on HaX mode, but no save
> editor can promise that an account will never be banned. Back up your saves before you edit, and keep edited Pokémon offline.

## Demo

[![PKForge on a Switch 2: Legends: Z-A boxes, the Mystery Gift gallery, a Summary, the Bank and the Poképark](screenshots/demo.gif)](https://github.com/silver115/PKForge-Switch2/releases/download/v0.5.2/PKForge-Switch2-demo.mp4)

The preview above loops a few scenes. Select it to download the full 97-second video, which was recorded on a Switch 2
with the console's Capture button.

## Screenshots

| | |
| --- | --- |
| ![The Saves list: Legends: Arceus, Legends: Z-A, Let's Go Pikachu and Violet, read from the console](screenshots/saves.png) | ![The Mystery Gift gallery for Legends: Z-A, with Shiny Xerneas marked as received](screenshots/mystery-gift.png) |
| The saves on the console, for every user on it | The Mystery Gift gallery; a check mark means the gift is already in your boxes |
| ![Restore points for a Let's Go Pikachu save](screenshots/restore-points.png) | ![The Poképark, with a Pidgeotto](screenshots/pokepark.png) |
| A restore point before every change | The Poképark |

## Requirements

- A Switch 2 running [kaiHEN](https://github.com/ouncebrew/kaihen), with the homebrew menu (hbmenu). Tested on
  firmware 23.0.1.
- About 230 MB free on the SD card: the app is 205 MB, and its save backups need room too.
- Touch works in handheld mode. Docked mode has not been tested.
- An internet connection is optional. PKForge uses it for [gift updates](#mystery-gifts),
  [Community boxes](#community-boxes), [pictures and the park](#pictures-and-the-park) and the update notice.

## Installation

1. Download `PKForge.nro` from the latest [release](https://github.com/silver115/PKForge-Switch2/releases).
2. Copy it to the `switch` folder on the SD card, with a card reader or over FTP:

```text
sdmc:/switch/PKForge.nro
```

On first launch, PKForge creates `sdmc:/switch/PKForge/` for its settings, restore points, logs and save backups.

## Quick start

1. On the HOME Menu, hold R while you start any game, then pick PKForge in hbmenu.
2. Home lists the Pokémon games that have a save on the console, for every user on it. Tap one to open its boxes.
3. Put the cursor on a Pokémon, press **+** and choose **Edit**. Text fields, such as Nickname, open the console's
   keyboard.
4. Press **B** to leave the editor and choose **Save changes**.
5. To quit, press **+** on Home and choose **Quit PKForge**.

## Saving and backups

PKForge writes nothing if any of these steps fails:

- A restore point is made first. Each save keeps its newest 20, plus any you pin.
- Before the first save of each session, the whole original save is copied to `sdmc:/switch/PKForge/save-backups/`.
  PKForge never deletes these copies.
- The write is refused if the save changed on the console since PKForge opened it, if the new file is a different
  size or does not fit, or if a Pokémon you changed fails PKHeX's legality check. HaX mode in Settings overrides the
  legality check.

After writing, PKForge reads the save back from the console and compares it. If the two differ, it asks you to go back
to the restore point it made.

To undo a save, open the game's boxes, press **Y** (Save data) and choose **Restore points**.

PKForge only opens the saves of the Pokémon games below. kaiHEN gives homebrew full access to the console's storage,
and kaiHEN's own README warns that a bad homebrew can brick a console.

## Music

PKForge plays your own music in the background. Copy MP3, FLAC, WAV or OGG files to `sdmc:/switch/PKForge/music/`
(an album can keep its own subfolder), then open Settings, Look and feel, Music, and choose **Add music files**. Menus,
Home, the boxes, the Bank and Poképark can each have their own music, and it fades from one to the next.

## Files on the SD card

The console has no share sheet and no system file picker, so PKForge uses its own folder. **Export all PKForge data**
(Settings) and other shares are saved to `sdmc:/switch/PKForge/shared/`. To import data, a QR image, an e-Reader card
or a Mystery Gift file, copy it into `sdmc:/switch/PKForge/` first; PKForge then lists it when you pick a file. The save
backups are never offered, and picked files are only read.

## Mystery Gifts

Open a game's boxes, press **Y** and choose **Mystery Gift gallery** to put a gift into the box. A card shows as
received when PKForge gave it out, or when its Pokémon is already in the boxes or party.

The cards come from Project Pokémon's [EventsGallery](https://github.com/projectpokemon/EventsGallery) and the
distribution dates from [PKHeX](https://github.com/kwsch/PKHeX). At each start PKForge asks GitHub for cards and dates
added since its release, so most new gifts need no new version of the app. It sends nothing about you or your saves,
though GitHub sees the console's IP address, as it does for any download. To keep PKForge offline, open Settings,
Editing and safety, and turn off **Gift updates**. Some gifts need new PKHeX code as well, and those come with a later
release.

## Community boxes

On Home, open Events and choose **Community boxes** to browse [RoC's PC](https://github.com/ReignOfComputer/RoCs-PC),
a collection of event Pokémon files sorted by generation, and put the ones you pick into the Bank. PKForge downloads the folders
from GitHub only while you browse them, and sends nothing about you or your saves.

## Pictures and the park

HOME renders (Bank), item pictures and item descriptions (bag) download over the console's own internet connection as
you browse. They download one at a time and stay on the SD card. With no connection, PKForge shows its pixel sprites
and plain item names. There is no 600 MB sprite pack to download on the console. Settings, Look and feel, **Sprite
pictures** explains how pictures download instead.

Brilliant Diamond and Shining Pearl box icons download one icon at a time from the add-on's upstream files. The
Poképark's event pop-ups show animated Showdown sprites, and the park can use the real weather, both over the same
connection.

PKForge also checks the [releases page](https://github.com/silver115/PKForge-Switch2/releases) and tells you when a
newer version is out. It does not install it. You update from the releases page or a homebrew store.

## Games

| Game | Reading | Saving | Restore points |
| --- | --- | --- | --- |
| Legends: Z-A | Tested on a console | Tested on a console: the game loads the edited save | Tested on a console |
| Violet | Tested on a console | Tested on a console: the game loads the edited save | Tested on a console |
| Legends: Arceus | Tested on a console | Tested on a console: the game loads the edited save | Tested on a console |
| Let's Go Pikachu | Tested on a console | Tested on a console: the game loads the edited save | Tested on a console |
| Scarlet, Let's Go Eevee | Same save format as Violet and Let's Go Pikachu | Not yet | Not yet |
| Brilliant Diamond, Shining Pearl | Tested on a PC with test saves | Not yet | Not yet |
| Sword, Shield | Not tested | Not yet | Not yet |

Each console test changed a Pokémon, saved, started the game to check the change was there, then went back to the
restore point PKForge made before saving and checked the game showed the Pokémon as it was.

Writing is switched on for a game only after a console test shows that the game loads a save PKForge wrote. Until
then, saving in that game shows a message instead.

## Controls

| Where | Button | Action |
| --- | --- | --- |
| Home | **A** | Open the selected game |
| Home | **+** | Settings (HaX mode, restore points, quitting) |
| Boxes | D-pad | Move the cursor |
| Boxes | **L** / **R** | Previous or next box |
| Boxes | **A** | Grab or place a Pokémon |
| Boxes | **+** | Menu for the Pokémon under the cursor (Summary, Edit, Move, and more) |
| Boxes | **Y** | Save data, including restore points |
| Boxes | **−** | Select several Pokémon |
| Anywhere | **B** | Back |

## Limitations

- Every screen and tool has been opened without errors, on a PC test build and on a Switch 2.
- Not yet tested on a console: Brilliant Diamond and Shining Pearl box icons, animated park sprites, the park's real
  weather and the update notice.
- If you opened a bag on an older version within the last 20 hours, some item icons can stay blank for up to 20 hours
  after you update. They come back by themselves.
- If the GPU cannot start, PKForge draws on the CPU instead, which is slower and has no page animations.

## Reporting problems

Open an [issue](https://github.com/silver115/PKForge-Switch2/issues) and attach the logs from
`sdmc:/switch/PKForge/logs/`. The logs include your console's account IDs, so look through them before you post them
publicly.

## Source code

The port's source is on the [`source`](https://github.com/silver115/PKForge-Switch2/tree/source) branch, and each
release names the tag it was built from (v0.5.2:
[`switch2-v0.5.2-r2`](https://github.com/silver115/PKForge-Switch2/tree/switch2-v0.5.2-r2)). It is PKForge with the Switch 2
work added in `switch2/`, `src/PKForge.MauiLite/` and `src/PKForge.Switch2.*`. Three PKHeX commits it needs are in
`switch2/patches/pkhex`.
[`switch2/README.md`](https://github.com/silver115/PKForge-Switch2/blob/source/switch2/README.md) explains how to build
it.

## Credits

- [PKForge](https://github.com/sofianeelhor/PKForge) by sofianeelhor: this port runs its screens and engine.
- PKHeX.Core by Kaphotics, through PKForge's fork
  [PKForge-PKHeX](https://github.com/sofianeelhor/PKForge-PKHeX), and
  [PKHeX-Plugins](https://github.com/santacrab2/PKHeX-Plugins) for legality fixes.
- [mono-nx](https://github.com/exelix11/mono-nx) by exelix11, which runs .NET on the console.
- [kaiHEN](https://github.com/ouncebrew/kaihen) and the libounce toolchain by ouncebrew.
- SkiaSharp, which draws every screen, and [OunceVK](https://github.com/ouncebrew/ouncevk) by ouncebrew, which lets
  it draw on the console's GPU.
- [Project Pokémon's EventsGallery](https://github.com/projectpokemon/EventsGallery), for the Mystery Gift cards.
- [Mbed TLS](https://github.com/Mbed-TLS/mbedtls), for the HTTPS of the downloads.
- [RoC's PC](https://github.com/ReignOfComputer/RoCs-PC) by ReignOfComputer, for the Community boxes.
- [libwebp](https://chromium.googlesource.com/webm/libwebp) and [wuffs](https://github.com/google/wuffs), which decode
  the WebP and GIF pictures.

## License

GPL-3.0, the same as PKForge and PKHeX. See [LICENSE](LICENSE). The app also contains other open-source software,
listed with its licences in [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md).
