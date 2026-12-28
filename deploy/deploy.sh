#!/usr/bin/env bash
# Deploys one image on the home server. It is the forced command of the deployment SSH key, so
# the only input is the commit SHA in SSH_ORIGINAL_COMMAND.
# Exit codes: 0 deployed, 1 deployment failed, 2 bad input.
#
# The caller's log is public. Print short status lines only; command output stays in state/deploy.log.
set -euo pipefail

# A dropped connection or a cancelled job closes the output. The deployment, and above all the
# rollback, must still finish, so a status line that cannot be written is ignored.
trap '' PIPE HUP
say() {
  echo "$1" 2>/dev/null || true
}

sha="${SSH_ORIGINAL_COMMAND:-}"

if [[ ! "$sha" =~ ^[0-9a-f]{40}$ ]]; then
  say "rejected: the input is not a commit SHA" >&2
  exit 2
fi

cd "$(dirname "$0")"

# The server, not the caller, decides which image runs. The setup script writes its name.
IMAGE="$(sed -n 's/^APP_IMAGE=//p' .env)"
readonly IMAGE
if [[ -z "$IMAGE" ]]; then
  say "failed: .env has no APP_IMAGE. Run the setup script on the server again." >&2
  exit 1
fi

exec 9>state/lock
if ! flock -n 9; then
  say "failed: another deployment is running" >&2
  exit 1
fi

readonly log=state/deploy.log
: >"$log"
previous="$(cat state/current-tag 2>/dev/null || true)"

compose() { # <tag> <compose arguments...>
  IMAGE_TAG="$1" docker compose "${@:2}" >>"$log" 2>&1
}

fail() {
  say "failed: $1. Details are in $log on the server." >&2
  exit 1
}

say "pull"
compose "$sha" pull app || fail "the image pull"

say "database"
compose "$sha" up -d --wait postgres || fail "the database start"

say "migrate"
compose "$sha" run --rm migrate || fail "the migration; the previous version keeps running"

say "start"
if ! compose "$sha" up -d --wait app --wait-timeout 180; then
  # Saved now: the rollback recreates the container and its log goes with it.
  compose "$sha" logs --no-color --tail 200 app || true
  if [[ -z "$previous" ]]; then
    fail "the readiness check; there is no previous version"
  fi
  say "rollback"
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

say "deployed $sha"
