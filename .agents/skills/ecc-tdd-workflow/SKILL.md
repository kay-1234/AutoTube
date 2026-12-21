---
name: ecc-tdd-workflow
description: AutoTubeの機能追加や不具合修正で、受け入れ条件を先にテストへ変換する。
license: MIT
---

# AutoTube · テスト駆動開発

### 1. Tests BEFORE Code
ALWAYS write tests first, then implement code to make tests pass.

1. docs/backlog.md の対象ATとIssueの差を確認。各条件を「入力 → 観測する出力 → テスト名」に分け、既存のテストランナーで実行する。
2. RED。最小の失敗例を追加し、期待した理由で失敗することを確認。ビルド不足やDB未起動を仕様の失敗に数えない。
3. GREEN。必要な実装だけを追加し、同じテストを再実行。整理後に隣接テストも再実行する。
4. 外部境界は固定応答、時計は差し替え可能にする。0件、上限直前と直後、同時要求、再起動、他チャンネル混入、応答消失から関連ケースを選ぶ。
5. PRに条件とテストの対応、失敗と成功の証拠、未検証の範囲を書く。テスト用に本物の鍵や動画を使わない。

Adapted from affaan-m/ECC (794513ac4b188d2bca645a9e44e258c89c8ba92e). See third_party/ecc/LICENSE.
