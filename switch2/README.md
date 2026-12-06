# PKForge for Switch 2

The Nintendo Switch 2 port of PKForge: the C host (`host/`), the shared C code (`pkfhost/`), the Mono runtime build and
patches (`runtime/`), the Skia build and patches (`skia/`), the PKHeX patches (`patches/pkhex/`), the Docker toolchain
(`toolchain/`) and the licence texts (`licenses/`). The app itself is the C# project in `app/PKForge.Switch2`.

## Build

Everything builds in one Docker image, `switch2/toolchain/Dockerfile`. On Linux, or under Ubuntu 24.04 in WSL2:

```sh
cd <your path>/pkforge
git submodule update --init external/PKHeX external/PKHeX-Plugins
git -C external/PKHeX am --keep-cr ../../switch2/patches/pkhex/*.patch
docker build -t pkforge-switch2 switch2/toolchain
switch2/toolchain/run.sh <command>      # runs <command> in the image, in the repo root
```

`run.sh` mounts the repo at `/work/pkforge` and `~/pkforge-deps` at `/deps`. The Mono and Skia sources go in
`~/pkforge-deps`, at the versions in the tables below, because they need a case-sensitive filesystem.

In the image:

- `sh switch2/runtime/build-mono.sh` builds the Mono fork, with `PKF_RUNTIME_TFM=net10.0 PKF_RUNTIME_DIR=/deps/dotnet_runtime10`.
- `sh switch2/skia/build-libskiasharp.sh` builds `libSkiaSharp.a` into `/deps/skia/out/libnx/switch/`.
- `sh switch2/host/build.sh aot` builds `switch2/host/PKForge.nro` in full AOT. Without `aot`, it builds with the Mono
  interpreter.

## Install

Copy `PKForge.nro` to `sdmc:/switch/` on the SD card. Hold R while starting any game, then pick PKForge in hbmenu.

## Pins

| What | Version |
|---|---|
| Base image | `devkitpro/devkita64:20260219` |
| ounce-devkit | `5e957599bd498643d82e5470aec80da67a12685d` |
| mono-nx | `285b277de16711344126cd90c2a21cfbd0d5d714` |
| exelix11/dotnet_runtime `libnx` | `289cdaa5d288809891e3e2fbac82cd6e0cdcfcd7` |
| PKForge | `c1d12b6d1b0239e57ead0c1e1add1432d24f7e3a` |
| PKHeX / PKHeX-Plugins | `0ef324a7` / `8e80759a` |
| SkiaSharp | `3.116.1` |

The fork branches, with their patches in `runtime/patches/`:

| Fork | Branch | Head | Patches |
|---|---|---|---|
| PKForge-PKHeX `0ef324a7` (the `external/PKHeX` submodule) | | | `../patches/pkhex/`: three kwsch/PKHeX commits for Legends: Z-A's gifts. Before building: `git -C external/PKHeX am --keep-cr ../../switch2/patches/pkhex/*.patch` |
| dotnet/runtime `v10.0.15` + exelix11's port | `ounce-net10` (.NET 10, in use) | `c463b03b3478a426b4da6cb4f8a94dcd4df66029` | `net10/`: the whole series, `git am` onto `v10.0.15` (exelix11's 15 port commits, then ours) |
| mono/skia (SkiaSharp 3.116.1's pin `c16e913577`) | `ounce` | `12d207e609838769e5a0fcd562d6f34bb051cddd` | `../../skia/patches/skia-*`: no mmap, no dynamic loader, a WebP stub, the Switch font manager |
| Skia's zlib (DEPS `3ca9f16`) | `ounce` | `450b5ad14ef8398b0e0983f454a6c0b83d826c68` | `../../skia/patches/zlib-0001`: static ARM CPU features |
| exelix11/dotnet_runtime | `ounce` (.NET 9) | `b1ad8058a512d1b7eeb6b5b054904fdf906ab5e6` | 0001 libounce target, 0002 Release sockets build, 0003 kaiHEN staged JIT, 0004 POSIX TLS destructors |
| exelix11/mono-nx | `ounce` | `aa693e66c57206a8f775c33f68dff9147c2b6c4d` | 0001 unbuffered file log |

## Licences

PKForge is GPL-3.0 (`LICENSE` at the repository root). The licences of the libraries in the app are in `licenses/`,
and the build copies them into the `.nro`.
