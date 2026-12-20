# AutoTube

開発版は外部キー不要のfixture専用です。実投稿は行いません。

`docker compose up --build -d --wait` で起動し http://127.0.0.1:8080 と /health/ready を確認します。`docker compose down` で停止します。
起動後「サンプル生成」を押すと30秒の動画を再生し、SRTを取得できます。[PC表示](docs/screens/preview-1280.png) · [360px表示](docs/screens/preview-360.png)

**現在は設計・バックログ段階。** このリポジトリには設計書、画面案、入力例、検査ツールがある。アプリの起動、AIへの接続、YouTubeへの投稿は今後実装する。

[最初の作業 AT-01](docs/backlog.md#at-01)　·　[34件のバックログ](docs/backlog.md)　·　[画面仕様](docs/ui.md)　·　[環境構築](docs/setup.md)

![運営画面の設計案。朝の予約、昼の承認待ち、夜の企画候補と、選んだ動画の確認項目を示す](docs/console.svg)

## 誰のどんな作業を減らすか

小規模な運営者が毎回、SNSを巡回し、企画を選び、音声と映像を作り、字幕を直し、投稿先を切り替えている。AutoTubeでは各枠を制作の起点にする。例えば昼の枠を開くと、話題の根拠、台本、縦動画、見積額、投稿先がまとまっている。誤字があれば字幕だけ直す。十分な根拠がなければ、その枠を見送れる。

```mermaid
flowchart TD
  A["YouTube・Google Trends・X"] --> B["候補と出典を確認"]
  B --> C["企画とシーン別の台本"]
  C --> D["画像・動画・ナレーション"]
  D --> E["字幕付き縦動画と品質検査"]
  E --> F{"公開条件を満たす？"}
  F -->|要修正| C
  F -->|承認済み| G["非公開で送信し予約"]
  F -->|見送り| H["理由を保存"]
  G --> I["公開結果と実績を確認"]
  I --> B
```

## 最初の到達点

1. **ローカル制作**　[AT-08](docs/backlog.md#at-08) までに外部キーなしで30秒の字幕付きMP4を再生できる。図形とテスト音を使う。
2. **初回運用**　[AT-27](docs/backlog.md#at-27) で1チャンネルの朝昼晩を疑似APIで通す。本番は運営者が承認した版のみ。実機での予約と取消を確認してから移行する。
3. **運用拡大**　[AT-28](docs/backlog.md#at-28) 以降でジャンル複製、ストレージ移行、配布、条件付き自動運転、公開後の改善へ進む。任意のX連携は [AT-12](docs/backlog.md#at-12)。

## 開発を始める

Python 3.10以上とGitで設計サンプルを検査できる。APIキー、Docker、課金は不要。

```sh
git clone https://github.com/kay-1234/AutoTube.git
cd AutoTube
python3 tools/check.py
```

|目的|読むもの|
|---|---|
|作業を決める|[依存関係・工数・受け入れ条件](docs/backlog.md)|
|機能とデータの流れを把握する|[要件、構成図、データ、処理の流れ](docs/design.md)|
|画面を設計する|[画面遷移・操作・異常時の表示](docs/ui.md)|
|環境や月額を見積もる|[環境構築と運用](docs/setup.md)|
|入力形式を見る|[チャンネル](examples/channel.json) · [絵コンテ](examples/story.json)|
|Issueを実装する|[開発手順](CONTRIBUTING.md) · [Codex向け手順](AGENTS.md)|

サンプルには架空のチャンネルを使用する。実在するアカウントの認証情報や未公開動画を公開リポジトリに入れない。
