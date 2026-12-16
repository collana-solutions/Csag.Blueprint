# Csag.Blueprint.Infrastructure

## Overview

This package provides the **shared infrastructure implementation layer** for CSAG Blueprint-based applications.

It contains the reusable EF Core persistence backbone, session/auth infrastructure, localization infrastructure, tenancy helpers, authorization transformation, and table-view execution components that consuming applications compose into their own host.

## What this package owns

### Persistence backbone

| Component | Purpose |
| --- | --- |
| `BlueprintDbContext<TAppTenant, TAppUser, TAppRole>` | Shared EF Core base context that owns the blueprint persistence model. |
| `Blueprint*Configuration` classes | EF Core mappings for blueprint-owned entities and inheritance roots. |
| `MultiTenancyModelBuilderExtensions` | Applies tenant filters/indexing/model conventions for tenant-scoped entities. See [Data isolation topology](#data-isolation-topology) for the database-per-tenant option. |
| `EntityFilteringModelBuilderExtensions` | Registers the named soft-delete query filter and creates the supporting `IX_{table}_DeletedAt` and composite `IX_{table}_ActiveRange` indexes for `ISoftDeletable` / `IHasActiveRange`. |
| `LocalizationModelBuilderExtensions` | Wires `IHasLocalizedTexts` entities to their `ILocalizedText` side, with the per-language unique constraint and indexes. |
| `ContractModelBuilderExtensions` | Applies the model conventions the domain contracts imply (`IHasInternalName` constraints, localized text constraints). |
| `TimeValueModelBuilderExtensions` | Names the columns of `PlaceTime` and `ZonedTime` properties after the property (`StartLocal`, `StartAt`, `StartTimeZoneId`), and stores every `DateTimeOffset` at offset zero. See [Time value columns](#time-value-columns) and [Instants are stored at UTC](#instants-are-stored-at-utc). |
| `KeyConventionModelBuilderExtensions` | On SQL Server, gives every single-column `Guid` primary key a `NEWSEQUENTIALID()` column default. This applies to **all** entities, not only contract adopters. EF Core still assigns the key client-side on `Add`; the default serves inserts that bypass EF Core. |

### Data isolation topology

`ConfigureBlueprintMultiTenancy` implements the **pooled** topology: every entity implementing
`IMustHaveTenant` gets a global query filter on `TenantId`, an index on that column, and a foreign key
to the tenant table.

```csharp
modelBuilder.ConfigureBlueprintMultiTenancy<ApplicationTenant, ApplicationDbContext>(this);
```

Because isolation is enforced by the *filter* and not the database, any table that cannot carry a
tenant discriminator — the user table, since identity is shared — is a permanent sharp edge that must
be scoped by membership on every query.

**Moving to database-per-tenant.** Pass `addTenantForeignKey: false` when tenant-owned data lives in a
different database from the tenant table; a foreign key cannot cross databases, so emitting one there
produces an invalid model. The filter and index still apply — only referential integrity moves from
the database to the application.

```csharp
modelBuilder.ConfigureBlueprintMultiTenancy<ApplicationTenant, BusinessDbContext>(
    this, addTenantForeignKey: false);
```

Note that `IMustHaveTenant` is **not** a synonym for "shardable". Some tenant-owned entities are
identity concerns — a service account is tenant-scoped but authentication needs it, so it must stay in
the central database. Classify each entity by plane before splitting anything.

### Named global query filters

Both blueprint-owned global filters are registered under a name (`BlueprintQueryFilters.Tenant` and
`BlueprintQueryFilters.SoftDelete`) so a query can drop one without dropping the other. Parameterless
`IgnoreQueryFilters()` disables *every* filter on the entity, which would silently remove tenant
isolation — never use it to reach soft-deleted rows.

```csharp
// Reads deleted rows, still scoped to the current tenant.
var pedalo = await context.Pedalos
    .IgnoreSoftDeleteFilter()
    .FirstOrDefaultAsync(p => p.PedaloId == id, ct);

// Same, but restricted to the deleted rows only.
var deleted = await context.Pedalos.OnlySoftDeleted().ToListAsync(ct);
```

There is deliberately no convenience extension for opting out of the tenant filter: crossing tenants
must stay an explicit, reviewed `IgnoreQueryFilters([BlueprintQueryFilters.Tenant])` at the call site.

EF Core does not allow an unnamed and a named query filter on the same entity. If your application
adds its own filter to a tenant-owned or soft-deletable entity, register it under a name of its own
(`HasQueryFilter("Archived", e => !e.Archived)`); an unnamed one makes the model fail to build. The
`Tenant` and `SoftDelete` keys are reserved: a filter of yours registered under one of them would
replace the blueprint's filter or be replaced by it, so that fails the model build too.

### When the conventions are applied

`BlueprintDbContext` does **not** apply the contract-driven conventions inside `OnModelCreating`. It
registers `BlueprintModelFinalizingConvention` in `ConfigureConventions`, which applies them once EF
Core has finished building the model.

That covers every entity type however it entered the model: a `DbSet`, a configuration applied after
your `base.OnModelCreating(builder)` call (the usual shape of `ApplyConfigurationsFromAssembly`), or
an owned type. Applied inline instead, the conventions would only see the entity types discovered up
to that point, and a type registered later would silently get none of them — for `IMustHaveTenant`
no tenant filter, for `ISoftDeletable` no soft-delete filter.

**Your own configuration wins.** Every setting is applied at EF Core's convention level, so anything
you configure explicitly — fluent API or data annotations — takes precedence, even though the
blueprint conventions run last. Map the tenant relationship yourself (with a `Tenant` navigation or
a different delete behavior), give `InternalName` another length or an index another name, and your
mapping is kept; the conventions only fill in what you left unconfigured.

Owned types carry no query filters of their own (EF Core does not allow it); their rows are only
reachable through the owner, whose filters apply. A primary key that is also a foreign key, such as an
owned type's, gets no `NEWSEQUENTIALID()` default.

A model convention is used rather than a replaced `IModelCustomizer` because registering that service
means modifying `DbContextOptions` from `OnConfiguring`, which EF Core forbids once `DbContext`
pooling is enabled:

```
'OnConfiguring' cannot be used to modify DbContextOptions when DbContext pooling is enabled.
```

Since `AddPooledDbContextFactory` is a normal way to register a context, that approach is not
available to a library. A convention touches neither options nor the service provider, so it works
under pooling.

If you override `ConfigureConventions`, **call `base.ConfigureConventions`** — that is where the
convention is registered, and without it none of the blueprint conventions, tenant isolation and
soft-delete filtering included, are applied.

Applications that do not derive from `BlueprintDbContext` can call the model-wide `Configure*`
extension methods (`ConfigureBlueprintMultiTenancy`, `ConfigureEntityFiltering`,
`ConfigureContractConstraints`, `ConfigureLocalizedTextConventions`, `ConfigureTimeValueColumns`,
`ConfigureGuidPrimaryKeyDefaults` and their parts) directly from their own `OnModelCreating`. They configure at convention level too, so
explicit configuration wins whether it comes before or after the call, but they only see the entity
types registered so far — call them last. The per-entity helpers you call with type arguments
(`ConfigureLocalizedTextRelationship`, `ConfigureLocalizedTextUniqueConstraint`, `ConfigureLocalization`)
are explicit configuration of those types, like any fluent call: the last configuration of an aspect
wins.

### Time value columns

EF Core maps a `PlaceTime` or `ZonedTime` property (`Csag.Blueprint.Domain.Time`) as a complex
type without any configuration, since the types carry `[ComplexType]`. The blueprint conventions name its columns
after the property, so an entity needs no configuration of its own:

| Member | Column | SQL Server type |
| --- | --- | --- |
| `Local` | `{Property}Local` | `datetime2` |
| `At` | `{Property}At` | `datetimeoffset` |
| `TimeZoneId` (`ZonedTime`) | `{Property}TimeZoneId` | `nvarchar(100)` |

```csharp
public PlaceTime Start { get; set; } = null!;            // StartLocal, StartAt: NOT NULL
public PlaceTime? End { get; set; }                      // EndLocal, EndAt: NULL
public ZonedTime StandOpens { get; set; } = null!;       // StandOpensLocal, StandOpensTimeZoneId, StandOpensAt
```

An optional property (`PlaceTime?`) gets nullable columns, all null when the value is. Inside another complex type or
an owned type stored in its owner's table, the columns keep the prefix EF Core gives that type (`Slot_OpensLocal`,
`Venue_DoorsOpenLocal`); a time value mapped to JSON is left to the JSON mapping. A column you name yourself keeps your
name:

```csharp
builder.Entity<Reservation>().ComplexProperty(r => r.Start, start => start.Property(t => t.Local).HasColumnName("StartsLocally"));
```

Checked against SQL Server with EF Core 10.0.12:

- Queries reach into a value and run in SQL: `Where(r => r.Start.At >= from)`, `OrderBy(r => r.Start.At)`,
  `Where(r => r.Start.Local < until)`, `Where(r => r.End == null)` (`[EndAt] IS NULL`), and projections into flat DTOs
  (`Select(r => new Row { StartLocal = r.Start.Local, StartAt = r.Start.At })`) that read only those columns. Table
  view columns select members the same way: `Column(dto => dto.StartLocal, e => e.Start.Local)`.
- `ExecuteUpdateAsync(s => s.SetProperty(r => r.Start, PlaceTime.Create(...)))` writes every column of the value, and
  `SetProperty(r => r.End, (PlaceTime?)null)` clears them.
- Assigning a new value to a property of a tracked entity is detected and saved like any other change.
- **Indexes.** EF Core 10 cannot declare an index over a member of a complex type: `HasIndex(r => r.Start.At)` throws
  `ArgumentException` ("... is not a valid member access expression ..."), and `HasIndex("Start.At")` finds no property.
  Create the index on the column in your migration instead. EF Core does not know about it, so `EnsureCreated` does not
  create it and later migrations leave it alone:

  ```csharp
  migrationBuilder.CreateIndex(name: "IX_Reservations_StartAt", table: "Reservations", column: "StartAt");
  ```

- **Audit.** Audit.NET records a value's columns under their column names (`StartLocal`, `StartAt`). An optional value
  that is null is recorded with `0001-01-01T00:00:00` as its reading and instant and a null `TimeZoneId`, not as nulls.
- **Table-per-concrete-type.** EF Core 10 creates no columns for a complex property declared on the abstract root of a
  TPC hierarchy, whatever its type. Declare time values on the concrete types there.

Rows are read back as stored; nothing is derived on load. After a time zone data update (or when the tenant's zone
changes), a job derives the stored values again with `Rederive` and logs the ones it reports as `Shifted`.

### Instants are stored at UTC

Every `DateTimeOffset` property in the model, of an entity, an owned type or a complex type (a time value's `At`
included), gets a value converter that writes `value.ToUniversalTime()` and reads the stored value unchanged. An instant
saved as `2026-07-01T10:00:00+02:00` is stored and read back as `2026-07-01T08:00:00+00:00`, the same instant. Query
parameters compared with such a property are converted the same way, so `Where(r => r.ConfirmedAt >= from)` with a
`+02:00` `from` still finds the rows it should.

- **PostgreSQL.** Npgsql writes a `DateTimeOffset` to a `timestamptz` column only at offset zero and throws for any
  other, so without the converter every instant with a local offset would fail to save.
- **SQL Server.** `datetimeoffset` keeps whatever offset a value was written with; with the converter every stored
  instant is `+00:00`, the way instants travel in the API.

A property with a value converter of its own (`HasConversion(...)`, including `HasConversion<string>()`) keeps it.
`BlueprintDbContext` applies the converter at model finalization, like the column names; a context that does not derive
from it gets it from `ConfigureTimeValueColumns()`, called last in `OnModelCreating`. An entity that is already tracked
keeps the offset it was given until it is read again.

### Query extensions for the domain contracts

`EntityFilteringExtensions` and `LocalizationExtensions` provide the query-side counterparts to
the `Csag.Blueprint.Domain` contracts:

| Contract | Extensions |
| --- | --- |
| `ISoftDeletable` | `WhereNotDeleted()`, `WhereDeleted()`, `WhereDeletedBefore()` |
| `IHasActiveRange` | `WhereActiveNow(timeProvider)`, `WhereActiveAt(at)`, `WhereActiveToday(timeProvider, timeZone)`, `WhereActiveInRange(start, end)`, `WhereInactiveNow(timeProvider)`, `WhereActiveAndNotDeleted(timeProvider)` |
| `IHasLocalizedTexts` / `ILocalizedText` | `SelectWithCurrentLanguageText()`, `CurrentLanguageTextExpression()`, `IncludeCurrentLanguageText()`, `WhereHasCurrentLanguageText()`, `GetCurrentLanguageText()`, `GetCurrentLanguageTextValue()` |

`WhereActiveNow()`, `WhereActiveAt()`, `WhereActiveInRange()` and `WhereInactiveNow()` compare against
an instant; the ones that mean "now" read it from the `TimeProvider` they are given, so a test can pin it.
`WhereActiveToday()` deliberately compares against **the start of today in the given zone** (normally the
tenant's, from `ITenantTimeZoneProvider`): today is the date a clock there shows now (`TimeZones.Today`), and
its start the first instant of that date there (`TimeZones.DayRange`), not midnight UTC. An entity whose
range starts later today does **not** yet count as active — use `WhereActiveNow()` when you need instant
precision.

**`IHasActiveRange` is deliberately not a global query filter.** An active range is evaluated against
a point in time chosen by the caller, and "now" is only one of them — availability searches look at a
future window, and administrators legitimately need to see entities that are not active yet or no
longer active. Pick the point in time explicitly with the `WhereActive*` extensions.

Language resolution goes through `ICurrentLanguageProvider`; `DefaultLanguageProvider` reads
`CultureInfo.CurrentUICulture` (set per request by the ASP.NET Core request localization middleware)
and falls back to a configured language code when the culture is invariant. Use
`ExplicitLanguageProvider` where the language comes from the call itself (an endpoint parameter,
a user profile, a tenant setting), or register your own implementation in DI.

The fallback ranking is exact current language → same language in another region (including the bare
language code, so `de` matches a current language of `de-CH`) → exact fallback → same language as the
fallback, compared case-insensitively. A language that matches none of these four tiers is **never**
returned; the projection yields `null` instead of an arbitrary translation.

`SelectWithCurrentLanguageText()` applies that ranking inside a single EF Core query, so the
translation is resolved by the database rather than in memory:

```csharp
var cards = await context.Pedalos
    .WhereActiveNow(timeProvider)
    .SelectWithCurrentLanguageText<Pedalo, PedaloText, PedaloCard>(
        languageProvider,
        (pedalo, name) => new PedaloCard(pedalo.PedaloId, name ?? pedalo.InternalName))
    .ToListAsync(ct);
```

### Interceptors

| Interceptor | Purpose |
| --- | --- |
| `AuditableTimestampInterceptor` | Sets `CreatedAt`/`UpdatedAt` automatically for `IAuditable` entities. |
| `TenantSaveInterceptor` | Assigns and protects `TenantId` for `IMustHaveTenant` entities. |

Both are registered as singletons by `AddBlueprintTenancyRuntime()`. Resolve them from the container
when wiring the pooled `DbContext` factory rather than constructing them — they are singleton-safe
because they read ambient `AsyncLocal` state and a singleton `TimeProvider`, never scoped services.
`AuditableTimestampInterceptor` stamps from that `TimeProvider`, so a `FakeTimeProvider` registered
before `AddBlueprintTenancyRuntime()` controls the timestamps it writes.

### Session and authorization infrastructure

| Component | Purpose |
| --- | --- |
| `DistributedCacheTicketStore` | ASP.NET Core `ITicketStore` implementation for server-side session storage. Owns session tracking: every ticket it stores or renews is mirrored into the session's tracking row. |
| `ActiveSessionTracker<TContext>` | Writes the tracking rows (`BlueprintActiveSessions`) for the ticket store: create or re-attribute on sign-in, follow the ticket on renewal, delete on removal. |
| `TicketCacheService` | Serialization/cache wrapper for authentication tickets. |
| `PostConfigureCookieAuthenticationOptions` | Injects the ticket store into cookie authentication options. |
| `ISessionLifecycle` implementation | The intents applications call; registered by `AddBlueprintSessionInfrastructure`. |
| `ExpiredSessionCleanupService<TContext>` | Hosted job deleting the tracking rows of expired sessions, user and service-account sessions alike. |
| `IServiceAccountCredentials` / `IServiceAccountSessionLifecycle` implementations | The service-account intents; registered by `AddBlueprintServiceAccountAuthentication`. See [Service-account credentials](#service-account-credentials). |
| `PermissionClaimsTransformation` | Expands role claims into permission claims after authentication. |
| `UserManagerAuthorizationExtensions` | Loads roles and permissions for users. |

### Cookie sessions

The packages own the cookie session lifecycle; the application registers it and states intents.

```csharp
services.AddBlueprintSessionInfrastructure<ApplicationUser, ApplicationDbContext>(options =>
    options.ClientIpHeader = "X-Client-IP");
services.AddBlueprintCookieSessions(cookie =>
{
    cookie.SecurePolicy = securitySettings.CookieSecurePolicy;
    cookie.SameSite = SameSiteMode.Lax;
});
```

`AddBlueprintCookieSessions` turns the Identity application cookie into the session cookie, after every other
`Configure` (including `AddIdentity`'s) in either registration order. The callback shapes the cookie; the package then
applies what it owns:

- the ticket store, with the session tracked server-side and the cookie carrying only its key;
- an HTTP-only, persistent cookie whose lifetime is `BlueprintSessionOptions.Lifetime` — set from
  `Blueprint:Security:SessionExpirationHours` by `Csag.Blueprint.Web` — with sliding expiration, so sign-in code sets
  no expiry;
- 401 and 403 instead of login and access-denied redirects;
- no Identity security-stamp validation: the session principal carries no stamp, and sessions end through the
  lifecycle instead;
- `ISessionEligibility` asked at every sign-in and sliding renewal.

Cookie event handlers the application assigns on `CookieAuthenticationOptions.Events` keep running, before the
package's. A scheme that sets `EventsType`, or whose events object overrides the events the package relies on, fails
when its options are built.

The tracking row records the client address with the rule the rate limiter uses: `ClientIpHeader` when present and
parseable, otherwise the connection's remote address.

Sign in with `HttpContext.SignInNewSessionAsync(principal)`:

```csharp
var principal = await principalBuilder.BuildAsync(user, tenantId, ct);
await HttpContext.SignInNewSessionAsync(principal);
```

It ends a session the request still holds and stores the new one under a new key, so a copy of the old cookie stops
working. Call it once per request: a second call on the same request throws `InvalidOperationException`. A plain `HttpContext.SignInAsync` on a request that still carries a live session cookie keeps that cookie's
key, because the cookie handler renews the ticket under the key it read
([dotnet/aspnetcore#22135](https://github.com/dotnet/aspnetcore/issues/22135)). The ticket store then attributes the
row to the signing-in account, and a copy of the old cookie reaches the new session.

Applications report what happened through `ISessionLifecycle`, after their database commit:

| Intent | Typical caller |
| --- | --- |
| `CredentialsChangedAsync` | password change, second factor enabled or disabled |
| `AccessRevokedAsync` (optionally per tenant) | account disabled or deleted, sign-in identity changed, membership removed, password reset that signs in the person on the same request |
| `ClaimsChangedAsync` (optionally per tenant) | profile, language, roles or permissions changed |
| `TenantRemovedAsync` | tenant deleted |
| `SwitchTenantAsync` | the caller switches tenant |
| `ListMySessionsAsync` / `RevokeMySessionAsync` | the caller's own session management; `RevokeMySessionAsync` returns `false` when the caller's account has no session with that id, for the application to answer 404 |

`CredentialsChangedAsync` ends every session of the account. When the caller's own session belongs to that account,
the caller continues in a new session with the same claims and tenant, through `SignInNewSessionAsync`: the person who
changed the credentials stays signed in, and a stolen copy of their cookie does not.

A password reset endpoint that signs in the person on the same request calls `AccessRevokedAsync(accountId)`, then
`SignInNewSessionAsync`. It does not call `CredentialsChangedAsync`: when the browser still holds a session cookie of
the account, `CredentialsChangedAsync` signs in that browser itself, and the sign-in of the endpoint is then a second
call on the same request, which throws.

Hooks the application keeps: `ISessionRevocationParticipant`s for its own credentials, an `ISessionEligibility`, the
cookie callback, its own cookie event handlers, and decorators around `ITicketStore` or `IActiveSessionTracker`
(resolve `DistributedCacheTicketStore` or `ActiveSessionTracker<TContext>` as the inner instance). A decorator around
`ITicketStore` forwards the overloads that take the `HttpContext`: the store reads the request through them, for
example to make `SignInNewSessionAsync` store a new key even when a concurrent renewal wrote the old ticket back. The
expired-session cleanup runs hourly by default; set `ExpiredSessionCleanup.Interval`, or turn it off with
`ExpiredSessionCleanup.Enabled = false`.

### Service-account credentials

The packages own a service account's credentials from end to end: the secret and its hash, issuing bearer tokens,
the lockout, rotation, revocation, and validating the tokens. The application keeps its endpoints (route, rate limit,
OpenAPI text) and the validation of the account data it accepts, and states intents.

```csharp
services.AddBlueprintServiceAccountAuthentication<ApplicationDbContext>();
```

The settings come from `Blueprint:Security:Jwt` and `Blueprint:Security:ServiceAccountLockout`, which
`Csag.Blueprint.Web` applies to `BlueprintServiceAccountOptions`. The registration needs no signing key, so it can run
unconditionally — also in a host started only to export its OpenAPI document. A configured key must have at least 32
characters besides surrounding white space, checked at startup; a missing key fails the first issuance or validation.

| Intent | Effect |
| --- | --- |
| `IssueTokenAsync(clientId, clientSecret)` | Returns a token (`AccessToken`, `TokenType` = `Bearer`, `ExpiresIn` in seconds) or a refusal: `InvalidCredentials` (401) for an unknown client, a wrong secret or a locked account, `AccountInactive` (403) only for the correct secret of a deactivated account. |
| `CreateCredentialsAsync(serviceAccount)` | Generates the client id and secret, stores the account with the secret's hash, returns the secret once. |
| `RotateSecretAsync(serviceAccountId)` | Generates a new secret; the previous secret and its tokens stop working at once. Looks the account up within the ambient tenant; `null` when there is none. |
| `AccountDeactivatedAsync(serviceAccountId)` / `AccountDeletedAsync(serviceAccountId)` | Ends the account's sessions, after the application committed the change. |

Issuance verifies every secret with the same key derivation, unknown clients included. A wrong secret counts towards
the lockout in one statement, so concurrent attempts all count; a locked account is refused whatever secret it is given.
Every time — issuance, expiry, lockout — comes from the injected `TimeProvider`. Rotation, deactivation and deletion tell
the `ISessionRevocationParticipant`s, with a service-account `SessionSubject`.

Each token refers to a server-side session and carries only `ServiceAccountClaimTypes` claims (`sub`, `name`, `type`,
`sid`). The service-account scheme pins HS256, validates issuer, audience and lifetime with no clock skew, signs and
validates over the key's UTF-8 bytes, and does not map inbound claims. Every request resolves the token's session and
builds the principal from the account's current name, tenant, roles and permissions; register
`IServiceAccountClaimsEnricher`s to add the application's own claims.

Secrets are hashed in ASP.NET Core Identity's `PasswordHasher` format with fixed parameters, so hashes the application
wrote with a default `PasswordHasher` keep verifying. A data seed sets a known secret with
`serviceAccount.SetClientSecret(secret)`.

Three authentication schemes are registered. Each request is authenticated by exactly one scheme:

| Scheme | Role |
| --- | --- |
| `BlueprintAuthenticationSchemes.ServiceAccountToken` | Validates service-account tokens. Endpoints do not list it. |
| `BlueprintAuthenticationSchemes.Bearer` (`"Bearer"`) | Forwards each request to the handler of its token kind; the service-account scheme unless an application token kind added through `BlueprintBearerOptions.AddTokenKind` claims the token. |
| `BlueprintAuthenticationSchemes.SessionOrBearer` | Forwards a request that carries a bearer token to `Bearer`, every other request to the session cookie. |

Expired service-account sessions are deleted by the job `AddBlueprintSessionInfrastructure` registers.

### Tenancy and localization infrastructure

| Component | Purpose |
| --- | --- |
| `TenantService` / `TenantManager` | Reusable tenant access and membership logic. |
| `UtcTenantTimeZoneProvider` | The `ITenantTimeZoneProvider` of a host without the tenant manager: every tenant is in UTC. `AddBlueprintTenancyRuntime` and `AddBlueprintTableViewCore` register it with `TryAdd`. `AddBlueprintTenantManager` puts the scoped provider that reads `BlueprintTenant.TimeZoneId` in its place, unless the application registered its own provider. |
| `BlueprintDbStringLocalizer` / `BlueprintDbStringLocalizerFactory` | Database-backed localization infrastructure. |
| `PassThroughStringLocalizer` | Generation-mode localizer that returns keys as-is. |
| `TranslationCacheKeys` | Cache key helpers for localization caching. |
| `MigrationBuilderExtensions` | Translation seeding helpers for migrations. |

### Country catalog

| Component | Purpose |
| --- | --- |
| `NagerCountryCatalog` | `ICountryCatalog` with the codes of the `Nager.Country` package. `AddBlueprintCountries` registers it. |

### Table view infrastructure

| Component | Purpose |
| --- | --- |
| `TableViewExecutor` | Executes filtering, sorting, counting, pagination, and projection for table-view queries. Filters on instant columns are evaluated in the request's zone, else in the zone of `ITenantTimeZoneProvider`, which it looks up only when the request has filter values. |
| `TableViewCatalogService` | Discovers and filters registered table views by permission. |
| `BlueprintTableViewPreferencesService` | Persists per-user table view preferences. |

## Ownership Boundary

This package owns **reusable infrastructure**, not application composition.

The consuming application still owns:

- the concrete `ApplicationDbContext`
- DI composition and host setup
- app-specific options and policies
- app-specific entities and migrations

