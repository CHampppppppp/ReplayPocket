![A gamer says NO to NVIDIA Instant Replay and gives ReplayPocket a thumbs-up](docs/banner.webp)

# ReplayPocket [![Total GitHub release downloads](https://img.shields.io/github/downloads/CHampppppppp/ReplayPocket/total?label=downloads&color=009b80)](https://github.com/CHampppppppp/ReplayPocket/releases)

[简体中文](README.md) · **English**

ReplayPocket is an alternative to NVIDIA Instant Replay.

Our goal is to keep ReplayPocket **lightweight and unobtrusive**, **free and open source**, **secure and reliable**, and **practical and easy to use**.

![A gamer blows a feather, unboxes free source code, shields a replay, and presses Alt + F10 to save a clip.](docs/features-en.webp)

Ever hit the save shortcut after a great play, only to find that Instant Replay had turned itself off again? With ReplayPocket, press **Alt + F10** to save up to 5 minutes of recent footage by default.

**Good riddance**, NVIDIA Instant Replay!

**[Download the Windows installer](https://github.com/CHampppppppp/ReplayPocket/releases/latest/download/ReplayPocket-Setup.exe)** · [Release notes](https://github.com/CHampppppppp/ReplayPocket/releases/latest)

## Getting started

Requires Windows 10 or later (x64). The installer, app, and uninstaller use Simplified Chinese when your Windows display language is Chinese (Simplified, China). All other display languages use English.

1. Run `ReplayPocket-Setup.exe`, choose whether to start ReplayPocket when you sign in, and click **Install and launch**. If you're upgrading, save any replays you want to keep and exit the old version from the system tray first.
2. When the tray icon turns green, press **Alt + F10** to save a replay. By default, clips go to **Videos → ReplayPocket**.
3. Press **F9** or choose **Take screenshot** from the tray menu to save a PNG. Screenshots use the same folder and local fallback as replays. Taking a screenshot leaves the replay buffer intact.

Right-click the tray icon and open **Screenshot settings**. The shortcut is global and enabled by default, including on the desktop. Turn off **Enable screenshots** to release the key. To change it, select **Screenshot shortcut**, press a new key and hit Enter.

Screenshots use the display selected in **Video settings → Display**. **Match replay** uses the video resolution by default. Choose **Highest · Native** to capture the full current display resolution even when recording at 720p. Neither mode changes video quality.

Consecutive clips only include footage recorded since the last successful save. With a 5-minute limit, save a full clip and press the shortcut again 3 minutes later. The second clip contains just those 3 minutes. Wait longer than 5 minutes and you get the most recent 5 minutes. ReplayPocket waits for the current segment to finish, so clip boundaries fall roughly every 2 seconds.

If a drive disconnects, a folder becomes unwritable, or the disk fills up, ReplayPocket retries the same clip once in `%USERPROFILE%\Videos\ReplayPocket` (usually on C:). The notification shows the drive used for the retry. Right-click the tray icon and choose **Open folder** to find the clip. Your next save still tries your chosen folder first. If both attempts fail, you can retry while the footage is still in the replay buffer.

Right-click the tray icon and open **Video settings** to set **Replay length** from 1 to 30 minutes. ReplayPocket uses your display’s native resolution up to 4K (3840 × 2160). By default, it follows your refresh rate up to 60 FPS. On high-refresh-rate displays, you can select up to 120 FPS under **Frame rate**.

ReplayPocket continuously records your screen and system audio in the background. The microphone is off by default. You can turn it on in **Audio settings**.

To uninstall, go to **Settings → Apps** in Windows. Your saved clips and preferences are kept.

## Building from source

Run these commands from the repository root on Windows x64. The build uses the .NET Framework C# compiler included with Windows.

```bat
get-ffmpeg.cmd
build.cmd
```

`build.cmd test` checks language selection, preferences, display selection, PNG resolution and pixels, screenshot fallback, audio clock drift, mixing, blocked writes, segment rotation, and low disk space. It then uses synthetic 1440p60 footage to test encoder recovery, consecutive saves without overlap, save fallback, recovery of the preferred folder, and decoding.

To build the installer, add [NSIS 3](https://nsis.sourceforge.io/) (tested with 3.13) to your PATH or set `MAKENSIS` to the full path of `makensis.exe`. Run `package.cmd` after the build. The installer is written to `dist\ReplayPocket-Setup.exe`. See [setup](setup) for the installer source.

ReplayPocket uses the [MIT license](LICENSE). The installer bundles FFmpeg 9.0.2 as a separate executable under [GPLv3](setup/COPYING.GPLv3). [FFmpeg source](https://ffmpeg.org/releases/ffmpeg-9.0.2.tar.xz) · [Build information](setup/FFmpeg.txt)
