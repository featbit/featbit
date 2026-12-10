# Release Health (in development)

The Release Health module is **under active development and not in service yet**. It is being built as a
series of stacked pull requests, and the code here is one part of that series. Do not treat the gaps listed
below as bugs or security issues: each one is known and intentionally deferred to a later pull request.

## Why it is not in service

- **No database schema is deployed.** The `release_health_metric_sources` table (PostgreSQL) and the
  `ReleaseHealthMetricSources` collection (MongoDB) are not created by any script under `infra/`. A draft
  schema lives in `tests/Infrastructure.IntegrationTests/Fixtures/ReleaseMonitor` and moves to a versioned
  infra script once the module is finalized.
- **The UI does not call these endpoints.** No part of `modules/front-end` uses them yet.

## Known gaps, deferred on purpose

| Gap | Planned in |
|---|---|
| Resource permission checks and access-token support (endpoints only require a signed-in member of the workspace and organization) | Authorization PR of the series |
| Read, update and delete look up a metric source by `id` only, without checking it belongs to the route's `envId` | Authorization PR of the series |
| `[OpenApi]` attributes, so the endpoints are not in the public API docs | Authorization PR of the series |
| Provider connection configuration and protected credential (passwords, tokens, client secrets) | Next PR of the series |
| Encryption of the protected credential (stored as plain-text `jsonb` at first) | A later PR of the series |

Remove this file once the module is complete and served.
