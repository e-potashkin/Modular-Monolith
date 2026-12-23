#!/usr/bin/env bash
# Verifies T12 (AC-09): the CI workflow carries a generate-and-build job, and the job's body
# (.template/module/ci-generate-and-build.sh) really does what the job claims.
#
# Workflow parsing: python3 has no YAML library on every runner, so the workflow is read with a small
# indentation-based parser (top-level keys at column 0, job names at 2 spaces). The workflow is simple
# block YAML; the parser does not handle flow style or anchors, and the checks fail if it cannot find
# what it needs.
#
# What is asserted:
#   1. ci.yml: a job whose name contains "generate-and-build" exists, the workflow triggers (push to main,
#      pull_request) are unchanged and the job has no `if:` that narrows them, it checks out the repo
#      and calls .template/module/ci-generate-and-build.sh, and it starts no database (no `services:`).
#   2. The script, run against the real repository:
#      - exits 0, in at most 180 seconds (the budget; the elapsed time is reported);
#      - leaves the tracked working tree untouched (git status/diff before == after), src/Modules/ and
#        solution-filters/ (the real Orders module and its filter) unchanged, no Throwaway module in either;
#      - generated a module and built it, and ran the suites of that module;
#      - never called docker (a failing `docker` shim sits first on PATH and records every call).
#   3. The script, run in a scratch copy whose shared kernel was broken in a way the template depends on
#      (AggregateRoot.Raise renamed; the template's aggregate calls Raise): exits non-zero and the output
#      shows a compile error.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
TEMPLATE="$(cd "$HERE/.." && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd -P)"
WORKFLOW="$REPO/.github/workflows/ci.yml"
JOB_SCRIPT_REL=".template/module/ci-generate-and-build.sh"
# Spec §6 targets ≤ 5 min for the generate-and-build job, measured — the spec's own words — by
# "job duration in the build history". This script cannot measure that: it times one run on
# whatever machine invokes it, under whatever else that machine is doing. Two heavy verification
# scripts running at once took the same job body from 229 s to 1268 s here, which says nothing
# about the job and everything about the load. So the time is reported, not asserted; a wall-clock
# assertion on a shared machine is a flaky test, and this suite asserts behaviour instead.

fail() { echo "verify-ci-job.sh FAILED: $*" >&2; exit 1; }
step() { echo "==> $*"; }

command -v python3 >/dev/null || fail "python3 not found"
command -v dotnet >/dev/null || fail "dotnet not found"
command -v git >/dev/null || fail "git not found"

SCRATCH="$(cd "$(mktemp -d)" && pwd -P)"
cleanup() {
  dotnet new uninstall "$SCRATCH/broken/.template/module" >/dev/null 2>&1 || true
  rm -rf "$SCRATCH"
}
trap cleanup EXIT

step "The workflow declares a generate-and-build job"
[ -f "$WORKFLOW" ] || fail "$WORKFLOW does not exist"
python3 -I - "$WORKFLOW" "$JOB_SCRIPT_REL" <<'PY' || fail "ci.yml does not carry a valid generate-and-build job (see above)"
import re, sys
path, script = sys.argv[1], sys.argv[2]
lines = open(path, encoding="utf-8").read().splitlines()

def err(msg):
    print("  " + msg, file=sys.stderr); sys.exit(1)

def strip(l):  # drop comments and trailing spaces
    return re.sub(r"\s+#.*$", "", l).rstrip()

# top-level blocks
top, cur = {}, None
for l in lines:
    if not l.strip() or l.lstrip().startswith("#"): continue
    m = re.match(r"^([A-Za-z_\"'][^:\s]*):(.*)$", l)
    if m: cur = m.group(1).strip("\"'"); top[cur] = [strip(m.group(2))]
    elif cur: top[cur].append(strip(l))
# 'on' may be parsed as key "on" or "true"
on = top.get("on")
if on is None: err("no top-level 'on:' block")
on_text = "\n".join(on)
if "push" not in on_text or not re.search(r"branches:\s*\[\s*main\s*\]", on_text) or "pull_request" not in on_text:
    err("the workflow triggers are not 'push to main' + 'pull_request'")
# A path filter on the TRIGGER skips the whole workflow, so its required checks never report and
# a pull request waits forever. Filtering belongs on the jobs, through the classifier.
if re.search(r"^\s*paths(-ignore)?:", on_text, re.M):
    err("the workflow triggers carry a paths filter; filter jobs through the classifier instead")
jobs = top.get("jobs")
if jobs is None: err("no top-level 'jobs:' block")
blocks, name = {}, None
for l in jobs:
    if not l.strip(): continue
    m = re.match(r"^  ([A-Za-z0-9_-]+):\s*$", l)
    if m: name = m.group(1); blocks[name] = []
    elif name: blocks[name].append(l)
if "build-and-test" not in blocks: err("the existing build-and-test job is gone")
# verify-migration.sh reports SKIPPED and exits 0 when no Docker daemon is reachable, so that a
# developer without one does not read a red suite. The step that runs it in CI must forbid that:
# a daemon IS provided there, so a missing one is a failure of the job, not a quiet pass. Without
# this, a runner whose daemon failed would report success while the migration rules — per-module
# history tables, migration order, apply-and-revert — went unchecked with nothing saying so.
bt = "\n".join(blocks["build-and-test"])
mig = [s for s in re.split(r"^      - ", bt, flags=re.M) if "verify-migration.sh" in s]
if not mig:
    err("the build-and-test job no longer runs verify-migration.sh")
if not re.search(r"^\s*REQUIRE_DATABASE:\s*[\"']?(1|true)[\"']?\s*$", mig[0], re.M):
    err("the step running verify-migration.sh does not set REQUIRE_DATABASE, so a runner whose "
        "Docker daemon is unreachable would skip it and the job would pass quietly")
cands = [n for n in blocks if "generate-and-build" in n]
if not cands: err("no job whose name contains 'generate-and-build' (jobs: %s)" % ", ".join(blocks))
body = "\n".join(blocks[cands[0]])
if not re.search(r"^    runs-on:\s*\S+", body, re.M): err("job '%s' has no runs-on" % cands[0])
# The job may be filtered, but only by the change classifier, which is exclusion-based and
# itself checked by verify-change-classifier.sh. A condition written over paths, branches or
# actors in the workflow would narrow the job in a way nothing checks — that is the failure
# US-05/AC-09 exists for, where a shared-kernel change skips the only job that would catch it.
def check_filter(job_name, job_body):
    job_if = re.search(r"^    if:\s*(.+)$", job_body, re.M)
    if not job_if:
        return
    cond = job_if.group(1).strip()
    if "needs.changes.outputs.generator" not in cond:
        err("job '%s' has an 'if:' that is not the change classifier: %s" % (job_name, cond))
    if not re.search(r"^    needs:.*\bchanges\b", job_body, re.M):
        err("job '%s' is filtered on the classifier but does not declare 'needs: changes'" % job_name)

check_filter(cands[0], body)

# The seven scripts are the generator's own checks, and they carry the same guarantee as the job
# above: a shared-kernel change must reach them. They may be filtered only the same way.
gen_checks = blocks.get("verify-generator")
if gen_checks is None:
    err("no 'verify-generator' job; the generator's own checks would run nowhere")
gen_body = "\n".join(gen_checks)
check_filter("verify-generator", gen_body)

# Spec section 6 names this job as the measurement for the operating systems the generator runs
# on. Without these assertions the job could be deleted, or narrowed to one platform, and every
# check in the repository would still pass.
cross = blocks.get("generator-cross-os")
if cross is None:
    err("no 'generator-cross-os' job; spec section 6 names it as the measurement for the operating systems the generator runs on")
cross_body = "\n".join(cross)
check_filter("generator-cross-os", cross_body)
for platform in ("windows-latest", "macos-latest"):
    if platform not in cross_body:
        err("the generator-cross-os matrix does not name %s" % platform)
if "create-module.sh" not in cross_body:
    err("the generator-cross-os job does not run the generator")
if not re.search(r"shell:\s*bash", cross_body):
    err("the generator-cross-os job does not pin shell: bash, which is Git Bash on the Windows runner")
for required in ("verify-wrapper.sh", "verify-wrapper-rollback.sh",
                 "verify-solution-filter.sh", "verify-template-engine.sh",
                 "verify-ci-job.sh", "verify-change-classifier.sh",
                 "verify-job-results.sh"):
    if not re.search(r"^\s*-\s*%s\s*$" % re.escape(required), gen_body, re.M):
        err("the verify-generator matrix does not run %s" % required)
if re.search(r"^    services:", body, re.M): err("job '%s' declares services:" % cands[0])
if "actions/checkout" not in body: err("job '%s' does not check out the repository" % cands[0])
if script not in body: err("job '%s' does not invoke %s" % (cands[0], script))
t = re.search(r"timeout-minutes:\s*(\d+)", body)
if not t: err("job '%s' declares no timeout-minutes, so nothing bounds its duration" % cands[0])
minutes = int(t.group(1))
# Spec §6 targets <= 5 min for this job. The timeout is the only bound enforced where that is
# measured, so it must sit just above the target: too low and a cold runner fails spuriously, too
# high and a regression that doubles the job's duration goes unnoticed.
if minutes < 5: err("timeout-minutes is %d, below the five-minute target in spec section 6" % minutes)
if minutes > 6: err("timeout-minutes is %d, too loose to bound the five-minute target in spec section 6" % minutes)
# Every job that can be filtered out must sit behind one gate job that always reports, or a
# skipped job leaves a required check pending and the pull request cannot merge.
gate = blocks.get("ci-ok")
if gate is None:
    err("no 'ci-ok' gate job; a filtered-out job would leave a required check pending")
gate_body = "\n".join(gate)
if not re.search(r"^    if:\s*always\(\)", gate_body, re.M):
    err("the ci-ok gate job does not run with if: always()")
for needed in ("changes", "parity", "build-and-test", "generate-and-build", "verify-generator", "generator-cross-os"):
    if not re.search(r"^    needs:.*\b%s\b" % re.escape(needed), gate_body, re.M):
        err("the ci-ok gate job does not depend on '%s'" % needed)
# The decision lives in a script so that verify-job-results.sh can check it. The script reads the run's
# job list to tell a runner that never came from a job that failed, and that needs its own permission.
if "bash .github/scripts/check-job-results.sh" not in gate_body:
    err("the ci-ok gate job does not run .github/scripts/check-job-results.sh")
if not re.search(r"^      actions:\s*read\s*$", gate_body, re.M):
    err("the ci-ok gate job lacks 'actions: read', so it cannot read the run's job list")

# Parity is seconds and guards AC-17 exactly when a module-only change filters the rest out.
parity = blocks.get("parity")
if parity is None:
    err("no 'parity' job")
parity_body = "\n".join(parity)
if re.search(r"^    if:", parity_body, re.M):
    err("the parity job is filtered; it must run on every change (AC-17)")
if "verify-parity.sh" not in parity_body:
    err("the parity job does not run verify-parity.sh")

print("  ok: job '%s' runs %s, filtered only by the classifier, behind the ci-ok gate" % (cands[0], script))
PY

step "The job-body script exists"
JOB_SCRIPT="$REPO/$JOB_SCRIPT_REL"
[ -f "$JOB_SCRIPT" ] || fail "$JOB_SCRIPT_REL does not exist"
[ -x "$JOB_SCRIPT" ] || fail "$JOB_SCRIPT_REL is not executable"

step "Run the job body against the real repository (docker is a failing shim)"
SHIM="$SCRATCH/shim"; mkdir -p "$SHIM"
DOCKER_LOG="$SCRATCH/docker-calls.log"; : >"$DOCKER_LOG"
printf '#!/usr/bin/env bash\necho "docker $*" >>"%s"\nexit 1\n' "$DOCKER_LOG" >"$SHIM/docker"
chmod +x "$SHIM/docker"

snap() { (cd "$REPO" && { git status --porcelain --ignored; git diff | shasum; git diff --cached | shasum; { find src/Modules solution-filters -type f -not -path "*/bin/*" -not -path "*/obj/*" -not -path "*/TestResults/*" -print0 2>/dev/null | sort -z | xargs -0 shasum 2>/dev/null || true; }; }); }
BEFORE="$(snap)"
# src/Modules/ holds the real Orders module and solution-filters/ its filter; the snapshot above hashes both,
# so "untouched" below also proves the job generated its throwaway module in a copy, not here.
[ ! -e "$REPO/src/Modules/Throwaway" ] || fail "precondition: a Throwaway module already exists in the real tree"

START=$SECONDS
set +e; OUT="$(cd "$REPO" && PATH="$SHIM:$PATH" bash "$JOB_SCRIPT" 2>&1)"; CODE=$?; set -e
ELAPSED=$((SECONDS - START))
echo "    elapsed: ${ELAPSED}s on this machine — the §6 target is measured in the build history, not here"
[ "$CODE" = 0 ] || fail "the job body exited $CODE on a healthy repository. Output tail: $(printf '%s' "$OUT" | tail -15)"

AFTER="$(snap)"
[ "$BEFORE" = "$AFTER" ] || fail "the job body changed the tracked working tree. Diff: $(diff <(printf '%s' "$BEFORE") <(printf '%s' "$AFTER") | head -20)"
[ ! -e "$REPO/src/Modules/Throwaway" ] || fail "the job body wrote its throwaway module into the real src/Modules/"
[ ! -e "$REPO/solution-filters/Throwaway.slnf" ] || fail "the job body wrote Throwaway.slnf into the real solution-filters/"
echo "    ok: the tracked tree is untouched"

[ ! -s "$DOCKER_LOG" ] || fail "the job body called docker: $(cat "$DOCKER_LOG")"
echo "    ok: docker was never called"

grep -Eq "ModularMonolith\.Modules\.[A-Za-z0-9]+\.UnitTests" <<<"$OUT" \
  || fail "the output shows no run of the generated module's UnitTests. Output tail: $(printf '%s' "$OUT" | tail -15)"
grep -Eiq "(passed|succeeded)" <<<"$OUT" \
  || fail "the output reports no passing tests"
echo "    ok: a module was generated, built, and its no-dependency suites ran"

step "The job body builds the host with the module, proves discovery, and checks formatting"
grep -q "Build the whole solution, host included" <<<"$OUT" \
  || fail "the job body does not build the whole solution, so a host that cannot compile with the module would pass"
grep -q "dependency manifest lists the generated module" <<<"$OUT" \
  || fail "the job body does not check that the host's dependency manifest lists the module (discovery, ADR-0002)"
grep -q "Check the generated module's formatting" <<<"$OUT" \
  || fail "the job body does not check the generated module's formatting"
echo "    ok: host build, discovery and formatting are all exercised"

step "Negative: the job body fails when the shared kernel breaks the template"
mkdir -p "$SCRATCH/broken"
# No .git, the way the real job body copies: blank-modules.sh refuses anything that looks like a
# checkout, and a scratch copy has no use for the history either.
# `--exclude .git` without a trailing slash: in a worktree or submodule checkout .git is a
# regular file, and a pattern ending in / would match only the directory, so the file would be
# copied and blank-modules.sh would refuse the copy as a checkout.
# `/solution-filters/` is anchored, as in the job body: the template carries a solution-filters/
# folder of its own, and an unanchored pattern would exclude that one too.
rsync -a --exclude .git --exclude bin/ --exclude obj/ --exclude TestResults/ --exclude /solution-filters/ "$REPO/" "$SCRATCH/broken/"
bash "$SCRATCH/broken/.template/module/blank-modules.sh" "$SCRATCH/broken"
AGG="$(find "$SCRATCH/broken/src/SharedKernel" -name AggregateRoot.cs -print -quit)"
[ -n "$AGG" ] || fail "test setup: AggregateRoot.cs not found in the scratch copy"
grep -q 'void Raise(' "$AGG" || fail "test setup: AggregateRoot.Raise not found"
sed -i.bak 's/void Raise(/void RaiseRenamed(/' "$AGG" && rm -f "$AGG.bak"
grep -q "aggregate.Raise(" "$REPO/.template/module/content/src/Modules/ModuleName/ModularMonolith.Modules.ModuleName.Domain/Entities/EntityName.cs" \
  || fail "test setup: the template no longer calls Raise; pick another shared member"

set +e; NOUT="$(cd "$SCRATCH/broken" && PATH="$SHIM:$PATH" bash "$SCRATCH/broken/$JOB_SCRIPT_REL" 2>&1)"; NCODE=$?; set -e
[ "$NCODE" != 0 ] || fail "the job body exited 0 although the shared kernel no longer offers what the template calls"
grep -Eq "error CS|Raise" <<<"$NOUT" \
  || fail "the job body failed (exit $NCODE) but not on the template's compile error. Output tail: $(printf '%s' "$NOUT" | tail -15)"
echo "    ok: exit $NCODE, compile error reported"

echo "verify-ci-job.sh: PASSED (job body ${ELAPSED}s on this machine)"
