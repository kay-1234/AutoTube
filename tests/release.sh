#!/bin/sh
set -eu
release() { docker compose -f compose.yaml -f compose.release.yaml "$@"; }
release config --quiet
release config --format json | python3 -c '
import json,sys
config=json.load(sys.stdin)
services=config["services"]
assert all(services[s]["pull_policy"]=="never" for s in ("api","worker"))
assert services["api"]["ports"][0]["host_ip"]=="127.0.0.1"
assert not services["db"].get("ports")
assert config["networks"]["default"]["internal"]
'
