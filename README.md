<div align="center">

# Mote

**A small, playful cursor companion for your desktop.**

[![Release](https://img.shields.io/github/v/release/nlqh7/Mote?style=flat-square&color=30363d)](https://github.com/nlqh7/Mote/releases)
[![Platform](https://img.shields.io/badge/platform-Windows%20x64-30363d?style=flat-square)](https://github.com/nlqh7/Mote/releases)

**English** · [简体中文](README.zh-CN.md) · [日本語](README.ja.md)

<p><img src="assets/mote-desktop-demo.gif" alt="Mote reacting to real interactions in a spreadsheet" width="520"></p>

<p><a href="https://github.com/nlqh7/Mote/releases/download/v0.6.0/Mote-Desktop-0.6.0-win-x64.zip"><img src="https://img.shields.io/badge/DOWNLOAD-Windows%20x64-238636?style=for-the-badge&logo=windows&logoColor=white" alt="Download Windows installer ZIP" height="42"></a></p>

Windows x64 · ZIP 47.8 MiB · Installer preview; read the installation notes below.

[Download Windows installer ZIP](https://github.com/nlqh7/Mote/releases/download/v0.6.0/Mote-Desktop-0.6.0-win-x64.zip) · [Release notes](https://github.com/nlqh7/Mote/releases/tag/v0.6.0)

**Web playground:** [Try Mote in your browser](https://nlqh.online/mote/#play)

</div>

## Project

Mote is an unofficial, independently implemented recreation inspired by [Cat Cursor by Bitan](https://www.catcursor.space/). The goal is to recreate its interaction experience in our own implementation, not to decompile the original desktop app or port its source. The rendering, movement and input implementations differ, with our own desktop performance and interaction adjustments. We do not claim exact feature parity.

If you love the original idea, [purchase the official Cat Cursor and support its creator](https://www.catcursor.space/). Mote is not affiliated with Bitan.

## Windows desktop

[v0.6.0 release and changelog](https://github.com/nlqh7/Mote/releases/tag/v0.6.0) · Windows x64 · ZIP, 47.8 MiB

This release is an **installer preview**, not a portable or independently security-audited build. Its published features include:

- The cat follows the pointer and reacts to clicks, scrolling, dragging and shaking.
- Tray controls for cat, laser dot, system cursor visibility, character, color, size, pause and exit.
- Game detection intended to suspend the companion, plus a meow with synthesized sound and mouth/bubble animation when you change system volume (drag the taskbar volume slider, click the speaker slider, or press volume/mute keys; loudness, pitch and MEOW! vs MEOW bubble follow the resulting volume level; sound can be toggled under Tray -> 角色 -> 喵叫声音).
- Bundled Node.js and Skia rendering dependencies.

**Important:** the current installer requires administrator permission, adds its self-signed signing certificate to the computer's Trusted Root and Trusted Publisher stores, creates a startup shortcut by default and hides the system pointer by default. This is not equivalent to a publicly trusted signature. Do not bypass Windows security warnings. The installer and recovery behavior have not been independently validated across clean Windows 10/11 PCs. If unsure, use the web playground while a lower-privilege release is prepared.

The release includes an uninstall script. Its intended emergency pause shortcut is `Ctrl + Alt + Shift + M`; the companion also includes a cursor-recovery process, but recovery in every failure case is not guaranteed.

Archive integrity: [SHA-256 checksum file](https://github.com/nlqh7/Mote/releases/download/v0.6.0/Mote-Desktop-0.6.0-win-x64.zip.sha256).

## Feedback

[Report a problem](https://github.com/nlqh7/Mote/issues) with your Windows version, display scaling and reproduction steps. If you enjoy Mote, a Star is appreciated.

## Source and license

The web and Windows desktop source code, build scripts and tests are now available under the [GNU General Public License v3.0](LICENSE). See [source and development notes](SOURCE.md) and [Windows build instructions](desktop/README.md). See [asset and dependency notices](THIRD-PARTY-NOTICES.md) for separate licenses and exclusions. The experimental SoftStep mesh payload is not included; the standard independent 05 renderer remains available. Existing installer preview releases are retained unchanged and are not retroactively relicensed as complete binary packages.

© 2026 NLQH.
