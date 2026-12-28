# Mote

A small, playful cursor companion, built around real-time motion and interaction.

**[网页直接体验 Web Playground →](https://nlqh.online/mote/#play)**

---

## 下载 Windows 桌面版（可直接运行）

不需要安装 Node.js 或任何开发环境，包内已自带运行所需环境。

### **[点击直接下载 Mote Windows 版（zip，约 48 MB）→](https://github.com/nlqh7/Mote/releases/latest/download/Mote-Desktop-0.6.0-win-x64.zip)**

- 全部版本与更新日志：[GitHub Releases](https://github.com/nlqh7/Mote/releases)
- 当前版本：**v0.6.0**（Windows 10 / 11 64 位，推荐 Windows 11）
- 压缩包 SHA256：`6d69ee21d034d43dcf7b7ca31bf7cede61a2938b595b8408e3324b7b889dff9a`（Release 附件中另附 `.sha256` 文件）

### 安装方法

1. **先把整个 zip 完整解压到一个文件夹**（不要直接在压缩软件窗口里双击运行）。
2. 双击文件夹里的 **`安装 Mote.cmd`**。
3. Windows 弹出一次用户账户控制（UAC）提示，点 **「是」**。
   - 安装完成后猫咪会立刻出现在桌面上，并创建桌面、开始菜单快捷方式（默认也开启开机启动）。
   - 压过 Win11 开始菜单需要程序位于 `C:\Program Files\Mote`、带有受信任的代码签名并通过 ShellExecute 启动，这些安装脚本都会自动处理好。
   - 安装器会自动信任随包的 `Mote-CodeSign.cer`（**只含公钥的签名证书**）。
   - 若出现蓝色 SmartScreen「Windows 已保护你的电脑」提示：本软件使用项目自签发布证书（非付费商业 CA 证书），点 **「更多信息」→「仍要运行」** 即可。

### 默认交互与游戏保护

- **默认模式**：「猫咪 + 红点」，系统原生鼠标默认隐藏（猫咪和红点充当指针；红点被猫遮住或猫休息时自动淡出）。
- **托盘图标右键菜单**（白底圆角中文菜单）可切换：猫咪 / 猫咪+红点 / 仅红点、**「显示原鼠标」**（勾选即恢复系统箭头并关闭红点）、角色（Ink / SoftStep）、毛色、大小、系统面板跟随方式、暂停、退出。
- **打游戏时猫绝不挡准星（默认自动开启）**：前台切到游戏时（常见游戏进程、Unreal / Unity 窗口、非浏览器/非播放器的无边框全屏游戏等），猫和红点会**立即自动隐藏并恢复你的系统原鼠标**，同时停止画面渲染；切回桌面、浏览器、聊天软件后自动回来。正常全屏看视频不受影响。
- **调音量猫会叫**：按键盘或笔记本 Fn 音量键（音量加 / 音量减 / 静音），猫咪会张嘴叫（视觉动画 + 气泡，不播放声音，也不影响系统正常调音量）；托盘「角色 → 叫一声」也能手动触发。
- **应急恢复**：任何时候按 **`Ctrl + Alt + Shift + M`** 可暂停/恢复猫咪（暂停时自动恢复系统原鼠标）。即使直接结束猫进程，独立的 `MoteCursorGuard.exe` 守护进程也会在几十毫秒内自动恢复系统光标，不会把鼠标弄丢。

### 卸载方法

保留最初解压出来的文件夹，双击里面的 **`卸载 Mote.cmd`** 并确认一次 UAC：
自动停止猫与光标守护、恢复原生鼠标，删除安装目录 `C:\Program Files\Mote`、全部快捷方式以及发布证书信任。个人设置文件保留在 `%LOCALAPPDATA%\Mote`，不需要可手动删除。

---

## About this repository

This public repository is the project page for release notes, downloads, and feedback. The engine, model source, and development repository are not published here.

Desktop download packages in **Releases** contain compiled binaries and runtime dependencies only. They do not include source code.

© NLQH. All rights reserved. No source code or asset redistribution license is granted by this repository.
