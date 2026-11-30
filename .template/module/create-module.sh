#!/usr/bin/env bash
# create-module.sh <Name> [--entity <EntityName>]
#
# Exit codes: 0 created, 2 the name broke a rule, 3 the name collided with an existing module,
# 4 something failed and the checkout was restored, 5 something failed and the rollback could not
# finish, so the checkout needs restoring by hand.
# Exits 2 and 3 happen before anything is written. See docs/features/module-generator/contracts/cli.md.
# -E (errtrace) matters: without it bash does not run an ERR trap for a command that fails inside
# a shell function, and every step below runs inside one. The trap installed in main would be a
# safety net that never catches anything.
set -Eeuo pipefail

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
  # Matched in the shell, against the whole string. `grep` matches line by line, so a name
  # carrying a newline passed, and each later pattern built from it then matched two alternatives.
  if ! [[ "$NAME" =~ ^[A-Z][a-z0-9]*([A-Z][a-z0-9]*)*$ ]]; then
    die 2 "'$NAME' is not a capitalised name: use one capitalised word, optionally followed by further capitalised words and digits (for example Orders or OrderItems)."
  fi
  local reserved r lname; lname="$(lower "$NAME")"
  # Fail closed. If this file moves, an empty list would accept every reserved name in silence,
  # and a generator that drops a rule without saying so is worse than one that stops.
  [ -n "$SCHEMAS_CS" ] && [ -f "$SCHEMAS_CS" ] \
    || die 2 "cannot read the platform's reserved schema names: no Schemas.cs under src/SharedKernel."
  reserved="$(sed -nE 's/.*const string [A-Za-z]+ = "([^"]+)".*/\1/p' "$SCHEMAS_CS")"
  [ -n "$reserved" ] || die 2 "cannot read the platform's reserved schema names: $SCHEMAS_CS declares none."
  while IFS= read -r r; do
    [ -n "$r" ] || continue
    [ "$(lower "$r")" = "$lname" ] && die 2 "'$NAME' is a reserved name: the platform uses '$r' for its own schema."
  done <<<"$reserved"
  # The sample names the entity's type directly — `IRepository<Order>`, not an alias — because an
  # alias hides the one domain name a reader is looking for. That only works while the entity's
  # name differs from the module's: inside `ModularMonolith.Modules.Billing`, a type also called
  # `Billing` is shadowed by the namespace and every use of it fails to compile (CS0118). So the
  # generator refuses that pairing here rather than emitting a module that cannot build.
  local effective_entity="${ENTITY:-$(printf '%s' "$NAME" | sed -E 's/s$//')}"
  if [ "$effective_entity" = "$NAME" ]; then
    if [ -n "$ENTITY" ]; then
      die 2 "the entity '$ENTITY' has the same name as the module: inside the namespace ModularMonolith.Modules.$NAME a type of that name is shadowed by the namespace and will not compile. Pass a different --entity."
    fi
    die 2 "'$NAME' needs an explicit entity name: the default drops one trailing 's', which leaves '$NAME' itself, and inside the namespace ModularMonolith.Modules.$NAME a type of that name is shadowed by the namespace and will not compile. Pass --entity <EntityName>, for example: create-module.sh $NAME --entity ${NAME}Item."
  fi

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
  # A module can be present in the solution or the host with its folder already gone — the
  # half-deleted state this generator exists to prevent. The schema is the name lower-cased, so a
  # name differing only in capitalisation collides there as well.
  local other
  if [ -f "$SLNX" ]; then
    other="$(sed -nE 's/.*<Project[[:space:]]+Path="src\/Modules\/([^\/"]+)\/.*/\1/p' "$SLNX" | sort -u || true)"
    while IFS= read -r d; do
      [ -n "$d" ] || continue
      if [ "$d" != "$NAME" ] && [ "$(lower "$d")" = "$lname" ]; then
        die 2 "'$NAME' differs only in capitalisation (case) from '$d', which the solution still lists; both would use the schema '$lname'."
      fi
    done <<<"$other"
  fi
  if [ -f "$HOST_CSPROJ" ]; then
    other="$(grep -E '<ProjectReference' "$HOST_CSPROJ" | sed -nE 's/.*Modules[\\/]([^\\/]+)[\\/].*/\1/p' | sort -u || true)"
    while IFS= read -r d; do
      [ -n "$d" ] || continue
      if [ "$d" != "$NAME" ] && [ "$(lower "$d")" = "$lname" ]; then
        die 2 "'$NAME' differs only in capitalisation (case) from '$d', which the host still references; both would use the schema '$lname'."
      fi
    done <<<"$other"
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
BACKUP_DIR=""; MODULE_DIR=""; FILTER_FILE=""; SHARED_DIR=""; FILTER_DIR_EXISTED=""
FILTER_DIR="$REPO/solution-filters"
LAYERS=(Domain Application Infrastructure Api Contracts)
TESTS=(UnitTests IntegrationTests ApiTests)

record() { # before acting: pristine copies of what the wiring will change, and the one folder to remove
  BACKUP_DIR="$(mktemp -d)"
  cp -p "$SLNX" "$BACKUP_DIR/ModularMonolith.slnx"
  cp -p "$HOST_CSPROJ" "$BACKUP_DIR/host.csproj"
  # The host's bin and obj are not saved, because nothing here builds. Generation writes files,
  # `dotnet sln add` edits the solution and `dotnet add reference` edits one csproj — none of them
  # restores or compiles. The generator stopped creating the module's migration, which was the one
  # step that built the host and so the only reason its build output ever needed restoring.
  [ -d "$FILTER_DIR" ] && FILTER_DIR_EXISTED=yes || FILTER_DIR_EXISTED=no
  MODULE_DIR="$MODULES_DIR/$NAME"
  FILTER_FILE="$FILTER_DIR/$NAME.slnf"
  SHARED_DIR="$SHARED_CONTRACTS_DIR/$NAME"
}

rollback() { # site-message
  # Disarm first. The trap that called this is still armed, so a second interrupt — or a failing
  # command inside this function, now that -E is set — would re-enter rollback, find the backup
  # already gone, and exit 5 telling the author to restore a checkout that is whole.
  trap - INT TERM ERR

  local failed=()
  cp -p "$BACKUP_DIR/ModularMonolith.slnx" "$SLNX" || failed+=("ModularMonolith.slnx")
  cp -p "$BACKUP_DIR/host.csproj" "$HOST_CSPROJ" || failed+=("src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj")
  if [ -n "$MODULE_DIR" ]; then
    rm -rf "$MODULE_DIR" || true
    [ ! -e "$MODULE_DIR" ] || failed+=("src/Modules/$NAME")
  fi
  # The template writes the filter, so a failed run leaves one behind unless the rollback removes
  # it. The generation step creates the directory on a checkout that had none, and "as it was"
  # includes removing that empty directory too.
  [ -z "$FILTER_FILE" ] || rm -f "$FILTER_FILE" || failed+=("$FILTER_FILE")
  [ "$FILTER_DIR_EXISTED" != no ] || rmdir "$FILTER_DIR" 2>/dev/null || true
  if [ -n "$SHARED_DIR" ]; then
    rm -rf "$SHARED_DIR" || true
    [ ! -e "$SHARED_DIR" ] || failed+=("shared/ModularMonolith.Contracts/$NAME")
  fi
  if [ ${#failed[@]} -gt 0 ]; then
    echo "create-module: $1" >&2
    echo "create-module: the rollback could not undo: ${failed[*]}. Restore the tracked ones by hand" >&2
    echo "create-module: (git checkout); any bin or obj named above is build output, which a clean build rewrites." >&2
    # Not 4: a caller reading only the exit code must be able to tell a restored checkout from one
    # that still needs a hand.
    exit 5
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

verify_filter() { # the template writes solution-filters/<Name>.slnf; this reads it back
  # Test seam: CREATE_MODULE_FORCE_FAIL=filter fails HERE. The filter is template content now, so
  # the generator cannot fail to write it — but it can still arrive wrong, and that is the failure
  # this seam stands in for.
  [ "${CREATE_MODULE_FORCE_FAIL:-}" != filter ] || return 1

  [ -f "$FILTER_FILE" ] || return 1
  local p="ModularMonolith.Modules.$NAME" l t
  for l in "${LAYERS[@]}"; do
    grep -Fq "\"src/Modules/$NAME/$p.$l/$p.$l.csproj\"" "$FILTER_FILE" || return 1
  done
  for t in "${TESTS[@]}"; do
    grep -Fq "\"src/Modules/$NAME/tests/$p.$t/$p.$t.csproj\"" "$FILTER_FILE" || return 1
  done

  # The filter's SharedKernel list is template content, so it is fixed at the moment the template
  # was written rather than read from the solution. A SharedKernel project added or removed since
  # then would leave every generated filter wrong, and silently: the filter would still build.
  local entry
  while IFS= read -r entry; do
    grep -Fq "\"$entry\"" "$FILTER_FILE" || return 1
  done < <(sed -nE 's/.*<Project[[:space:]]+Path="(src\/SharedKernel\/[^"]+)".*/\1/p' "$SLNX")
}

report() {
  echo "Created:"
  # Source files only. Nothing here builds, so bin and obj should not exist; they are excluded
  # anyway, because a previous build of the author's may have left some.
  # Guarded: the run has succeeded by now, and a listing that fails must not turn it into a failure.
  (cd "$REPO" && find "src/Modules/$NAME" -type f -not -path '*/bin/*' -not -path '*/obj/*' 2>/dev/null | sort | sed 's/^/  /') || true
  (cd "$REPO" && find "shared/ModularMonolith.Contracts/$NAME" -type f -not -path '*/bin/*' -not -path '*/obj/*' 2>/dev/null | sort | sed 's/^/  /') || true
  echo "  solution-filters/$NAME.slnf"
  echo "Changed:"
  echo "  ModularMonolith.slnx"
  echo "  src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj"
  # The module has no migration, by design: the generator does not know the schema the author is
  # about to design, and a migration of the sample entity would freeze a table nobody wants. The
  # module's integration tests build their schema from the model until the first one exists.
  echo "Next step: model your aggregate, then create the module's first migration:"
  echo "  dotnet ef migrations add InitialCreate \\"
  echo "    --project src/Modules/$NAME/ModularMonolith.Modules.$NAME.Infrastructure \\"
  echo "    --startup-project src/Host/ModularMonolith.Host \\"
  echo "    --context ${NAME}DbContext \\"
  echo "    --output-dir Persistence/Migrations"
  echo "Then apply it:"
  echo "  dotnet run --project src/Host/ModularMonolith.Host -- migrate"
  echo "Elapsed: $((SECONDS - START))s"
}

main() {
  START=$SECONDS
  parse_args "$@"
  validate_name
  check_collisions
  record
  # From here the checkout is being changed. An interrupt, or any unguarded failure, rolls back the
  # way a failed step does — otherwise Ctrl-C during the slowest part leaves a half-made module.
  trap 'rollback "the run was interrupted or a step failed unexpectedly."' INT TERM ERR
  generate || rollback "generation failed."
  wire_and_verify
  verify_filter || rollback "the solution filter is missing or does not list the module's projects (solution-filters/$NAME.slnf)."
  trap - INT TERM ERR
  rm -rf "$BACKUP_DIR"
  report
}

main "$@"
