#!/usr/bin/env bash
# create-module.sh <Name> [--entity <EntityName>]
#
# Exit codes: 0 created, 2 the name broke a rule, 3 the name collided with an existing module.
# Exits 2 and 3 happen before anything is written. See docs/features/module-generator/contracts/cli.md.
set -euo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
SLNX="$REPO/ModularMonolith.slnx"
HOST_CSPROJ="$REPO/src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj"
MODULES_DIR="$REPO/src/Modules"
SHARED_CONTRACTS_DIR="$REPO/shared/ModularMonolith.Contracts"
SCHEMAS_CS="$(find "$REPO/src/SharedKernel" -name Schemas.cs -print -quit 2>/dev/null || true)"

die() { # code message
  echo "create-module: $2" >&2
  exit "$1"
}

lower() { printf '%s' "$1" | tr '[:upper:]' '[:lower:]'; }

parse_args() {
  NAME=""; ENTITY=""
  local positional=0
  while [ $# -gt 0 ]; do
    case "$1" in
      --entity)
        [ $# -ge 2 ] || die 2 "--entity needs a value."
        ENTITY="$2"; shift 2 ;;
      *)
        if [ "$positional" = 0 ]; then NAME="$1"; positional=1
        else die 2 "unexpected argument '$1'. Usage: create-module.sh <Name> [--entity <EntityName>]"; fi
        shift ;;
    esac
  done
}

validate_name() { # exit 2, writes nothing
  [ -n "$NAME" ] || die 2 "the name is empty. Usage: create-module.sh <Name> [--entity <EntityName>]"
  if ! printf '%s' "$NAME" | grep -Eq '^[A-Z][a-z0-9]*([A-Z][a-z0-9]*)*$'; then
    die 2 "'$NAME' is not a capitalised name: use one capitalised word, optionally followed by further capitalised words and digits (for example Orders or OrderItems)."
  fi
  local reserved r lname; lname="$(lower "$NAME")"
  reserved="$(sed -nE 's/.*const string [A-Za-z]+ = "([^"]+)".*/\1/p' "$SCHEMAS_CS" 2>/dev/null || true)"
  for r in $reserved; do
    [ "$(lower "$r")" = "$lname" ] && die 2 "'$NAME' is a reserved name: the platform uses '$r' for its own schema."
  done
  if [ -d "$MODULES_DIR" ]; then
    local d base
    for d in "$MODULES_DIR"/*/; do
      [ -d "$d" ] || continue
      base="$(basename "$d")"
      if [ "$base" != "$NAME" ] && [ "$(lower "$base")" = "$lname" ]; then
        die 2 "'$NAME' differs only in capitalisation (case) from the existing module '$base'; both would use the schema '$lname'."
      fi
    done
  fi
}

check_collisions() { # exit 3, writes nothing; each message names exactly one site
  [ ! -e "$MODULES_DIR/$NAME" ] || die 3 "collision: the module folder src/Modules/$NAME already exists. Nothing was written."
  [ ! -e "$FILTER_DIR/$NAME.slnf" ] || die 3 "collision: the solution filter solution-filters/$NAME.slnf already exists. Nothing was written."
  [ ! -e "$SHARED_CONTRACTS_DIR/$NAME" ] || die 3 "collision: the shared wire contracts shared/ModularMonolith.Contracts/$NAME already exist. Nothing was written."
  if [ -f "$SLNX" ] && grep -Eq "<Project[[:space:]]+Path=\"src/Modules/$NAME/" "$SLNX"; then
    die 3 "collision: the solution file already lists projects under src/Modules/$NAME/. Nothing was written."
  fi
  if [ -f "$HOST_CSPROJ" ] && grep -E '<ProjectReference' "$HOST_CSPROJ" | grep -Eq "Modules[\\/]$NAME[\\/]"; then
    die 3 "collision: the host project already references src/Modules/$NAME/. Nothing was written."
  fi
}

install_template() {
  # Install THIS repository's template, always. Asking "is a template called mm-module listed?"
  # is not the same question: the registration can point at another checkout, or at a scratch copy
  # that has since been deleted, and generation then fails with "unable to locate the template
  # content". --force overwrites any registration carrying the same identity.
  dotnet new install "$REPO/.template/module" --force >/dev/null
}

generate() {
  local args=(--name "$NAME")
  [ -z "$ENTITY" ] || args+=(--entity "$ENTITY")
  install_template
  dotnet new mm-module "${args[@]}" -o "$REPO" >/dev/null
}

# Wiring, verification and rollback (exit 4). The rollback restores byte-for-byte copies of the two
# changed files and removes only the ONE recorded module folder; it never deletes by pattern.
BACKUP_DIR=""; MODULE_DIR=""; FILTER_FILE=""; SHARED_DIR=""
FILTER_DIR="$REPO/solution-filters"
LAYERS=(Domain Application Infrastructure Api Contracts)
TESTS=(UnitTests IntegrationTests ApiTests)

record() { # before acting: pristine copies of what the wiring will change, and the one folder to remove
  BACKUP_DIR="$(mktemp -d)"
  cp -p "$SLNX" "$BACKUP_DIR/ModularMonolith.slnx"
  cp -p "$HOST_CSPROJ" "$BACKUP_DIR/host.csproj"
  MODULE_DIR="$MODULES_DIR/$NAME"
  FILTER_FILE="$FILTER_DIR/$NAME.slnf"
  SHARED_DIR="$SHARED_CONTRACTS_DIR/$NAME"
}

rollback() { # site-message
  local failed=()
  cp -p "$BACKUP_DIR/ModularMonolith.slnx" "$SLNX" || failed+=("ModularMonolith.slnx")
  cp -p "$BACKUP_DIR/host.csproj" "$HOST_CSPROJ" || failed+=("src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj")
  if [ -n "$MODULE_DIR" ]; then
    rm -rf "$MODULE_DIR" || true
    [ ! -e "$MODULE_DIR" ] || failed+=("src/Modules/$NAME")
  fi
  [ -z "$FILTER_FILE" ] || rm -f "$FILTER_FILE" || failed+=("$FILTER_FILE")
  if [ -n "$SHARED_DIR" ]; then
    rm -rf "$SHARED_DIR" || true
    [ ! -e "$SHARED_DIR" ] || failed+=("shared/ModularMonolith.Contracts/$NAME")
  fi
  if [ ${#failed[@]} -gt 0 ]; then
    echo "create-module: $1" >&2
    echo "create-module: the rollback could not undo: ${failed[*]}. Restore them by hand (git checkout)." >&2
    exit 4
  fi
  rm -rf "$BACKUP_DIR"
  echo "create-module: $1 Every change was undone and the checkout is restored." >&2
  exit 4
}

wire_solution() {
  # Test seam: CREATE_MODULE_FORCE_FAIL=solution skips the real command; the read-back below still runs.
  [ "${CREATE_MODULE_FORCE_FAIL:-}" != solution ] || return 0
  local l t
  for l in "${LAYERS[@]}"; do
    dotnet sln "$SLNX" add --include-references false --solution-folder "src/Modules/$NAME" \
      "$MODULE_DIR/ModularMonolith.Modules.$NAME.$l/ModularMonolith.Modules.$NAME.$l.csproj" >/dev/null
  done
  for t in "${TESTS[@]}"; do
    dotnet sln "$SLNX" add --include-references false --solution-folder "src/Modules/$NAME/tests" \
      "$MODULE_DIR/tests/ModularMonolith.Modules.$NAME.$t/ModularMonolith.Modules.$NAME.$t.csproj" >/dev/null
  done
}

wire_host() {
  # Test seam: CREATE_MODULE_FORCE_FAIL=host skips the real command; the read-back below still runs.
  [ "${CREATE_MODULE_FORCE_FAIL:-}" != host ] || return 0
  # The boundary suite's wiring rule (R1) wants every module project declared by the host, not only Api.
  local l refs=()
  for l in "${LAYERS[@]}"; do
    refs+=("$MODULE_DIR/ModularMonolith.Modules.$NAME.$l/ModularMonolith.Modules.$NAME.$l.csproj")
  done
  dotnet add "$HOST_CSPROJ" reference "${refs[@]}" >/dev/null
}

verify_solution() { # prints the first project the solution does not list
  local p="ModularMonolith.Modules.$NAME" l t
  for l in "${LAYERS[@]}"; do
    grep -Eq "<Project[[:space:]]+Path=\"src/Modules/$NAME/$p.$l/$p.$l.csproj\"" "$SLNX" || { echo "$p.$l"; return 1; }
  done
  for t in "${TESTS[@]}"; do
    grep -Eq "<Project[[:space:]]+Path=\"src/Modules/$NAME/tests/$p.$t/$p.$t.csproj\"" "$SLNX" || { echo "$p.$t"; return 1; }
  done
}

verify_host() {
  local l
  for l in "${LAYERS[@]}"; do
    grep -E '<ProjectReference' "$HOST_CSPROJ" \
      | grep -Eq "Modules[\\\\/]$NAME[\\\\/]ModularMonolith.Modules.$NAME.$l[\\\\/]ModularMonolith.Modules.$NAME.$l.csproj" || return 1
  done
}

wire_and_verify() {
  local missing
  wire_solution || rollback "the solution change failed (slnx): dotnet sln add did not succeed."
  if ! missing="$(verify_solution)"; then
    rollback "the solution change did not take (slnx does not list $missing)."
  fi
  wire_host || rollback "the host change failed: dotnet add reference did not succeed."
  verify_host || rollback "the host change did not take (host project has no reference to the module's Api project)."
}

write_filter() { # the module's 8 projects and every SharedKernel project from the solution; no host (it references every module)
  local p="ModularMonolith.Modules.$NAME" l t entry list=()
  for l in "${LAYERS[@]}"; do list+=("src/Modules/$NAME/$p.$l/$p.$l.csproj"); done
  for t in "${TESTS[@]}"; do list+=("src/Modules/$NAME/tests/$p.$t/$p.$t.csproj"); done
  while IFS= read -r entry; do list+=("$entry"); done < <(
    sed -nE 's/.*<Project[[:space:]]+Path="(src\/SharedKernel\/[^"]+)".*/\1/p' "$SLNX")
  list+=("shared/ModularMonolith.Contracts/ModularMonolith.Contracts.csproj")
  mkdir -p "$FILTER_DIR" || return 1
  [ "${CREATE_MODULE_FORCE_FAIL:-}" != filter ] || return 1
  {
    printf '{\n  "solution": {\n    "path": "../ModularMonolith.slnx",\n    "projects": [\n'
    local i last=$((${#list[@]} - 1))
    for i in "${!list[@]}"; do
      printf '      "%s"' "${list[$i]}"
      [ "$i" = "$last" ] || printf ','
      printf '\n'
    done
    printf '    ]\n  }\n}\n'
  } >"$FILTER_FILE"
}

report() {
  echo "Created:"
  (cd "$REPO" && find "src/Modules/$NAME" -type f | sort | sed 's/^/  /')
  (cd "$REPO" && find "shared/ModularMonolith.Contracts/$NAME" -type f | sort | sed 's/^/  /')
  echo "  solution-filters/$NAME.slnf"
  echo "Changed:"
  echo "  ModularMonolith.slnx"
  echo "  src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj"
  echo "Next step: create the module's initial migration (run from the repository root; restore first, because the EF tools need the new projects' assets):"
  echo "  dotnet restore ModularMonolith.slnx"
  echo "  dotnet ef migrations add InitialCreate \\"
  echo "    --project src/Modules/$NAME/ModularMonolith.Modules.$NAME.Infrastructure \\"
  echo "    --startup-project src/Host/ModularMonolith.Host \\"
  echo "    --context ${NAME}DbContext \\"
  echo "    --output-dir Persistence/Migrations"
  echo "Elapsed: $((SECONDS - START))s"
}

main() {
  START=$SECONDS
  parse_args "$@"
  validate_name
  check_collisions
  record
  generate || rollback "generation failed."
  wire_and_verify
  write_filter || rollback "the solution filter could not be written (solution-filters/$NAME.slnf)."
  rm -rf "$BACKUP_DIR"
  report
}

main "$@"
