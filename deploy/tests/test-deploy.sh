#!/usr/bin/env bash
# Tests deploy.sh against a fake docker. Needs no daemon.
set -uo pipefail

SOURCE="$(cd "$(dirname "$0")/.." && pwd)"
ROOT="$(mktemp -d)"
trap 'rm -rf "$ROOT"' EXIT

export OLD=1111111111111111111111111111111111111111
export NEW=2222222222222222222222222222222222222222

mkdir "$ROOT/bin"
cat >"$ROOT/bin/docker" <<'FAKE'
#!/usr/bin/env bash
echo "IMAGE_TAG=${IMAGE_TAG:-} $*" >>"$DOCKER_LOG"
echo DETAIL
echo DETAIL >&2
if [[ -n "${FAIL_ON:-}" && "$*" == *"$FAIL_ON"* && "${IMAGE_TAG:-}" == "${FAIL_TAG:-}" ]]; then
  exit 1
fi
if [[ "$1" == images ]]; then
  printf '%s\n%s\n' "$OLD" "$NEW"
fi
FAKE
printf '#!/usr/bin/env bash\nexit 0\n' >"$ROOT/bin/flock"
chmod +x "$ROOT/bin/docker" "$ROOT/bin/flock"
export PATH="$ROOT/bin:$PATH"

failures=0
problems=""

# Starts a case: a fresh install directory, optionally with a current tag.
setup() {
  problems=""
  DIR="$ROOT/$1"
  mkdir -p "$DIR/state"
  cp "$SOURCE/deploy.sh" "$SOURCE/compose.yml" "$DIR/" 2>/dev/null
  export DOCKER_LOG="$DIR/docker.log"
  : >"$DOCKER_LOG"
  export FAIL_ON="" FAIL_TAG=""
  if [[ -n "${2:-}" ]]; then echo "$2" >"$DIR/state/current-tag"; fi
}

run() {
  OUTPUT="$(SSH_ORIGINAL_COMMAND="$1" bash "$DIR/deploy.sh" 2>&1)"
  CODE=$?
}

expect() { # <description> <command...>
  local what="$1"
  shift
  "$@" >/dev/null 2>&1 || problems+="    expected $what"$'\n'
}

report() {
  if [[ -z "$problems" ]]; then
    echo "PASS $1"
  else
    echo "FAIL $1"
    printf '%s' "$problems"
    failures=$((failures + 1))
  fi
}

tag_is() { [[ "$(cat "$DIR/state/current-tag" 2>/dev/null)" == "$1" ]]; }
exit_is() { [[ "$CODE" == "$1" ]]; }
logged() { grep -qF -- "$1" "$DOCKER_LOG"; }
not_logged() { ! logged "$1"; }
waits_for_app() { [[ "$(grep -cF 'up -d --wait app' "$DOCKER_LOG")" == "$1" ]]; }

# --- rejects_non_sha
setup rejects_non_sha "$OLD"
for input in "" "main" "$NEW; id" "${NEW:0:39}"; do
  run "$input"
  expect "exit 2 for '$input', got $CODE" exit_is 2
done
expect "no docker call" test ! -s "$DOCKER_LOG"
report rejects_non_sha

# --- success
setup success "$OLD"
run "$NEW"
expect "exit 0, got $CODE" exit_is 0
order="$(grep -oE 'pull app|up -d --wait postgres|run --rm migrate|up -d --wait app' "$DOCKER_LOG" | paste -sd, -)"
expect "the step order, got '$order'" test "$order" = "pull app,up -d --wait postgres,run --rm migrate,up -d --wait app"
expect "the new tag" tag_is "$NEW"
expect "the old image removed" logged "rmi ghcr.io/e-potashkin/modular-monolith:$OLD"
expect "the new image kept" not_logged "rmi ghcr.io/e-potashkin/modular-monolith:$NEW"
report success

# --- pull_fails
setup pull_fails "$OLD"
FAIL_ON="pull" FAIL_TAG="$NEW"
run "$NEW"
expect "exit 1, got $CODE" exit_is 1
expect "no migration" not_logged "migrate"
expect "the app untouched" waits_for_app 0
expect "the old tag" tag_is "$OLD"
report pull_fails

# --- migration_fails
setup migration_fails "$OLD"
FAIL_ON="run --rm migrate" FAIL_TAG="$NEW"
run "$NEW"
expect "exit 1, got $CODE" exit_is 1
expect "the app untouched" waits_for_app 0
expect "the old tag" tag_is "$OLD"
report migration_fails

# --- not_ready_rolls_back
setup not_ready_rolls_back "$OLD"
FAIL_ON="up -d --wait app" FAIL_TAG="$NEW"
run "$NEW"
expect "exit 1, got $CODE" exit_is 1
last="$(grep -F 'up -d --wait app' "$DOCKER_LOG" | tail -1)"
expect "the old image started again, got '$last'" test "${last%% *}" = "IMAGE_TAG=$OLD"
expect "the old tag" tag_is "$OLD"
report not_ready_rolls_back

# --- first_deploy_not_ready
setup first_deploy_not_ready
FAIL_ON="up -d --wait app" FAIL_TAG="$NEW"
run "$NEW"
expect "exit 1, got $CODE" exit_is 1
expect "one start attempt" waits_for_app 1
expect "no current tag" test ! -e "$DIR/state/current-tag"
report first_deploy_not_ready

# --- output_is_quiet
setup output_is_quiet "$OLD"
run "$NEW"
expect "no command output, got: $OUTPUT" test "${OUTPUT/DETAIL/}" = "$OUTPUT"
expect "a status line" test -n "$OUTPUT"
expect "the detail in the log file" grep -q DETAIL "$DIR/state/deploy.log"
report output_is_quiet

if ((failures > 0)); then
  echo "$failures case(s) failed"
  exit 1
fi
