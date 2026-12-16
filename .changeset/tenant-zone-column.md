---
"@collana-solutions/csag-blueprint-domain": minor
"@collana-solutions/csag-blueprint-application": minor
"@collana-solutions/csag-blueprint-infrastructure": minor
"@collana-solutions/csag-blueprint-web": minor
---

Own the tenant zone in the packages, and read any tenant's zone by its id

`BlueprintTenant` has a required `TimeZoneId`, the IANA id of the tenant zone. The packages read it, so an application writes no provider.

`ITenantTimeZoneProvider` has a second method, `GetTimeZoneAsync(Guid tenantId, CancellationToken)`, for work outside the tenant: a sign-in before the session has a tenant, or a platform request that names several tenants.

`AddBlueprintTenantManager` registers a scoped provider that reads the tenant's row. It keeps each zone for the rest of the request. A stored zone that this host cannot resolve is in UTC, and the provider logs an error once per tenant and zone. An id that no tenant has is in UTC too, with a warning. A host that does not register the tenant manager keeps `UtcTenantTimeZoneProvider`, as before.

`TenantManager.CreateTenantAsync` and `UpdateTenantAsync` return a failure, and save nothing, when this host cannot resolve the tenant's `TimeZoneId`.

**EF model change:** `BlueprintTenants.TimeZoneId` is now a required column of the root type, `nvarchar(100)`. Generate a migration.

**Breaking changes:**

- An application tenant type that declares its own `TimeZoneId` hides the inherited property (CS0108, an error in a build that treats warnings as errors). Delete the property and its mapping.
- The database refuses a tenant without a zone. Before, only the application's forms did.
- The provider that reads the database is **scoped**. A singleton that takes `ITenantTimeZoneProvider` in its constructor fails at startup when scope validation is on, which is the default in Development. Resolve the provider per request.
- A class that implements `ITenantTimeZoneProvider`, a test fake included, must implement the new method.
- `ITenantManager` refuses a zone that this host cannot resolve. A test that creates a tenant through the tenant manager must give it a resolvable zone.

**When upgrading:**

1. Delete `TimeZoneId` from the application's tenant type, and its mapping from the tenant's entity configuration. Code that reads `tenant.TimeZoneId` compiles unchanged.
2. Delete the application's own `ITenantTimeZoneProvider` and the registration that put it in place of the package's.
3. Generate the migration. It changes `BlueprintTenants.TimeZoneId` to `NOT NULL`, because the column of an application tenant type was nullable in the database.
4. Remove `defaultValue: ""` from the generated `AlterColumn`: an empty string is not a zone. Then make sure that no row lacks a zone before the migration runs. Either check the database (`SELECT COUNT(*) FROM BlueprintTenants WHERE TimeZoneId IS NULL`), or add an `UPDATE` to the migration that gives each such row a real zone.
5. A request outside the tenant that needs a tenant's zone calls `GetTimeZoneAsync(tenantId, ct)`. A validation rule passes `(a, ct) => this.Resolve<ITenantTimeZoneProvider>().GetTimeZoneAsync(a.TenantId, ct)`.
6. To keep the application's own provider, implement the new method and register the provider. The packages do not replace a provider that the application registers.
