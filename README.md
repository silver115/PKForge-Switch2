<p align="center"><img src="docs/images/logo-transparent.png" alt="PKForge" width="140" /></p>

# PKForge for Switch 2

[![GPL-3.0 Licensed](https://img.shields.io/badge/license-GPL--3.0-brightgreen.svg?style=flat-square)](LICENSE)

This is the source code of PKForge for Switch 2, a fork of [PKForge](https://github.com/sofianeelhor/PKForge) by
sofianeelhor. PKForge is a Pokémon save editor and bank built on PKHeX.Core. This fork runs it as Switch 2 homebrew
under [kaiHEN](https://github.com/ouncebrew/kaihen), so it edits the Pokémon saves stored on the console itself.

To download the app, see the [releases](https://github.com/silver115/PKForge-Switch2/releases). The
[main page](https://github.com/silver115/PKForge-Switch2) has screenshots, the supported games and how to use it.

Not affiliated with Nintendo, Game Freak, or The Pokémon Company.

> [!WARNING]
> Editing a save can go wrong, and using edited Pokémon online can get your Nintendo Account banned. Back up your
> saves before you edit, and keep edited Pokémon offline.

## Demo

[![PKForge on a Switch 2: Legends: Z-A boxes, the Mystery Gift gallery, a Summary, the Bank and the Poképark](https://raw.githubusercontent.com/silver115/PKForge-Switch2/main/screenshots/demo.gif)](https://github.com/silver115/PKForge-Switch2/releases/download/v0.5.2/PKForge-Switch2-demo.mp4)

The preview above loops a few scenes. Select it to download the full 97-second video, which was recorded on a Switch 2
with the console's Capture button.

## What is in this source

| Folder | What it is |
| --- | --- |
| `src/PKForge.App`, `src/PKForge.Domain`, `src/PKForge.Engine`, `src/PKForge.Infrastructure`, `src/PKForge.AutoMod`, `src/PKForge.Chrome` | PKForge's screens and save engine, shared with the Android app |
| `src/PKForge.MauiLite` | Small stand-ins for the .NET MAUI parts PKForge uses, since MAUI does not run on the Switch 2 |
| `src/PKForge.Switch2.App`, `src/PKForge.Switch2.Platform` | The Switch 2 app: saves on the console, files on the SD card, downloads, input and drawing |
| `switch2/` | The C host, the .NET (Mono) runtime and Skia builds with their patches, the Docker toolchain and the licence texts |
| `external/PKHeX`, `external/PKHeX-Plugins` | PKHeX.Core and the Auto Legality Mod, as git submodules |

Each release names the tag it was built from.

## Building

The app builds in one Docker image. [`switch2/README.md`](switch2/README.md) has the steps, the pinned versions and
the forks it needs. The output is `switch2/host/PKForge.nro`.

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

GPL-3.0 or later, the same as PKForge and PKHeX. See [LICENSE](LICENSE). The licences of the other open-source
software in the app are in [`switch2/licenses`](switch2/licenses).
