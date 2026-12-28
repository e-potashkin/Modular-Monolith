#!/usr/bin/env bash
# Deploys one image on the home server. It is the forced command of the deployment SSH key, so
# the only input is the commit SHA in SSH_ORIGINAL_COMMAND.
# Exit codes: 0 deployed, 1 deployment failed, 2 bad input.
#
# The caller's log is public. Print short status lines only; command output stays in state/deploy.log.
set -euo pipefail

readonly IMAGE=ghcr.io/e-potashkin/modular-monolith
sha="${SSH_ORIGINAL_COMMAND:-}"

if [[ ! "$sha" =~ ^[0-9a-f]{40}$ ]]; then
  echo "rejected: the input is not a commit SHA" >&2
  exit 2
fi

cd "$(dirname "$0")"
exec 9>state/lock
if ! flock -n 9; then
  echo "failed: another deployment is running" >&2
  exit 1
fi

readonly log=state/deploy.log
: >"$log"
previous="$(cat state/current-tag 2>/dev/null || true)"

compose() { # <tag> <compose arguments...>
  IMAGE_TAG="$1" docker compose "${@:2}" >>"$log" 2>&1
}

fail() {
  echo "failed: $1. Details are in $log on the server." >&2
  exit 1
}

echo "pull"
compose "$sha" pull app || fail "the image pull"

echo "database"
compose "$sha" up -d --wait postgres || fail "the database start"

echo "migrate"
compose "$sha" run --rm migrate || fail "the migration; the previous version keeps running"

echo "start"
if ! compose "$sha" up -d --wait app --wait-timeout 180; then
  if [[ -z "$previous" ]]; then
    fail "the readiness check; there is no previous version"
  fi
  echo "rollback"
  compose "$previous" up -d --wait app --wait-timeout 180 || fail "the readiness check and the rollback"
  fail "the readiness check; the previous version is running again"
fi

echo "$sha" >state/current-tag

# Old images fill the disk. A removal that fails is not a failed deployment.
docker images "$IMAGE" --format '{{.Tag}}' 2>>"$log" |
  { grep -E '^[0-9a-f]{40}$' || true; } |
  while read -r tag; do
    if [[ "$tag" != "$sha" ]]; then
      docker rmi "$IMAGE:$tag" >>"$log" 2>&1 || true
    fi
  done

echo "deployed $sha"
