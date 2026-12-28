#!/usr/bin/env bash
# Tests setup-server.sh. It changes users and /opt, so run it in a throwaway container only:
#   docker run --rm -v "$PWD:/repo:ro" ubuntu:26.04 bash /repo/deploy/tests/test-setup.sh
set -uo pipefail

[[ -f /.dockerenv ]] || {
  echo "refusing to run outside a container" >&2
  exit 1
}

SOURCE="$(cd "$(dirname "$0")/.." && pwd)"
readonly DIR=/opt/modular-monolith
WORK="$(mktemp -d)"

groupadd docker
mkdir "$WORK/bin"
printf '#!/usr/bin/env bash\necho "$*" >>%q\n' "$WORK/ufw.log" >"$WORK/bin/ufw"
chmod +x "$WORK/bin/ufw"
export PATH="$WORK/bin:$PATH"
echo "ssh-ed25519 AAAATESTKEY ci" >"$WORK/key.pub"
image=ghcr.io/owner/app

failures=0
expect() { # <description> <command...>
  local what="$1"
  shift
  if "$@" >/dev/null 2>&1; then
    echo "PASS $what"
  else
    echo "FAIL $what"
    failures=$((failures + 1))
  fi
}
mode_is() { [[ "$(stat -c '%U:%G %a' "$1")" == "$2" ]]; }
deploy_can_write() { su deploy -c "test -w $1"; }
deploy_cannot_write() { ! deploy_can_write "$1"; }

# A CPU without these instructions cannot start .NET. The setup must say so and change nothing.
printf '#!/usr/bin/env bash\necho x86_64\n' >"$WORK/bin/uname"
chmod +x "$WORK/bin/uname"
echo "flags : fpu sse sse2 syscall" >"$WORK/cpu-old"
echo "flags : fpu sse sse2 ssse3 sse4_1 sse4_2 popcnt" >"$WORK/cpu-new"
old_cpu="$(CPUINFO_FILE="$WORK/cpu-old" bash "$SOURCE/setup-server.sh" "$WORK/key.pub" "$image" 2>&1)"
old_cpu_exit=$?
expect "an old CPU is refused" test "$old_cpu_exit" -ne 0
expect "the message names the CPU type" grep -q "CPU type" <<<"$old_cpu"
expect "nothing is installed on an old CPU" test ! -e "$DIR"
export CPUINFO_FILE="$WORK/cpu-new"

expect "first run succeeds" bash "$SOURCE/setup-server.sh" "$WORK/key.pub" "$image"
first="$(cat "$DIR/.env" 2>/dev/null)"
expect "second run succeeds" bash "$SOURCE/setup-server.sh" "$WORK/key.pub" "$image"
second="$(cat "$DIR/.env" 2>/dev/null)"

expect "the image name is stored" grep -qx "APP_IMAGE=$image" "$DIR/.env"
image=ghcr.io/other/app
expect "a run with another image succeeds" bash "$SOURCE/setup-server.sh" "$WORK/key.pub" "$image"
expect "the image name is replaced" grep -qx "APP_IMAGE=$image" "$DIR/.env"
expect "one image line" test "$(grep -c '^APP_IMAGE=' "$DIR/.env")" = 1
expect "the password still survives" test "$(grep '^POSTGRES_PASSWORD=' "$DIR/.env")" = "$(grep '^POSTGRES_PASSWORD=' <<<"$first")"
for bad in "" "ghcr.io/Owner/app" "ghcr.io/owner/app:latest" 'ghcr.io/owner/app x'; do
  image_output="$(bash "$SOURCE/setup-server.sh" "$WORK/key.pub" "$bad" 2>&1)"
  expect "the image name '$bad' is refused" test "$?" -ne 0
done

expect ".env is root:deploy 640" mode_is "$DIR/.env" "root:deploy 640"
expect "the password is 48 hex characters" grep -qE '^POSTGRES_PASSWORD=[0-9a-f]{48}$' "$DIR/.env"
expect "the password survives a second run" test "$first" = "$second"
for file in compose.yml deploy.sh; do
  expect "$file belongs to root" test "$(stat -c %U "$DIR/$file" 2>/dev/null)" = root
  expect "deploy cannot write $file" deploy_cannot_write "$DIR/$file"
done
expect "deploy.sh is executable" test -x "$DIR/deploy.sh"
expect "deploy can write state/" deploy_can_write "$DIR/state"

keys=/home/deploy/.ssh/authorized_keys
expect "exactly one key" test "$(wc -l <"$keys" 2>/dev/null)" = 1
expect "the key is restricted to the deploy script" \
  grep -qF "command=\"$DIR/deploy.sh\",restrict ssh-ed25519 AAAATESTKEY ci" "$keys"
expect "deploy cannot edit its own key" deploy_cannot_write "$keys"
expect "deploy is in the docker group" sh -c 'id -nG deploy | tr " " "\n" | grep -qx docker'
expect "SSH is allowed on the Tailscale interface" \
  grep -qx "allow in on tailscale0 to any port 22 proto tcp" "$WORK/ufw.log"
expect "no firewall rule is deleted" sh -c "! grep -q delete '$WORK/ufw.log'"

if ((failures > 0)); then
  echo "$failures check(s) failed"
  exit 1
fi
