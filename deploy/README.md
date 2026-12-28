# Deployment to a home server

A push to `main` that passes CI builds the image, publishes it to ghcr.io and deploys it to one
Linux server with Docker. This folder holds the server side. The examples below use an Ubuntu VM
on Proxmox.

```mermaid
flowchart LR
    push("push to main") --> checks("CI checks")
    checks --> publish("publish the image<br/>ghcr.io")
    publish --> deploy("deploy job")
    deploy -->|"Tailscale, SSH"| pull
    subgraph server["<b>VM</b>: deploy.sh"]
        pull("pull") --> migrate("migrate") --> start("start") --> ready("readiness<br/>check")
    end

    classDef ci fill:#2DA44E26,stroke:#2DA44E,stroke-width:2px
    classDef target fill:#D4A01726,stroke:#D4A017,stroke-width:2px
    class push,checks,publish,deploy ci
    class server,pull,migrate,start,ready target
    linkStyle default stroke:#8B949E,stroke-width:1.5px
```

| File | Purpose |
|---|---|
| `compose.yml` | PostgreSQL and the application |
| `deploy.sh` | The only command the deployment key can run |
| `setup-server.sh` | Installs the two files above, the `deploy` user and its key |
| `tests/` | Tests of both scripts |

`<VM_HOST>` is the address of the VM on the home network. `<PVE_HOST>` is the Proxmox host.
This repository is public, so no real address belongs in it.

The API has no authentication. Every device on the home network can read and write the data.

## 1. Tailscale

1. Create a Tailscale account.
2. Replace the default access rules (**Access controls**) with this policy:

   ```json
   {
     "tagOwners": { "tag:ci": ["autogroup:admin"], "tag:server": ["autogroup:admin"] },
     "grants": [
       { "src": ["tag:ci"], "dst": ["tag:server"], "ip": ["tcp:22"] },
       { "src": ["autogroup:member"], "dst": ["*"], "ip": ["*"] }
     ]
   }
   ```

3. Create an OAuth client with the scope **Auth Keys: write** and the tag `tag:ci`. Keep the
   client ID and the secret for step 3.

These rules are what limits the CI runner to port 22. UFW does not: Tailscale accepts traffic on
its own interface before UFW sees it.

## 2. The VM

The VM needs Docker with the Compose plugin.

The VM also needs a virtual CPU that .NET can run on. The Proxmox type `kvm64` is too old: the
migration then fails with `The current CPU is missing one or more of the following instruction
sets`. Set the type on the Proxmox host and restart the VM:

```bash
qm set <VM_ID> --cpu host
qm reboot <VM_ID>
```

1. Make a key pair for the deployment on your workstation. Keep it outside this repository:

   ```bash
   ssh-keygen -t ed25519 -N "" -C github-deploy -f ~/.ssh/modular-monolith-deploy
   ```

2. Install Tailscale on the VM with the official instructions for Ubuntu
   (<https://tailscale.com/download/linux>). Then join the network:

   ```bash
   sudo tailscale up --advertise-tags=tag:server
   tailscale ip -4   # this address is DEPLOY_HOST
   ```

3. Copy this folder and the public key to the VM, then run the setup. The last argument is the image
   the VM runs: `ghcr.io/` and your repository name in lower case.

   ```bash
   scp -r deploy <user>@<VM_HOST>:
   scp ~/.ssh/modular-monolith-deploy.pub <user>@<VM_HOST>:deploy_key.pub
   ssh -t <user>@<VM_HOST> 'sudo ./deploy/setup-server.sh deploy_key.pub ghcr.io/<owner>/<repository>'
   ```

   If `sudo sshd -T | grep -i allow` prints an `AllowUsers` or `AllowGroups` line on the VM, add
   `deploy` to it.

4. Check the key. The command must answer `rejected: the input is not a commit SHA`:

   ```bash
   ssh -i ~/.ssh/modular-monolith-deploy deploy@<VM_HOST> main
   ```

## 3. GitHub

1. Create the environment `production` (**Settings → Environments**).
2. Under **Deployment branches and tags**, allow only `main`.
3. Under **Settings → Secrets and variables → Actions → Variables**, add the repository variable
   `DEPLOY_ENABLED` with the value `true`. Without it, CI publishes and deploys nothing.
4. Add these secrets to the environment:

| Secret | Value |
|---|---|
| `TS_OAUTH_CLIENT_ID` | The OAuth client ID |
| `TS_OAUTH_SECRET` | The OAuth client secret |
| `DEPLOY_HOST` | The Tailscale address of the VM |
| `DEPLOY_SSH_KEY` | The content of `~/.ssh/modular-monolith-deploy` |
| `DEPLOY_KNOWN_HOSTS` | The host key of the VM, see below |

For `DEPLOY_KNOWN_HOSTS`, read the host key over the home network and replace the address with the
Tailscale one:

```bash
ssh-keyscan -t ed25519 <VM_HOST> | sed "s/^[^ ]*/<DEPLOY_HOST>/"
```

Delete `~/.ssh/modular-monolith-deploy` after you store it.

## 4. After the first push

The VM pulls the image without a login, so the package must be public. If the deploy job fails on
the pull, open the package on GitHub, set its visibility to **Public** and run the job again.

## 5. Backup

One job copies the whole VM every day and keeps 7 copies. Run this once on the Proxmox host
(`<PVE_HOST>`). Replace `<VM_ID>` with the ID of your VM:

```bash
pvesh create /cluster/backup --id daily-ubuntu --vmid <VM_ID> --storage local \
  --schedule "03:00" --mode snapshot --compress zstd --prune-backups keep-last=7 --enabled 1
```

The copies are on the same disk as the VM. A disk failure loses both.

## 6. Restore

In the Proxmox web UI, open the VM, then **Backup**, select a copy and click **Restore**. The
restore replaces the VM. Changes made after that copy are lost.

Then check `http://<VM_HOST>:58080/health/ready`. It must answer `Healthy`.

## 7. Daily use

- The application: `http://<VM_HOST>:58080`, and Swagger at `http://<VM_HOST>:58080/swagger`.
- The last deployment: `/opt/modular-monolith/state/deploy.log` on the VM.
- The application log, on the VM:

  ```bash
  sudo sh -c 'cd /opt/modular-monolith && IMAGE_TAG=$(cat state/current-tag) docker compose logs app'
  ```

- **Re-running an old workflow run deploys that old commit.** Re-run only the latest run on `main`.
- Do not re-run the deploy job with debug logging. The Tailscale action then prints network details
  into the public log.
- A deployment does not update the files in this folder. After a change here, copy the folder to the
  VM again, read the public key back from the VM and run the setup:

  ```bash
  scp -r deploy <user>@<VM_HOST>:
  ssh -t <user>@<VM_HOST> "sudo sed 's/^.*restrict //' /home/deploy/.ssh/authorized_keys > deploy_key.pub && sudo ./deploy/setup-server.sh deploy_key.pub ghcr.io/<owner>/<repository>"
  ```
