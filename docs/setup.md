# 環境構築と運用計画

[README](../README.md) · [実装順](backlog.md) · [設計](design.md)

## 開発版を試す

通常は `main` を使用する。Linux コンテナ対応の Docker Engine と Compose v2.24 以上を用意する。初回ビルドには依存取得の通信が必要。生成は自作図形・テスト音、収集と OAuth は固定応答のみ。外部キー不要で dryRun・手動承認。実投稿は行わない。

1. 初回は `git clone https://github.com/kay-1234/AutoTube.git` の後に `cd AutoTube`。既存の作業があれば別の空ディレクトリにクローンする。`git rev-parse HEAD` で起動するコミットを記録する。未統合の変更を試す場合だけ、対象の PR 番号を `N` に設定し、`git fetch origin "refs/pull/$N/head"` → `git switch --detach FETCH_HEAD` の順で実行する。`git rev-parse HEAD` と PR の先端 SHA が一致することを確認。すでに一致する場合は切替不要。
2. `docker compose up --build -d --wait` で起動し、http://127.0.0.1:8080/health/ready の HTTP 200 を確認する。
3. 自分だけが見られる端末で `docker compose exec -T api cat /tmp/autotube-auth/admin` を実行する。出力はログやチャットに貼らない。
4. http://127.0.0.1:8080/ の「管理者キー」に入力し「ログイン」を押す。API が再起動するとキーとセッションは無効になる。画面を再読み込みし、手順3からやり直す。
5. 実績比較は [READMEの独立サンプル手順](../README.md) で公開待ちなしに試せる。通常の制作は「サンプル生成」を押す。完成後に30秒の動画を再生し、「字幕を保存」で SRT を取得する。「ライブラリ」で制作結果を確認できる。
6. 「終了」でログアウトし、`docker compose down` で停止する。DB と媒体のボリュームは残る。

## 設計サンプルの検査

GitとPython 3.10以上を用意し、リポジトリ直下で次を実行する。外部サービスとの通信は発生しない。Windowsではpython3の代わりにpy -3を使える。

```sh
python3 --version
python3 tools/check.py
```

検査対象はサンプルの時刻・尺・投稿禁止設定、依存関係、文書リンクと図のXML。API契約・課金登録は実接続を検証する段階まで不要。

## 開発環境

Docker Engine と Compose v2.24 以上で実行する。初回のみ依存取得に通信が必要。SDK 10.0.102、Node 22.22.0、Angular 20.3.15、PostgreSQL 17.7 を使用。Web は API に同梱し 127.0.0.1:8080 のみ公開。DB パスワードは初回に専用ボリュームに自動生成する。

```sh
docker compose config --quiet
docker compose up --build -d --wait
curl -f http://127.0.0.1:8080/health/ready
sh tests/ready.sh  # 開発DBを一時停止し 200 → 503 → 200 を確認
docker compose down
```

起動時はDBの準備を待ち、マイグレーションを単一プロセスで実行する。停止時はボリュームを保持する。サンプルの確認方法は末尾を参照。

## 将来の実接続に向けた計画（この開発版では未対応）

|段階|準備と確認|有効化の条件|
|---|---|---|
|開発|固定応答、固定時計、ローカル保存に設定。外部送信を遮断|秘密情報なしで結合試験が通る|
|トレンド|YouTube Data APIの検索用キーに制限を設定。地域別のGoogle Trends RSSを設定。Xは任意|取得予算、規約、利用上限、取得時刻と保持期限が確認できる|
|AI制作|OpenAIとRunwayの開発用キーを秘密管理に登録。台本、画像、音声、動画を順に1件ずつ検証|単価を更新し、原価台帳と利用明細を突合。再生成上限を設定|
|投稿接続|Google CloudでData API、OAuth同意画面、WebクライアントとリダイレクトURIを設定。必要時のみAnalyticsの読取権限を追加|テスト用チャンネルのIDを照合し、解除・再認可を確認|
|予約試験|所有者の許可を得たテスト動画1本で非公開送信、未来日時の予約と取消を順番に検証|YouTube Studioと状態が一致。公開範囲・審査要否・トークン寿命を実環境で確認|
|本番|HTTPS、アクセス制限、監視、バックアップを設定し、対象チャンネルのみ手動承認で開始|外部予約の確認・取消と復元試験に合格。自動運転はAT-31で別に評価|

OAuthはオフラインアクセスを要求し、認可後のトークンはアプリの暗号鍵と別管理する。外部向けテスト状態では短期失効に注意する。初期例では秘密値を入れる欄そのものを設けない。実装時は認証先とAPIキーの参照名だけを設定に載せる。Googleアカウントの権限やAPIプロジェクトの状態によって実行可能な操作を本番前に確認する。

## 月次予算の例

30日 × 3枠、1本30秒、静止画6枚と冒頭動画5秒、音声150文字、画像と動画は再生成30%増、1ドル150円という仮定。金額は計画用の入力例で、契約時に再見積もりする。

|費目|仮定|月額の目安|
|---|---|---:|
|台本・検索|1本あたり入力2万、出力3千トークン、検索2回|655円|
|画像|540枚 × 1.3 × 0.05ドル|5,265円|
|動画|450秒 × 1.3 × 0.05ドル|4,388円|
|音声|1本0.03ドル|405円|
|X地域トレンド|360回 × 0.01ドル|540円|
|ホスト|月12ドルを仮置き|1,800円|
|合計|項目ごとに四捨五入|13,053円|

税、追加ストレージ、配信・通信費、音楽の権利料、開発工数、Xの本文取得は含まない。小型ホストでの同時処理数は負荷試験で決める。共有費は別台帳にし、チャンネルごとの変動費上限とプロジェクト全体の予算を二重計上しない。

## 障害対応

|検知|止める範囲|復帰の判断|
|---|---|---|
|予算不足・不明な請求|該当する有料処理|プロバイダーで費用を確認し予約額を精算|
|認可失効|対象チャンネルの投稿・読取|再認可で宛先IDを再照合。登録済み外部予約を確認|
|送信結果不明|該当枠の再送|既存セッション、動画ID、Studioを確認。確認できない間は保留|
|時刻超過|該当枠の公開|新しい日時で承認し直す|
|障害時の全停止|新規ジョブと実行中の次の外部操作|外部予約の残件を別に確認。必要な予約のみ取り消す|
|更新後の不整合|書き込みと外部送信|DBと素材を同じ復元点に戻し、外部状態と照合して再開|

## 実装時に確認する一次資料

- [YouTube 検索](https://developers.google.com/youtube/data/v3/docs/search/list) · [割り当て](https://developers.google.com/youtube/data/determine_quota_cost) · [動画の公開設定](https://developers.google.com/youtube/data/v3/docs/videos) · [Analytics](https://developers.google.com/youtube/analytics/metrics)
- [認可](https://developers.google.com/youtube/data/guides/authentication) · [OAuthの期限](https://developers.google.com/identity/protocols/oauth2) · [開発者ポリシー](https://developers.google.com/youtube/terms/developer-policies) · [指標の扱い](https://developers.google.com/youtube/terms/developer-policies-guide)
- [収益化](https://support.google.com/youtube/answer/1311392?hl=ja) · [合成メディア開示](https://support.google.com/youtube/answer/14328491?hl=ja) · [Google Trends](https://support.google.com/trends/answer/3076011?hl=ja)
- [OpenAI](https://developers.openai.com/api/docs/pricing) · [Runway](https://docs.dev.runwayml.com/guides/pricing/) · [X](https://docs.x.com/x-api/getting-started/pricing) · [Lightsail](https://docs.aws.amazon.com/lightsail/latest/userguide/amazon-lightsail-bundles.html) · [R2](https://developers.cloudflare.com/r2/pricing/)

設定は GET /channels/space-demo?revision=1 で取得（版省略で最新）。PUT /channels/{id} は取得時の revision、新規は 0 を指定。日本時間の3枠、JPY、手動・dryRun、外部接続無効のみ受け付ける。起動後 python3 tests/api.py で検証。

POST /productions に {"key":"新しいUUID","channelId":"space-demo","revision":1} を渡し、GET /productions/{UUID} で確認。同じキーは再利用する。python3 tests/jobs.py docker compose restart worker で同時投入と工程間の再起動を検証。

動画単体の検査は sh tests/render.sh（FFmpeg、libass、libx264、Noto Sans CJK JP、fontconfig、Python 3 と Pillow が必要）。生成先で story.json の字幕だけ直し python3 /app/render.py --captions-only を実行すると図形・音声を再利用する。入力は検証済みfixture限定。

ローカル素材は media ボリューム内の チャンネル/制作UUID/制作版/ に manifest.json とともに保存する。API では読み取り専用。dotnet run --project tests/Assets で隔離と欠損処理を確認する。

## 30秒サンプルを確認する

起動後 http://127.0.0.1:8080 で「サンプル生成」を押す。設定確認、台本検証、書き出しの順に進む。プレーヤーで再生し「字幕を保存」で SRT を取得する。同じブラウザで再読込しても同じ制作を参照する。「別の制作として再生成」で新しい ID を作成する。失敗時は表示された工程の原因を取り除いて「この工程から再試行」を押す。制作中に Worker が停止した場合は docker compose start worker で復帰し、リース満了まで最大5分待つ。

結合検査は事前に Chrome または Chromium と Python の playwright パッケージ（CI は 1.51.0）を用意し、起動後に python3 tests/preview.py を実行する。外部へのページ通信を遮断し、連打、再生、字幕取得、PC・360px幅、疑似失敗応答を検証する。画像は artifacts に出力する。API はローカル開発専用で管理者ログイン必須。外部公開しない。

## 鍵不要の収集 fixture

POST /channels/space-demo/searches に {"region":"JP","term":"月","since":"2026-01-01T00:00:00Z","until":"2026-02-01T00:00:00Z"} を送る。期間は開始含む、終了含まず。検索結果は経路別に取得し、180秒以下は短尺候補とする。Shorts の確定判定はしない。API 環境変数 SearchLimit（既定3ページ）と SearchMinutes（既定60分）は全チャンネル共有。部分取得は limited、枠切れは429と nextAt。同じ条件は次回までキャッシュ。開発専用の固定データで、管理者ログイン必須。検査は初期状態のテスト用DBで行う。

GET /videos/{動画ID}/observations は直近30日の履歴。POST は observedAt（UTC）、viewCount（欠測時null）、hidden（非公開）を指定する。同時刻は訂正扱い。読み書き時と API 起動時・以後1時間ごとに30日超の履歴を削除する。

POST /feeds/JP に xml フィールドで国別の固定 RSS 2.0 を投入。GET /feeds/JP は直近の正常な一覧。64KiBまで。リンクは参照表示用で取得しない。

「企画候補」は GET /channels/space-demo/topics で設定版に紐づく検索、JPフィードのキーワード一致、手入力を取得。POST は term、末尾 /{候補ID}/decisions は action（accept/hold/reject）と reason を受け取る。承認や投稿には連動しない。

模擬台帳 GET/POST /channels/{id}/reservations。job（UUID）、revision、units、product（fixture）、attempt（初回0）で予約。PUT /channels/{id}/reservations/{job}?attempt=0 の actual に実績円または不明時null。月は予約時の日本時間、固定円単価で換算係数1。外部決済なし。

POST /channels/{id}/x-fixtures は tests/xfixture.py の模擬要求だけを扱う。regional と counts を独立指定。mockKey は真偽値で本物の鍵を渡さない。simulate429 時は60秒待機。月枠不足は state=budget。

「企画候補」→「収集サンプルを表示」で新着・人気の検索、12万→15万の2点観測、固定RSSを投入する。space-demo と JP のテストデータが更新される。時刻は日本時間。

企画候補で YouTube「月」を採用し、POST /channels/space-demo/drafts に job（新しいUUID）、topic（yt-moon）、scenario（normal）を渡す。検証済みの固定出典だけを扱い、検証成功後も review に留める。検査は search.py → rss.py → topics.py → drafts.py の順。

POST /drafts/{job}/motions に mode（still、intro、full）と timeout（模擬応答消失）を指定。GET /drafts/{job}/motions/{task} で1時間以内に描画指示を取得。不明時は confirmFallback として残し、再送しない。

Worker の speech.py は文字ごとの自作テスト音で発話を模擬する。story.json の dictionary と lineWidth（上限12）を参照し、尺超過時は timing.json に短縮候補を返す。人声・音声サービスは使わない。

## 台本から承認待ちまでのローカル検査

外部接続のない専用テスト環境でのみ実行する。開発データと分けるため、別の空の Compose プロジェクトと空いている 8080 番を使う。CI はテスト専用の新しい DB を使う。次の手順は同じ企画を再投入すると重複判定になる。

```sh
docker compose -p autotube-check up --build -d --wait
python3 tests/search.py
python3 tests/rss.py
python3 tests/quality.py
docker compose -p autotube-check down
```

1. YouTube の月の図形サンプルを手動採用扱いにし、固定台本を検査する。未知の出典や自由入力から台本は生成しない。
2. 描画タスク取得後 POST /productions/{task}/edits に sourceVerified、rightsKnown、disclosed の真偽値を送る。missingAudio は試験用の任意項目。シーン数と音声の模擬費用を予約・記録し、Worker が plan.json、静止画、テスト音、字幕、動画、検査結果を同じ版に保管する。
3. 完了後 GET /productions/{task}/quality で判定する。出典・利用条件・合成表示は手動確認値。PUT で確認値だけを更新できる。音声トラック欠落時は POST /productions/{task}/repairs に {"stage":"speech"} を送ると、保存済みのミックス音と映像を再利用して第2版を作る。音源自体が欠損・破損した場合は復旧できない。
4. 合格時も awaitingApproval、publishable=false のまま。重複検査は同一チャンネルの切り口完全一致。映像の知覚的な類似判定は行わない。

## 管理者認証

Linux Compose の API 起動時、開発用のランダムキーを /tmp/autotube-auth に生成する。ローカル端末で `docker compose exec -T api cat /tmp/autotube-auth/admin` を実行して管理者キー欄に入力する。表示を共有・記録しない。キーは再起動で更新。セッションは4時間、終了ボタンで破棄。limited は同名範囲の設定参照のみ。/health/ready と静的画面を除きログイン必須。変更時は X-CSRF が必要。監査は GET /audit の直近100件。HTTP のためループバック専用。

疑似OAuthは /channels/space-demo 配下の authorizations → callbacks → connection。demo-jp と demo-alt のみ。state は5分、認可は1時間。refreshes で更新、DELETE connection で解除。clock は隔離した疑似運用時刻だけを秒単位で進める。

POST /slots に date（日本の暦日 YYYY-MM-DD）を指定する。GET /slots?date=... で確認し、PUT /slots/{id}/production に production（制作UUID）を渡す。設定版変更時は未送信枠を再計算し、期限後は見送る。

POST /slots/{id}/uploads は承認済みの対象に限り outcome=ok、disconnect、lost と destination を受け取る。バイト位置とセッションをローカル模擬保存する。結果不明は同じセッションを /reconciliations で照合する。

POST /slots/{id}/schedules に at（承認済み日時）、outcome（ok、lost）を送る。時刻変更には再承認が必要。取消は cancellations。202 は再送せず reconciliations で模擬側の結果を読み直す。

「本日の運営」で疑似連携し、翌日などの未来日を選び「3枠を作成」。対象動画を選び、実際に出典・権利・表示を確認して子ども向け区分を指定。「手動承認」→「非公開送信」→「模擬予約」。確認は「照合」、取り消す場合は「予約取消」。停止は既存予約を取り消さない。

疑似受信側を独立保存する。schedules と cancellations は ok、failed（明示失敗）、notReached（未到達）、lost（受信後応答消失）だけを受け付ける。reconciliations の outcome=unavailable は202で警告を維持。確認できるまで再送をしない。

「チャンネル」で設定だけを複製し、編集対象を選択して時刻・ジャンル・月上限を変更する。複製先は独立した疑似接続、制作ジョブ、素材と台帳を持つ。管理者は全体を扱い、limited ロールは同名チャンネルだけ参照できる。「本日の運営」の運営チャンネルで切り替える。複製先の疑似宛先は demo-alt。切替後に疑似連携と手動確認が必要。

### 非公開バケットの模擬検査

新しいプロジェクトで MEDIA_BACKEND=private を API と Worker の両方に指定する。実 R2 やネットワークを使わず、media ボリュームの objects 配下を使う。30日経過後は論理的に非表示。物理削除は行わない。POST /workspaces/{scope}/jobs/{id}/links で name と seconds（1〜300）を指定する。取得は署名、ロール、期限、管理範囲を照合し、API再起動時にも失効する。署名URLを共有しない。

バックアップ前に API と Worker を停止する。同じ時点の PostgreSQL ダンプと media ボリュームを非公開で保管し、同じバックエンド設定の空環境に復元する。起動前に channel・制作 UUID・版別の manifest.json と SHA-256 を照合し、不一致なら起動を保留する。dotnet run --project tests/Assets で両方式の保存・復元契約を確認する。

### 模擬自動運転
既定は手動。管理者セッションと CSRF 検証の下で、連携済みの宛先・品質確認済みの自作素材を割り当てた枠（最大3件）・日次上限・7日以内の期限・非公開・規約同意を POST /automation に指定する。POST /automation/runs で一度だけ評価し、DELETE /automation で今後の実行を解除する。登録済みの模擬予約は別途取消が必要。リクエスト例は tests/automation.py。常駐実行や実送信は行わない。
