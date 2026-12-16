---
"@collana-solutions/csag-blueprint-application": minor
"@collana-solutions/csag-blueprint-infrastructure": minor
"@collana-solutions/csag-blueprint-web": minor
---

Resolve the tenant's time zone in the packages, and read any tenant's zone by its id

`ITenantTimeZoneProvider` has a second method, `GetTimeZoneAsync(Guid tenantId, CancellationToken)`, for work outside the tenant: a sign-in before the session has a tenant, or a platform request that names several tenants.

The packages now supply the provider. It reads the stored zone id through the new `ITenantTimeZoneStore` (`Csag.Blueprint.Application.Abstractions.Services`) and resolves it with `TimeZones.TryFindIanaTimeZone`. It keeps each zone for the rest of the request. A tenant without a stored zone is in UTC. A stored zone that this host cannot resolve is in UTC too, and the provider logs an error once per tenant and zone.

`AddBlueprintTenantTimeZones` (`Csag.Blueprint.Infrastructure.Tenancy`) registers the provider and a store that knows no zone, with `TryAdd`. It also registers `TenantService` as the `ITenantService` when none is registered, and the logging services. `AddBlueprintTenancyRuntime`, `AddBlueprintTableViewCore` and `AddBlueprintServices` call it. Without an application store, every tenant is in UTC, as before.

**Breaking changes:**

- `UtcTenantTimeZoneProvider` is removed. The package's provider without an application store gives the same answer.
- The provider is registered as **scoped**, not as a singleton. A singleton that takes `ITenantTimeZoneProvider` in its constructor fails at startup when scope validation is on, which is the default in Development. Without scope validation, the singleton keeps the first scoped provider and its store for the life of the process. Resolve the provider per request.
- A class that implements `ITenantTimeZoneProvider`, a test fake included, must implement the new method.

**When upgrading:**

1. Write an `ITenantTimeZoneStore` that returns the stored zone id of the tenant, or `null` when no tenant has the id or the tenant stores no zone. Register it as scoped.
2. Delete the application's own `ITenantTimeZoneProvider` and the registration that put it in place of the package's. The rules for a missing or unknown zone now come from the packages.
3. A request outside the tenant that needs a tenant's zone calls `GetTimeZoneAsync(tenantId, ct)`. A validation rule passes `(a, ct) => this.Resolve<ITenantTimeZoneProvider>().GetTimeZoneAsync(a.TenantId, ct)`.
4. To keep the application's own provider instead of step 2, implement the new method. The packages register theirs with `TryAdd`, so the application's provider still wins.
