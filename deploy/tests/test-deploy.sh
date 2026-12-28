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
  printf 'POSTGRES_PASSWORD=x\nAPP_IMAGE=registry.test/owner/app\n' >"$DIR/.env"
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
expect "the old image removed" logged "rmi registry.test/owner/app:$OLD"
expect "the new image kept" not_logged "rmi registry.test/owner/app:$NEW"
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
# The rollback recreates the container, so its own log must be saved before that.
order="$(grep -E 'logs .*app|up -d --wait app' "$DOCKER_LOG" | awk '{print $1":"($0 ~ / logs / ? "logs" : "up")}' | paste -sd, -)"
expect "the failed app log saved before the rollback, got '$order'" \
  test "$order" = "IMAGE_TAG=$NEW:up,IMAGE_TAG=$NEW:logs,IMAGE_TAG=$OLD:up"
report not_ready_rolls_back

# --- first_deploy_not_ready
setup first_deploy_not_ready
FAIL_ON="up -d --wait app" FAIL_TAG="$NEW"
run "$NEW"
expect "exit 1, got $CODE" exit_is 1
expect "one start attempt" waits_for_app 1
expect "no current tag" test ! -e "$DIR/state/current-tag"
report first_deploy_not_ready

# --- closed_output_rolls_back
# A dropped connection or a cancelled job leaves the script writing to a pipe with no reader.
setup closed_output_rolls_back "$OLD"
FAIL_ON="up -d --wait app" FAIL_TAG="$NEW"
mkfifo "$DIR/pipe"
exec 8<>"$DIR/pipe"
exec 7>"$DIR/pipe"
exec 8<&-
SSH_ORIGINAL_COMMAND="$NEW" bash "$DIR/deploy.sh" >&7 2>&7
CODE=$?
exec 7>&-
expect "exit 1, got $CODE" exit_is 1
last="$(grep -F 'up -d --wait app' "$DOCKER_LOG" | tail -1)"
expect "the old image started again, got '$last'" test "${last%% *}" = "IMAGE_TAG=$OLD"
report closed_output_rolls_back

# --- published_on_ipv4_only
# The API has no authentication. An IPv6 address of the server can be public.
setup published_on_ipv4_only
expect "the app port bound to IPv4" grep -qF '"0.0.0.0:58080:8080"' "$DIR/compose.yml"
report published_on_ipv4_only

# --- no_image_name
setup no_image_name "$OLD"
echo "POSTGRES_PASSWORD=x" >"$DIR/.env"
run "$NEW"
expect "exit 1, got $CODE" exit_is 1
expect "a message that names APP_IMAGE, got: $OUTPUT" test "${OUTPUT/APP_IMAGE/}" != "$OUTPUT"
expect "no docker call" test ! -s "$DOCKER_LOG"
report no_image_name

# --- the_image_comes_from_the_server
setup the_image_comes_from_the_server
expect "no registry owner in the compose file or the script" \
  sh -c "! grep -qE 'ghcr\.io/[a-z0-9]' '$DIR/compose.yml' '$DIR/deploy.sh'"
report the_image_comes_from_the_server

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
