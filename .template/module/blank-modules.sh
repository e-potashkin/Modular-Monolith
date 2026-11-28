#!/usr/bin/env bash
# Usage: blank-modules.sh <repository copy>
# Returns a scratch COPY of the repository to the state before any module existed: removes every module
# folder, every module entry from the solution, every module reference from the host project and the
# solution filters. The verify scripts and the CI job body generate into a copy; since Orders became a
# real module, a plain copy of the tracked files already carries it. Never run this on the tracked tree.
set -euo pipefail
W="${1:?usage: blank-modules.sh <repository copy>}"
[ -f "$W/ModularMonolith.slnx" ] || { echo "blank-modules: $W is not a repository copy" >&2; exit 1; }

# The checks above are satisfied by the tracked tree itself, and what follows deletes every module,
# every solution filter and every module's wire contracts. Refuse the repository this script lives
# in, and refuse any directory that contains it: a copy is somewhere else by definition.
SELF_REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
TARGET="$(cd "$W" && pwd -P)"
if [ "$TARGET" = "$SELF_REPO" ] || case "$SELF_REPO/" in "$TARGET"/*) true ;; *) false ;; esac; then
  echo "blank-modules: refusing to blank '$TARGET': it is, or contains, this script's own repository ($SELF_REPO). Pass a scratch copy." >&2
  exit 1
fi
rm -rf "$W/src/Modules" "$W/solution-filters"
mkdir -p "$W/src/Modules"
# Each module also owns a folder of wire contracts in the shared package project.
find "$W/shared/ModularMonolith.Contracts" -mindepth 1 -maxdepth 1 -type d \
  ! -name bin ! -name obj -exec rm -rf {} + 2>/dev/null || true
python3 - "$W" <<'PY'
import re, sys, os
root = sys.argv[1]
slnx = os.path.join(root, "ModularMonolith.slnx")
s = open(slnx).read()
s = re.sub(r'[ \t]*<Folder Name="/src/Modules/[^"]*"\s*/>\r?\n', '', s)
s = re.sub(r'[ \t]*<Folder Name="/src/Modules/[^"]*">.*?</Folder>\r?\n', '', s, flags=re.S)
open(slnx, "w").write(s)
host = os.path.join(root, "src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj")
h = open(host).read()
h = re.sub(r'[ \t]*<ProjectReference Include="[^"]*[\\/]Modules[\\/][^"]*"\s*/>\r?\n', '', h)
open(host, "w").write(h)
PY
