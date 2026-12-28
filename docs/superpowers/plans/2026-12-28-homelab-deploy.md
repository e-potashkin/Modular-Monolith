# Homelab Deploy Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A merge into `main` deploys the application to a home Ubuntu VM, and Proxmox backs the VM up daily.

**Architecture:** CI publishes the host image to ghcr.io. A GitHub-hosted runner joins Tailscale and sends the commit SHA over SSH to a restricted key, which runs `deploy.sh` on the VM. The VM runs PostgreSQL and the application with Docker Compose.

**Tech Stack:** GitHub Actions, ghcr.io, Tailscale (`tailscale/github-action@v4`), Docker Compose, bash, Proxmox `vzdump`.

**Spec:** `docs/superpowers/specs/2026-12-28-homelab-deploy-design.md`

## Global Constraints

- The repository is public: no IP address, host name, password or key in any tracked file. Use `<VM_HOST>` and `<PVE_HOST>`.
- Image: `ghcr.io/e-potashkin/modular-monolith:<40-hex commit SHA>`.
- Application port `58080` is open to the home network. PostgreSQL publishes no port.
- Two containers only: `postgres:18-alpine` and the application, with `ASPNETCORE_ENVIRONMENT=Production`.
- The database password is generated on the VM and never leaves it.
- Server files live in `deploy/`. A deployment never overwrites them.
- One backup only: daily Proxmox `vzdump`, snapshot mode, keep last 7. No database dumps.
- Do not remove or change the existing UFW SSH rule.
- Actions logs are public: the deploy script prints short status lines only. Command output goes to a file on the VM.
- Every action in the workflow is pinned by commit SHA, with the version in a comment.
- Scripts are bash with `set -euo pipefail`, LF line endings.
- Branch: `feature/homelab-deploy`. Commit per task. Push and merge only with the owner's approval.

## Review Focus

1. The ghcr package is private, so the VM cannot pull: the deploy fails and the old version keeps running (Task 1 test, Task 5 check).
2. An older commit finishes CI after a newer one: it must not overwrite the newer version (Task 3).
3. The VM reboots: both containers start again by themselves (Task 5 check).
4. The first deployment fails readiness with nothing to roll back to: it must fail loudly (Task 1 test).
5. The setup script runs a second time: the database password must not change (Task 2 test).

---

### Task 1: Compose file and deploy script

**Files:**
- Create: `deploy/compose.yml`, `deploy/deploy.sh` (mode 755), `deploy/tests/test-deploy.sh`

**Interfaces:**
- Produces: `deploy.sh` reads the SHA from `$SSH_ORIGINAL_COMMAND` only. Exit `0` deployed, `1` deployment failed, `2` bad input. It works in its own directory, writes `state/current-tag` and locks `state/lock` with `flock`.
- Produces: compose project `modular-monolith`, services `postgres`, `migrate` (profile `tools`), `app`; variables `IMAGE_TAG`, `POSTGRES_PASSWORD` (from `.env` beside the file).

- [ ] **Step 1: Create the branch and commit the spec and this plan**

```bash
git switch -c feature/homelab-deploy
git add docs/superpowers
git commit -m "docs: design and plan for the homelab deployment"
```

- [ ] **Step 2: Write the failing test `deploy/tests/test-deploy.sh`**

The script copies `deploy.sh` and `compose.yml` into a temporary directory per case. It puts fake `docker` and `flock` on `PATH`. The fake `docker` appends `IMAGE_TAG=<tag> <args>` to a log, exits 1 when its arguments contain `$FAIL_ON` and `IMAGE_TAG` equals `$FAIL_TAG`, and prints `$OLD`, `$NEW` for `images`.

| Case | Setup | Assertions |
|---|---|---|
| `rejects_non_sha` | inputs `""`, `main`, `$NEW; id`, 39 hex | exit 2, docker log empty |
| `success` | current `$OLD` | exit 0; order `pull app`, `up -d --wait postgres`, `run --rm migrate`, `up -d --wait app`; `state/current-tag` is `$NEW`; `rmi` names `$OLD` and not `$NEW` |
| `pull_fails` | `FAIL_ON="pull"` | exit 1; no `migrate`, no `wait app`; tag stays `$OLD` |
| `migration_fails` | `FAIL_ON="run --rm migrate"` | exit 1; no `wait app`; tag stays `$OLD` |
| `not_ready_rolls_back` | `FAIL_ON="up -d --wait app"` | exit 1; last `wait app` has `IMAGE_TAG=$OLD`; tag stays `$OLD` |
| `first_deploy_not_ready` | same, no `state/current-tag` | exit 1; exactly one `wait app`; no `state/current-tag` |
| `output_is_quiet` | fake `docker` prints `DETAIL` on stdout and stderr | the script's output has no `DETAIL`; `state/deploy.log` has it |

- [ ] **Step 3: Run it and see it fail**

Run: `bash deploy/tests/test-deploy.sh`
Expected: FAIL, `deploy.sh` does not exist.

- [ ] **Step 4: Write `deploy/compose.yml`**

- `postgres`: database `modular_monolith`, user `app`, password `${POSTGRES_PASSWORD}`, volume `postgres-data:/var/lib/postgresql`, the `pg_isready` healthcheck from `docker-compose.infrastructure.yml`.
- `migrate`: image `ghcr.io/e-potashkin/modular-monolith:${IMAGE_TAG:-none}`, command `["migrate"]`, `profiles: ["tools"]`, depends on healthy `postgres`, `DOTNET_ENVIRONMENT=Production`, `restart: "no"`.
- `app`: same image, ports `58080:8080`, `ASPNETCORE_ENVIRONMENT=Production`, `ASPNETCORE_URLS=http://+:8080`, the `/health/ready` healthcheck from `docker-compose.yml`.
- Both application services: `ConnectionStrings__Postgres: "Host=postgres;Port=5432;Database=modular_monolith;Username=app;Password=${POSTGRES_PASSWORD}"`.
- `postgres` and `app`: `restart: unless-stopped`. All services: `json-file` logging, `max-size: 10m`, `max-file: "3"`.

- [ ] **Step 5: Write `deploy/deploy.sh`**

Validate `^[0-9a-f]{40}$`. Take `flock` on `state/lock`. Run the four compose commands in the order of the `success` case. When `up -d --wait app` fails and `state/current-tag` exists, run it again with the previous tag, then exit 1. Send the output of every `docker` command to `state/deploy.log` (overwritten per run); print one status line per step. After success write the tag, then `docker rmi` every other tag of this image (a failed removal is not an error).

- [ ] **Step 6: Run the checks**

Run: `bash deploy/tests/test-deploy.sh && POSTGRES_PASSWORD=x IMAGE_TAG=x docker compose -f deploy/compose.yml config -q`
Expected: all seven cases PASS, exit 0.

- [ ] **Step 7: Run the real stack once on the workstation**

```bash
docker build -t ghcr.io/e-potashkin/modular-monolith:local .
cd deploy
export POSTGRES_PASSWORD=x IMAGE_TAG=local
docker compose -p deploy-smoke run --rm migrate
docker compose -p deploy-smoke up -d --wait app
curl -fsS http://localhost:58080/health/ready
docker compose -p deploy-smoke --profile tools down -v
```

Expected: `migrate` exits 0, `curl` prints `Healthy`.

- [ ] **Step 8: Commit** `feat: add the server compose file and deploy script`

### Task 2: Server setup script

**Files:**
- Create: `deploy/setup-server.sh` (mode 755), `deploy/tests/test-setup.sh`

**Interfaces:**
- Consumes: `deploy/compose.yml`, `deploy/deploy.sh`.
- Produces: `setup-server.sh <public-key-file>`, run as root on the VM. Install directory `/opt/modular-monolith`, user `deploy`.

- [ ] **Step 1: Write the failing test `deploy/tests/test-setup.sh`**

It runs in a throwaway `ubuntu:26.04` container with the repository mounted read-only, a `docker` group created and a fake `ufw` on `PATH`. It runs the setup twice and asserts:

- `.env` is `root:deploy` mode `640`, and `POSTGRES_PASSWORD` is 48 hex characters and identical after the second run.
- `compose.yml` and `deploy.sh` are owned by `root` and not writable by `deploy`; `state/` is writable by `deploy`.
- `authorized_keys` holds exactly one line that starts with `command="/opt/modular-monolith/deploy.sh",restrict `.
- `deploy` belongs to group `docker`.
- The fake `ufw` received `allow in on tailscale0 to any port 22 proto tcp`, and no `delete`.

- [ ] **Step 2: Run it and see it fail**

Run: `docker run --rm -v "$PWD:/repo:ro" ubuntu:26.04 bash /repo/deploy/tests/test-setup.sh`
Expected: FAIL, `setup-server.sh` does not exist.

- [ ] **Step 3: Write `deploy/setup-server.sh`**

Idempotent. Generate the password with `openssl rand -hex 24` (fall back to `od` on `/dev/urandom` when `openssl` is absent) only when `.env` does not exist. Overwrite `authorized_keys`, `compose.yml` and `deploy.sh`.

- [ ] **Step 4: Run it and see it pass** (same command as Step 2, exit 0)

- [ ] **Step 5: Commit** `feat: add the server setup script`

### Task 3: Pipeline

**Files:**
- Modify: `.github/workflows/ci.yml`

**Interfaces:**
- Consumes: the SSH command is the bare commit SHA.
- Produces: environment `production` with secrets `TS_OAUTH_CLIENT_ID`, `TS_OAUTH_SECRET`, `DEPLOY_HOST`, `DEPLOY_SSH_KEY`, `DEPLOY_KNOWN_HOSTS`.

- [ ] **Step 1: Serialise runs on `main`** with a workflow-level block. A newer push then waits for the older one, so the order holds:

```yaml
concurrency:
  group: ${{ github.ref == 'refs/heads/main' && 'main-deploy' || github.run_id }}
  cancel-in-progress: false
```

- [ ] **Step 2: Add the deploy script tests to `build-and-test`**: both commands from Task 1 Step 6 and Task 2 Step 2, before `Set up .NET`.

- [ ] **Step 3: Add job `publish`**

`needs: [build-and-test, generate-and-build, verify-generator, generator-windows]`, `if: github.event_name == 'push' && github.ref == 'refs/heads/main'`, `permissions: {contents: read, packages: write}`. Log in with `docker login ghcr.io --password-stdin` and `GITHUB_TOKEN`, then `docker build` and `docker push` the image tagged `${{ github.sha }}`.

- [ ] **Step 4: Add job `deploy`**

`needs: publish`, same `if`, `environment: production`, `timeout-minutes: 10`, `permissions: {}`. Steps: `tailscale/github-action@v4` with `oauth-client-id`, `oauth-secret`, `tags: tag:ci`, `ping: ${{ secrets.DEPLOY_HOST }}`; write key and `known_hosts` with mode 600; `ssh -o StrictHostKeyChecking=yes deploy@"$DEPLOY_HOST" "$GITHUB_SHA"`. Pass secrets through `env`, never inline in `run`.

- [ ] **Step 5: Pin every `uses:` line** to the commit SHA of its current tag (`gh api repos/<owner>/<repo>/commits/<tag> --jq .sha`), with `# <tag>` after it.

- [ ] **Step 6: Validate**

Run: `docker run --rm -v "$PWD:/repo" -w /repo rhysd/actionlint:latest`
Expected: exit 0, no findings.

- [ ] **Step 7: Commit** `ci: publish the image and deploy it on a push to main`

### Task 4: Setup and restore guide

**Files:**
- Create: `deploy/README.md`
- Modify: `AGENTS.md` (Layout block: one line for `deploy/`)

- [ ] **Step 1: Write `deploy/README.md`** with these sections, in this order:

1. **Tailscale** — create the account; replace the default access rules with the policy below; create an OAuth client with scope `auth_keys` (write) and tag `tag:ci`.

```json
{
  "tagOwners": { "tag:ci": ["autogroup:admin"], "tag:server": ["autogroup:admin"] },
  "grants": [
    { "src": ["tag:ci"], "dst": ["tag:server"], "ip": ["tcp:22"] },
    { "src": ["autogroup:member"], "dst": ["*"], "ip": ["*"] }
  ]
}
```

   State that the access rules, not UFW, limit the runner: Tailscale accepts its own interface before UFW.
2. **VM** — install Tailscale from the official Ubuntu instructions, `sudo tailscale up --advertise-tags=tag:server`; copy `deploy/` and the public key to the VM; run `sudo ./setup-server.sh <key.pub>`.
3. **GitHub** — create environment `production`, restrict it to branch `main`, add the five secrets (Task 3 Interfaces). `DEPLOY_KNOWN_HOSTS` is `ssh-keyscan -t ed25519 <VM_HOST>` with the host name replaced by `DEPLOY_HOST`.
4. **After the first push** — the package must be public: `docker pull` without a login must work.
5. **Backup** — the command, run on the Proxmox host:

```bash
pvesh create /cluster/backup --id daily-ubuntu --vmid 100 --storage local \
  --schedule "03:00" --mode snapshot --compress zstd --prune-backups keep-last=7 --enabled 1
```

6. **Restore** — Web UI: VM 100 → Backup → select a copy → Restore. It replaces the VM and loses later changes. Then check `/health/ready`.
7. **Daily use** — application URL `http://<VM_HOST>:58080`; logs with `IMAGE_TAG=$(cat state/current-tag) docker compose logs app`; after a change in `deploy/`, run the setup script again.

- [ ] **Step 2: Check that no real address is tracked**

Run: `git grep -nE '192\.168\.|100\.[0-9]+\.[0-9]+\.[0-9]+' -- deploy .github docs/superpowers`
Expected: no output.

- [ ] **Step 3: Commit** `docs: add the homelab setup and restore guide`

### Task 5: Go live

No tracked files change. Run in this order. **Ask the owner before each change on the VM, the Proxmox host or GitHub.**

- [ ] **Step 1 (owner):** Tailscale account, access rules, OAuth client (`deploy/README.md` §1).
- [ ] **Step 2:** On the VM, check `df -h /` and `sshd -T | grep -i allow` (an `AllowUsers` line must include `deploy`). Install Tailscale; the owner approves the login.
- [ ] **Step 3:** Generate an ed25519 deploy key in the scratchpad, run `setup-server.sh` on the VM. Verify `ssh -i <key> deploy@<VM_HOST> main` exits 2 from the allowed workstation.
- [ ] **Step 4 (owner):** Create environment `production` and the five secrets. Delete the local private key after it is stored.
- [ ] **Step 5:** Push the branch and open the PR. The owner merges it. Watch with `gh run watch`.
  Expected: `publish` passes. If `deploy` fails on pull, the owner makes the package public and re-runs the job.
- [ ] **Step 6:** From a second device on the home network: `curl http://<VM_HOST>:58080/health/ready` prints `Healthy`; port `5432` on the VM refuses the connection.
- [ ] **Step 7:** `sudo reboot` the VM. Both containers run again and `/health/ready` is `Healthy`.
- [ ] **Step 8:** On the Proxmox host, create the backup job (§5), then run `vzdump 100 --storage local --mode snapshot --compress zstd` once.
  Expected: `INFO: Backup job finished successfully`. A real restore overwrites the VM, so offer it to the owner and do not run it unasked.
