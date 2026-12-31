# Mote Windows 桌面版（原生 Win11 候选）

这是当前真机验证通过的 Windows 原生桌面猫实现：透明点击穿透置顶窗（UIAccess band=2）、自绘白底圆角中文托盘菜单（猫可显示在自家菜单上方）、光标守护进程（默认隐藏系统原生鼠标，猫 + 红点充当指针）、与原站对齐的轻晃/猛晃手势引擎。

> 本目录源码与网页版 `src/` 分开维护：网页试玩仍用仓库根目录 `src/`，桌面版使用 `desktop/engine/`（`follow.js` 含对齐原站的 `Shake` 摇晃状态机）。

## 当前默认行为与交互

- **默认指针模式**：启动后默认隐藏系统原生箭头（由独立守护进程 `MoteCursorGuard.exe` 处理透明光标并兜底恢复），默认勾选 **「猫咪 + 红点」**。
  - 红点在被猫身体像素遮住时自动淡出，猫休息时自动隐藏；选「仅红点」时红点强制显示防丢光标。
  - 托盘菜单勾选 **「显示原鼠标」** 会恢复系统原生箭头并自动关闭红点（两者互斥，不会箭头+红点叠在一起）。
- **置顶能力**：压过 Win11 开始菜单 / 搜索 / Win+X（UIAccess 合成带 `band=2`）。对普通全屏视频不隐藏猫，仅在锁屏/UAC/凭据界面（`Protected`）自动隐藏，或在游戏前台按下方规则自动隐藏。
- **游戏自动保护（默认开启）**：
  - 前台进入游戏时（已知游戏进程名、`UnityWndClass` / `UnrealWindow` 窗口类、Minecraft Java 标题，以及非白名单进程的无边框全屏窗口），猫与红点**立即隐藏**，同时 `MoteCursorGuard.exe` **立即恢复系统原生光标**（实测通常 20–60ms 内完成），并暂停帧渲染请求。
  - 切回普通桌面/浏览器/聊天窗口后自动恢复「猫咪 + 红点（或用户设置模式）」，**不修改**用户保存的 `show-native-cursor.setting` / `mode.setting`。
  - 白名单保留猫的全屏场景：Chrome/Edge/Firefox 等浏览器全屏、VLC/PotPlayer/mpv 等视频播放器全屏、Office/WPS 演示、VS Code/VS/IDEA、终端、Explorer、OBS 等；锁屏/UAC（`Protected`）同样保持隐藏。
- **动作与摇晃（对齐原站）**：
  - 左/中/右键点击：拍左爪 / 双爪 / 拍右爪；滚轮：翻滚。
  - 轻晃 → `purr360`（转圈，约 2.6s；光标连续远离超过阈值 >140ms 可提前结束）。
  - 猛甩 → `spinFall`（眩晕摔倒，完整播放 3.6s）。期间不被鼠标移动、点击、抓握、喵叫或继续摇晃打断；正在 `purr360` 转圈时猛甩可直接升级成 `spinFall`。
  - 防连击：一轮 `spinFall` 播完后有 1.2s 硬冷却，并让鼠标静止约 0.35s 以上后再发起下一轮；最新一划超过 420ms 即不再视为当前摇晃链。左键按住拖动、光标瞬移（>150 CSS px 且间隔 >70ms）不计入摇晃。
  - **调音量喵叫（内置小猫录音 + 张嘴气泡视觉）**：通过 Windows Core Audio `IAudioEndpointVolume`（`RegisterControlChangeNotify` 被动回调）监听系统主音量变化——鼠标拖任务栏音量滑条、点喇叭滑条、键盘/Fn 音量键、HID 媒体音量、音量合成器、触屏等**任何改变系统主音量的方式**都会触发；同时保留 `GetAsyncKeyState` 轮询 `VK_VOLUME_UP` / `VK_VOLUME_DOWN` / `VK_VOLUME_MUTE` 作为音量已在 0%/100% 不变时的兜底（300ms 去重防双触发）。**不用 `RegisterHotKey`、不注入钩子、绝不调用 `SetMasterVolume` / `SetMute`**，完全被动、绝不抢占或改变系统音量。**喵叫响度跟随调整后的系统主音量**：
    - **声音**由后台线程串行播放[六段内嵌录音](sounds/README.md)，轻声两段、响声四段，相邻两次使用不同片段。橘猫播放速率为黑猫的 94%。自动叫声最少间隔 820 ms，停止输入 420 ms 后才算新手势。静音保留气泡。托盘一级菜单「声音」中的喵叫声、呼噜声、拍击音效、其他动作音效（抓放、滚动、摔倒）默认全部关闭。只读取显式开启的偏好，四项独立保存。关闭声音保留全部动画。
    - **视觉**：0..1 连续响度经 IPC 第 13 个字段传入 `render.cjs` → `cat.vocalize(level)`：音量高张大嘴、气泡大且写 `MEOW!`（`loud > 0.5`），音量低小嘴、气泡小且写 `MEOW`（`loud <= 0.5`，不带感叹号，对齐原站 `yV` 的 `A>.5?"!":""` 与 `mix(.72,1,A)` 响度逻辑，`loud` 以 50ms 时间常数平滑追随目标）；连续拖滑条以 45ms 最小间隔节流喂最新音量响度，使猫持续张嘴不闭嘴并随滑条实时变大声/变小声，松开自然闭嘴。启动监听器 `Start()` 成功即通过 `SetBaseline` 写入当前音量基线，**启动后第一次真实调音量也会立即触发，不会被当成初始读数吞掉**。
    - **动作与声音同步**。一条音量请求最多等待 900 ms，只有实际张嘴、气泡出现、脸朝向可见且窗口成功提交像素才允许发声。较新的请求覆盖旧请求。左键持续按住时发生音量变更，按音量拖动处理至松手，优先于自动抓取。普通音量输入有 240 ms 移动保护，主动点击仍可打断。游戏、保护界面、暂停、仅红点或托盘菜单期间不补发自动叫声。角色里的「叫一声」在菜单收起后生效。
    - **动作与休息**。单爪落下时轻拍，中键错开双拍。抓取、释放、滚动、摔倒按渲染端状态触发。轻摇与睡眠用不同速率、响度和淡入淡出，睡着后 14 秒开始淡出。普通站立和走跑安静。只在有活动声音时开启 WinMM 输出。
- **紧急恢复与退出**：
  - **`Ctrl+Alt+Shift+M`**：应急恢复全部系统光标（同时会切换猫的暂停状态）。光标守护进程在异常退出、心跳丢失时也会自动恢复系统光标。
  - 托盘菜单「退出」，或命令行运行 `MoteDesktopCandidateV5MenuFix.exe --stop`。

## 依赖

- Windows 10/11 x64（压过开始菜单需要 Win11 的 UIAccess band 行为）。
- Node.js **22 x64**（运行期子进程渲染引擎；`render.cjs` 需要 `@napi-rs/canvas`）。
  - 在本目录执行 `npm install`（或 `npm ci`）安装 `@napi-rs/canvas@0.1.100` 到 `desktop/node_modules`。
  - 运行时查找顺序：`MOTE_NODE` 环境变量 → 程序同目录 `node.exe` → `runtime\node.exe` → `C:\Program Files\nodejs\node.exe` → `PATH` 中的 `node.exe`。
  - `@napi-rs/canvas` 查找顺序：程序目录 `node_modules` → 上级目录 `node_modules`（所以默认输出到 `desktop/out/` 时能直接找到 `desktop/node_modules`）→ 已有 `NODE_PATH` → 旧本机开发缓存目录（仅在本机存在时兜底）。
- .NET Framework 4.8 自带 C# 编译器（`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）。
- 构建原生像素内核需要 **x64 MinGW-w64**（`gcc`、`dlltool` 在 `PATH` 上）。

## 构建与测试

在 `desktop/` 目录下：

```powershell
npm install
.\build.ps1
# 产物输出在 desktop/out/（含 exe、render.cjs、engine/、assets/、pixels.node、blur.node）
```

可选签名（UIAccess 压过系统开始菜单的必要条件之一）：

```powershell
# 需要你自己的受信任代码签名证书指纹（不内置任何人的个人证书指纹）
.\build.ps1 -SignThumbprint <你的证书SHA1指纹>
```

运行测试（全部在非交互自测或独立隐藏桌面执行，不移动你的真鼠标、不在当前桌面开窗口）：

```powershell
.\run-tests.ps1
# 或 npm test
```

测试覆盖：几何与边缘自检、跟随/指针自检、激光自检、指针策略互斥自检（`--dot-proof`）、音量喵叫状态机自检（`--vol-proof`：被动边沿/长按重复/静音不连发/主音量事件节流与键盘去重/游戏与菜单期间防残留防幽灵触发/真实 Core Audio 回调注册与跨线程 `OnNotify` 投递/位掩码与鼠标按键隔离）、隔离隐藏桌面上的光标隐藏/杀父恢复（`--cursor-proof`）、层级与点击穿透（`--zorder-proof`）、游戏保护（`--game-proof`：默认隐藏光标 → 进游戏恢复光标+猫消失+迟到帧不复活 → 切回自动恢复）、托盘菜单会话（`--menu-session-proof`）、完整 `Follower` 摇晃仿真 `tests/shake-proof.cjs`、音量喵叫引擎优先级/持续包络/可打断/叫醒与 `Tile` 真实出图像素验证 `tests/vol-meow-proof.cjs`，以及干净环境（无 `NODE_PATH`、独立 `runtime\node.exe` + `node_modules`）真实出图渲染自检（IsoRender）。

## 面向用户的安装包打包与分发

源码与直接下载的二进制分开：**二进制发行包不发源码**，只发 `dist/Mote-Desktop-<版本>-win-x64.zip`。

```powershell
# 需要本机受信任的代码签名证书（压 Win11 开始菜单需要签名 + Program Files 安装 + ShellExecute 启动）
.\release\build-release.ps1 -Version 0.6.0 -SignThumbprint <证书SHA1指纹>
# 产物：desktop/dist/Mote-Desktop-0.6.0-win-x64.zip（附 .sha256 校验文件）
```

zip 内容（解压后顶层目录 `Mote/`）：
- `安装 Mote.cmd` / `install.ps1`：一次 UAC → 导入随包公钥证书 `Mote-CodeSign.cer` 到受信根与受信发布者 → 安装到 `C:\Program Files\Mote` → 创建桌面/开始菜单/开机启动快捷方式 → 通过 `explorer.exe`（ShellExecute）以普通中等完整性启动。
  - 安装脚本可选参数：`-InstallDir`（自定义目录）、`-NoStartupShortcut`（不建开机启动快捷方式）、`-SkipShortcuts`（不建任何快捷方式）、`-SkipStop`（不停旧实例）、`-NoLaunch`（装完不启动）。
- `卸载 Mote.cmd` / `uninstall.ps1`：发送停止事件让猫与光标守护优雅退出（守护进程先恢复原系统光标）→ 删除记录过的快捷方式、安装目录与发布证书信任。
- `README-user-guide.txt`：普通用户中文使用说明、应急恢复快捷键（`Ctrl+Alt+Shift+M`）说明。
- `payload/`：`Mote.exe`（已签名 uiAccess）、`MoteCursorGuard.exe`（已签名，无 uiAccess）、`runtime\node.exe`（官方 Node 22）、`node_modules\@napi-rs\canvas` 与 `canvas-win32-x64-msvc`、`engine/`、`assets/`、`render.cjs`、`pixels.node`、`blur.node`。**不含任何源码仓库或私钥（`.pfx`）。**

## 重要：为什么直接双击本地 unsigned exe 可能压不住开始菜单？

Windows 对带 `uiAccess="true"` 清单的程序有两条硬性安全限制：
1. 可执行文件必须放在安全目录（如 `C:\Program Files\...` 或 `C:\Program Files (x86)\...`），放在下载目录或桌面时系统会静默忽略 `uiAccess`；
2. 必须用本机受信任的代码签名证书签名（自签名证书需要先把证书加入受信任根/受信任发布者，正式分发需要受信任 CA 证书）；
3. 启动方式要用资源管理器/`ShellExecute`（不要用裸 `CreateProcess`，否则可能报 740 需要提升）或让已提权安装程序复制后启动。UIAccess 程序**不需要也不应该**用管理员权限运行（清单里 `requestedExecutionLevel` 为 `asInvoker`）。

没有满足上述条件时猫仍能正常显示、互动、隐藏原鼠标，只是打开 Win 开始菜单时会被开始菜单盖住。

## 运行时文件与隐私

- 诊断日志、配置（如 `show-native-cursor.setting`、`mode.setting`）和性能 CSV 写在 `%LOCALAPPDATA%\Mote\`，不写进程序目录。
- 不联网、无音频、不读取键盘（除上述 `Ctrl+Alt+Shift+M` 组合键与鼠标按键状态查询外不做键盘钩子）、不注入 DLL。
- 程序自身运行时不写注册表自启；安装包 `install.ps1` 默认在开始菜单「启动」文件夹放一个快捷方式（可用 `-NoStartupShortcut` 跳过，卸载脚本会自动清理）。
