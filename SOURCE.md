> **公开源码说明**：本仓库包含 GPL-3.0 授权的自有代码。SoftStep 实验模型网格未包含；默认 05 模型及网页、Windows 核心源码保留。请参阅 [第三方声明](THIRD-PARTY-NOTICES.md)。

# Mote · 微灵

Mote 是一个在浏览器页面内跟随鼠标的小猫原型。默认的 05 使用连续姿态和圆润轮廓，SoftStep 实验版用同一套动作驱动自有的 27 骨骼网格。项目完全静音，无需联网、构建或系统鼠标权限。

## 本机试玩

直接打开 [index.html](index.html)，或在项目根目录运行 `node tools/preview.cjs`。本机服务只监听 127.0.0.1，以下链接在服务运行期间可用。

| 入口 | 用途 |
| --- | --- |
| [05 试玩](http://127.0.0.1:4968/#play) | 默认造型，按 B 原地切换造型，点击 Auto 切换 40 px、两倍和自动大小 |
| [SoftStep 试玩](http://127.0.0.1:4968/?model=softstep#play) | 需自行提供有权使用的实验网格才可开启 |
| [同步对照](http://127.0.0.1:4968/?model=compare#sheet) | 左侧 05，右侧 SoftStep。共用方向、动作、时间和骨架开关，按侧面站姿高度统一比例 |
| [05.8 留档](http://127.0.0.1:4968/review/05.8/index.html#play) | 修复前的独立页面，也可直接打开 [留档文件](review/05.8/index.html) |

移动指针，停下来让猫休息。左、中、右键分别触发左爪、双爪和右爪，滚轮控制翻滚。拖动毛线球或文件，双击文件打开临时便笺。刷新会清空便笺和位置。Volume 滑杆只控制网页中的喵叫表情。按 Esc 暂停跟随，点击右上角播放键继续。

按 M、L、P、F、S、W 分别触发喵叫、等待、撒娇、转晕、伸展和睡醒。动作表提供 16 种动作、八个方向、逐帧步进和慢放。走路一周期 0.72 秒，共 16 个采样点。跑步一周期 0.44 秒，共 12 个采样点。

[八向造型](review/05.9/views.png) · [40 px 完整相位](review/05.9/cycles-40.png) · [放大步态](review/05.9/gaits.png)

## Windows 桌面版（原生桌面猫）

原生 Windows 11 桌面版源码位于 [desktop/](desktop/README.md)：压过开始菜单的 UIAccess 置顶（猫也能显示在自家白底菜单上）、守护进程默认隐藏系统原鼠标（猫 + 红点）、与原站对齐的摇晃区分（轻晃转圈 `purr360` / 猛甩眩晕 `spinFall`），以及**游戏自动隐藏保护**（打游戏时猫和红点自动消失、系统原鼠标自动恢复，切出游戏自动回来）。

- 用户下载版（成品 zip，不需要装 Node 或编译环境）在公开项目主页仓库 [`nlqh7/Mote`](https://github.com/nlqh7/Mote) 的 **Releases** 中发布；本公开仓库包含源码、测试与打包脚本。
- 自行构建与打包发行 zip 见 [desktop/README.md](desktop/README.md#面向用户的安装包打包与分发)。

## 运行与检查

- `src/app.js` 管理输入和页面，`src/follow.js` 管理追随、接地和抓持，`src/pose.js` 计算姿态，`src/ink.js` 绘制轮廓和表情。
- `src/softstep.js` 把姿态映射到网格。`src/softstep-data.js` 已包含所需网格和蒙皮权重。重新导出工具 `tools/softstep.cjs` 需要本地自有模型归档，日常运行无需重新导出。
- 使用 Node.js 22 依次运行 `node tools/ground.cjs`、`node tools/gestures.cjs` 和 `node tools/boundaries.cjs` 检查接地、交互、滚轮和喵叫。
- 离线渲染测试另需 `@napi-rs/canvas`。用 `node tools/audit.cjs` 和 `node tools/audit.cjs --softstep` 检查轮廓。`node tools/compare.cjs` 将自有造型对照图写入系统临时目录下的 mote-review。
- SoftStep 的尾巴更粗，屈腿时足部遮挡更多。轮廓连通检查只能识别分离的部分，无法判断受力、接触或整段动作的自然度。

交互研究参考了 Bitan Paul 的 [Cat Cursor](https://cat-cursor-xi.vercel.app/#sheet)。仓库不包含原站源码、帧图或本机研究档案。
