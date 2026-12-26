![同一位玩家对 NVIDIA 即时回放生气地说 NO，对 ReplayPocket 笑着竖起大拇指说 YES](docs/banner.webp)

# ReplayPocket [![GitHub Releases 累计下载量](https://img.shields.io/github/downloads/CHampppppppp/ReplayPocket/total?label=downloads&color=009b80)](https://github.com/CHampppppppp/ReplayPocket/releases)

**简体中文** · [English](README.en.md)

ReplayPocket 是 NVIDIA 即时回放（Instant Replay）的平替。

我们的宗旨是**轻量无感、开源免费、安全稳定、好用易用**。

![四格漫画中，玩家吹起羽毛、打开免费的源码包、用盾牌守护回放，按 Alt + F10 保存精彩瞬间](docs/features-zh.webp)

打完一局，想存下精彩操作，才发现 N 卡即时回放又自己关了？试试 ReplayPocket，按 **Alt + F10** 就能保存最近的精彩画面，默认最长 5 分钟。

让 N 卡即时回放**见鬼去吧**！

**[下载 Windows 安装程序](https://github.com/CHampppppppp/ReplayPocket/releases/latest/download/ReplayPocket-Setup.exe)** · [版本说明](https://github.com/CHampppppppp/ReplayPocket/releases/latest)


## 开始使用

需要 Windows 10 或更高版本（x64）。安装程序、应用和卸载程序会跟随 Windows 显示语言。选择「中文（简体，中国）」时显示简体中文，其他语言均显示英文。

1. 双击 `ReplayPocket-Setup.exe`，选择是否开机自启，点 **安装并启动**。升级前请先保存需要的回放，再从托盘退出旧版。
2. 托盘图标变绿后，按 **Alt + F10** 保存回放。视频默认在 **视频 → ReplayPocket** 文件夹中。
3. 按 **F9** 拍一张 PNG 截图，或右键托盘图标选择 **拍照**。截图与回放保存在同一个文件夹，原目录不可写时也会自动回退到本机。拍照不会重置回放。

右键托盘图标，打开 **拍照设置**。拍照默认开启，快捷键全局生效，在桌面也能用。关闭 **启用拍照** 会释放快捷键。选择 **拍照快捷键**，按下新按键并回车即可更改。

截图始终使用 **视频设置 → 屏幕** 选中的显示器。默认 **跟随回放** 分辨率。选择 **最高 · 屏幕原生** 后，即使回放设为 720p，也能按屏幕当前的完整分辨率拍照。两种模式都不会更改录像画质。

连续保存回放时只会保存上次成功保存之后的新画面。例如，回放时长设为 5 分钟，先保存一段 5 分钟的回放，3 分钟后再按快捷键，第二段就只有这 3 分钟。如果间隔超过 5 分钟，则只保存最近 5 分钟。录制按约 2 秒的片段分段，保存时会等当前片段录完。

如果移动硬盘掉线、保存目录不可写或磁盘空间不足，ReplayPocket 会用同一批片段在本机的 `%USERPROFILE%\Videos\ReplayPocket`（通常在 C 盘）重试一次。保存成功后，提示会显示实际盘符。右键托盘图标，点 **打开文件夹** 即可找到回放。下次保存仍会优先使用你选的目录。两个位置都保存失败时，尚在回放时长范围内的画面可以重试。

右键托盘图标，在 **视频设置** 中可将回放时长调为 1 到 30 分钟。默认使用屏幕原生分辨率，最高 4K（3840 × 2160）。默认帧率跟随屏幕刷新率，最高 60 FPS。高刷新率屏幕可在 **帧率** 中选择更高的帧率，最高 120 FPS。

ReplayPocket 在后台持续录制屏幕和系统声音。麦克风默认关闭，可在 **音频设置** 中开启。

后续可通过 Windows **设置 → 应用** 卸载，已保存的视频和个人设置会保留。


## 从源码构建

在 Windows x64 上从项目根目录运行以下命令，使用系统自带的 .NET Framework C# 编译器。

```bat
get-ffmpeg.cmd
build.cmd
```

`build.cmd test` 会检查语言选择、设置、屏幕选择、PNG 截图尺寸与像素、截图保存回退、音频时钟漂移、混音、写入阻塞、录制片段轮换和低磁盘空间处理，再用 1440p60 合成画面验证编码器中断恢复、连续保存不重复、保存失败时的自动回退、原目录恢复和视频解码。

生成安装包需要 [NSIS 3](https://nsis.sourceforge.io/)（已用 3.13 验证）。将 `makensis.exe` 加入 PATH 或将环境变量 `MAKENSIS` 指向该文件。在构建完成后运行 `package.cmd`，输出为 `dist\ReplayPocket-Setup.exe`。安装器源码位于 [setup](setup)。

ReplayPocket 使用 [MIT 许可](LICENSE)。安装包中的 FFmpeg 9.0.2 为独立程序，使用 [GPLv3](setup/COPYING.GPLv3)。[FFmpeg 源码](https://ffmpeg.org/releases/ffmpeg-9.0.2.tar.xz) · [构建信息](setup/FFmpeg.txt)
