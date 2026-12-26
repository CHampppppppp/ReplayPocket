# ReplayPocket [![Total GitHub release downloads](https://img.shields.io/github/downloads/CHampppppppp/ReplayPocket/total?label=downloads&color=009b80)](https://github.com/CHampppppppp/ReplayPocket/releases)

[简体中文](README.md) · **English**

Ever finish a match, try to save your best play, and realize NVIDIA Instant Replay turned itself off again? Give ReplayPocket a try. Just press **Alt + F10** to save the highlight.

ReplayPocket is an alternative to NVIDIA Instant Replay. **Good riddance**, NVIDIA Instant Replay!

![A gamer says NO to NVIDIA Instant Replay and gives ReplayPocket a thumbs-up](docs/banner.webp)

![A gamer blows a feather, unboxes free source code, shields a replay, and presses Alt + F10 to save a clip.](docs/features-en.webp)

**[Download the Windows installer](https://github.com/CHampppppppp/ReplayPocket/releases/latest/download/ReplayPocket-Setup.exe)** · [Release notes](https://github.com/CHampppppppp/ReplayPocket/releases/latest)

## Building from source

Run these commands from the repository root on Windows x64. The build uses the .NET Framework C# compiler included with Windows.

```bat
get-ffmpeg.cmd
build.cmd
```

`build.cmd test` checks language selection, preferences, display selection, PNG resolution and pixels, screenshot fallback, audio clock drift, mixing, blocked writes, segment rotation, and low disk space. It then uses synthetic 1440p60 footage to test encoder recovery, consecutive saves without overlap, save fallback, recovery of the preferred folder, and decoding.

To build the installer, add [NSIS 3](https://nsis.sourceforge.io/) (tested with 3.13) to your PATH or set `MAKENSIS` to the full path of `makensis.exe`. Run `package.cmd` after the build. The installer is written to `dist\ReplayPocket-Setup.exe`. See [setup](setup) for the installer source.

ReplayPocket uses the [MIT license](LICENSE). The installer bundles FFmpeg 9.0.2 as a separate executable under [GPLv3](setup/COPYING.GPLv3). [FFmpeg source](https://ffmpeg.org/releases/ffmpeg-9.0.2.tar.xz) · [Build information](setup/FFmpeg.txt)
