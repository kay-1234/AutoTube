# AutoTube の作業ガイド

- README.md、docs/backlog.md の対象AT、依存Issueと対応する設計を読んでから着手する。技術選定の変更理由はPRに書く。
- 外部APIはアダプター境界で差し替える。開発・テストはfixture、dryRun、手動承認が既定。明示的な実行依頼なく有料生成・実投稿・クラウド資源作成を行わない。
- チャンネルID、版、許可、残予算を外部操作直前に照合する。結果不明の有料処理と投稿を自動で再送しない。
- 変更後に python3 tools/check.py と対象のテストを実行する。未実装・未確認の範囲をPRに明記する。公開用の説明とIssueは日本語で記述する。

## 続きの開発

- 「続きやって」「再開」や連続開発の依頼では .agents/skills/autotube-resume/SKILL.md を最初に読み、docs/progress.md と現在の差分、ブランチ、PR、CIの状態を照合する。履歴を優先し、未マージの実装を作り直さない。
- 追加料金を発生させない。利用枠が切れたときは従量課金・追加クレジット・上位プランに切り替えない。有料または費用不明の処理は送信前に保留し、無償のfixtureと独立した作業を進める。既存の開発範囲で通常の技術判断は自律的に行う。
- AutoTube用のECCは docs/ecc.md を参照。実装前に ecc-tdd-workflow、完了判断に ecc-verification-loop を使う。APIには ecc-api-design、画面には ecc-e2e-testing も適用する。検索できない場合は .agents/skills/<名前>/SKILL.md を直接読む。
- 調査・レビュー・資料確認には .codex/agents/ の該当する役割を使う。専用ロールを利用できない環境では同じTOMLの developer_instructions を読み、主担当が工程を分けて実施する。ロール定義やスキルは権限を与えない。プロジェクト設定で利用モデル、承認設定、ネットワークを変更しない。
