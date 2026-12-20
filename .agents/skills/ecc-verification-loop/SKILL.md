---
name: ecc-verification-loop
description: AutoTubeの変更後、区切りやPR作成前にビルド、回帰試験、差分と費用境界を確認する。
license: MIT
---

# AutoTube · 検証

## Verification Phases

Review the repository's check definitions and use its installed, pinned toolchain. Select commands for the affected project and use the host's native shell. Review changed or unfamiliar scripts before running them. If a required command is missing, report the prerequisite and use the repository's pinned setup only when installation is in scope.

### Phase 1: Build Verification

Run the configured build for the affected package, such as `npm run build` or `pnpm build` when the corresponding script is present. Check its actual exit status before summarizing its output. Stop dependent checks when build fails and report the cause or fix it within the task scope.

### Phase 2: Type Check

Run the repository's configured type-check command, such as `npm run typecheck` when defined. A known, already installed local type checker can be used for the affected modules. Report type errors without downloading a floating tool as a fallback.

### Phase 3: Lint Check

Run the configured lint target, such as `npm run lint` or a pinned, installed `ruff` for Python. Report the exit status, relevant diagnostics, and any warnings. Summarize or truncate logs only after saving the status of the original command.

### Phase 4: Test Suite

Run tests only against local or dedicated test resources. If the test
configuration points at a shared or production database or API, stop and
report instead of running it.

- python3 tools/check.py と python3 tools/check_ecc.py を実行。変更範囲のジョブ定義、プロジェクト、テストを読み、実在するものだけ実行する。
- API・DBは一時DBへ接続することを確認。テスト例は tests/api.py、tests/jobs.py、tests/story.py。動画は tests/render.sh、プレビューは tests/preview.py を参照。ブラウザ操作に移る前に依存とポートの隔離を確認。
- git diff --check とコミット対象のファイル一覧を確認し、秘密値・メディア・CI権限・外部送信の変更を確認。差分は今回のベースに対して検証する。
- コマンド、対象コミット、成功・失敗・未実施と原因を区別して記録。CIは同一SHAの結果を確認する。

Adapted from affaan-m/ECC (794513ac4b188d2bca645a9e44e258c89c8ba92e). See third_party/ecc/LICENSE.
