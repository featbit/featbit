---
name: backend-code-convention
description: Architecture, design patterns and code conventions for the FeatBit API server (modules/back-end, .NET). Use BEFORE writing or changing any C# code under modules/back-end — controllers, Mediator requests/handlers, validators, domain entities, services, persistence, or tests. MUST copy the shape of the nearest existing feature and reuse existing base classes, attributes, permissions, exceptions and services. NEVER invent a new authorization mechanism, response shape, error type, layering, or persistence style when one already exists.
---

# FeatBit back-end code convention

**The one rule:** every layer already has a working pattern. Find the closest existing feature, copy its
shape, reuse its building blocks. Create something new only when nothing existing fits — and say so in
your reply when you do. Don't over-engineer: no extra abstractions, guards, options classes or
"future-proofing" that sibling features don't have.

## Step 0 — find your sibling before writing code

1. Pick the nearest existing feature (same scope, similar operations). Good references:
   - `FeatureFlags` — the canonical, richest example (controller, commands, queries, audit/notifications).
   - `Segments`, `Triggers`, `Webhooks`, `RelayProxies`, `AccessTokens` — simpler CRUD.
2. Open its controller, request/handler files, service interface, both service implementations, and tests.
3. Mirror naming, file layout, method signatures and registration. Reuse its helpers rather than re-writing them.

## Layers

`Api → Application → Domain`, with `Infrastructure` implementing `Application` interfaces.

| Layer | Path | Holds | Must not |
|---|---|---|---|
| Api | `src/Api` | Controllers, authn/authz, middlewares, OpenAPI setup | Contain business logic or touch persistence |
| Application | `src/Application/<Feature>` | Requests + handlers + validators, payloads, view models (`*Vm`), filters, notifications, service **interfaces** (`Application/Services/I*Service.cs`) | Reference Infrastructure, MongoDB driver, or EF Core |
| Domain | `src/Domain/<Feature>` | Entities, value objects, domain constants, state-changing behaviour | Depend on Application/Infrastructure or do I/O |
| Infrastructure | `src/Infrastructure` | Service implementations for **both** MongoDB and Postgres, MQ, caches, OLAP, hosted workers | Hold business rules that belong in a handler or entity |

## Api layer — controllers

Model: `src/Api/Controllers/FeatureFlagController.cs`.

- Inherit `ApiControllerBase`. It already supplies `[Authorize]`, `[ApiController]`, JSON produces,
  versioned default route, and `Mediator`, `CurrentUser`, `OrgId`, `WorkspaceId`,
  `GetRequestPermissionsAsync()`, `Ok(...)`, `Error<T>(...)`. Don't re-declare any of these.
- Route on the class, scoped like siblings: `[Route("api/v{version:apiVersion}/envs/{envId:guid}/<kebab-plural>")]`.
  Use route constraints (`{id:guid}`), kebab-case segments.
- Return type is always `Task<ApiResponse<T>>`; return `Ok(result)`. Use `Error<T>(code)` only for
  non-exception soft failures (see `PatchAsync`). Never return `IActionResult`, raw DTOs, or set status codes.
- Action body is thin: build one request object from route values + `WorkspaceId`/`OrgId` + payload,
  `await Mediator.Send(request)`, return `Ok(...)`. No logic, no service injection.
  - Queries: object initializer (`new GetFeatureFlag { EnvId = envId, Key = key }`).
  - Commands with a body: **bind a `XxxPayload`, never the command.** The controller builds the command
    from the payload, route values and request context:
    `new CreateSegment(WorkspaceId, OrgId, envId, payload)` (FeatureFlags, Segments, since #1125).
  - Legacy, don't copy: RelayProxies and Webhooks bind the command (`XxxBase`) and assign route values with
    `request.EnvId = envId;`. Use the payload style for new code even when extending those features.
- Name actions `GetListAsync`, `GetAsync`, `CreateAsync`, `UpdateXxxAsync`, `DeleteAsync`, `ArchiveAsync`…
- `[OpenApi]` means "callable with an access token" (enforced by `VerifyOpenApiApplicableAttribute`). Put
  it **per action**, only on endpoints meant for the public API, together with `/// <summary>` and
  `/// <remarks>`. Internal UI-only endpoints get neither.
- Changes that may need approval take `[FromBody] ResourceChangeRequest? changeRequest = null` like
  Archive/Toggle/Delete.

## Authorization — reuse, never invent

Everything below already exists; pick from it.

1. **Tenant check is automatic.** `TenantAccessValidationMiddleware` validates workspace + organization
   membership for every endpoint. Only opt out with `[TenantContext(TenantContextRequirement.Workspace|None)]`
   when a sibling (e.g. `UserController`, `OrganizationController`) does the same.
2. **Permission per action:** `[Authorize(Permissions.Xxx)]` with a constant from
   `src/Domain/Policies/Permissions.cs`. The handler (`DefaultPermissionChecker`) resolves the resource from
   route values (`envId`, `projectId`, flag `key`, segment `id`…) **and verifies it belongs to the
   request's organization**. So do NOT write a feature-specific "access guard" that re-checks
   env/org ownership or access-token ownership in a handler — that is already done.
   - Reads in an env → `Permissions.CanAccessEnv`; env-level settings changes → `Permissions.UpdateEnvSettings`;
     flags/segments → their specific `*Flag` / `*Segment` permissions. Choose the closest existing one.
3. **License-gated features:** `[Authorize(LicenseFeatures.Xxx)]` from `src/Domain/Workspaces/LicenseFeatures.cs`.
4. **Field-level / multi-permission updates** (one endpoint touching several permissioned fields): no
   `[Authorize(...)]`; pass `await GetRequestPermissionsAsync()` into the request and check in the handler
   with the existing guards — `FlagPermissionGuard`, `SegmentPermissionGuard`, `EnvironmentPermissionGuard`,
   `PermissionGuard` (see `UpdateGeneral`, `UpdateTargeting`, `CopyToEnv`).
5. Only if no existing permission fits: add a constant to `Permissions` **and** its `ResourceMap` entry
   (policies are auto-registered from `Permissions.All`), plus a data migration for built-in policies
   (see `infra/postgresql/.../v6.1.0.sql`, ViewEnvSecret). Ask the user before adding a permission.

Never: custom `IAuthorizationHandler`s, policy names as string literals, manual claim parsing in
controllers/handlers, reading `HttpContext` inside Application handlers for auth decisions.

## Application layer

Model: `src/Application/FeatureFlags/CreateFeatureFlag.cs`, `GetFeatureFlagList.cs`, `ArchiveFeatureFlag.cs`.

- **One file per use case**, named by the verb: `CreateXxx.cs`, `GetXxx.cs`, `GetXxxList.cs`, `UpdateXxx.cs`,
  `DeleteXxx.cs`. It contains, in order: `XxxPayload` (if any) → request → `XxxValidator` → `XxxHandler`.
- Request: `public class Xxx : IRequest<TResult>` (Mediator, not MediatR).
- Payload + command (model: `Segments/CreateSegment.cs`, `Segments/UpdateName.cs`):
  - `XxxPayload` holds only body fields, each with a `/// <summary>`.
  - `Xxx : XxxPayload, IRequest<TResult>` adds the route/context values (`EnvId`, `Id`, plus `WorkspaceId`
    and `OrgId` only when the handler uses them) and copies the payload in a constructor
    `Xxx(Guid envId, ..., XxxPayload payload)`.
  - When create and update take the same body, share one payload (`MetricSourceConnectionPayload`) and one
    `XxxPayloadValidator`, included in each command validator with `Include(...)`.
- Handler: `public class XxxHandler(deps...) : IRequestHandler<Xxx, TResult>` with a primary constructor,
  `public async ValueTask<TResult> Handle(Xxx request, CancellationToken cancellationToken)`.
- Depend on `I*Service` interfaces from `Application/Services`, `ICurrentUser` for the operator id, and
  `IPublisher` for notifications. Before adding a method to a service interface, check whether
  `IService<TEntity>` (`GetAsync`, `FindOneAsync`, `FindManyAsync`, `AnyAsync`, `AddOneAsync`,
  `UpdateAsync`, `DeleteOneAsync`…) already covers it.
- **Validation:** FluentValidation `AbstractValidator<TRequest>` in the same file. Validators are
  auto-registered and run by `ValidationBehaviour`. Use `.WithErrorCode(ErrorCodes.Required("field"))` /
  `ErrorCodes.Invalid("field")`. Don't validate in controllers or handlers when a validator can do it.
- **Errors:** throw existing exceptions from `Application/Bases/Exceptions` — the API middleware maps them:
  `EntityNotFoundException` → 404, `ConflictException` → 409, `ForbiddenException` → 403,
  `BusinessException(ErrorCodes.X)` → 422, `ValidationException` → 400. Add a new constant to
  `ErrorCodes` if needed; don't add new exception types or return error flags.
- **Lists:** filters extend `PagedRequest`; return `PagedResult<TVm>`.
- **View models:** `XxxVm` in the feature folder, with a constructor from the entity (see `FeatureFlagVm`),
  named per the Naming section. Return the domain entity directly when siblings do (e.g. `GetFeatureFlag`
  returns `FeatureFlag`).
- **Side effects** (audit log, webhooks, cache, MQ publishing, revisions) go through a notification
  (`OnXxxChanged : INotification` + handler, see `OnFeatureFlagChanged`) published with
  `publisher.Publish(...)`, carrying `Operations.*` and a `DataChange`. Don't write audit logs or
  publish to MQ inline in the command handler.
- DI: handlers/validators register automatically. Only plain helper classes go in
  `Application/ConfigureServices.cs`.

## Domain layer

Model: `src/Domain/FeatureFlags/FeatureFlag.cs`.

- Entities inherit `Entity` / `AuditedEntity` / `FullAuditedEntity` (`Domain/Bases`). Use
  `FullAuditedEntity` for user-owned resources (creator/updator + timestamps).
- State changes are entity methods that return a `DataChange` and call `MarkAsUpdated(operatorId)`
  (see `Archive`, `Restore`, `Toggle`). Handlers call these methods; they don't mutate fields ad hoc.
- String "enums" are a class of `public const string` values plus `All` and `IsDefined(...)`, like
  `VariationTypes`, `Permissions`, `MetricSourceProviderTypes`.
- Plain classes with public get/set properties (serialized by both Mongo and EF). No persistence attributes.

## Infrastructure layer

Every service has **two implementations** — implement both, same class name, mirrored behaviour:

- `Infrastructure/Services/MongoDb/XxxService.cs` : `MongoDbService<TEntity>, IXxxService`
- `Infrastructure/Services/EntityFrameworkCore/XxxService.cs` : `EntityFrameworkCoreService<TEntity>, IXxxService`

And register/configure in all of:

1. `Infrastructure/Persistence/DbServiceCollectionExtensions.cs` — **both** `AddMongoDbServices` and
   `AddEntityFrameworkCoreServices`, `services.AddTransient<IXxxService, ...>()`.
2. Mongo: collection name in `_collectionNameMap` in `Persistence/MongoDb/MongoDbClient.cs` (PascalCase
   plural); class maps/serializers in `ClassMaps.cs` only if needed.
3. Postgres: `Persistence/EntityFrameworkCore/Configurations/XxxConfiguration.cs`
   (`IEntityTypeConfiguration<T>`, snake_case plural table, explicit `HasMaxLength`, `jsonb` for objects,
   indexes) — copy `TriggerConfiguration`.
4. Schema/data changes: a Postgres SQL script and a MongoDB JS script under
   `infra/postgresql/docker-entrypoint-initdb.d/` and `infra/mongodb/docker-entrypoint-initdb.d/`,
   following the latest versioned file. Ask the user which version file to use if it isn't obvious.
   While a schema is still a draft, keep it as `vNext.Postgres.sql` / `vNext.MongoDb.js` under
   `tests/Infrastructure.IntegrationTests/Fixtures/<Feature>/` and promote it once finalized.

Prefer the base-class helpers (`Queryable`, `Collection`, `Set`, `SaveChangesAsync`) over new query plumbing.

## Tests

Mirror the source layer and the sibling feature's tests:

- `tests/Domain.UnitTests/<Feature>` — entity behaviour.
- `tests/Application.UnitTests/<Feature>` or `Handlers/` / `Validators/` — handlers with mocked services (Moq), validators.
- `tests/Application.IntegrationTests/Controllers` — routing, permission and response shape via
  `TestApp` / `PermissionCheckTestApp` (see `FeatureFlagControllerTests`, `AccessTokenControllerTests`).
- `tests/Api.UnitTests` — Api-layer pieces (authorization, middlewares).
- `tests/Infrastructure.IntegrationTests` — service implementations against real DBs.

## Naming

- Class and file names: **no more than four words**, counting suffixes like `Vm`
  (`MetricSourceConnectionVm`, not `ReleaseMetricSourceConnectionVm`). Long names are hard to read and say.
- Don't repeat context the folder/namespace already gives. Inside `Application/ReleaseMetricSourceConnections`,
  drop the `Release` prefix; inside `Application/FeatureFlags`, siblings use `UpdateName`, `SetTags`.
- Keep simple and direct: `XxxVm`, `XxxFilter`, `CreateXxx`, `GetXxxList`. When `GetXxxList` would exceed
  four words, use the plural (`GetMetricSourceConnections`). A `Handler` / `Validator` suffix on a request
  name follows the request's name.
- Entity names are fixed by the domain/spec (e.g. `ReleaseMetricSourceConnection`). Don't rename them to fit the rule.

## Style

- File-scoped namespaces matching the folder (`namespace Application.FeatureFlags;`).
- Rely on global usings (`Usings.cs` per project: Mediator, FluentValidation, `Application.Services`,
  `Domain.Bases`…); don't re-import them.
- Primary constructors for new handlers/services; `Async` suffix on async methods.
- XML doc comments on every payload property, and on filter properties exposed through `[OpenApi]` endpoints.
- No new NuGet packages without asking (versions live in `modules/Directory.Packages.props`).

## Done checklist

```bash
cd modules/back-end
dotnet build -c Release
dotnet test -c Release --no-build --filter "FullyQualifiedName~<YourFeature>"
```

Before finishing, confirm: thin controller using `ApiControllerBase` helpers · payload bound, command
built in the controller · existing permission attribute (no custom guard) · names of four words or
fewer · validator in the request file · existing exceptions/`ErrorCodes` · side
effects via notification · both Mongo and EF services implemented and registered · Mongo collection
mapped + EF configuration + infra scripts for schema changes · tests next to the sibling's tests.
