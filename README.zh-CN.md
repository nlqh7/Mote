<div align="center">

# Mote 微灵

**一只在桌面陪你移动、玩耍的小猫。**

[![发行版本](https://img.shields.io/github/v/release/nlqh7/Mote?style=flat-square&color=30363d)](https://github.com/nlqh7/Mote/releases)
[![平台](https://img.shields.io/badge/platform-Windows%20x64-30363d?style=flat-square)](https://github.com/nlqh7/Mote/releases)

[English](README.md) · **简体中文** · [日本語](README.ja.md)

<p><img src="assets/mote-desktop-demo.gif" alt="真实桌面中小猫随鼠标操作的演示" width="520"></p>

<p><a href="https://github.com/nlqh7/Mote/releases/download/v0.6.0/Mote-Desktop-0.6.0-win-x64.zip"><img src="https://img.shields.io/badge/%E7%9B%B4%E6%8E%A5%E4%B8%8B%E8%BD%BD-Windows%20x64-238636?style=for-the-badge&logo=windows&logoColor=white" alt="直接下载 Windows 安装 ZIP" height="42"></a></p>

Windows x64 · ZIP 约 47.8 MiB · 安装预览版，请先阅读下方安装说明。

[直接下载 Windows 安装 ZIP](https://github.com/nlqh7/Mote/releases/download/v0.6.0/Mote-Desktop-0.6.0-win-x64.zip) · [版本记录](https://github.com/nlqh7/Mote/releases/tag/v0.6.0)

**网页试玩：** [打开 Mote 试玩网页](https://nlqh.online/mote/#play)

</div>

## 关于 Mote

Mote 是受到 [Bitan 的 Cat Cursor](https://www.catcursor.space/) 启发后独立实现的非官方复刻项目，以还原交互体验为目标，而非反编译原版桌面程序或直接移植其源码。我们的渲染、动作与输入实现存在差异，并对桌面性能和部分交互做了自己的优化；目前不宣称与原版完全等同。

喜欢这个创意的话，欢迎 [购买正版 Cat Cursor，支持原作者](https://www.catcursor.space/)！Mote 与 Bitan 无官方关联。

## Windows 桌面版

[v0.6.0 发行与更新日志](https://github.com/nlqh7/Mote/releases/tag/v0.6.0) · Windows x64 · ZIP 约 47.8 MiB

本版为安装预览版，不是免安装版，也未完成独立安全审核。发布版本列出的功能：

- 跟随指针，响应点击、滚轮、拖动与甩动。
- 托盘可调整猫咪、红点、原鼠标显示、角色、毛色、大小、暂停与退出。
- 游戏检测自动暂停陪伴效果，拖动或点击任务栏音量滑块、按音量键或静音键，触发带声音的喵叫（本地合成喵叫声 + MEOW 气泡，响度随当前系统音量，可在托盘「角色 → 喵叫声音」开关）。
- 内置 Node.js 与 Skia 运行组件，无需额外安装开发环境。

**安装前请注意：** 当前安装器需要管理员权限，会将项目自签名证书导入计算机级受信任根证书和发布者证书库；默认创建开机启动快捷方式并隐藏原鼠标。自签名不等同于公开可信的数字签名，不要绕过 Windows 安全警告。目前尚未在独立干净的 Windows 10/11 机器上完成安装与异常恢复验证。不确定时，建议先试玩网页版，等待低权限版本。

包内附有卸载脚本。应急暂停快捷键为 `Ctrl + Alt + Shift + M`，程序包含光标恢复守护机制，但还不能保证所有异常情况都能恢复。

压缩包校验：[SHA-256 校验文件](https://github.com/nlqh7/Mote/releases/download/v0.6.0/Mote-Desktop-0.6.0-win-x64.zip.sha256)。

## 反馈

遇到问题，请在 [Issues](https://github.com/nlqh7/Mote/issues) 提供系统版本、缩放比例及复现步骤。喜欢的话，也欢迎点一颗 Star。

## 源码与许可证

网页端和 Windows 桌面端源码、构建脚本与测试现按 [GPL-3.0](LICENSE) 开放。参见[源码与开发说明](SOURCE.md)、[Windows 构建说明](desktop/README.md)和[第三方资源声明](THIRD-PARTY-NOTICES.md)。实验性 SoftStep 网格数据未随源码分发，标准 05 渲染仍可使用；已发布的安装预览包保持原样。

© 2026 NLQH.
