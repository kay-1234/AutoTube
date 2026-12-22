# 開発の引き継ぎ

更新されている作業ブランチを優先する。下記は記録時点の状態。再開時には現在のコミットとPRを確認する。

## 2026-12-20　初回の制作機能

- AT-01〜08は [PR #35](https://github.com/kay-1234/AutoTube/pull/35) から [PR #42](https://github.com/kay-1234/AutoTube/pull/42) に順番に実装済み。記録時はドラフトで未マージ。
- 実装先端は feat/at-08 の 573756f36e11a3ff54ec4f6d0a5ba32780d3a4b9。先端のPR向けActions成功を確認。テスト用動画の生成まで。実AI生成・公開は未実施。
- 次の候補は [AT-09](https://github.com/kay-1234/AutoTube/issues/9)。先行する設定の版管理を含む実装ブランチを使う。新着と人気の重複排除、上限到達時の停止と次回時刻をテストする。鍵なしでの固定応答を既定にする。
- 課金、実投稿、外部アカウント接続は保留。AT-12とAT-14の順序に注意する。

## 記録項目

更新日とAT番号、作業ブランチと基点、PRまたは直前のコミット、実装した内容、実行した検証と未確認事項、費用による保留、次に行う具体的な操作を記す。自分自身のコミットSHAを事前に書く必要はない。秘密情報、未公開素材、非公開チャットへのリンクは書かない。

## 2026-12-20　収集・費用管理の再開

autotube-resume で PR #42（573756f、CI成功）と #43（59a0c42）を確認。未保存差分なし。feat/at-09 のみで統合。以降は主担当が .codex/agents の explorer、reviewer と .agents/skills の ecc-tdd-workflow、ecc-api-design、ecc-verification-loop を直接適用。Channels.Map → 設定版 → Productions.Map の経路を調査。収集は制作ジョブ・投稿から独立。各項目は一時 PostgreSQL と .NET 10 API でテスト先行。公開は開発用ループバック限定。実接続・課金・投稿は対象外。CI は各 PR の最新 SHA で再確認する。

### AT-09　新着・人気の検索経路と共有枠を保存

基点 feat/at-08（先行 PR #42）、作業先 feat/at-09。search.py は404から成功。並行4件を統合し、2経路・短尺・3回目で停止・429を確認。レビューでページごとの上限判定とDBロックを確認。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/search.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-10。

### AT-10　再生数の観測履歴と実測差分を記録

基点 feat/at-09（先行 PR #44）、作業先 feat/at-10。views.py は404から成功。12万→15万の63分差、初回、訂正、欠測、非公開、期限を確認。レビューで同時刻の上書きと非公開後の比較リセットを確認。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/views.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-11。

### AT-11　国別RSSの固定応答を安全に取り込む

基点 feat/at-10（先行 PR #45）、作業先 feat/at-11。rss.py は404から成功。再取込、破損、外部参照、64KiB超過、最終成功保持を検証。レビューでXML解決の無効化、書込み前の全件検証を確認。実RSS取得なし。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/rss.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-13。

### AT-13　出典別の候補一覧と手入力・採否を追加

基点 feat/at-11（先行 PR #46）、作業先 feat/at-13。topics.py の404、board.py のボタン未検出から成功。禁止語、全件除外、版別の理由履歴、媒体別表示を確認。ecc-e2e-testing で手入力と保留を確認。画像は docs/screens/board-{360,1280}.png。差分の実画面検査と30日清掃はAT-12後に追補。PR #44 CI成功。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/topics.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-14。

### AT-14　月別の模擬予算を原子的に予約・精算

基点 feat/at-13（先行 PR #47）、作業先 feat/at-14。budget.py の404から成功。残100円で80円の同時要求を1件に限定。不明分保持、重複精算、版・再試行上限を検証。レビューでチャンネル別行ロックと日本時間の月集計を確認。実為替なし。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/budget.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-12。

### AT-12　X地域・件数の固定応答と予算・待機処理

基点 feat/at-14（先行 PR #48）、作業先 feat/at-12。xfixture.py は404から成功。RSS混在時もXの2経路を個別に検査。無効・鍵なし0件、重複、精算、予算切れ、429待機を検証。レビューで本文・鍵の保存なしを確認。PR #45、#46 CI成功。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/xfixture.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は 未参照動画清掃→出典別画面・JSTと増分表示。

### 2026-12-20 AT-13 プレビュー試験の対象ボタンを明示 （fix/preview-selector）

基点 feat/at-12（PR #49）。tests/preview.py の先頭ボタン選択が企画候補に変わったため生成ボタンを名前で指定。実Worker・Chromiumで連打、再生、SRT、board.py 成功。既存ブランチは変更しない。
主担当が ECC の調査・テスト先行・API境界・差分レビューを実施。python3 tools/check.py、python3 tools/check_ecc.py、git diff --check 成功。実接続・課金なし。次は 履歴清掃。

### 2026-12-20 AT-10 未参照動画の観測履歴を起動時と毎時に清掃 （fix/observation-retention）

基点 fix/preview-selector（PR #50）。Refs #10。PGHOST=127.0.0.1 dotnet run --project tests/Retention を隔離スキーマで実行。未参照の残存失敗から、固定時計で30日境界・期限超過・同時更新・再実行・他領域保持が成功。views.py、topics.py 成功。1時間の実時間経過は未確認。
主担当が ECC の調査・テスト先行・API境界・差分レビューを実施。python3 tools/check.py、python3 tools/check_ecc.py、git diff --check 成功。実接続・課金なし。次は 出典別表示の検証と日本時間表記。

### 2026-12-20 AT-13 収集結果を日本時間と実測増分で表示 （fix/source-preview）

基点 fix/observation-retention（PR #51）。Refs #13。収集ボタン未検出から tests/board.py 成功。新規一時DBで検索・観測・RSSと画面を接続。npm run build と node --test でJST、初回・未観測・訂正、63分で＋30,000回を検証。docs/screens/board-1280.png と board-360.png 更新。修正前 #47 af2f58b は preview.py 失敗。修正 0e808ee 以降の CI は別途確認。
主担当が ECC の調査・テスト先行・API境界・差分レビューを実施。python3 tools/check.py、python3 tools/check_ecc.py、git diff --check 成功。実接続・課金なし。次は AT-15 出典付き台本、CI照合。

### CI 再確認

修正前 PR #47 (af2f58b)、#48 (f487213) は preview.py 失敗。修正後 PR #50 (0e808ee) と清掃追加 #51 (60cbdea) は両方成功。古いブランチは変更していない。

### AT-15　採用企画から固定出典付きの台本を検証

基点 fix/source-preview（先行 PR #52）、作業先 feat/at-15。drafts.py の404から成功。Topics.Candidates → Ledger → Story.Errors を調査し、採用済み月の固定応答・修復上限・不正JSON・指示・未根拠の遮断と重複防止を確認。レビュー待ちまで。OpenAI実接続は対象外。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/drafts.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-16。

修正前 #49 (60e0cfc) も preview.py 失敗。修正後 #50 と #51 は同じ試験を通過。

### AT-16　静止画を入力単位で再利用し破損を拒否

基点 feat/at-15（先行 PR #53）、作業先 feat/at-16。images.py の枚数失敗から成功。render.py→stills.prepare→素材保管を調査し、入力・比率・版・モデル・原価・利用条件とハッシュを記録。1枚変更で5枚再利用、破損時に旧版保持。sh tests/render.sh 成功。Runway実接続なし。
テスト先行で未実装時の失敗を確認後、dotnet build src/Worker、python3 tests/images.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-17。

PR #52 の追補 CI 成功。#47〜49 の失敗とは区別する。

### AT-17　動画モード別の模擬タスクを永続化し重複依頼を遮断

基点 feat/at-16（先行 PR #54）、作業先 feat/at-17。motion.py の404から成功。0/5/30秒、同時投入とタイムアウト後の同一ID、代替確認待ちを検証。レビューで不明分の予算維持と取得期限判定を確認。実プロバイダーへの送信なし。描画接続はAT-19。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/motion.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-18。

### AT-18　模擬発話の開始時刻で日本語字幕を同期

基点 feat/at-17（先行 PR #55）、作業先 feat/at-18。speech.py のイベント数失敗から成功。波形と6発話の開始差200ms以内、辞書と超過時の短縮候補・既存音声保持を確認。sh tests/render.sh でASSとSRTの初回250ms、画像再利用と尺を確認。PR #53 CI成功。自然音声は対象外。
テスト先行で未実装時の失敗を確認後、dotnet build src/Worker、python3 tests/speech.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-19。

PR #54 (720d934)、#55 (d02bc54)、#56 (3d05c9b) の CI 成功。

### AT-19　台本から編集・品質判定・音声差し戻しまで接続

基点 feat/at-18（先行 PR #56）、作業先 feat/at-19。quality.py は404と音声欠落検出失敗から成功。API・Workerビルドとmedia_check.py成功。採用企画→台帳→制作ID→素材版を調査。実MP4の音声欠落を検出し6枚・完了工程を維持して再多重化。出典・権利・合成表示は手動確認、黒画面・音量はFFmpeg。重複判定は切り口完全一致。レビューで常時公開不可を確認。実AI・知覚類似判定は対象外。
テスト先行で未実装時の失敗を確認後、dotnet build src/Worker、python3 tests/quality.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は CI照合後にAT-20。

## 2026-12-20　運用の疑似試験

autotube-resume により #57 d35b6e1 と origin 一致、CI 成功、未保存なしを確認。以降は主担当が explorer、reviewer と ecc-tdd-workflow、ecc-api-design、ecc-verification-loop、画面では ecc-e2e-testing を直接適用。テストは一時 PostgreSQL と固定データ。各PRのCIは先端SHAで照合。実認証、外部API・投稿・追加課金は行わない。

### AT-20　制作・素材APIを管理者認証とCSRF検証で保護

基点 feat/at-19（先行 PR #57）、作業先 feat/at-20。security.py の401不一致から成功。ルーティング全体を調査し、制作・動画・字幕、別範囲403、CSRF、監査・設定・ログの原文漏洩を検査。API・台本・login.py・board.py、Webビルドとnode --test成功。画像 docs/screens/login-{1280,360}.png。キーとセッションは一時的。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/security.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-21。

### AT-21　疑似OAuthの宛先照合と失効・再認可

基点 feat/at-20（先行 PR #58）、作業先 feat/at-21。oauth.py は404から成功。アクセス制御→設定版→操作行ロックを確認。セッション紐付け、5分期限、使い回し拒否、別ID、更新と解除・再認可を検証。実トークンなし。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/oauth.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-22。

PR #58 の CI 成功。README と setup 冒頭を開発ブランチ、API 起動、再起動時に更新されるローカルキー、ログイン、サンプル生成、終了の順に統一。キー原文は非掲載。

### AT-22　ライブラリと手動承認を素材版・認可・公開条件に固定

基点 feat/at-21（先行 PR #59）、作業先 feat/at-22。library.py の404と画面未検出から成功。版・品質・ハッシュ、未判定、重複、編集失効、差し戻しを確認。PCと360pxでlibrary_ui.py、ログイン→生成→再生・字幕、API再起動時のキー更新も検査。画像 docs/screens/library-{1280,360}.png。PR #59 CI成功。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/library.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-23。

### AT-23　東京の設定時刻から重複しない制作枠を保存

基点 feat/at-22（先行 PR #60）、作業先 feat/at-23。slots.py の404から成功。設定→IANA→UTC→制作IDを確認。並行3回で朝昼晩3件、07時→前日22時、150分先行、期限超過の紐付け拒否を検査。自動公開なし。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/slots.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-24。

### 2026-12-20 AT-22 保存済みタイトル検索と承認条件の再表示 （fix/review-reload）

基点 feat/at-23（PR #61）。Refs #22。tests/reload.py は見出しが旧タイトルのまま失敗→修正後、疑似連携、編集、承認、検索、再読込、編集失効、再認可後のチェック解除まで成功。旧版・別宛先・別認可の判定は表示だけに限定。Webビルド・node --test・library.py 成功。docs/screens/review-{1280,360}.png 参照。
主担当が ECC の調査・テスト先行・API境界・差分レビューを実施。python3 tools/check.py、python3 tools/check_ecc.py、git diff --check 成功。実接続・課金なし。次は AT-24。

### AT-24　承認と宛先を照合し中断位置から疑似送信を再開

基点 fix/review-reload（先行 PR #62）、作業先 feat/at-24。uploads.py の404から成功。素材ハッシュ・設定・承認時刻・認可・停止を照合。未承認と別宛先は開始なし、通信断と応答消失後も開始1件を確認。模擬受信のみ。PR #60 CI成功。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/uploads.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-25。

### AT-25　模擬予約と取消の結果を照合し応答消失時の再送を防止

基点 feat/at-24（先行 PR #63）、作業先 feat/at-25。PR #62・#63 CI成功。未保存5ファイルを回収。publish.py の404、消失時409→202。版・認可・処理・未来時刻・再承認を照合。予約変更、公開1回、取消保留、期限超過、消失時の登録1回を検証。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/publish.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-26。

### AT-26　本日の運営で手動承認・模擬予約・取消と緊急停止を操作

基点 feat/at-25（先行 PR #64）、作業先 feat/at-26。operations.py の404と操作待ち失敗から成功。停止中の新規制作・予約拒否と既存予約表示を確認。Chromiumで承認から取消照合、幅360pxの横溢れ検査、Webビルドとnode --test成功。画像 docs/screens/operations-{1280,360}.png。保留照合の追補は次。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/operations.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-27。

### AT-27　3枠の疑似公開と応答消失・取消の照合を回帰検査

基点 feat/at-26（先行 PR #65）、作業先 feat/at-27。day.py 不正値409から400へ。受信側と認識を別記録。失敗、未到達、消失、照合不能、公開後取消、期限、予算、通信断を検査。3制作で各1公開。publish.py、operations.py、Webビルド・node --test成功。PR #64 CI成功。実機確認前の移行は保留。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/day.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-28。

### AT-28　設定の複製と切替、チャンネル別制作・素材・認可の分離

基点 feat/at-27（先行 PR #66）、作業先 feat/at-28。workspaces.py 404から成功。DB行ロック内で予約とジョブ作成。2設定、停止・予算の独立、limited別範囲拒否、Worker出力隔離、workspace_ui.pyとWebビルド成功。画像 docs/screens/channels-{1280,360}.png。従来の運営画面はspace-demo専用。PR #65 CI成功。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/workspaces.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-29。

### AT-29　非公開バケットをローカルで模擬し期限付き取得と復元を検査

基点 feat/at-28（先行 PR #67）、作業先 feat/at-29。objects.py 404から成功。tests/Assets で2方式の保存・複製復元ハッシュ・期限検査、URLの署名・範囲・時計を検証。Compose設定成功。実R2、物理削除なし。PR #66 CI成功。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/objects.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-28運営画面追補→AT-30。

### 2026-12-20 AT-28 運営対象の切替とチャンネル別の承認・予約・停止 （fix/channel-operations）

基点 feat/at-29（PR #68）。Refs #28。multi.py は他チャンネルの一覧混入から改善。設定時刻、素材ID、認可、承認、台帳、個別停止を選択範囲で照合。別素材送信0件、個別・全体停止、PC・360pxで承認→予約→取消→照合→切替とsecurity.py、operations.py成功。画像 docs/screens/multi-{1280,360}.png。複製先の宛先は疑似demo-alt。元の企画・台本生成はデモ専用。PR #67 CI成功。
主担当が ECC の調査・テスト先行・API境界・差分レビューを実施。python3 tools/check.py、python3 tools/check_ecc.py、git diff --check 成功。実接続・課金なし。次は AT-30。

### AT-30　閉域用Composeと旧版への復元演習を追加

基点 fix/channel-operations（先行 PR #69）、作業先 feat/at-30。release.sh の定義不存在から設定検査成功。復元シェルの構文検査成功。空ホスト相当・復元の実行はCIで確認。TLS・実OAuth審査・配布許諾と削除窓口は未確定。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、sh tests/release.sh、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-31。

### AT-31　模擬自動運転の同意と保留、対象PR先端での起動手順

基点 feat/at-30（先行 PR #70）、作業先 feat/at-31。PR #69・#70 CI成功（復元含む）。README・setup・releaseを統一し#70の取得SHA一致。ECC主担当が同意境界と監査をレビュー。期限切れ・解除・3枠・再送防止を確認。自作fixtureの明示実行限定。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/automation.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-32。

### AT-32　自チャンネルの日別模擬実績と追加同意

基点 feat/at-31（先行 PR #71）、作業先 feat/at-32。PR #70・71 CI成功。中断時の404から再開。ECC主担当が認可境界、訂正・未確定・ゼロ・別チャンネル・再連携を検証。JST一日単位の明示同期限定。画面は次。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/analytics.py、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-33。

### AT-33　日別実績と内部原価を比較する画面

基点 feat/at-32（先行 PR #72）、作業先 feat/at-33。主担当がECCの調査・API設計・E2E・認可と台帳をレビュー。JST経過日単位、公開当日の長さは異なる。PCと360pxで同意・同期・時刻・形式・秒数・欠測・解除を確認、docs/screens/compare-*に保存。台帳未登録分は未確定。
テスト先行で未実装時の失敗を確認後、dotnet build src/Api、python3 tests/comparison.py、npm run build、node --test、tools/check.py、tools/check_ecc.py、差分検査成功。外部通信・実課金は未検証。次は AT-34。

### AT-33 追補　終了済みの同じJST暦日だけを比較

feat/at-33 → fix/complete-days。先行 #73。公開当日を除外できなかったE2Eを先に確認。翌日を1日目として終了済み24時間、日中取得は再取得待ち。npm run build、node --test、tests/comparison.py（PC・360px）、check.py、check_ecc.py成功。外部計測なし。次はAT-34。

### AT-34 手動承認した字幕幅を新規制作に固定し復元

fix/complete-days → feat/at-34。先行 #74。PR #72～74 CI成功（復元含む）。主担当がECC調査、404からテスト先行、API設計、実制作E2E、差分レビュー。制作登録時の幅未反映で3本同一となる失敗を修正。API・Worker build、Web build、node --test、tests/experiment.py、check.py、check_ecc.py成功。PC・360pxで仮説・保留・承認・評価保留・復元を確認。新規3本のMP4とSRTが12→6で変化し12に戻すと先頭と一致。枠に割当済みの既存動画は不変。字幕幅のみ、実投稿なし。次は独立サンプル・統合試験と資料更新。

### AT-32〜34 統合　制作時の字幕幅と独立サンプル、運用資料

feat/at-34 → feat/isolated-walkthrough。先行 #75 CI成功（復元含む）。主担当がECCの調査・API設計・E2E・レビュー・検証を実施。サンプル未実装で操作失敗、比較APIのcaptionWidth欠落でKeyErrorを確認して修正。空の一時PostgreSQLとWorkerでtests/sample.py、tests/experiment.py（trial_historyを含む）成功。実制作3本を模擬承認・予約・照合し、復元後も制作時の12・6・12文字で絞り込み可能。期限前409、期限後採用、別チャンネルへの切替、PC・360pxを確認。APIとWebのbuild、node --test、check.py、check_ecc.py成功。README、docs/implementation.md、docs/screensを更新。実接続・実投稿・料金発生なし。次は本PRのCI確認とdocs/implementation.mdの優先課題。

### 2026-12-21　初回の main 統合

#35〜#42、#44〜#76 の41件を #76 の先端 3fabdad から integration/at-01-34 にまとめた。#43 はすでに main にあり、#44 で取り込み済み。#35 の起動試験は #36 以降、#47〜49 のプレビュー試験の失敗は #50 のボタン指定修正以降で確認。全件を含む #76 の CI は復元を含めて成功。初回だけ復元先を #76 に固定し、main 起動手順を更新。最終結果は統合 PR の Actions と main の履歴で確認する。

統合後は main を基点に [実装範囲と本番前の課題](implementation.md) の先頭から再開する。外部API・実投稿・従量課金はいずれも保留。開発版は fixture、dryRun、手動承認で検証する。

統合レビューで、素材リンクの有効期限が他チャンネルの仮想時計に連動する点と、既定チャンネル専用の制作経路に別の workspace を指定できる点を修正。tests/objects.py で所有元の時計だけを進めた期限切れ、誤った指定の拒否、制作ジョブが増えないことを確認する。別チャンネルの制作には /workspaces/{scope}/jobs を使う。

### AT-35 更新順序のDB保証と重複送信防止（検証中）

main → feat/at-35。Refs #78。origin/main 0ceddc0 基点。主担当がECC調査・テスト先行・API設計・差分レビューを実施。修正前にDB待機の迂回、予算消尽後の予約成功、重複制作の同意受理を再現。APIビルド成功。tests/concurrency.py、budget.py、jobs.pyの最終結果とCIは保存時点で未確認。既存同意の重複保留を含む。実接続・実投稿なし。再開はこのブランチで検証後、AT-36（#79）へ。

#### AT-35　PR #80 保存後の確認

feat/at-35 の 2afff09 で API・Worker ビルド、一時 PostgreSQL で tests/concurrency.py、tests/budget.py、tests/jobs.py 成功。並行テストの同期にはローカルの libpq 補助を使用。新規同意の重複拒否、旧データの保留、承認・認可・品質・設定失効、上限到達、停止中の取消・照合を確認。check.py、check_ecc.py、差分検査成功。CI の Compose 版は利用者確認、待機なし。次回は #80 の最新CIと差分を確認し、失敗時は同PRで修正。その後 feat/at-35 先端から feat/at-36 を作成し #79 へ。tests/objects.py の既定経路の誤指定拒否を維持する。

### AT-36 チャンネル別の企画採択・台本・素材・編集と再生

feat/at-35 → feat/at-36。Refs #79。先行 #80（883e840、CI成功は利用者確認）。主担当がECC調査・テスト先行（新経路404）・API設計を実施。明示したチャンネルと版を検証し台帳・制作・再編集を分離。既定経路とtests/objects.pyは維持。API・Workerビルド、check.py、check_ecc.py成功。tests/studio.pyの実制作・再編集の最終結果、画面と資料はこのPRで追記予定。自作fixture、dryRun、手動承認のみ。

#### AT-36 設定履歴の回帰修正

4532e33 で tests/studio.py の2チャンネルと再編集は成功。tests/api.py 末尾が409となる回帰を再現し、設定自身の履歴取得を最新版検査から除外。修正後にAPI build、tests/api.py、tests/story.py成功。企画・収集の版検査は維持。次は画面と追加テスト。

#### AT-36 画面の途中保存

設定版を明示した収集・採択、台本確認、素材、編集、再生、字幕保存を接続。tests/studio.py の旧版操作拒否・再編集を含む再検証、Web build と node --test 成功。画面追加前に選択欄の不在を確認。次は2チャンネルの tests/studio_ui.py と既存経路確認・画像保存。

#### AT-36　PR #81 画面検証と資料保存

実装先端 60f93d6 の GitHub Actions 成功を確認。設定版2の別々のチャンネルで tests/studio_ui.py により PC（1280px）と360pxで月教材の収集、採用、台本確認、素材、編集、MP4再生、SRTダウンロードを確認。tests/board.py も成功。画像は docs/screens/studio-1280.png と studio-360.png。tests/studio.py で予算不足、停止、対象と版の不一致、他チャンネルの素材・再編集拒否、音声復旧と第2版を確認。設定履歴の409は a60261e で修正済み。再開時に tests/api.py、objects.py、story.py、tools/check.py、tools/check_ecc.py、差分検査を再実行して成功。今回の追記は資料・画像のみ。CI完了待ちはせず、次回は PR #81 先端とレビューを照合する。

教材は自作の月の図形とテスト音に限定。音声の再編集はAPIのみ。実生成・実投稿・有料処理は未実施。dryRun・手動承認を維持。

### AT-37　チャンネル別ライブラリと音声再編集

feat/at-36（824037d）→ feat/at-37。Refs #82。先行 #80 は55項目、#81 は57項目の CI 成功を確認し、両方ともレビュー投稿なし。ライブラリの対象を選択できないことを Node の模擬リクエストで再現。修正後は検索・字幕・疑似連携で選択先を確認。従来の API の停止判定は ConsoleRoutes、設定版付きは Scope にあることを確認。重複する判定を除き、両方を回帰試験に追加。選択先の設定版と動画の版を区別し、初版の音声欠落時だけ再編集を案内する。

tests/studio.py に停止・旧版・重複拒否と新版の品質確認、tests/studio_ui.py に幅360pxでの再編集、版比較、字幕保存、手動承認と失効、別チャンネルの確認を追加。tests/reload.py は明示した既定チャンネルの応答を待つ。再開時は先端の GitHub Actions を確認する。自作図形・テスト音・模擬連携のみ。実 API、実投稿、課金処理なし。

初回 CI で tests/reload.py が失敗。タイトルでの検索結果を改題すると元の検索に合致せず、承認失効を確認する前に対象が一覧から消えていた。検索中の改題後は制作 ID で同一動画を追跡し、テストで検索欄・ID・新タイトル・承認失効を確認する。停止判定は既存処理を維持。別途、ローカルで render.py と remux.py を実行し、30秒の無音初版と復旧後で映像ストリームの SHA-256 と SRT のバイト列が一致し、AAC 音声と音量判定が復旧したことを確認。

### AT-38　3つの企画から同一チャンネルで朝昼晩を模擬予約

#80、#81、#83 はレビュー・CI確認後に順に main へ統合し、各段階で検証済み先端と統合結果のツリー一致を確認。#78、#79、#82 完了。#84 は b96ce1f → feat/at-38。変更前に tests/images.py で orbit-1 の描画失敗、Node の模擬収集で星の検索欠落を再現。変更後に12場面の画像の違いと検索上限時の既存候補保持を確認。テスト用カタログ以外は台本を生成しない。tests/studio_ui.py から three_topics.py を呼び、採択と制作、別動画・字幕、未承認の送信拒否、3枠への手動承認と模擬予約、再照合と別チャンネルの不変性を確認する。

GitHub Actions で先端のビルド・通し試験・復元を確認する。模擬データ、テスト音、手動承認のみ。全体計画は #85。次は #86 の企画選定と見送り、続いて #87 の日次起動。外部連携、追加料金と実投稿は保留。

### AT-39　累計と直近増加を区別した企画選定

#86。先行 #95（3139246）→ feat/at-39。選定操作が存在しない状態をNodeで確認。設定版ごとに対象語、除外語、累計、増加数と間隔、同じ切り口の見送り期間を保存。選定理由と出典IDを直近1回分保存し、再評価して一致する間だけ画面に再表示する。集計値や外部本文を選定記録に複製しない。日時のない旧台本は重複候補として安全側に倒す。

ローカルのNode模擬確認（更新先の版・チャンネル切替・検索上限）、JSとPython構文、check.py、check_ecc.py、差分検査に成功。tests/workspace_ui.py と tests/studio_ui.py 内の selection.py で設定UI、初回・欠測・訂正・非公開、重複、別ジャンル、2出典、見送りと台帳不変を検証する。再開時は同じ先端の GitHub Actions を照合。自作教材のみ。選定は推薦までで生成・投稿・外部接続を起動しない。次は #87。

#95 の 3139246 は [全57ステップ成功](https://github.com/kay-1234/AutoTube/actions/runs/51067449391)。後続 #96 の初版 4168713 では全件見送り理由を区別できないことを Node で再現。対象動画なし、除外語、推薦条件未達を区別し、API保存・再読込・画面切替の試験を追加。ローカルで3種の案内を確認。次回は #96 の最新コミットのCIを参照する。

### 2026-12-23　AT-40　毎日の収集と制作・再起動

#95 と #96 は各57ステップの成功と差分を確認し、順に main へ統合。#84、#86 を完了。#87 は eff46f4 → feat/at-40。設定が存在しない状態で Node の定時設定テストが失敗。追加後は選択したチャンネルでの開始・停止と、直接送信しないことを確認。既存の枠作成、検索、推薦、予算、編集、照合処理を共用する。API と定時処理のロック順を統一。制作登録・台帳・枠は同じ DB トランザクションに含める。

tests/studio_ui.py から tests/daily.py を実行。隔離した Compose で仮想時計の2日間、APIの多重起動・再起動、承認と許可、期限切れ・停止・設定変更を検証する。ローカルは Node、構文、check.py、check_ecc.py、差分検査。再開時は最新PRのビルド・ブラウザ試験・復元を照合する。外部接続、実API、実送信、課金処理なし。次は #88 の費用と利用条件。

### 2026-12-23　AT-41　公開単価と費用の試算

#88。feat/at-40（319ea65）から feat/at-41。docs/setup.md の仮置き費用を docs/costs.md とオフラインで再計算できる単価表へ更新。tests/test_costs.py の未実装を確認後、9通り、再生成、TTS超過、固定費配賦、為替、未確定単価、予算超過を検査。tools/check.py からも実行する。契約・購入・鍵・API接続なし。#14 への受け渡しは試算JSONまで。次は #20 の鍵管理。#24 は実送信の前に非公開指定を必須化する。
