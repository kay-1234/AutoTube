# 30秒ショートの費用と接続判断

2026-12-23 確認 · [全体計画 #85](https://github.com/kay-1234/AutoTube/issues/85) · [比較 #88](https://github.com/kay-1234/AutoTube/issues/88) · [試算入力](../examples/costs.json)

**初回の候補は静止画6枚＋日本語音声。** まず同じ台本から冒頭だけ動かす版を作り、追加費用に見合うか比較する。月90本で冒頭5秒に約3,375円、全編30秒に約20,250円を追加する見積もり。開発版は引き続き自作図形とテスト音。外部サービスへの支出許可は全項目で **0円**。

## 予算の比較

1ドル150円は試算用の仮定。通常の公開単価を使い、再生成なし、TTS無料枠に他の消費がない場合の生成API従量分。各列は独立した利用例。計算後に円表示を丸める。

|構成|1本|1日3本|30日90本|90本と月額1,800円のホスト例|
|---|---:|---:|---:|---:|
|静止画6枚|45.25円|135.74円|4,072.28円|5,872.28円|
|同じ6枚＋冒頭5秒|82.75円|248.24円|7,447.28円|9,247.28円|
|同じ6枚から5秒ずつ6場面|270.25円|810.74円|24,322.28円|26,122.28円|

- 1本の台本は入力2,000・出力1,000トークンで 0.00165 USD。検索ツールや追加の校正は含めない。画像は 6 × 0.05 USD。動画は生成秒数 × 0.05 USD。音声は150文字。実際のトークン・文字数・生成秒数で精算する。
- 画像・動画の消費クレジット相当額と最初に購入する金額は異なる。税、換算手数料、従量通信、バックアップ、音楽・素材、外部検索、SNS、人件費、手元PCの電気代は別途。未決定の費用は保留。月額上限15,000円の例では、全編動画は従量分だけで上限超過。
- [ChatGPT と API の請求](https://help.openai.com/en/articles/9039756-managing-billing-for-chatgpt-and-the-api-platform)は別。既存の個人プラン代を新規API予算に含めない。定時起動、編集、保存、OAuth、送信照合は AutoTube 側の担当。

## オフラインで再計算する

Python 3.10以上の標準ライブラリのみ。外部に接続しない。各行の固定費は月90本で按分する。1本しか作らず契約を継続する月は固定費全額が必要。

```sh
python3 tools/costs.py
python3 tools/costs.py --fx 150 --fixed 1800 --limit 15000
python3 tools/costs.py --fx 160 --fixed 3000 --limit 15000 --extra 1 --used 1000000 --json
python3 tests/test_costs.py
```

`--extra` は全工程を丸ごと再生成する追加回数（0〜2）。部分再試行の実績は該当工程のみ台帳に追記する。`--used` は他の同月利用文字数。残り無料枠を一度だけ引く。固定費や上限未指定なら総額または上限判定は保留。単価変更時は入力のコピーを `--rates` で指定し、確認日、版、モデル、出典も更新する。未確定の単価は JSON の null にし、必要な行だけ保留する。

## どこで費用・許可が必要になるか

|工程|候補と公式資料|費用・制限と実行条件|代替|
|---|---|---|---|
|YouTubeの発見|[割当](https://developers.google.com/youtube/data/determine_quota_cost)・[派生指標](https://developers.google.com/youtube/terms/derived-metrics-policy)|既定は検索とアップロードが各100回/日、その他合計10,000単位/日。太平洋時間の午前0時に更新。2語×新着と人気×24回で96検索。追加ページや他チャンネルに注意。共有キャッシュを使い上限前に停止。再生差分や順位の利用は目的・追加条件の適用を確認するまで模擬のみ|手動入力|
|検索・SNS|[Google Trends](https://developers.google.com/search/apis/trends)・[X](https://docs.x.com/x-api/getting-started/pricing)|Trends API は限定アルファ。RSSの許諾や継続性も別途確認。Xは前払い従量。対象ごとの価格、保存・再利用条件、許可上限が未確認のため購入・取得しない|許諾済みのファイル|
|台本|[GPT-5.4 nano](https://developers.openai.com/api/docs/models/gpt-5.4-nano)・[データ利用](https://developers.openai.com/api/docs/guides/your-data)|通常入力0.20、出力1.25 USD/100万トークン。リージョン指定等は再見積もり。学習共有は既定で無効。濫用監視ログの原則最大30日と例外・保存設定を確認し、未許諾の本文は送らない|固定台本、[Geminiの単価](https://cloud.google.com/model-garden/pricing)|
|画像・動画|[Runway Dev料金](https://docs.dev.runwayml.com/guides/pricing/)・[上限](https://docs.dev.runwayml.com/usage/tiers/)・[出力](https://docs.dev.runwayml.com/assets/outputs/)・[利用規約](https://runway.com/terms-of-use)|1 credit は0.01 USD。gen4_image の720pが5 credits/枚、gen4_turbo が5 credits/秒。プロジェクト・モデル別制限、購入単位、入力権利と保存条件を確認。出力URLは一時的なので非公開で保存。利用者に提供する場合は画面のブランド表示・リンク要件も確認|自作画像＋FFmpegの動き|
|日本語音声|[Cloud TTS料金](https://cloud.google.com/text-to-speech/pricing)・[音声一覧](https://docs.cloud.google.com/text-to-speech/docs/list-voices-and-types)・[ログ](https://docs.cloud.google.com/text-to-speech/docs/data-logging)|Chirp 3 HD、例 ja-JP-Chirp3-HD-Aoede。月100万文字まで無料、超過は100万文字30 USD。90本で13,500文字。枠消費済みなら0.405 USD分の従量費。無料枠でも請求設定を伴うので保留|本人収録|
|保管|ローカル非公開ボリューム、[R2 Standard](https://developers.cloudflare.com/r2/pricing/)|R2 は月10 GB-monthまでの保管枠。操作回数、改定時期、削除とバックアップを含めて再計算するまで未採用。公開URLにしない|手元の追加ディスク|
|実行|既存機のCompose、[Droplet](https://www.digitalocean.com/pricing/droplets)|例 1 vCPU・2 GiB・月12 USD。契約前にFFmpegの時間・メモリ・空き容量を測る。性能保証なし。障害時は保留して重複を照合|既存の常時稼働機|
|投稿|[アップロード](https://developers.google.com/youtube/data/reference/rest/v3/videos/insert)・[公開範囲](https://developers.google.com/youtube/data/reference/rest/v3/videos)・[監査](https://developers.google.com/youtube/data/guides/quota_and_compliance_audits)|書込はOAuthとチャンネルID照合が必要。既定枠内の公開に一律の監査要件はない。OAuth審査と割当拡張は別に確認。公開範囲の省略は public になり得るため、初回は明示した private 以外を拒否。実送信と予約公開の許可を分ける|模擬受信側、手動でStudioに登録|

[YouTubeのデータ規定](https://developers.google.com/youtube/terms/developer-policies)に沿い、追加条件未適用の非認可統計は最長30日。アプリからの同意撤回ではトークンを直ちに無効化し、該当する認可済みデータを7日以内に削除する設計とする。元動画を流用せず、権利、合成表示、子ども向け判断、タイトル、宛先と日時を承認対象に含める。

## 台帳への受け渡し

[単価と精算 #14](https://github.com/kay-1234/AutoTube/issues/14) で `--json` の rates.version、checked、currency、models、source、usd と各行の units、linesUsd、fx、attempts を読み取る。確認日と単価適用日は別。適用期間、為替の根拠、残枠、契約、実行許可を照合するまで本番単価へ昇格させない。試算は常に authorized=false。上限判定は計画上の按分比較で、台帳では月の固定費を1回だけ引き、既払・予約中・未精算を差し引いた残額で再判定する。請求不明なら予約を維持し、自動再送しない。
