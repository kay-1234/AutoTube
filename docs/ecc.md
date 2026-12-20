# AutoTube の Codex 開発設定

[Everything Claude Code / ECC](https://github.com/affaan-m/ECC/tree/794513ac4b188d2bca645a9e44e258c89c8ba92e) のCodex向け定義から、AutoTubeの開発に必要な部分をリポジトリ内に導入した。[原著作権表示とMITライセンス](../third_party/ecc/LICENSE) はECC由来部分に適用される。取得時点は `794513ac4b188d2bca645a9e44e258c89c8ba92e`。更新時は上流差分、ライセンス、テスト手順を確認し、固定するコミットを更新する。

|役割|定義|AutoTubeでの使い方|
|---|---|---|
|調査|[ecc_explorer](../.codex/agents/explorer.toml)|実行経路・影響先・既存テストを確認|
|レビュー|[ecc_reviewer](../.codex/agents/reviewer.toml)|重複処理・費用・誤投稿・回帰を確認|
|公式資料|[ecc_docs_researcher](../.codex/agents/docs-researcher.toml)|仕様が不確かな箇所だけ一次資料で確認|
|テスト駆動|[ecc-tdd-workflow](../.agents/skills/ecc-tdd-workflow/SKILL.md)|受け入れ条件と失敗例から実装を始める|
|API|[ecc-api-design](../.agents/skills/ecc-api-design/SKILL.md)|契約、取得上限、重複とエラー応答|
|画面|[ecc-e2e-testing](../.agents/skills/ecc-e2e-testing/SKILL.md)|プレビューと字幕を合成データで確認|
|検証|[ecc-verification-loop](../.agents/skills/ecc-verification-loop/SKILL.md)|ビルド、回帰、秘密値と差分確認|
|再開|[autotube-resume](../.agents/skills/autotube-resume/SKILL.md)|このプロジェクト独自の[引き継ぎ](progress.md)|

上流の .codex/agents の指示に名前・説明と対象プロジェクトの観点を追加した。モデルと推論設定は継承し、権限は実行環境に従う。上流 .agents/skills の tdd-workflow、api-design、e2e-testing、verification-loop は該当箇所を抜粋し、既存の開発手順に合わせて短縮・変更した。インストーラー、シェルフック、外部MCP、ユーザー共通設定は使用しない。

「続きやって」で再開する。新しいチャットではこの設定を含むブランチを使う。起動済みのチャットや専用ロールが利用できないクライアントでは、AGENTS.mdから該当ファイルを直接読み、主担当が確認工程を実施する。利用枠を監視する常駐処理はない。

確認は Python 3.11 以上で `python3 tools/check_ecc.py` を実行する。これは構成ファイルと参照の静的検査であり、クラウドでの専用ロール起動を保証するものではない。
