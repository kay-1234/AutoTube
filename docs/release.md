# 閉域の模擬配布・更新・切り戻し

配布物は同じ Git コミットの compose.yaml、compose.release.yaml、API と Worker のローカルイメージ、PostgreSQL 17.7、手順と第三者表示。一般公開は保留。

## 初回

1. [README](../README.md) の手順1で起動するコミットのSHAを確認し、同じ作業ツリーで開発版を起動・確認して停止する。配布時はブランチを切り替えず、compose.release.yaml がそのコミットに含まれることを確認する。手元の Docker に必要な依存を用意し、空の専用プロジェクトで次を実行する。

```sh
export COMPOSE_PROJECT_NAME=at-local
export COMPOSE_FILE=compose.yaml:compose.release.yaml
export RELEASE_TAG=$(git rev-parse --short HEAD)
docker compose config --quiet
docker compose build api worker
docker compose up --no-build --wait -d
docker compose ps
docker compose exec -T api curl -fsS http://localhost:8080/health/ready
```

2. 配布先でも同じタグ・構成を選ぶ。ローカルイメージは docker image save / load で移送し、転送前後の sha256sum を照合。外部レジストリへ push しない。ネットワークは internal、ポートはループバックのみ。README のキー参照とログイン、サンプル制作、模擬予約確認を行う。ブラウザから接続できないホストではポートを外に開けず README の開発用 Compose を使う。
3. API 再起動で管理者キーを交換し再ログイン。DB 鍵交換は新しい独立プロジェクトに復元して行う。TLS は同一ホスト上のリバースプロキシと管理下の証明書で終端し、HTTPS 強制、転送元の限定と Secure Cookie を検証するまでは外部公開禁止。TLS 実機試験は保留。

## 更新と復元

新規処理を停止し予約を照合。処理中がなくなってから以下を実行する。保存先は専用の非公開ディレクトリを使い、バックアップをGitに入れない。

```sh
umask 077
backup=$(mktemp -d)
docker compose stop worker api
docker compose exec -T db pg_dump -Fc -U postgres postgres > "$backup/db.dump"
docker compose run --rm --no-deps -T --entrypoint tar worker -C /media -cf - . > "$backup/media.tar"
sha256sum "$backup/db.dump" "$backup/media.tar" > "$backup/checksums"
```

旧タグ・コード・DB・媒体を一組で保全。新タグをビルドし API 起動時に移行する。ready、ジョブ滞留、ディスク使用量、ログイン、素材ハッシュ、取消警告を点検。不一致時は新環境を停止し、旧コードとタグ、未使用の COMPOSE_PROJECT_NAME に切り替える。

```sh
sha256sum -c "$backup/checksums"
docker compose up -d --wait db
docker compose exec -T db pg_restore --exit-on-error -U postgres -d postgres < "$backup/db.dump"
docker compose run --rm --no-deps -T --entrypoint tar worker -C /media -xf - < "$backup/media.tar"
docker compose up --no-build -d --wait
```

CI の [復元演習](../tests/restore.sh) は PR 先端のテスト用データを別プロジェクトに復元し、全完了制作の一覧と各版の SHA-256、復元先の ready を照合する。通常は PR の基点を復元先とする。初回の統合に限り、基点の `59a0c42` には Compose がないため、検証済みの #76（`3fabdad`）を使用する。破壊的移行に対する後方互換性は仮定しない。実運用では必ず移行前の組を使用する。

## 公開前の保留事項

- 模擬連携では OAuth 接続なし。実際のスコープ、公開区分、審査と API 監査の要否、YouTube 帰属表示は公開前に確認する。
- ECC の [MIT 表示](../third_party/ecc/LICENSE) を保持する。FFmpeg・libx264、Noto、Hangfire、Angular、コンテナ同梱物のライセンスと再配布・ソース提供義務、アプリ自体の利用許諾は未確定。
- プライバシー通知、保存期間、削除窓口と担当者、バックアップを含む削除手順、本人確認を確定するまで個人データを受け付けない。
