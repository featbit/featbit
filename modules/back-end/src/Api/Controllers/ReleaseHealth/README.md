# Release Health (in development)

The Release Health module is **under active development and not in service yet**. It is being built as a
series of stacked pull requests, and the code here is one part of that series. Do not treat the gaps listed
below as bugs or security issues: each one is known and intentionally deferred to a later pull request.

## Why it is not in service

- **No database schema is deployed.** The `release_health_*` tables (PostgreSQL) and the `ReleaseHealth*`
  collections (MongoDB) are not created by any script under `infra/`. A draft
  schema lives in `tests/Infrastructure.IntegrationTests/Fixtures/ReleaseHealth` and moves to a versioned
  infra script once the module is finalized.
- **The UI does not call these endpoints.** No part of `modules/front-end` uses them yet.

## Credential encryption key

Credentials (passwords, tokens, client secrets) are encrypted with AES-256-GCM before they are stored. The key
comes from an environment variable of the API server:

| Name | Description | Default |
|---|---|---|
| `ReleaseHealth__CredentialKey` | Base64 of 32 random bytes, e.g. from `openssl rand -base64 32`. Use the same value on every API instance, and keep it in a secret (a Kubernetes `Secret`, for example), apart from database backups. | none |

The API server starts and runs without it. Only an operation that encrypts or decrypts a credential needs it, and
returns 422 `CredentialKeyMissingOrInvalid` when the key is missing or malformed.

## Known gaps, deferred on purpose

| Gap | Planned in |
|---|---|
| Resource permission checks and access-token support (endpoints only require a signed-in member of the workspace and organization) | Authorization PR of the series |
| Read, update and delete look up a metric source or metric by `id` only, without checking it belongs to the route's `envId` or `projectId` | Authorization PR of the series |
| Binding endpoints do not yet check that the metric belongs to the environment's project or that the environment belongs to the current organization | PR 12 |
| Flag metric mapping endpoints have no flag permission checks and do not check that the environment belongs to the current organization | PR 12 |
| Metric monitor endpoints (read, read the collected points, pause and resume) have no permission checks and do not check that the environment belongs to the current organization | PR 12 |
| Webhooks can subscribe to `alert.triggered` and `alert.recovered`, but nothing sends these events yet: the `IWebhookHandler.HandleAsync` method that takes a `WebhookAlert` has no caller | PR 9.2 |
| The alert rules of a flag metric mapping are checked after each query of the metric, but they trigger no alerts yet | PR 9.2 |
| Every API server collects metrics in the background. On PostgreSQL it logs an error every 15 seconds until the `release_health_*` tables exist | With the infra script for the schema |
| Deleting a metric or metric source leaves its bindings in place, even when they reference the deleted record | PR 15 |
| Deleting a feature flag or a metric leaves the flag metric mappings that reference it, so a deleted flag still counts in a metric monitor's `flagCount` and its metrics are still collected | PR 15 |
| Deleting a metric or an environment leaves its metric monitors, and its collected snapshots, which can still be read until they are 7 days old | PR 15 |
| `[OpenApi]` attributes, so the endpoints are not in the public API docs | Authorization PR of the series |
| Rotation of the credential encryption key. Changing the key makes stored credentials unreadable, so they have to be entered again | Before the module is served |
| Prometheus endpoints can use `http`, so the connection test, the binding preview and metric collection can send a password or token unencrypted. Self-hosted deployments often use `http` on an internal network; requiring `https` on SaaS is still to be decided | Not scheduled |
| The connection test, the binding preview and metric collection can reach private addresses on self-hosted deployments, where Prometheus often runs. SaaS allows public addresses only | By design |

Remove this file once the module is complete and served.
