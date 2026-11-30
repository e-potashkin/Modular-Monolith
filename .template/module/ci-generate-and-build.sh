#!/usr/bin/env bash
# The body of the CI generate-and-build job: copy the repository to a scratch directory, generate a
# throwaway module there, build the whole solution with it, prove the host would discover it, check
# its formatting and run the suites that need no database. Needs no Docker and never writes to the
# real tree. It skips the repository's own suites, and the generated module's IntegrationTests, to
# stay inside its budget: those need a database, and verify-migration.sh covers them in the job that
# has one.
set -euo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
NAME="Throwaway"
ENTITY="Item"
SCRATCH="$(cd "$(mktemp -d)" && pwd -P)"
COPY="$SCRATCH/repo"

cleanup() {
  dotnet new uninstall "$COPY/.template/module" >/dev/null 2>&1 || true
  rm -rf "$SCRATCH"
}
trap cleanup EXIT

echo "==> Copy the repository to $COPY"
mkdir -p "$COPY"
# `--exclude .git` without a trailing slash: in a worktree or submodule checkout .git is a
# regular file, and a pattern ending in / would match only the directory, so the file would be
# copied and blank-modules.sh would refuse the copy as a checkout.
# `/solution-filters/` is anchored at the copy's root on purpose: the repository's own filters are
# dropped so the throwaway module starts from none, but the template carries a solution-filters/
# folder of its own now, and an unanchored pattern would exclude that too — leaving a template that
# generates no filter and a job that fails for a reason nothing in it names.
rsync -a --exclude .git --exclude bin/ --exclude obj/ --exclude TestResults/ --exclude /solution-filters/ "$REPO/" "$COPY/"
bash "$COPY/.template/module/blank-modules.sh" "$COPY"  # the real tree carries Orders; the throwaway module starts from none

echo "==> Generate module $NAME in the copy"
bash "$COPY/.template/module/create-module.sh" "$NAME" --entity "$ENTITY"

P="ModularMonolith.Modules.$NAME"
echo "==> Build the generated module through its own solution filter"
(cd "$COPY" && dotnet build "solution-filters/$NAME.slnf" --configuration Release)

# The filter excludes the host by design (AC-14), so the filter build cannot show that the host
# still compiles with the new module. Build the whole solution for that.
echo "==> Build the whole solution, host included"
(cd "$COPY" && dotnet build ModularMonolith.slnx --configuration Release)

# Discovery reads the host's dependency manifest for project libraries named *.Modules.* (ADR-0002).
# If the module is not listed there, the host will not find it however well it compiles.
echo "==> The host's dependency manifest lists the generated module"
DEPS="$COPY/src/Host/ModularMonolith.Host/bin/Release/net11.0/ModularMonolith.Host.deps.json"
[ -f "$DEPS" ] || { echo "no dependency manifest at $DEPS" >&2; exit 1; }
for layer in Domain Application Infrastructure Api Contracts; do
  grep -q "\"$P.$layer/" "$DEPS" \
    || { echo "the host's dependency manifest does not list $P.$layer, so discovery cannot find it" >&2; exit 1; }
done

echo "==> Check the generated module's formatting"
(cd "$COPY" && dotnet format "solution-filters/$NAME.slnf" --verify-no-changes --no-restore)

# IntegrationTests are left out on purpose: they apply the module's migrations to a container.
#
# Run from inside the copy. `dotnet test` writes TestResults/ relative to the working directory,
# not to the project, so running it from the real checkout drops a directory there — which this
# script promises never to do, and which verify-ci-job.sh catches.
for suite in UnitTests ApiTests; do
  echo "==> Test $P.$suite"
  (cd "$COPY" && dotnet test --project "src/Modules/$NAME/tests/$P.$suite/$P.$suite.csproj" --configuration Release --no-build)
done
echo "generate-and-build: OK"
