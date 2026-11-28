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
HOST_OUT=""; HOST_OUT_SAVED=()
FILTER_DIR="$REPO/solution-filters"
LAYERS=(Domain Application Infrastructure Api Contracts)
TESTS=(UnitTests IntegrationTests ApiTests)

record() { # before acting: pristine copies of what the wiring will change, and the one folder to remove
  BACKUP_DIR="$(mktemp -d)"
  cp -p "$SLNX" "$BACKUP_DIR/ModularMonolith.slnx"
  cp -p "$HOST_CSPROJ" "$BACKUP_DIR/host.csproj"
  # Creating the migration restores and builds the host, which rewrites its project.assets.json and
  # the generated nuget props from a csproj that references the new module. Undoing the csproj
  # without undoing those leaves a `dotnet build --no-restore` resolving against an assets file
  # that names projects the rollback has deleted.
  HOST_OUT="$(dirname "$HOST_CSPROJ")"
  # Both, because both are removed on rollback and neither is tracked: "restore it by hand with
  # git checkout" cannot bring back build output. A run that fails before anything is built must
  # still leave a developer's existing output exactly as it was.
  HOST_OUT_SAVED=()
  local out
  for out in obj bin; do
    if [ -d "$HOST_OUT/$out" ]; then
      cp -R "$HOST_OUT/$out" "$BACKUP_DIR/host-$out"
      HOST_OUT_SAVED+=("$out")
    fi
  done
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
  [ -z "$FILTER_FILE" ] || rm -f "$FILTER_FILE" || failed+=("$FILTER_FILE")
  # write_filter creates the directory before it can fail, so a checkout that had none keeps an
  # empty one unless the rollback removes it too. "As it was" includes that.
  [ "$FILTER_DIR_EXISTED" != no ] || rmdir "$FILTER_DIR" 2>/dev/null || true
  if [ -n "$SHARED_DIR" ]; then
    rm -rf "$SHARED_DIR" || true
    [ ! -e "$SHARED_DIR" ] || failed+=("shared/ModularMonolith.Contracts/$NAME")
  fi
  if [ -n "$HOST_OUT" ]; then
    # Both: the host deps.json in bin names the module assemblies and is what discovery reads,
    # and obj carries the package assets. Remove, then read back before restoring — without the
    # read-back a surviving directory would receive the backup INSIDE itself, the copy would
    # succeed, and the run would claim a restored checkout.
    local out
    for out in obj bin; do
      rm -rf "$HOST_OUT/$out" || true
      if [ -e "$HOST_OUT/$out" ]; then
        failed+=("src/Host/ModularMonolith.Host/$out")
      elif [[ " ${HOST_OUT_SAVED[*]-} " == *" $out "* ]]; then
        cp -R "$BACKUP_DIR/host-$out" "$HOST_OUT/$out" \
          || failed+=("src/Host/ModularMonolith.Host/$out")
      fi
    done

    # The restored project file keeps its original timestamp and the outputs just removed were
    # newer, so touch it: otherwise MSBuild can judge the host up to date and skip the rebuild.
    touch "$HOST_CSPROJ" 2>/dev/null || true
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

run_ef_migrations_add() { # infrastructure-project-dir
  # Test seam: CREATE_MODULE_FORCE_FAIL=migration fails HERE, after the restores and the build, so
  # the rollback is exercised on a tree that has really been written to and built — which is what a
  # genuine migration failure looks like.
  [ "${CREATE_MODULE_FORCE_FAIL:-}" != migration ] || return 1

  dotnet ef migrations add InitialCreate \
    --project "$1/ModularMonolith.Modules.$NAME.Infrastructure.csproj" \
    --startup-project "$HOST_CSPROJ" \
    --context "${NAME}DbContext" \
    --output-dir Persistence/Migrations
}

RESTORE_SECONDS=0

create_migration() {
  # A module with no migration never gets its schema or its table from the migration pass, so
  # AC-02 — "its migrations have been applied" — cannot hold until someone runs this by hand. The
  # generator runs it, and the files land inside the module folder, which the rollback removes.
  local infra="$MODULE_DIR/ModularMonolith.Modules.$NAME.Infrastructure"
  local log started
  log="$(mktemp)"
  started=$SECONDS
  # Only the package restores are subtracted from the reported elapsed time. The §6 target
  # excludes package restore and nothing else, so the build and the EF invocation below — the
  # generator's own work — stay inside the figure that target is measured by.

  # The EF tools build the startup project, which now references the new module, so its package
  # assets must exist first. On failure the tool's own output is shown: it carries the compile
  # error, and a bare "it did not work" leaves the author with nowhere to look.
  if ! (cd "$REPO" && dotnet restore "$HOST_CSPROJ" >"$log" 2>&1) \
    || ! (cd "$REPO" && dotnet tool restore >>"$log" 2>&1) \
    || ! { RESTORE_SECONDS=$((SECONDS - started)); (cd "$REPO" && dotnet build "$HOST_CSPROJ" --no-restore >>"$log" 2>&1); } \
    || ! (cd "$REPO" && run_ef_migrations_add "$infra" >>"$log" 2>&1); then
    cat "$log" >&2
    rm -f "$log"
    return 1
  fi
  rm -f "$log"

  # The migration lands inside the module folder, which the rollback removes wholesale.
  [ -n "$(find "$infra/Persistence/Migrations" -name '*_InitialCreate.cs' ! -name '*.Designer.cs' -print -quit 2>/dev/null)" ] || return 1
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
  # Source files only. Creating the module's migration builds the host, so bin and obj exist by
  # now; they are build output, not files the author was handed.
  # Guarded: the run has succeeded by now, and a listing that fails must not turn it into a failure.
  (cd "$REPO" && find "src/Modules/$NAME" -type f -not -path '*/bin/*' -not -path '*/obj/*' 2>/dev/null | sort | sed 's/^/  /') || true
  (cd "$REPO" && find "shared/ModularMonolith.Contracts/$NAME" -type f -not -path '*/bin/*' -not -path '*/obj/*' 2>/dev/null | sort | sed 's/^/  /') || true
  echo "  solution-filters/$NAME.slnf"
  echo "Changed:"
  echo "  ModularMonolith.slnx"
  echo "  src/Host/ModularMonolith.Host/ModularMonolith.Host.csproj"
  echo "Next step: apply the migrations:"
  echo "  dotnet run --project src/Host/ModularMonolith.Host -- migrate"
  # The §6 target is "<= 30 s excluding package restore", measured by this figure, so the package
  # restores are reported apart from it. Everything else the generator does, the build the
  # migration needs included, stays inside it.
  echo "Elapsed: $((SECONDS - START - RESTORE_SECONDS))s (plus ${RESTORE_SECONDS}s restoring packages)"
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
  write_filter || rollback "the solution filter could not be written (solution-filters/$NAME.slnf)."
  create_migration || rollback "the module's initial migration could not be created (dotnet ef migrations add)."
  trap - INT TERM ERR
  rm -rf "$BACKUP_DIR"
  report
}

main "$@"
