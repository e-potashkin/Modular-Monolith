#!/usr/bin/env bash
# Decides whether the ci-ok gate passes, from the results of the jobs it depends on.
#
# Every job must have succeeded or been skipped, with ONE exception: the macOS leg of
# generator-cross-os when no hosted runner ever picked it up. GitHub cancels such a job after about
# fifteen minutes in the queue. That says nothing about the change, so it is a warning.
#
# A matrix job reports one result for all its legs, and "cancelled" also covers a job that was
# stopped half-way. The result alone therefore cannot tell the two apart, and the run's job list
# decides: a job that never started has no runner and no steps. Anything unclear fails the gate.
#
# Reads:
#   NEEDS      toJSON(needs)
#   JOBS_FILE  the run's job list as the API returns it. Optional: without it the script asks the
#              API, and only when generator-cross-os did not succeed. That needs GH_TOKEN with
#              `actions: read`.
set -euo pipefail

CROSS_OS="generator-cross-os"
WINDOWS="$CROSS_OS (windows-latest)"
MACOS="$CROSS_OS (macos-latest)"

fail() { echo "ci-ok: $*" >&2; exit 1; }

RESULTS="$(jq -r 'to_entries[] | "\(.key) \(.value.result)"' <<<"${NEEDS:?NEEDS is not set}")" \
  || fail "the job results could not be read"
[ -n "$RESULTS" ] || fail "there are no job results to check"
echo "$RESULTS"

CROSS_OS_OK=true
while read -r name result; do
  case "$result" in
    success|skipped) ;;
    *)
      [ "$name" = "$CROSS_OS" ] || fail "$name reported '$result'"
      CROSS_OS_OK=false
      ;;
  esac
done <<<"$RESULTS"

if [ "$CROSS_OS_OK" = true ]; then
  echo "ci-ok"
  exit 0
fi

if [ -n "${JOBS_FILE:-}" ]; then
  JOBS="$(cat "$JOBS_FILE")"
else
  JOBS="$(gh api --paginate \
    "repos/$GITHUB_REPOSITORY/actions/runs/$GITHUB_RUN_ID/attempts/$GITHUB_RUN_ATTEMPT/jobs?per_page=100")" \
    || fail "$CROSS_OS did not succeed, and the run's job list could not be read"
fi

# leg <name>: the job's conclusion, or "never-started" when no runner picked it up. --paginate prints
# one document per page, hence --slurp. A name that is absent or repeated is an error, not a guess.
leg() {
  jq -er --slurp --arg name "$1" '
    [.[].jobs[] | select(.name == $name)]
    | if length != 1 then error("expected one job named \($name), found \(length)") else .[0] end
    | if .conclusion == "cancelled" and (.runner_id // 0) == 0 and (.runner_name // "") == ""
         and (.steps | type == "array" and length == 0)
      then "never-started" else .conclusion end' <<<"$JOBS"
}

WINDOWS_RESULT="$(leg "$WINDOWS")" || fail "the result of $WINDOWS could not be read"
MACOS_RESULT="$(leg "$MACOS")" || fail "the result of $MACOS could not be read"

[ "$WINDOWS_RESULT" = success ] || fail "$WINDOWS reported '$WINDOWS_RESULT'"
[ "$MACOS_RESULT" = never-started ] || fail "$MACOS reported '$MACOS_RESULT'"

echo "::warning title=macOS was not checked::GitHub assigned no runner to $MACOS, so this run did not check the generator on macOS. Re-run all jobs to try again."
echo "ci-ok"
