# Design: deploy to a home server on merge to main

Status: waiting for approval.

This repository is public. This document uses placeholders for every address and host name.

## Intent

A merge into `main` puts the new application version on a home Ubuntu VM with no manual step.
The environment is a test environment.

## Goals

- Every merge into `main` that passes CI is deployed automatically.
- Devices on the home network can use the application.
- The VM, with its data, has a daily backup.
- GitHub Actions shows whether the deployment succeeded.

## Non-goals

- A backup outside the home server. The owner declined it.
- Access from the public internet, HTTPS, authentication.
- Zero-downtime deployment.
- Monitoring and alerts.

## Anti-goals

- A pull request from a fork reaches the server or the deployment secrets.
- The database is reachable from the home network or uses a password from the repository.
- A failed deployment looks successful.

## Constraints

- The server is an Ubuntu 26.04 VM on Proxmox: 2 vCPU, about 10 GB RAM, about 21 GB free disk.
- Docker and Compose are installed on the VM. No containers run there.
- UFW denies incoming traffic except SSH from one workstation.
- Docker published ports bypass UFW.
- The home router forwards no ports, and this does not change.
- The repository and therefore the image can be public.
- Migrations are backward compatible (`docs/adr/0006-migration-failure-policy.md`).

## Approaches

| Approach | How | Gain | Cost |
|---|---|---|---|
| A. Pull | A timer on the VM pulls new images | GitHub cannot run anything on the VM | No deployment status in GitHub |
| B. Self-hosted runner | A runner on the VM runs the deploy job | Status and logs in GitHub | On a public repository, a settings mistake gives a fork pull request root through Docker |
| C. SSH through Tailscale | A GitHub-hosted runner connects and starts the deployment | Status in GitHub, no runner on the VM | Needs Tailscale and a server key in GitHub secrets |

**Chosen: C**, by the owner.

## Design

```
merge to main
   |
GitHub Actions: CI jobs -> publish image (ghcr.io) -> deploy job
                                                        |
                                            Tailscale + SSH (port 22 only)
                                                        v
VM: deploy script: pull -> migrate -> start -> readiness check
```

### Pipeline

- Two new jobs follow the existing CI jobs: `publish` and `deploy`.
- Both run only for a push to `main`, and only after all existing jobs pass.
- The image is tagged with the full commit SHA.
- Deployments run one at a time.
- `deploy` uses a GitHub environment `production` that only `main` can use. The secrets live there.
- The job fails when the deploy script fails.
- Actions logs are public, so the deploy script prints only short status lines. Details stay on the VM.
- Actions are pinned by commit SHA.

### Access

- The VM and the runner join the owner's Tailscale network. The runner is ephemeral.
- The Tailscale access rules let the runner reach only port 22 of the VM.
- UFW additionally allows SSH on the Tailscale interface.
- A user `deploy` accepts one key. The key is restricted to the deploy script and takes only a
  commit SHA as input.
- The job verifies the VM host key.

### Server

- Two containers: PostgreSQL and the application. The application code uses no other dependency,
  so Redis, MongoDB, Azurite and the telemetry dashboard are not installed.
- The application listens on port 58080 for the home network. PostgreSQL publishes no port.
- The application runs with the `Production` environment.
- The database password is generated on the VM and stays there.
- Containers restart after a reboot. Container logs are rotated.
- The server's compose file and deploy script live in `deploy/` in the repository. The owner
  installs them on the VM. A deployment does not overwrite them, so a commit cannot change what
  the restricted key runs.

### Failure

- A failed migration stops the deployment. The previous version keeps running.
- A failed readiness check restarts the previous image. The database is not reverted.

### Backup

One Proxmox backup job copies the whole VM once a day (`vzdump`, snapshot mode) and keeps the last
7 copies. There are no separate database dumps. This is a pet project for learning a homelab, so
the owner wants the simplest backup.

To undo bad data or a bad migration, the owner restores the whole VM from the last daily copy.
Changes made after that copy are lost. The documentation gives the restore steps.

The copies go to the Proxmox `local` storage, which has about 82 GB free. The VM uses about 5 GB,
so seven compressed copies fit. They are on the same physical disk as the VM, so a disk failure
loses them all. The owner accepts this.

## Who does what

The owner:

- Creates a Tailscale account, its access rules and an OAuth client for CI.
- Creates the GitHub environment and its secrets.

The builder, over SSH from the owner's workstation (builder's call):

- Sets up the VM: Tailscale, the `deploy` user and its key, the UFW rule and the server files. The owner approves the Tailscale login.
- Creates the Proxmox backup job.
- Keeps the existing SSH rule, so access to the VM is not lost.

## Left to the builder

- File layout inside `deploy/`, script details, timer times, log limits, image cleanup.
- A short setup and restore guide in the repository.
