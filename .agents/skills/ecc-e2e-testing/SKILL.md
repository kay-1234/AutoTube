---
name: ecc-e2e-testing
description: AutoTubeの画面、縦動画のプレビュー、字幕、エラー復旧をローカルで通し検証するときに使用する。
license: MIT
---

# AutoTube · 画面テスト

## Verify the Test Target

Run state-changing journeys only against an authorized sandbox with verified
identity, isolated storage, and synthetic accounts and data. Confirm the
effective origin and that payments, wallets, notifications, and similar
services are stubbed or isolated. A hostname or an environment variable alone
does not establish this. If the target or its dependencies cannot be verified,
stop before the mutation and use a local fixture instead.

- PCと幅360pxで検証。状態と役割によるセレクタを使い、固定秒数ではなく実際の状態変化を待つ。
- サンプル生成の連打 → 1制作 → 30秒のMP4再生 → SRT取得。ffprobeで尺と音声を確認。失敗工程からの再開で完了済み工程が増えないことを確認する。
- 予約は疑似APIのみに限定。宛先・版変更で承認が失効し、結果不明時に送信されないことを確認する。画面証跡は架空データだけ残す。

Adapted from affaan-m/ECC (794513ac4b188d2bca645a9e44e258c89c8ba92e). See third_party/ecc/LICENSE.
