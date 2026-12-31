<div align="center">

# Mote

**デスクトップのカーソルに寄り添う小さな猫。**

[![リリース](https://img.shields.io/github/v/release/nlqh7/Mote?style=flat-square&color=30363d)](https://github.com/nlqh7/Mote/releases)
[![プラットフォーム](https://img.shields.io/badge/platform-Windows%20x64-30363d?style=flat-square)](https://github.com/nlqh7/Mote/releases)

[English](README.md) · [简体中文](README.zh-CN.md) · **日本語**

<p><img src="assets/mote-desktop-demo.gif" alt="実際の表計算ソフト操作に反応する Mote" width="520"></p>

<p><a href="https://github.com/nlqh7/Mote/releases/download/v0.6.0/Mote-Desktop-0.6.0-win-x64.zip"><img src="https://img.shields.io/badge/%E3%83%80%E3%82%A6%E3%83%B3%E3%83%AD%E3%83%BC%E3%83%89-Windows%20x64-238636?style=for-the-badge&logo=windows&logoColor=white" alt="Windows インストーラー ZIP をダウンロード" height="42"></a></p>

Windows x64 · ZIP 約 47.8 MiB · プレビュー版です。下記の注意事項をご確認ください。

[Windows インストーラー ZIP をダウンロード](https://github.com/nlqh7/Mote/releases/download/v0.6.0/Mote-Desktop-0.6.0-win-x64.zip) · [変更履歴](https://github.com/nlqh7/Mote/releases/tag/v0.6.0)

**ブラウザ版：** [Mote を試す](https://nlqh.online/mote/#play)

</div>

## Mote について

Mote は [Bitan 氏の Cat Cursor](https://www.catcursor.space/) に着想を得た非公式の独立実装です。元のデスクトップアプリを逆コンパイルしたり、そのソースコードを移植したりするのではなく、操作体験を独自の実装で再現することを目指しています。描画、動作、入力処理には独自の調整を加えています。現時点では完全な機能互換性を保証しません。

元のアイデアが気に入った方は、[公式 Cat Cursor を購入して作者を応援](https://www.catcursor.space/)してください。Mote と Bitan 氏に公式な関係はありません。

## Windows 版

[v0.6.0 のリリースと変更履歴](https://github.com/nlqh7/Mote/releases/tag/v0.6.0) · Windows x64 · ZIP 約 47.8 MiB

現在はインストーラーのプレビュー版です。ポータブル版ではなく、独立したセキュリティ監査は未実施です。公開されている主な機能：

- カーソルへの追従、クリック、スクロール、ドラッグ、振り動作への反応。
- トレイから猫、赤いドット、システムカーソル、キャラクター、色、サイズ、一時停止の切り替え。
- ゲーム検知時の自動停止と、タスクバーの音量スライダーや音量・ミュートキーに反応する鳴き声（ローカル合成の鳴き声と MEOW バブル、音量に応じた大きさ、トレイの「角色 → 喵叫声音」で切り替え可能）。
- Node.js と Skia の同梱。

**注意：** 現在のインストーラーには管理者権限が必要で、自己署名証明書がコンピューターの信頼されたルート証明書及び発行元ストアに追加されます。既定で自動起動ショートカットを作成し、通常のポインターを非表示にします。自己署名は公的に信頼された署名とは異なります。Windows のセキュリティ警告を回避しないでください。別のクリーンな Windows 10/11 PC でのインストール・障害復旧の独立検証は未完了です。不安な場合は、ブラウザ版をお試しください。

アンインストール用スクリプトが同梱されています。緊急停止ショートカットは `Ctrl + Alt + Shift + M` です。カーソル復旧プロセスもありますが、すべての障害で復旧できる保証はありません。

ZIP の検証：[SHA-256 チェックサム](https://github.com/nlqh7/Mote/releases/download/v0.6.0/Mote-Desktop-0.6.0-win-x64.zip.sha256)。

## フィードバック

不具合は [Issues](https://github.com/nlqh7/Mote/issues) に Windows のバージョン、表示倍率、再現手順とともにご報告ください。気に入ったら Star をいただけると嬉しいです。

## ソースコードとライセンス

Web 版と Windows デスクトップ版のソースコード、ビルドスクリプト、テストは [GPL-3.0](LICENSE) で公開します。[開発の説明](SOURCE.md)、[Windows のビルド手順](desktop/README.md)、[サードパーティーの告知](THIRD-PARTY-NOTICES.md)をご覧ください。実験的な SoftStep メッシュデータは含まれません。標準の 05 レンダラーは利用できます。既存のインストーラープレビューは変更しません。

© 2026 NLQH.
