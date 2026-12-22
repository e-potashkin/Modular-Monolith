# Security

## What this skeleton does and does not decide

The skeleton ships **no authentication scheme and no authorization policy**, deliberately: those are decisions of the service built from it, and the host leaves the pipeline position where a deployment adds its own.

What it *does* decide is the default posture. The shared `ApiController` carries `[Authorize]`, so every endpoint built on it requires an authenticated caller unless it opts out. Adding `[AllowAnonymous]`, or a controller on bare `ControllerBase`, is a deliberate decision that needs a human behind it — not something to add to make a test pass.

A deployment that supplies no authentication scheme gets a service whose endpoints cannot be satisfied. That is the safe direction to fail, and it fails loudly: with no scheme registered, `[Authorize]` has nothing to challenge with, so the request raises rather than returning a 401. That is deliberate. The exception names what is missing, where a 401 would read as a rejected token rather than an unconfigured service, and a placeholder scheme would be the skeleton choosing the one thing it says it does not choose.

The Catalog and Orders modules are **examples**, and they opt out on every endpoint with `[AllowAnonymous]` by a deliberate decision: an example nobody can call teaches nothing. The same decision, for the same reason, covers **the sample endpoint the generator emits** into every new module — it ships headed `// SAMPLE: delete this file`, and its author deletes the opt-out along with the sample. Those three are the whole of it among module controllers: the Catalog example, the Orders example, and the generated sample until it is replaced. The host's own health endpoints are anonymous as well, by a separate decision — a probe cannot authenticate, and they carry no module data. Anything that does not opt out keeps the closed default, and `[AllowAnonymous]` is still never added to make a test pass. A real endpoint inherits the closed default.

## Sensitive data hygiene

**Never:**
- Log personal data or anything business-sensitive. Log identifiers and counts, and let the database hold the values.
- Put a user identifier or a request payload in a telemetry span attribute or a metric dimension — personal data and high cardinality at once. Correlate through the trace id.
- Put an identifier or a token in a **query string**. It ends up in proxy logs, browser history and URL attributes. Use a header or the body.
- Return more data than the use case needs. A DTO is minimal by design, not a filtered view of a full entity.
- Write personal data into an exception message. It propagates to logs and into `ProblemDetails`.

## Input and injection

- Raw SQL is always parameterised. Never interpolate user input into SQL — including an `ORDER BY` or a column name, which must come from a whitelist.
- Validate an upload's content type and size on the server. Never trust the client's filename; sanitise it before it reaches a storage path.
- FluentValidation guards shape. It is not an authorization check: a valid request is not the same as an allowed one.

## Secrets

- No secrets in code, in committed `appsettings*.json`, in `AGENTS.md`, in these rules files, or in test fixtures. Use user secrets locally and the environment or a vault in deployment.
- The connection strings in `docker-compose.yml` are for local throwaway containers. Never copy a real environment's credentials into the repository.
- This repository also carries no employer, vendor, product or internal-path names, in code, comments, commits or documents. Check before committing.
