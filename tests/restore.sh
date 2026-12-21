#!/bin/sh
# CI only: create an unused project and restore the prior build there.
set -eu
test "${GITHUB_ACTIONS:-}" = true
# The initial main branch has no Compose application. Exercise the last
# tested build in the stack for this one transition, never skip the test.
baseline=$1
if [ "$baseline" = "59a0c42494f549be72f0f603bf3586ba4f807e4a" ]; then
    baseline=3fabdad5b79517cfff64b3b47b3a9593bf7cb1e1
    git fetch --no-tags --depth=1 origin "$baseline"
fi
echo "Restore baseline: $baseline"
umask 077
dir=$(mktemp -d)
git archive "$baseline" >"$dir/source.tar"
tar xf "$dir/source.tar" -C "$dir"
export RELEASE_TAG="rollback-$GITHUB_RUN_ID"
prior() {
    docker compose -p "rollback-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT" -f "$dir/compose.yaml" -f "$PWD/compose.release.yaml" "$@"
}
backup() { docker compose exec -T db "$@"; }
docker compose stop worker api
backup pg_dump -U postgres -Fc postgres >"$dir/db.dump"
docker compose run --rm --no-deps -T --entrypoint tar worker -C /media -cf - . >"$dir/media.tar"
backup psql -U postgres -Atc "select channel||'/'||id from productions where state='complete' order by id" >"$dir/expected"
test -s "$dir/expected"
trap 'prior down' EXIT
prior build api worker
prior up -d --wait db
prior exec -T db pg_restore --exit-on-error -U postgres -d postgres <"$dir/db.dump"
prior run --rm --no-deps -T --entrypoint tar worker -xf - -C /media <"$dir/media.tar"
prior exec -T db psql -U postgres -Atc "select channel||'/'||id from productions where state='complete' order by id" >"$dir/restored"
cmp "$dir/expected" "$dir/restored"
prior run --rm --no-deps -T --entrypoint python3 worker -c '
from pathlib import Path
import sys,json,hashlib
for line in sys.stdin:
    root=Path("/media")/line.strip()
    editions=list(root.glob("*/manifest.json"))
    assert editions
    for manifest in editions:
        for item in json.loads(manifest.read_text()):
            blob=manifest.parent/item["Name"]
            assert hashlib.sha256(blob.read_bytes()).hexdigest().upper()==item["Hash"]
' <"$dir/restored"
prior up -d --wait --no-build
prior exec -T api curl -fsS http://localhost:8080/health/ready
