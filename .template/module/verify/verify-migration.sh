#!/usr/bin/env bash
# Verifies T11 (AC-13): a generated module's FIRST migration — the one its author creates, with the
# command the module README gives — matches the DDL the sample entity (EntityName.cs in the template)
# maps to, applies and reverts against a real Postgres container,
# keeps its history table in its own schema, and migrates after the platform's core schema.
# The generator does not create that migration: it does not know the schema the author is about to
# design. This script therefore does what the author does, and then asserts the rest.
# AC-13 is given MORE THAN ONE module in the same service, so a second module is generated and both
# are asserted: each history table in its own schema, neither depending on the other.
# Runs in a scratch copy of the repository; the tracked working tree is never written to.
# Needs a Docker daemon. Without one it reports SKIPPED and exits 0, unless REQUIRE_DATABASE=1,
# which the automated build sets — see the guard below.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
TEMPLATE="$(cd "$HERE/.." && pwd -P)"
REPO="$(cd "$HERE/../../.." && pwd -P)"

fail() { echo "verify-migration.sh FAILED: $*" >&2; exit 1; }
step() { echo "==> $*"; }

# Without a reachable Docker daemon this script reports that it did not run, rather than failing:
# a developer with no daemon is not a broken generator, and an exit code that cannot tell the two
# apart makes the whole suite read as red on every machine that lacks one. The same rule the
# module's integration fixture follows, for the same reason — and the same escape hatch.
#
# ONLY an absent or unreachable daemon skips. Everything after this point — an image that will not
# pull, a container that never becomes ready, a migration that does not apply — still fails
# loudly, because those are the failures this script exists to catch.
#
# REQUIRE_DATABASE=1 forbids skipping outright. The automated build sets it (ci.yml), so in CI a
# missing daemon is a failure of the job rather than a quiet pass, and this script is mandatory
# there on every change that touches the generator.
skip() { echo "verify-migration.sh SKIPPED: $*"; exit 0; }
database_required() { [ "${REQUIRE_DATABASE:-}" = "1" ] || [ "${REQUIRE_DATABASE:-}" = "true" ]; }
no_docker() { # reason
  database_required && fail "$1, and REQUIRE_DATABASE forbids skipping"
  skip "$1. Set REQUIRE_DATABASE=1 to make this a failure instead."
}

command -v dotnet >/dev/null || fail "dotnet not found"
command -v docker >/dev/null || no_docker "docker not found (this test needs a real container)"
docker info >/dev/null 2>&1 || no_docker "docker is not reachable (this test needs a real container)"

SCRATCH="$(cd "$(mktemp -d)" && pwd -P)"
W="$SCRATCH/repo"
CID=""
cleanup() {
  [ -z "$CID" ] || docker rm -f "$CID" >/dev/null 2>&1 || true
  dotnet new uninstall "$W/.template/module" >/dev/null 2>&1 || true
  rm -rf "$SCRATCH"
}
trap cleanup EXIT

MODULE=Orders; ENTITY=Order; SCHEMA=orders
SECOND=Billing; SECOND_ENTITY=Invoice; SECOND_SCHEMA=billing
INFRA="src/Modules/$MODULE/ModularMonolith.Modules.$MODULE.Infrastructure"
HOST="src/Host/ModularMonolith.Host"

step "Copy the repository to a scratch directory"
mkdir -p "$W/src"
for item in src/SharedKernel src/Host tests .template Directory.Build.props Directory.Packages.props \
            ModularMonolith.slnx global.json .editorconfig StyleCop.ruleset NuGet.config .config shared; do
  [ -e "$REPO/$item" ] || continue
  mkdir -p "$W/$(dirname "$item")"
  cp -R "$REPO/$item" "$W/$item"
done
find "$W" \( -name bin -o -name obj -o -name TestResults \) -type d -prune -exec rm -rf {} + 2>/dev/null || true
bash "$TEMPLATE/blank-modules.sh" "$W"  # the tracked tree has a real module now; start without one
cp "$TEMPLATE/create-module.sh" "$W/.template/module/create-module.sh"

step "Generate $SECOND (entity $SECOND_ENTITY) with the wrapper — AC-13 needs a second module"
(cd "$W" && bash .template/module/create-module.sh "$SECOND" --entity "$SECOND_ENTITY" >"$SCRATCH/gen2.log" 2>&1) \
  || { cat "$SCRATCH/gen2.log" >&2; fail "the generator did not exit 0 for $SECOND"; }

step "Generate $MODULE (entity $ENTITY) with the wrapper"
(cd "$W" && bash .template/module/create-module.sh "$MODULE" --entity "$ENTITY" >"$SCRATCH/gen.log" 2>&1) \
  || { cat "$SCRATCH/gen.log" >&2; fail "the generator did not exit 0"; }

step "Restore the scratch copy (the host references the generated module)"
(cd "$W" && dotnet restore "$HOST/ModularMonolith.Host.csproj" >"$SCRATCH/restore.log" 2>&1) \
  || { tail -30 "$SCRATCH/restore.log" >&2; fail "dotnet restore of the host failed"; }

step "Create each module's first migration, the way its author does"
(cd "$W" && dotnet tool restore >/dev/null) || fail "dotnet tool restore failed"

# Exactly the command the module's README gives. If this stops working, a module author following
# the README is stuck at their first step, and that is what this part of the script is for.
add_initial_migration() { # module-name
  (cd "$W" && dotnet ef migrations add InitialCreate \
    --project "src/Modules/$1/ModularMonolith.Modules.$1.Infrastructure" \
    --startup-project "$HOST/ModularMonolith.Host.csproj" \
    --context "${1}DbContext" \
    --output-dir Persistence/Migrations >"$SCRATCH/mig-$1.log" 2>&1) \
    || { tail -30 "$SCRATCH/mig-$1.log" >&2; fail "the README's migration command failed for $1"; }
}
add_initial_migration "$MODULE"
add_initial_migration "$SECOND"

MIG_DIR="$W/$INFRA/Persistence/Migrations"
MIG="$(find "$MIG_DIR" -name '*_InitialCreate.cs' ! -name '*.Designer.cs' -print -quit 2>/dev/null || true)"
[ -n "$MIG" ] || fail "no *_InitialCreate.cs migration under $MIG_DIR"
[ -f "${MIG%.cs}.Designer.cs" ] || fail "no .Designer.cs next to $MIG"
[ -f "$MIG_DIR/${MODULE}DbContextModelSnapshot.cs" ] || fail "no ${MODULE}DbContextModelSnapshot.cs in $MIG_DIR"

step "Compare the emitted Up against the DDL the sample entity maps to"
UP="$(sed -n '/protected override void Up/,/protected override void Down/p' "$MIG")"
FLAT_UP="$(tr -s ' \n' ' ' <<<"$UP")"
has() { grep -Eq -- "$1" <<<"$FLAT_UP" || fail "emitted Up lacks: $2"; }
has 'EnsureSchema\( name: "orders"' 'EnsureSchema for schema "orders"'
has 'CreateTable\( name: "orders", schema: "orders"' 'CreateTable name "orders" in schema "orders"'
has 'Id = table\.Column<Guid>\(type: "uuid", nullable: false\)' 'Id as uuid, not null'
has 'Name = table\.Column<string>\(type: "character varying\(64\)", maxLength: 64, nullable: false\)' 'Name as varchar(64) not null'
has 'IsClosed = table\.Column<bool>\(type: "boolean", nullable: false\)' 'IsClosed as boolean not null'
has 'PlacedOn = table\.Column<DateTimeOffset>\(type: "timestamp with time zone", nullable: false\)' 'PlacedOn as timestamptz not null'
has 'table\.PrimaryKey\("PK_orders", x => x\.Id\)' 'primary key PK_orders on Id'

step "Start a throwaway Postgres container"
CID="$(docker run --rm -d -e POSTGRES_USER=app -e POSTGRES_PASSWORD=app -e POSTGRES_DB=modular_monolith \
  -p 127.0.0.1::5432 postgres:18-alpine)" || fail "could not start postgres:18-alpine"
PORT="$(docker port "$CID" 5432/tcp | head -1 | sed 's/.*://')"
for _ in $(seq 1 60); do
  docker exec "$CID" pg_isready -U app -d modular_monolith >/dev/null 2>&1 && break
  sleep 1
done
sleep 2
docker exec "$CID" pg_isready -U app -d modular_monolith >/dev/null 2>&1 || fail "postgres did not become ready"
CONN="Host=127.0.0.1;Port=$PORT;Database=modular_monolith;Username=app;Password=app"
psql() { docker exec "$CID" psql -U app -d modular_monolith -tA -c "$1"; }

step "Run the host's migration pass"
set +e
(cd "$W" && ConnectionStrings__Postgres="$CONN" dotnet run --project "$HOST/ModularMonolith.Host.csproj" -- migrate >"$SCRATCH/migrate.log" 2>&1)
MC=$?
set -e
[ "$MC" = 0 ] || { tail -40 "$SCRATCH/migrate.log" >&2; fail "the migration pass exited $MC"; }

[ "$(psql "select count(*) from information_schema.tables where table_schema='$SCHEMA' and table_name='orders'")" = 1 ] \
  || fail "table $SCHEMA.orders does not exist after the migration pass"
[ "$(psql "select count(*) from information_schema.tables where table_schema='$SCHEMA' and table_name='__EFMigrationsHistory'")" = 1 ] \
  || fail "history table $SCHEMA.\"__EFMigrationsHistory\" is not in the module's own schema"
[ "$(psql "select count(*) from \"$SCHEMA\".\"__EFMigrationsHistory\"")" -ge 1 ] || fail "module history table has no rows"
[ "$(psql "select count(*) from information_schema.tables where table_schema='public' and table_name='__EFMigrationsHistory'")" = 0 ] \
  || fail "a history table landed in the public schema"
[ "$(psql "select count(*) from information_schema.tables where table_schema='core' and table_name='outbox_messages'")" = 1 ] \
  || fail "the platform's core tables were not migrated"
[ "$(psql "select count(*) from information_schema.tables where table_schema='core' and table_name='__EFMigrationsHistory'")" = 1 ] \
  || fail "the core history table is not in the core schema"

step "Both modules track their migrations in their own schema (AC-13)"
[ "$(psql "select count(*) from information_schema.tables where table_schema='$SECOND_SCHEMA' and table_name='invoices'")" = 1 ] \
  || fail "table $SECOND_SCHEMA.invoices does not exist after the migration pass"
[ "$(psql "select count(*) from information_schema.tables where table_schema='$SECOND_SCHEMA' and table_name='__EFMigrationsHistory'")" = 1 ] \
  || fail "history table $SECOND_SCHEMA.\"__EFMigrationsHistory\" is not in the module's own schema"
[ "$(psql "select count(*) from \"$SECOND_SCHEMA\".\"__EFMigrationsHistory\"")" -ge 1 ] \
  || fail "$SECOND history table has no rows"
# Three history tables, one per schema: core, and one for each module. Each context tracks its own
# migrations, so no module's migration waits on another having been applied (ADR-0004).
[ "$(psql "select count(distinct table_schema) from information_schema.tables where table_name='__EFMigrationsHistory'")" = 3 ] \
  || fail "expected three migration-history tables, one per schema (core, $SCHEMA, $SECOND_SCHEMA)"

step "Check that core migrated before the module (AC-13)"
CORE_LINE="$(grep -n 'Migrating ' "$SCRATCH/migrate.log" | grep -i 'core' | head -1 | cut -d: -f1 || true)"
MOD_LINE="$(grep -n 'Migrating ' "$SCRATCH/migrate.log" | grep "$MODULE" | head -1 | cut -d: -f1 || true)"
SECOND_LINE="$(grep -n 'Migrating ' "$SCRATCH/migrate.log" | grep "$SECOND" | head -1 | cut -d: -f1 || true)"
[ -n "$CORE_LINE" ] && [ -n "$MOD_LINE" ] || fail "migration log does not show both core and $MODULE being migrated"
[ -n "$SECOND_LINE" ] || fail "migration log does not show $SECOND being migrated"
[ "$CORE_LINE" -lt "$MOD_LINE" ] || fail "core was not migrated before $MODULE"
[ "$CORE_LINE" -lt "$SECOND_LINE" ] || fail "core was not migrated before $SECOND"

step "Revert the migration"
(cd "$W" && dotnet ef database update 0 \
  --project "$INFRA/ModularMonolith.Modules.$MODULE.Infrastructure.csproj" \
  --startup-project "$HOST/ModularMonolith.Host.csproj" \
  --context "${MODULE}DbContext" --connection "$CONN" >"$SCRATCH/revert.log" 2>&1) \
  || { tail -30 "$SCRATCH/revert.log" >&2; fail "dotnet ef database update 0 failed"; }
[ "$(psql "select count(*) from information_schema.tables where table_schema='$SCHEMA' and table_name='orders'")" = 0 ] \
  || fail "table $SCHEMA.orders still exists after the revert"

echo "verify-migration.sh PASSED"
