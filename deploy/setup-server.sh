#!/usr/bin/env bash
# Installs the server side of the deployment. Run it as root on the server, from a copy of this
# folder, with the public key of the deployment and the image the server runs:
#   sudo ./setup-server.sh <public-key-file> ghcr.io/<owner>/<repository>
# Running it again is safe: it refreshes the files and keeps the database password.
set -euo pipefail

readonly DIR=/opt/modular-monolith
readonly KEYS=/home/deploy/.ssh/authorized_keys

fail() {
  echo "$1" >&2
  exit 1
}

[[ $# -eq 2 && -f "$1" ]] || fail "usage: $0 <public-key-file> ghcr.io/<owner>/<repository>"
image="$2"
[[ "$image" =~ ^[a-z0-9][a-z0-9._/-]*$ ]] || fail "the image name must be lower case and have no tag"
[[ "$(id -u)" -eq 0 ]] || fail "run this script as root"
getent group docker >/dev/null || fail "the docker group does not exist; install Docker first"

key="$(head -n 1 "$1")"
[[ "$key" == ssh-* ]] || fail "$1 does not hold a public key"
source_dir="$(cd "$(dirname "$0")" && pwd)"

# .NET does not start on a virtual CPU without these instructions, and the failure shows only at
# the first migration. Check before anything changes.
if [[ "$(uname -m)" == x86_64 ]]; then
  cpuinfo="${CPUINFO_FILE:-/proc/cpuinfo}"
  for flag in sse4_2 popcnt; do
    grep -qw "$flag" "$cpuinfo" ||
      fail "the CPU has no $flag, so .NET cannot run. In Proxmox set the CPU type of the VM to host or x86-64-v2-AES, then restart the VM"
  done
fi

id deploy >/dev/null 2>&1 || useradd --create-home --shell /bin/bash deploy
usermod -aG docker deploy

# Root owns everything the restricted key runs or reads, so a deployment cannot change it.
install -d -o root -g root -m 755 "$DIR"
install -d -o deploy -g deploy -m 750 "$DIR/state"
install -o root -g root -m 755 "$source_dir/deploy.sh" "$DIR/deploy.sh"
install -o root -g root -m 644 "$source_dir/compose.yml" "$DIR/compose.yml"

# PostgreSQL takes the password only when it creates its volume, so never replace it.
if [[ -f "$DIR/.env" ]]; then
  password="$(sed -n 's/^POSTGRES_PASSWORD=//p' "$DIR/.env")"
  [[ -n "$password" ]] || fail "$DIR/.env has no POSTGRES_PASSWORD; restore it before you continue"
else
  password="$(od -An -N24 -tx1 /dev/urandom | tr -d ' \n')"
fi
(umask 077 && printf 'POSTGRES_PASSWORD=%s\nAPP_IMAGE=%s\n' "$password" "$image" >"$DIR/.env")
chown root:deploy "$DIR/.env"
chmod 640 "$DIR/.env"

install -d -o root -g root -m 755 "$(dirname "$KEYS")"
echo "command=\"$DIR/deploy.sh\",restrict $key" >"$KEYS"
chown root:root "$KEYS"
chmod 644 "$KEYS"

ufw allow in on tailscale0 to any port 22 proto tcp

echo "done: $DIR is ready"
