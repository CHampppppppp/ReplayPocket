![同一位玩家对 NVIDIA 即时回放生气地说 NO，对 ReplayPocket 笑着竖起大拇指说 YES](docs/banner.webp)

# ReplayPocket [![GitHub Releases 累计下载量](https://img.shields.io/github/downloads/CHampppppppp/ReplayPocket/total?label=downloads&color=009b80)](https://github.com/CHampppppppp/ReplayPocket/releases)

**简体中文** · [English](README.en.md)

ReplayPocket 是 NVIDIA 即时回放（Instant Replay）的平替。

我们的宗旨是**轻量无感、开源免费、安全稳定、好用易用**。

![四格漫画中，玩家吹起羽毛、打开免费的源码包、用盾牌守护回放，按 Alt + F10 保存精彩瞬间](docs/features-zh.webp)

打完一局，想存下精彩操作，才发现 N 卡即时回放又自己关了？试试 ReplayPocket，按 **Alt + F10** 就能保存最近的精彩画面，默认最长 5 分钟。

让 N 卡即时回放**见鬼去吧**！

**[下载 Windows 安装程序](https://github.com/CHampppppppp/ReplayPocket/releases/latest/download/ReplayPocket-Setup.exe)** · [版本说明](https://github.com/CHampppppppp/ReplayPocket/releases/latest)


## 从源码构建

在 Windows x64 上从项目根目录运行以下命令，使用系统自带的 .NET Framework C# 编译器。

```bat
get-ffmpeg.cmd
build.cmd
```

`build.cmd test` 会检查语言选择、设置、屏幕选择、PNG 截图尺寸与像素、截图保存回退、音频时钟漂移、混音、写入阻塞、录制片段轮换和低磁盘空间处理，再用 1440p60 合成画面验证编码器中断恢复、连续保存不重复、保存失败时的自动回退、原目录恢复和视频解码。

生成安装包需要 [NSIS 3](https://nsis.sourceforge.io/)（已用 3.13 验证）。将 `makensis.exe` 加入 PATH 或将环境变量 `MAKENSIS` 指向该文件。在构建完成后运行 `package.cmd`，输出为 `dist\ReplayPocket-Setup.exe`。安装器源码位于 [setup](setup)。

ReplayPocket 使用 [MIT 许可](LICENSE)。安装包中的 FFmpeg 9.0.2 为独立程序，使用 [GPLv3](setup/COPYING.GPLv3)。[FFmpeg 源码](https://ffmpeg.org/releases/ffmpeg-9.0.2.tar.xz) · [构建信息](setup/FFmpeg.txt)
