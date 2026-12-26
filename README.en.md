![A gamer says NO to NVIDIA Instant Replay and gives ReplayPocket a thumbs-up](docs/banner.webp)

# ReplayPocket [![Total GitHub release downloads](https://img.shields.io/github/downloads/CHampppppppp/ReplayPocket/total?label=downloads&color=009b80)](https://github.com/CHampppppppp/ReplayPocket/releases)

[简体中文](README.md) · **English**

ReplayPocket is an alternative to NVIDIA Instant Replay.

Our goal is to keep ReplayPocket **lightweight and unobtrusive**, **free and open source**, **secure and reliable**, and **practical and easy to use**.

![A gamer blows a feather, unboxes free source code, shields a replay, and presses Alt + F10 to save a clip.](docs/features-en.webp)

Ever hit the save shortcut after a great play, only to find that Instant Replay had turned itself off again? With ReplayPocket, press **Alt + F10** to save up to 5 minutes of recent footage by default.

**Good riddance**, NVIDIA Instant Replay!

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
