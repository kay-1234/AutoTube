#!/bin/sh
set -eu
url=http://127.0.0.1:8080
expect() {
  for n in $(seq 1 45); do
    if [ "$(curl -s --max-time 6 -o /dev/null -w '%{http_code}' "$url/health/ready")" = "$1" ]; then return; fi
    sleep 1
  done
  exit 1
}
expect 200
curl -fsS "$url/" | grep -q auto-tube
trap 'docker compose start db' EXIT
docker compose stop db
expect 503
docker compose start db
trap - EXIT
expect 200
