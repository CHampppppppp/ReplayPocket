![同一位玩家对 NVIDIA 即时回放生气地说 NO，对 ReplayPocket 笑着竖起大拇指说 YES](docs/banner.webp)

# ReplayPocket [![GitHub Releases 累计下载量](https://img.shields.io/github/downloads/CHampppppppp/ReplayPocket/total?label=downloads&color=009b80)](https://github.com/CHampppppppp/ReplayPocket/releases)

NVIDIA（N 卡）即时回放的免费开源平替。

打完一局，想存下精彩操作，才发现 N 卡录制又自己关了？试试 ReplayPocket，按 **Alt + F10** 就能保存最近 5 分钟的回放，时长可调。

ReplayPocket 默认按屏幕原生分辨率和刷新率录制，最高支持 4K（3840 × 2160）和 120 FPS。

让 N 卡录制**见鬼去吧**！

**[下载 Windows 安装程序](https://github.com/CHampppppppp/ReplayPocket/releases/latest/download/ReplayPocket-Setup.exe)** · [版本说明](https://github.com/CHampppppppp/ReplayPocket/releases/latest)


## 开始使用

1. 双击 `ReplayPocket-Setup.exe`，选择是否开机自启，点 **安装并启动**。
2. 托盘图标变绿后，按 **Alt + F10** 保存回放。视频默认在 **视频 → ReplayPocket** 文件夹中。

后续可通过 Windows **设置 → 应用** 卸载，已保存的视频和个人设置会保留。


## 从源码构建

在 Windows x64 上从项目根目录运行以下命令，使用系统自带的 .NET Framework C# 编译器。

```bat
get-ffmpeg.cmd
build.cmd
```

`build.cmd test` 会检查设置、屏幕选择、音频时钟漂移、混音、写入阻塞、录制片段轮换和低磁盘空间处理，再用 1440p60 合成画面验证编码器中断恢复、保存与解码。

生成安装包需要 [NSIS 3](https://nsis.sourceforge.io/)（已用 3.13 验证）。将 `makensis.exe` 加入 PATH 或将环境变量 `MAKENSIS` 指向该文件。在构建完成后运行 `package.cmd`，输出为 `dist\ReplayPocket-Setup.exe`。安装器源码位于 [setup](setup)。

ReplayPocket 使用 [MIT 许可](LICENSE)。安装包中的 FFmpeg 9.0.2 为独立程序，使用 [GPLv3](setup/COPYING.GPLv3)。[FFmpeg 源码](https://ffmpeg.org/releases/ffmpeg-9.0.2.tar.xz) · [构建信息](setup/FFmpeg.txt)
