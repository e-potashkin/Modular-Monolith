# Deployment to a server

A push to `main` that passes CI builds the image, publishes it to ghcr.io and deploys it to one
Linux server with Docker. This folder holds the server side.

```mermaid
flowchart LR
    push("push to main") --> checks("CI checks")
    checks --> publish("publish the image<br/>ghcr.io")
    publish --> deploy("deploy job")
    deploy --> pull
    subgraph server["<b>server</b>: deploy.sh"]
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
| `deploy.sh` | Deploys one image |
| `setup-server.sh` | Installs the two files above. Its header shows the usage |
| `tests/` | Tests of both scripts |

## 1. GitHub

1. Create the environment `production` (**Settings → Environments**).
2. Under **Deployment branches and tags**, allow only `main`.
3. Under **Settings → Secrets and variables → Actions → Variables**, add the repository variable
   `DEPLOY_ENABLED` with the value `true`. Without it, CI publishes and deploys nothing.
4. Add these secrets to the environment:

| Secret | Value |
|---|---|
| `TS_OAUTH_CLIENT_ID` | The OAuth client ID |
| `TS_OAUTH_SECRET` | The OAuth client secret |
| `DEPLOY_HOST` | The address of the server |
| `DEPLOY_SSH_KEY` | The private key of the deployment |
| `DEPLOY_KNOWN_HOSTS` | The host key of the server |

## 2. After the first push

The server pulls the image without a login, so the package must be public. If the deploy job fails on
the pull, open the package on GitHub, set its visibility to **Public** and run the job again.
