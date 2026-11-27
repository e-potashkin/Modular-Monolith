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
  if [ -f "$SLNX" ] && grep -Eq "<Project[[:space:]]+Path=\"src/Modules/$NAME/" "$SLNX"; then
    die 3 "collision: the solution file already lists projects under src/Modules/$NAME/. Nothing was written."
  fi
  if [ -f "$HOST_CSPROJ" ] && grep -E '<ProjectReference' "$HOST_CSPROJ" | grep -Eq "Modules[\\/]$NAME[\\/]"; then
    die 3 "collision: the host project already references src/Modules/$NAME/. Nothing was written."
  fi
}

install_template() {
  if ! dotnet new list mm-module 2>/dev/null | grep -q 'mm-module'; then
    dotnet new install "$REPO/.template/module" >/dev/null
  fi
}

generate() {
  local args=(--name "$NAME")
  [ -z "$ENTITY" ] || args+=(--entity "$ENTITY")
  install_template
  dotnet new mm-module "${args[@]}" -o "$REPO" >/dev/null
}

main() {
  parse_args "$@"
  validate_name
  check_collisions
  generate
  # T9: wire the solution and host, verify, roll back on failure (exit 4). T10: solution filter.
  echo "Created src/Modules/$NAME"
}

main "$@"
