#!/usr/bin/env bash
# The body of the CI generate-and-build job: copy the repository to a scratch directory, generate a
# throwaway module there, build it and run its three suites. Needs no Docker and never writes to the
# real tree. Skips dotnet format and the repository's own suites to stay inside the three-minute budget.
set -euo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
NAME="Throwaway"
SCRATCH="$(cd "$(mktemp -d)" && pwd -P)"
COPY="$SCRATCH/repo"

cleanup() {
  dotnet new uninstall "$COPY/.template/module" >/dev/null 2>&1 || true
  rm -rf "$SCRATCH"
}
trap cleanup EXIT

echo "==> Copy the repository to $COPY"
mkdir -p "$COPY"
rsync -a --exclude .git/ --exclude bin/ --exclude obj/ --exclude TestResults/ --exclude solution-filters/ "$REPO/" "$COPY/"
bash "$COPY/.template/module/blank-modules.sh" "$COPY"  # the real tree carries Orders; the throwaway module starts from none

echo "==> Generate module $NAME in the copy"
bash "$COPY/.template/module/create-module.sh" "$NAME"

P="ModularMonolith.Modules.$NAME"
echo "==> Build the generated module"
dotnet build "$COPY/solution-filters/$NAME.slnf" --configuration Release

for suite in UnitTests IntegrationTests ApiTests; do
  echo "==> Test $P.$suite"
  dotnet test --project "$COPY/src/Modules/$NAME/tests/$P.$suite/$P.$suite.csproj" --configuration Release --no-build
done
echo "generate-and-build: OK"
