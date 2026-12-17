# @collana-solutions/csag-blueprint-web

## 0.16.0

### Minor Changes

- [#118](https://github.com/collana-solutions/Csag.Blueprint/pull/118) [`16d326a`](https://github.com/collana-solutions/Csag.Blueprint/commit/16d326a1f2eb643e771bd9ed037492feb913248e) Thanks [@neoscie](https://github.com/neoscie)! - Own the tenant zone in the packages, and read any tenant's zone by its id
  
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

### Patch Changes

- [#117](https://github.com/collana-solutions/Csag.Blueprint/pull/117) [`47b6cfd`](https://github.com/collana-solutions/Csag.Blueprint/commit/47b6cfdbe9e0bc6f6704cf9be6c27c189fd99350) Thanks [@dependabot](https://github.com/apps/dependabot)! - Bump Microsoft.Bcl.Cryptography from 10.0.2 to 10.0.16

- [#116](https://github.com/collana-solutions/Csag.Blueprint/pull/116) [`759c2b6`](https://github.com/collana-solutions/Csag.Blueprint/commit/759c2b6cd754df18868320c805a7d0db9b0889b0) Thanks [@dependabot](https://github.com/apps/dependabot)! - Bump Microsoft.Extensions.Identity.Core from 10.0.13 to 10.0.16

## 0.15.0

### Minor Changes

- [#83](https://github.com/collana-solutions/Csag.Blueprint/pull/83) [`b8f3d44`](https://github.com/collana-solutions/Csag.Blueprint/commit/b8f3d4408406fca1c2579b2f76057f905e2769b5) Thanks [@neoscie](https://github.com/neoscie)! - Add a country catalog and a validation rule for country codes
  
  `ICountryCatalog` in `Csag.Blueprint.Application.Abstractions.Services` holds the accepted ISO 3166-1 alpha-2 country codes.
  
  `NagerCountryCatalog` in `Csag.Blueprint.Infrastructure.Countries` implements it with the `Nager.Country` package, so `Csag.Blueprint.Infrastructure` now depends on `Nager.Country` 4.8.0. `AddBlueprintServices` registers it through `AddBlueprintCountries`.
  
  `MustBeCountryCode` in `Csag.Blueprint.Web.Validation` is a FluentValidation rule for a country code field. A null or empty value passes, so the rule fits an optional field.
  
  **When upgrading:**
  
  - To use `MustBeCountryCode`, define the `Validation.InvalidCountry` translation key with a `{FieldName}` placeholder, for example `"{FieldName} must be a valid country"`.

## 0.14.0

### Minor Changes

- [#108](https://github.com/collana-solutions/Csag.Blueprint/pull/108) [`5d042e4`](https://github.com/collana-solutions/Csag.Blueprint/commit/5d042e41d8c2c66e29d60054c235cd83d1a777b5) Thanks [@neotrow](https://github.com/neotrow)! - Screen passwords against common passwords, context-specific words, the account's own names and breach data
  
  - `WithStrongPasswordRules` refuses a password on the embedded common-password list (`CommonPasswordList`, 40,000 passwords of 8 or more characters, at least 10,000 of them for any minimum length up to 15) and a password that contains a word of the new `PasswordSettings.ContextSpecificWords`.
  - `AddBlueprintPasswordScreening()` on the Identity builder adds `BlueprintPasswordValidator<TUser>`, which screens every password `UserManager` sets: the common-password list, `ContextSpecificWords`, the account's email local part and user name, and an optional breached-password check.
  - `PasswordSettings.BreachCheck` configures that check: `Mode` (`Disabled` by default, `Online` for the Pwned Passwords range API with k-anonymity and padding, `Offline` for a local directory of range files), `FailOpen` (default `true`), `TimeoutMilliseconds` (default 2000), `RangeApiBaseUrl` and `OfflineRangeDirectory`. Startup validation checks the words and these settings.
  
  **Behaviour change:** `WithStrongPasswordRules` now refuses common passwords even if the application changes nothing else. A test, seed or fixture that sets a password such as `Password1234` through a validator that uses it now gets a validation error.
  
  **To upgrade:**
  
  1. Call `.AddBlueprintPasswordScreening()` on the application's Identity builder, after `AddIdentity` or `AddIdentityCore`.
  2. List the organisation, product and application names under `Blueprint:Security:PasswordSettings:ContextSpecificWords`. Each word needs at least 3 letters or digits.
  3. Add the translation keys `Validation.PasswordTooCommon`, `Validation.PasswordContainsContextWord` (with a `{Word}` placeholder), `Validation.PasswordContainsAccountName`, `Validation.PasswordBreached` and `Validation.PasswordBreachCheckUnavailable`. Until they exist, the English fallback is shown.
  4. To check breach data, set `Blueprint:Security:PasswordSettings:BreachCheck:Mode` to `Online` and allow outbound HTTPS to `api.pwnedpasswords.com`, or to `Offline` with `OfflineRangeDirectory`.
  5. With step 1, a test that creates a user through `UserManager` with a password containing its own email local part, such as `Test@123` for `…_test@test.local`, is refused. Give such fixtures a password unrelated to the address.

## 0.13.0

### Minor Changes

- [#102](https://github.com/collana-solutions/Csag.Blueprint/pull/102) [`e52e26e`](https://github.com/collana-solutions/Csag.Blueprint/commit/e52e26ef8509b21114c0b4c59962dd59ac0ebc0b) Thanks [@neotrow](https://github.com/neotrow)! - Depend on the renamed Csag caching and Google Secrets packages instead of the deprecated Neolution ones
  
  | Package | Up to 0.12.x | From this release |
  | --- | --- | --- |
  | Csag.Blueprint.Infrastructure, Csag.Blueprint.Web | `Neolution.Extensions.Caching.Distributed` 3.0.0 | `Csag.Extensions.Caching.Distributed` 4.0.0 |
  | Csag.Blueprint.Web | `Neolution.Extensions.Configuration.GoogleSecrets` 1.6.0 | `Csag.Extensions.Configuration.GoogleSecrets` 2.0.0 |
  
  The new packages are the same code under new IDs and namespaces.
  
  **Breaking:** the distributed cache that `AddConfigurableDistributedCache` registers, and that the public constructors of `TicketCacheService`, `TranslationCacheInvalidator` and `TranslationProvider<TContext>` take, is now `Csag.Extensions.Caching.Abstractions.IDistributedCache<TCacheId>`. Applications get the new package through Csag.Blueprint.Infrastructure.
  
  **To upgrade:**
  
  1. Replace `using Neolution.Extensions.Caching.Abstractions;` with `using Csag.Extensions.Caching.Abstractions;` wherever the application uses `IDistributedCache<TCacheId>`, `CacheEntryOptions` or another type of that namespace.
  2. If the application references a `Neolution.Extensions.Caching.*` package itself, replace it with the `Csag.Extensions.Caching.*` package of the same name at 4.0.0, or remove it. With both libraries loaded, `AddSerializedDistributedCache()` no longer compiles (CS0121, ambiguous call), and a service that asks for the old `IDistributedCache<TCacheId>` does not get the cache the Blueprint registers.
  3. If the application references `Neolution.Extensions.Configuration.GoogleSecrets*` itself, replace it with `Csag.Extensions.Configuration.GoogleSecrets*` 2.0.0 and change `using Neolution.Extensions.Configuration.GoogleSecrets;` to `using Csag.Extensions.Configuration.GoogleSecrets;`.
  4. The Google Secrets provider now logs to the console under the category `Csag.Extensions.Configuration.GoogleSecrets.GoogleSecretsProvider`. Update log queries and alerts that filter on `Neolution.Extensions.Configuration.GoogleSecrets.GoogleSecretsProvider`.
  
  Unchanged: `AddGoogleSecretsIfConfigured`, the `Blueprint:GoogleSecrets:ProjectId` setting, the cache keys and the serialized format. Sessions, service account sessions and translations cached by 0.12.x stay readable after the upgrade, so users stay signed in. The EF model does not change.

## 0.12.1

### Patch Changes

- [#99](https://github.com/collana-solutions/Csag.Blueprint/pull/99) [`e7c60cb`](https://github.com/collana-solutions/Csag.Blueprint/commit/e7c60cb2011514ef2df3e46d9d4a7787ea36eb65) Thanks [@neotrow](https://github.com/neotrow)! - The packages now show the project URL and the collana solutions icon on nuget.org, and ship symbol packages (`.snupkg`) with Source Link, so a debugger can step into the package code. `Csag.Blueprint.SourceGenerators` ships as an analyzer only and has no symbol package.

## 0.12.0

### Minor Changes

- [#95](https://github.com/collana-solutions/Csag.Blueprint/pull/95) [`eff6704`](https://github.com/collana-solutions/Csag.Blueprint/commit/eff670433cb27c63d19b87b3e2601ddf46100403) Thanks [@neoscie](https://github.com/neoscie)! - Give new Entra accounts the first name and the last name that Entra sends through UserInfo
  
  Without optional claims in the app registration, Entra does not put `given_name` and `family_name` in the ID token. It sends them only through its UserInfo endpoint. The Entra profile did not map these values to `ClaimTypes.GivenName` and `ClaimTypes.Surname`, so the external callback created the account with an empty first name and an empty last name. The Entra profile now maps them. When the ID token and UserInfo both have a name, the name from the ID token stays.
  
  The Entra profile also maps the UserInfo `email` to `ClaimTypes.Email`, but only when the sign-in has no email yet and the email trust that the package computes from the ID token is true. An untrusted multi-tenant sign-in still gets no email, and the address that links accounts does not change.
  
  `GetClaimsFromUserInfoEndpoint` (default: true) must stay on for an Entra provider, unless the app registration adds the names as optional claims. Accounts that earlier sign-ins created without names keep their empty names.
  
  **Breaking change:** the public static class `EntraClaimPolicy` is removed. `EntraOidcProfile` applies its rules itself, so an application that uses the Entra profile needs no change. An application that called `EntraClaimPolicy` directly must use the Entra profile instead.

## 0.11.0

No changes in this release.

## 0.10.0

No changes in this release.

## 0.9.0

### Minor Changes

- [#66](https://github.com/neolution-ch/Csag.Blueprint/pull/66) [`4b342d1`](https://github.com/neolution-ch/Csag.Blueprint/commit/4b342d1002a6f896440e83bb1bbfd4eb25562f17) Thanks [@neotrow](https://github.com/neotrow)! - Model dates, local readings and instants as distinct kinds, with a tenant time zone, zone-aware table views and real date cells in exports
  
  A `DateTime` in a contract now always means a local reading (the clock reading at a place, no offset) and a `DateTimeOffset` an instant. The packages give applications the pieces to keep the two apart: a tenant zone seam, conversions that handle daylight saving time, validation rules, and table views that filter and export each kind correctly.
  
  **New:** `TimeZones` (Csag.Blueprint.Domain, namespace `Csag.Blueprint.Domain.Time`), a static helper over `TimeZoneInfo` with IANA ids: `TryToInstant(localReading, zone, out instant)` (false in a spring-forward gap, including past gaps that Linux's `TimeZoneInfo.IsInvalidTime` misses in zones that later dropped daylight saving time; a fall-back overlap resolves to the earlier occurrence; instants are returned in UTC), `ToLocalReading(instant, zone)`, `Today(timeProvider, zone)`, `DayRange(date, zone)` (half-open `[Start, End)`, 23 or 25 hours on transition days, starting at the transition when local midnight does not exist), `TryFindIanaTimeZone(id, out zone)` (exact, case-sensitive IANA ids only; Windows ids such as `W. Europe Standard Time` and paths such as `Europe//Zurich`, `localtime` or `right/UTC`, which `TimeZoneInfo` also resolves, are rejected; backward links such as `UTC` are accepted where the host's data has them; Debian and Ubuntu ship `Asia/Calcutta`, `Asia/Saigon`, `Europe/Kiev` and other links browsers still send in `tzdata-legacy`), and `IsWellFormedIanaTimeZoneId(id)`, which tells an id of the IANA form (at most 64 characters) that this host's time zone data may not know from a value that is no id at all.
  
  **New:** `PlaceTime` and `ZonedTime` (Csag.Blueprint.Domain, namespace `Csag.Blueprint.Domain.Time`), immutable records that hold a local reading together with the instant derived from it, so an entity cannot hold a reading and an instant that disagree. They differ in where the zone comes from: `PlaceTime` (`Local`, `At`) is a place time whose zone the caller knows (normally the tenant's, or that of a place the entity belongs to) and does not store; `ZonedTime` (`Local`, `TimeZoneId`, `At`) stores its zone with the reading. A `ZonedTime` holds either a place time at a place with its own zone (a boat-show stand in Miami, `America/New_York`, for a Zurich tenant), shown as the clock time there and labelled with its zone, or a viewer time an organiser sets in their own zone (an online briefing at 10:00 `Europe/Zurich`), shown to each viewer in theirs; the entity property and its DTO decide which display rule applies, not the type. `Local` is a `DateTime` with `DateTimeKind.Unspecified` (the `Kind` of the reading passed in is ignored), `At` a `DateTimeOffset` in UTC. The only way to get a value is `PlaceTime.TryCreate(local, zone, out value)` / `Create(local, zone)` or `ZonedTime.TryCreate(local, timeZoneId, out value)` / `Create(local, timeZoneId)`, which derive `At` with `TimeZones.TryToInstant`: a reading in a spring-forward gap fails (`false`, or an `ArgumentException` naming the reading), one in a fall-back overlap denotes its earlier occurrence, and `ZonedTime` also refuses an id `TimeZones.TryFindIanaTimeZone` rejects. `PlaceTime.Rederive(zone)` and `ZonedTime.Rederive()` keep the reading and derive the instant again, for the job an application runs after a time zone data update or a change of the tenant's zone; `ZonedTime.WithTimeZone(timeZoneId)` keeps the reading in another zone. Both return `(Value, Shifted)`: a reading the new rules put into a spring-forward gap moves forward by the length of the gap (02:30 becomes 03:30), and `Shifted` is `true` so the caller can log it. DTOs stay flat, with no converters or schema processors for these types: a request carries the reading (and a `TimeZoneId` for a `ZonedTime`), and the endpoint builds the value with the factory.
  
  **New:** EF Core maps the time values as complex types without any configuration (they carry `[ComplexType]`), and the blueprint conventions name their columns after the property: `{Property}Local` (`datetime2`), `{Property}At` (`datetimeoffset`) and `{Property}TimeZoneId` (`nvarchar(100)`), so `PlaceTime Start` is stored in `StartLocal` and `StartAt`. An optional property (`PlaceTime?`) gets nullable columns. A column the application names explicitly keeps its name. `BlueprintDbContext` applies the convention at model finalization; a context that does not derive from it calls `TimeValueModelBuilderExtensions.ConfigureTimeValueColumns()` (Csag.Blueprint.Infrastructure) last in `OnModelCreating`. Checked on SQL Server: round trips of both types, required and optional; `Where`, `OrderBy`, `== null` and projections into flat DTOs through the members, all in SQL; `ExecuteUpdateAsync` setting a value or clearing an optional one; table view columns over members (`Column(dto => dto.StartLocal, e => e.Start.Local)`, `Column(dto => dto.StartAt, e => e.Start.At)`, and a `ZonedTime` reading with `WithTimeZoneFrom`) filtering, sorting and exporting. EF Core 10 cannot index a member of a complex type (`HasIndex(e => e.Start.At)` throws `ArgumentException: ... is not a valid member access expression`): create the index on the column in the migration (`migrationBuilder.CreateIndex(name: "IX_Reservations_StartAt", table: "Reservations", column: "StartAt")`). Audit.NET records a null optional value's columns as `0001-01-01T00:00:00` and a null `TimeZoneId` rather than as nulls. EF Core 10 creates no columns for a complex property declared on the abstract root of a table-per-concrete-type hierarchy, so declare time values on the concrete types there.
  
  **New:** `ITenantTimeZoneProvider` (Csag.Blueprint.Application) supplies the current tenant's zone. Applications implement it; `AddBlueprintTenancyRuntime`, `AddBlueprintTableViewCore` and `AddBlueprintServices` register `UtcTenantTimeZoneProvider` (Csag.Blueprint.Infrastructure) with `TryAdd`, so every tenant is in UTC until the application registers its own.
  
  **New:** `TimeZoneRuleBuilderExtensions` (Csag.Blueprint.Web.Validation): `MustBeIanaTimeZone()` for zones that are stored (a tenant's, a venue's), which must resolve; `MustBeWellFormedIanaTimeZone()` for a zone a request names for itself, which only needs the IANA form; `MustNotBeAfterToday(timeProvider, timeZone)` for `DateOnly`/`DateOnly?`, and `MustExistInTimeZone(timeZone)` for `DateTime`/`DateTime?`. The zone-dependent rules take a `Func<T, CancellationToken, ValueTask<TimeZoneInfo>>` that runs on every validation, because FastEndpoints validators are singletons: pass `(_, ct) => this.Resolve<ITenantTimeZoneProvider>().GetTimeZoneAsync(ct)`. They are asynchronous rules.
  
  **New:** `TimeZoneDataHealthCheck` and `AddBlueprintTimeZoneDataCheck()` (Csag.Blueprint.Web.HealthChecks): Unhealthy when the host cannot resolve `Europe/Zurich`, i.e. the image has no time zone data; Degraded when it cannot resolve `Asia/Calcutta`, the legacy name Chromium sends for India, i.e. Debian or Ubuntu without `tzdata-legacy` (those viewers' table views fall back to the tenant zone); registered as `time_zone_data_check`, tagged `ready`. Both probe ids can be overridden.
  
  **New:** `TableViewDataTypes` (Csag.Blueprint.Application) names the `TableViewColumnMetadata.DataType` values.
  
  **New:** `TableViewColumnDefinition.WithTimeZoneFrom(Expression<Func<TDto, string?>> timeZoneSelector)` declares that a local reading column's readings are in the zone its row names instead of the tenant's, for places that store their own IANA `TimeZoneId` (a site the tenant runs, a one-off venue). The selector must name a property of the DTO itself (`dto => dto.TimeZoneId`; `dto => dto.Venue.TimeZoneId` is refused with an `ArgumentException`), and that property must be a column; `TableViewColumnMetadata.TimeZoneColumn` names it, so clients label each reading with its row's zone. Filters on the column are unchanged (local readings compare as they read), and its export header names no zone. Only local reading columns accept it.
  
  ```csharp
  Column(dto => dto.OpensLocal)
      .Filterable(TableViewFilterOperator.DateRange)
      .WithTimeZoneFrom(dto => dto.TimeZoneId);
  Column(dto => dto.TimeZoneId);
  ```
  
  **New:** `TableViewDataRequest.TimeZone` and `TableViewExportRequest.TimeZone`, an optional IANA id (normally the viewer's browser zone). `TableViewDataRequestValidator` and `TableViewExportRequestValidator` reject a value that does not have the IANA form with a 400 validation error. Without it, the tenant zone applies, and UTC when there is none. Browsers can know zones the server's time zone data does not yet (`America/Coyhaique`), so a well-formed id the server cannot resolve is no error: the request falls back to the tenant zone, a warning is logged (once per id and process, then at debug level), and an export's headers name the zone actually used. An id longer than 64 characters is not well-formed. `TableViewRequestTimeZone.TryFindRequested(id, logger, out zone)` (Csag.Blueprint.Web) applies that rule for endpoints that handle these requests themselves. `TableViewQueryRequest.TimeZone` carries the resolved zone to the executor.
  
  **New:** `LocalDateTimeFormat` (Csag.Blueprint.Application.Json): `Format`, `TryParse` and `GetInvalidMessage` for the text form of a local reading, shared by the JSON converter, query/route/form binding and table view filters.
  
  **New:** `InstantFormat` (Csag.Blueprint.Application.Json): `TryParse` for the text form of an instant, ISO 8601 with a UTC offset or `Z` as System.Text.Json's own parser reads it, shared by `InstantJsonConverter` and query/route/form/header binding.
  
  **Breaking:** `TableViewColumnMetadata.DataType` reports `localDateTime` for a `DateTime` column and `instant` for a `DateTimeOffset` column; only `DateOnly` columns still report `date`.
  
  **Breaking:** `BlueprintJsonOptions` registers `LocalDateTimeJsonConverter` (Csag.Blueprint.Application) for `DateTime` and `DateTime?`, on the wire and in JSON the packages persist. It writes `yyyy-MM-ddTHH:mm:ss` (no fraction, no offset) and reads `yyyy-MM-ddTHH:mm:ss` or `yyyy-MM-ddTHH:mm` with `DateTimeKind.Unspecified`. A value with a UTC offset or `Z`, a fraction, or any other format is refused with a 400 naming the field ("…without a UTC offset or 'Z'…"). Writing a `DateTime` whose `Kind` is `Utc` or `Local`, as a value or a dictionary key, throws an `InvalidOperationException` naming the kind: such a value holds an instant or the server's clock (`DateTime.UtcNow`, `.UtcDateTime`, `.LocalDateTime`, `ToLocalTime()`), which a reading without an offset would misrepresent. Readings EF Core reads from `datetime2` columns, and those `TimeZones` and the time values return, are `Unspecified`. None of the packages' own contracts used `DateTime`.
  
  **Breaking:** `BlueprintJsonOptions` registers `InstantJsonConverter` (Csag.Blueprint.Application) for `DateTimeOffset` and `DateTimeOffset?`, dictionary keys included, on the wire and in JSON the packages persist. It reads with System.Text.Json's own ISO 8601 parser, so every value with a UTC offset or `Z` accepted before still is, and keeps its offset. A value without one (`2026-07-01T10:00:00`), which System.Text.Json read in the server's zone, a date on its own (`2026-07-01`) and a non-string token are refused with a 400 naming the field ("…with a UTC offset or 'Z'…"). Writing is unchanged.
  
  **Breaking:** `UseFastEndpointsWithConventions` binds `DateTime` and `DateTime?` from query, route, form and header values with the same formats as a JSON body, and `DateTimeOffset` and `DateTimeOffset?` with the same rule as one (`InstantFormat`). FastEndpoints' own parsers accepted offsets or `Z` for a `DateTime` (converting to the server's zone, `Kind=Local`), fractions, culture formats such as `25.10.2026 10:00` and bare dates, and read a `DateTimeOffset` without an offset in the server's zone; those now answer 400 with FastEndpoints' binding failure message. An empty value is refused for a `DateTime` or a `DateTimeOffset`. An omitted nullable value binds null, and an empty `DateTime?` or `DateTimeOffset?` query or form value binds `default`: FastEndpoints' `UseDefaultValuesForNullableProps` (on by default) assigns empty nullable values without consulting the parser's verdict.
  
  **Breaking:** The `IHasActiveRange` query extensions that read the clock take it as a parameter (`EntityFilteringExtensions`, Csag.Blueprint.Infrastructure): `WhereActiveNow(timeProvider)`, `WhereInactiveNow(timeProvider)` and `WhereActiveAndNotDeleted(timeProvider)` compare against `timeProvider.GetUtcNow()`, and `WhereActiveToday(timeProvider, timeZone)` compares against the start of today in `timeZone` (`TimeZones.Today`, then the start of `TimeZones.DayRange`) instead of midnight UTC, so a Zurich tenant's day starts at 22:00 or 23:00 UTC the evening before. `WhereActiveAt` and `WhereActiveInRange` are unchanged.
  
  **Breaking:** `DateRange` filters take calendar dates only (`yyyy-MM-dd,yyyy-MM-dd`, either side optional) and mean whole days per kind: `date` matches `[from, to]` inclusive; `localDateTime` matches `>= from 00:00` and `< (to + 1 day) 00:00` on the reading; `instant` matches `>= start of from` and `< start of (to + 1 day)` in the effective zone. No range matches a row without a value, not even `,9999-12-31`, which has no bound because the day after it cannot be represented. A one-day filter on an instant or local reading column now covers the whole day instead of only 00:00:00, and full timestamps as range bounds are no longer accepted (the filter is ignored, like any malformed value). Temporal values are parsed as ISO 8601 only, never in the server's culture or zone: an `Equals` value on a `DateOnly` column is `yyyy-MM-dd`, on a `DateTime` column `yyyy-MM-ddTHH:mm[:ss]` without an offset, and on a `DateTimeOffset` column either carries an offset or `Z` or is read as a local reading in the effective zone. A local reading for an instant column that does not exist in that zone (a spring-forward gap) is well-formed but names no instant, so an `Equals` or `In` entry with it matches no row.
  
  **Breaking:** `ITableViewDefinition.GetFilterExpression` takes a `TimeZoneInfo timeZone` third parameter. `TableViewDefinition` keeps the two-argument overload, which evaluates instant filters in UTC, so definition tests keep compiling.
  
  **Breaking:** `ITableViewExecutor` gains a member, `ExecuteWithoutPaginationAsync(query, definition, filters, sortColumns, TimeZoneInfo? timeZone, cancellationToken)`. Migration: an application class that implements the interface (a decorator, a test fake) adds the overload, typically forwarding to its inner executor or to the existing overload.
  
  **Breaking:** `TableViewExecutor` takes an `ITenantTimeZoneProvider` in its constructor. It is resolved from DI as before; code that constructs it directly passes one (`new UtcTenantTimeZoneProvider()` in tests).
  
  **Behaviour change:** `TableViewExcelExporter` writes temporal values as real date cells: a `DateOnly` as a date, a local reading as it reads, and an instant converted to the effective zone with its time (previously its UTC date with the time dropped). Number formats follow the request culture's short date and time patterns (instants include seconds) and its calendar instead of the fixed `dd.MM.yyyy`: a `th-TH` export shows Buddhist years and an `fa-IR` export Persian dates, as the UI does (a culture's default calendar comes from the host's ICU data; Excel shows Taiwan-calendar years as Gregorian ones). The headers of columns with a time name their zone as an IANA id after the column header: an instant column the effective zone (`Created at (Europe/London)`, the tenant's or UTC when the requested zone was unknown), a local reading column the tenant's zone (`Start (Europe/Zurich)`); date columns are unchanged, and so is a local reading column whose zone comes from its row (see `WithTimeZoneFrom`), since its rows can be in different zones that the zone column carries. `Export` takes optional `timeZone` (the zone instants are shown in and named by; UTC when null), `placeTimeZone` (named by local reading columns; none when null) and `culture` (current culture when null) parameters; `TableViewExportEndpointBase` passes the effective zone, the tenant zone and `CultureInfo.CurrentCulture`.
  
  **Behaviour change:** The OpenAPI document describes a `DateTime` as `type: string, format: date-time-local, pattern: ^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2})?$` (instead of `format: date-time`), a `TimeOnly` as `type: string, format: time-local, pattern: ^\d{2}:\d{2}:\d{2}(\.\d{1,7})?$` (instead of `format: time`, which is RFC 3339 `full-time` and requires an offset), and a `TimeSpan` as a string with the pattern of its constant format `[-][d.]hh:mm:ss[.fffffff]`, without `format: duration` (`TemporalSchemaProcessor`, registered by `AddSwaggerDocumentation`). `date-time-local` and `time-local` are the names the OpenAPI Format Registry gives RFC 3339 date-times and times without the time zone component. The `TimeOnly` pattern is what System.Text.Json writes (`HH:mm:ss`, a seven-digit fraction when there is one); it also reads `HH:mm` and one-digit hours, which the pattern leaves out.
  
  **Behaviour change:** Every `DateTimeOffset` and `DateTimeOffset?` property in the model, of an entity, an owned type or a complex type (a time value's `At` included), gets a value converter that writes `value.ToUniversalTime()` and reads the stored value unchanged, so an instant saved as `10:00+02:00` is stored and read back as `08:00+00:00`, the same instant. Npgsql writes a `DateTimeOffset` to a `timestamptz` column only at offset zero and throws for any other; on SQL Server every stored instant is now `+00:00`, the way instants travel in the API. Query parameters compared with such a property are converted the same way, so filters written with another offset match the same rows. A property with a value converter of its own keeps it. `BlueprintDbContext` applies the converter at model finalization; a context that does not derive from it gets it from `ConfigureTimeValueColumns()`. Rows stored earlier with another offset read back as stored.
  
  **Fix:** The `IAuditable.CreatedAt` / `UpdatedAt` docs name the registered `TimeProvider` as the clock the interceptor stamps with.
  
  No migration is needed for existing entities: the time value conventions only apply to properties of the new types, and the UTC converter changes no column type, so neither changes the migration model snapshot until an application adds a time value.
  
  Consumer migration (`csag-blueprint-web`):
  
  - Frontend `components/table-view/cells.tsx` switches on `dataType`: add `localDateTime` (format the reading as it reads, labelled with the place zone when the viewer's differs: the zone in the row's `timeZoneColumn` field when the column names one, else the tenant zone) and `instant` (format in the viewer's zone); until then both fall through to raw text. Send the viewer's zone (`Intl.DateTimeFormat().resolvedOptions().timeZone`) as `timeZone` on table view data and export requests.
  - Every client that sends a `DateTime` must send `yyyy-MM-ddTHH:mm[:ss]` without an offset or `Z`. Today's form-kit `DateTimeInputField` appends the browser offset, so the Example `TestEndpoint` (`DateTimeValue`, `OptionalDateTime`) answers 400 until the form sends local readings. Its `new DateTime(..., DateTimeKind.Utc)` values are OpenAPI examples, and an example, a response or a serialized request with such a value throws, so build readings with `DateTimeKind.Unspecified`.
  - Every client that sends a `DateTimeOffset` must include a UTC offset or `Z` (`Date.prototype.toISOString()` does); a value without one, or a date on its own, answers 400. Check raw JSON in tests and seeds as well.
  - A `DateTime` used as an instant in a DTO loses its meaning on the wire, and writing one with `Kind` `Utc` or `Local` throws: change it to `DateTimeOffset`. Test code that builds request DTOs with `DateTimeKind.Utc` and posts them with `BlueprintJsonOptions` throws too.
  - Pass the injected `TimeProvider` to `WhereActiveNow`, `WhereInactiveNow` and `WhereActiveAndNotDeleted`, and the tenant's zone (`ITenantTimeZoneProvider`) as well to `WhereActiveToday`.
  - Regenerate the OpenAPI spec and the Orval client: `DateTime` properties change format to `date-time-local`, `TimeOnly` properties to `time-local`, and `TimeSpan` properties lose `format: duration`; the generated TypeScript types stay `string`.
  - Replace a hand-kept pair of reading and instant (`DateTime StartLocal` + `DateTimeOffset StartsAt`) with a time value (`PlaceTime Start`), built with its factory wherever the reading changes. To keep existing columns, name them on the complex property (`ComplexProperty(r => r.Start, s => s.Property(t => t.At).HasColumnName("StartsAt"))`); an index on such a column moves into the migration (`migrationBuilder.CreateIndex`).
  - Implement `ITenantTimeZoneProvider` over the tenant's `TimeZoneId` and register it; add `AddBlueprintTimeZoneDataCheck()` to the health checks.
  - Use `MustNotBeAfterToday` instead of comparisons with `DateOnly.FromDateTime(DateTime.UtcNow)`, and `MustExistInTimeZone` on local readings.

### Patch Changes

- [#86](https://github.com/neolution-ch/Csag.Blueprint/pull/86) [`c40ccad`](https://github.com/neolution-ch/Csag.Blueprint/commit/c40ccadd601ed06adf642ffe9623719c045b16bc) Thanks [@neotrow](https://github.com/neotrow)! - OpenAPI examples refuse a `DateTime` that is not a local reading, as responses do
  
  **Breaking:** `LocalDateTimeFormat.Format` (Csag.Blueprint.Application) throws an `InvalidOperationException` for a `DateTime` whose `Kind` is `Utc` or `Local`. `LocalDateTimeJsonConverter` and the OpenAPI example converter both format through it, so an endpoint whose `ExampleRequest` holds such a value (`DateTime.UtcNow`, `new DateTime(..., DateTimeKind.Utc)`) now fails the OpenAPI document instead of showing an instant as a reading without its `Z`. Build example readings with `DateTimeKind.Unspecified`.

## 0.8.0

### Minor Changes

- [#77](https://github.com/neolution-ch/Csag.Blueprint/pull/77) [`2c18208`](https://github.com/neolution-ch/Csag.Blueprint/commit/2c182084773deefef1c925fd3e180ba144965864) Thanks [@neoscie](https://github.com/neoscie)! - Let applications customize FastEndpoints discovery and OpenAPI document generation
  
  `AddBlueprintServices` gains an optional `BlueprintServicesOptions` callback. `FastEndpointsAdditionalAssemblies` finds endpoints and command/event handlers outside the entry assembly. `ConfigureOpenApiDocument` sets extra OpenAPI document settings on top of the Blueprint defaults, for example registering a custom `IDocumentProcessor`.
  
  Consumer migration: none. The callback is optional. `AddBlueprintServices()` with no argument behaves as before.

### Patch Changes

- [#76](https://github.com/neolution-ch/Csag.Blueprint/pull/76) [`ba77ed4`](https://github.com/neolution-ch/Csag.Blueprint/commit/ba77ed4f0708084b43417fb5c9ab1ee0a5d0fe48) Thanks [@dependabot](https://github.com/apps/dependabot)! - Bump the nuget-ecosystem group with 9 updates
  
  | Package | From | To | Bump |
  |---------|------|----|------|
  | coverlet.collector | 10.0.1 | 10.1.0 | 🟡 minor |
  | FluentValidation | 12.1.1 | 12.2.0 | 🟡 minor |
  | Microsoft.Data.SqlClient | 7.0.3 | 7.1.1 | 🟡 minor |
  | Microsoft.Extensions.TimeProvider.Testing | 10.10.0 | 10.11.0 | 🟡 minor |
  | Microsoft.NET.Test.Sdk | 18.10.1 | 18.11.0 | 🟡 minor |
  | Testcontainers.MsSql | 4.15.0 | 4.16.0 | 🟡 minor |
  | WireMock.Net.Testcontainers | 2.15.0 | 2.19.0 | 🟡 minor |
  | xunit.runner.visualstudio | 4.0.0 | 4.0.1 | 🟢 patch |
  | xunit.v3.mtp-off | 4.0.1 | 4.0.2 | 🟢 patch |

- [#70](https://github.com/neolution-ch/Csag.Blueprint/pull/70) [`d6ba798`](https://github.com/neolution-ch/Csag.Blueprint/commit/d6ba798344ed41169f0af77f25d1dfd6fc890843) Thanks [@neotrow](https://github.com/neotrow)! - Raise vulnerable dependencies to patched versions
  
  The ASP.NET Core and EF Core packages move to the 10.0.13 servicing release. It brings
  `System.Security.Cryptography.Xml` 10.0.13 (GHSA-7hqp-7c5m-4vq6, GHSA-c399-9853-6jmj,
  GHSA-r955-8q5j-3h83) and `System.Security.Cryptography.Pkcs` 10.0.13 (GHSA-846f-f764-76mx,
  GHSA-2fmv-rv2c-59x7).
  
  `Csag.Blueprint.Infrastructure`, `Csag.Blueprint.Web` and `Csag.Blueprint.Testing` now also depend
  on `System.Security.Cryptography.Pkcs` 10.0.13. The package that pulls it in,
  `Microsoft.Data.SqlClient`, still asks for a vulnerable version. Upgrading the blueprint packages is
  enough to get the patched version, without a pin of your own.
  
  **When upgrading:**
  
  - Your own `Microsoft.AspNetCore.*` and `Microsoft.EntityFrameworkCore.*` references must be 10.0.13
    or later, or restore fails with a package downgrade error (NU1605, or NU1109 under central package
    management).
  - Run your applications on the .NET 10.0.13 runtime or later. Microsoft fixes these advisories in
    the runtime as well as in the packages, and the Xml advisory also covers `System.Private.Xml`,
    which only ships with the runtime. Update the installed runtime or the container base image, and
    rebuild and redeploy self-contained applications.

- [#75](https://github.com/neolution-ch/Csag.Blueprint/pull/75) [`5872a19`](https://github.com/neolution-ch/Csag.Blueprint/commit/5872a19d6296c06a325f24d2be0fd64d5a685a44) Thanks [@neoscie](https://github.com/neoscie)! - Update `Neolution.Extensions.Caching.Distributed` to 3.0.0
  
  `Csag.Blueprint.Infrastructure`, `Csag.Blueprint.Web` and `Csag.Blueprint.Testing` now depend on
  `Neolution.Extensions.Caching.Distributed` 3.0.0. This version depends on
  `Foundatio.MessagePack` 13.0.5. `Foundatio.MessagePack` 13.0.5 requires `MessagePack` 3.1.12, which
  fixes GHSA-qhrr-8q5h-9q3h. Thus, the blueprint packages do not pin `MessagePack` now.
  
  **When you upgrade:**
  
  - If your central package versions set `Neolution.Extensions.Caching.Distributed`, set it to
    3.0.0 or later. If you do not, restore fails with a package downgrade error (NU1605, or
    NU1109 with central package management).

## 0.7.0

### Minor Changes

- [#44](https://github.com/neolution-ch/Csag.Blueprint/pull/44) [`dbb4310`](https://github.com/neolution-ch/Csag.Blueprint/commit/dbb4310799f3cdf954e2f9247961670cc32a1652) Thanks [@neotob](https://github.com/neotob)! - Stop the culture fallback from swapping one region for another
  
  `CultureNormalizationHelper` previously fell back on the two-letter language for **any** request,
  so `fr-FR` resolved to a supported `fr-CH`. The language fallback now narrows but never swaps
  regions: it still applies when either side is a bare language code — `de` resolves to a supported
  `de-CH`, and `en-GB` resolves to a supported bare `en` — but two region-qualified tags must match
  exactly.
  
  This is a behaviour change: requests for a regional variant you do not support now fall through to
  the default language instead of silently being served a different region's content.

## 0.6.0

### Minor Changes

- [#65](https://github.com/neolution-ch/Csag.Blueprint/pull/65) [`57c3c85`](https://github.com/neolution-ch/Csag.Blueprint/commit/57c3c8554bbf10e84bce1c674806c0be214b0f99) Thanks [@neotrow](https://github.com/neotrow)! - Let applications decide which tenant an entity-change audit event is recorded under
  
  `ConfigureBlueprintAuditLogging` records every EF audit event under the ambient `TenantContext.Current`, the actor's active tenant. That is not always the tenant the change belongs to: a platform administrator who changes a global row while a tenant is active records the change under that tenant.
  
  **New:** `BlueprintAuditOptions.EntityChangeTenantResolver`, an `AuditTenantResolver` delegate `(HttpContext? httpContext, Guid? activeTenantId) => Guid?`. It is called once per `SaveChanges`, with the request the change was saved in (null outside one) and the active tenant, and returns the tenant to write to the `TenantId` column, or null for none. Left unset, the active tenant is recorded, as before. HTTP audit events are not affected.
  
  Consumer migration: none.

- [#64](https://github.com/neolution-ch/Csag.Blueprint/pull/64) [`662d1b5`](https://github.com/neolution-ch/Csag.Blueprint/commit/662d1b5f439af6d687898c5b96f3a67a4c764a2e) Thanks [@neotrow](https://github.com/neotrow)! - Table view exports validate pagination and cap unpaginated exports at `MaxExportRows`
  
  `TableViewExportEndpointBase` accepted any `Page` and `PageSize`, and an export without them read every row matching its filters into one workbook, however many there were.
  
  **New:** `TableViewExportRequestValidator` (Csag.Blueprint.Web) applies to every endpoint taking a `TableViewExportRequest`. `Page` and `PageSize` are set both or neither; when set, `Page` is at least 1 and `PageSize` is between 1 and 100, as for `TableViewDataRequest`. Sort columns follow the same rules as on the data request.
  
  **New:** `TableViewExportEndpointBase.MaxExportRows`, a `protected virtual int`, default `10_000`. An export without a page that matches more rows than that is refused with `400 Bad Request` and a ProblemDetails body naming the cap; it is never truncated. Override it per endpoint, like `ExportFileName`.
  
  **Behaviour change:** the base endpoint reads an unpaginated export through `ITableViewExecutor.ExecuteAsync` as one page of `MaxExportRows + 1` rows, instead of `ExecuteWithoutPaginationAsync`; the extra row detects a match the separate count read missed. `ExecuteWithoutPaginationAsync` remains on the interface.
  
  Consumer migration: a client that sent `Page` without `PageSize` (or the reverse), or a `PageSize` above 100, now gets `400` — send both, within the bounds, or neither. An endpoint whose tables legitimately export more than 10,000 rows overrides `MaxExportRows`. Frontends surface the `400` to the user, for example as a hint to narrow the filters.

### Patch Changes

- [#63](https://github.com/neolution-ch/Csag.Blueprint/pull/63) [`4d7a818`](https://github.com/neolution-ch/Csag.Blueprint/commit/4d7a818b97c31875a7555c4963b616de3e146288) Thanks [@neotrow](https://github.com/neotrow)! - Record audit entries as column values only, so field exclusions apply to the whole entry
  
  `ConfigureBlueprintAuditLogging` stored each EF audit entry with a serialized copy of the entity object next to its column values and changes. Audit.NET applies field exclusions (`ForEntity<T>(e => e.Ignore(...))`) to the column values and changes only, so the entity copy still carried the excluded fields, the standard ones (`PasswordHash`, `SecurityStamp`, `ConcurrencyStamp`, `ClientSecretHash`) and any an application adds through `BlueprintAuditOptions.EntityFieldConfigurator` alike. Entity objects are now left out (`IncludeEntityObjects(false)`), and an excluded field appears nowhere in the stored entry.
  
  **Behaviour change:** entries in `BlueprintAuditLogs.JsonData` no longer have an `Entity` property under `EntityFrameworkEvent.Entries[]`. `ColumnValues` and `Changes` are unchanged and carry every field that is not excluded.
  
  Consumer migration: code or queries that read `Entries[].Entity` read `Entries[].ColumnValues` instead. Rows written before this release still hold the entity copy; an application that wants the excluded fields gone from existing rows removes `Entity` from them in a data migration.

## 0.5.0

### Minor Changes

- [#57](https://github.com/neolution-ch/Csag.Blueprint/pull/57) [`7a35cac`](https://github.com/neolution-ch/Csag.Blueprint/commit/7a35cac38b84e89df719cd26c29ac7134b9a165b) Thanks [@neotrow](https://github.com/neotrow)! - Own service-account credentials in the packages; applications state intents through `IServiceAccountCredentials` and `IServiceAccountSessionLifecycle`
  
  Applications issued service-account tokens themselves (secret verification, lockout, session tracking, minting), generated and hashed secrets, revoked sessions by hand on rotation, deactivation and deletion, and registered and validated the bearer scheme. The packages now own that whole credential lifecycle; the application registers it with one call and keeps thin endpoint shells.
  
  **New:** `IServiceAccountCredentials` (Csag.Blueprint.Application), registered by `AddBlueprintServiceAccountAuthentication<TContext>`:
  
  | Intent | Effect |
  | --- | --- |
  | `IssueTokenAsync(clientId, clientSecret)` | Returns a `ServiceAccountTokenResult`: `Issued` with `AccessToken`, `TokenType` (`Bearer`) and `ExpiresIn` (seconds), or `InvalidCredentials` (unknown client, wrong secret, locked account) or `AccountInactive` (correct secret, deactivated account). |
  | `CreateCredentialsAsync(serviceAccount)` | Generates the client id and secret, stores the account with the secret's hash, returns `ServiceAccountClientCredentials` (client id and secret) once. |
  | `RotateSecretAsync(serviceAccountId)` | Generates a new secret and returns it once; the previous secret and every token issued with it stop working at once. Looks the account up within the ambient tenant and returns `null` when there is none. |
  
  **New:** `IServiceAccountSessionLifecycle`, next to `ISessionLifecycle`: `AccountDeactivatedAsync(serviceAccountId)` and `AccountDeletedAsync(serviceAccountId)` end the account's sessions. Rotation, deactivation and deletion call every `ISessionRevocationParticipant` with a `SessionSubject` of kind `ServiceAccount`.
  
  No intent takes a `CancellationToken`; call the session intents after the change they report is committed. Failures throw, after every step has run.
  
  **New:** `IServiceAccountClaimsEnricher` adds the application's claims to a service-account principal on every request. Tokens stay references to their session and carry no claims beyond `ServiceAccountClaimTypes`.
  
  **New:** `ServiceAccountClaimTypes` (Csag.Blueprint.Application) names the claims of a service-account token and principal: `Subject` (`sub`), `Name` (`name`), `Type` (`type`, value `ServiceAccountType`) and `SessionId` (`sid`).
  
  **New:** `AddBlueprintServiceAccountAuthentication<TContext>(Action<BlueprintServiceAccountOptions>?)` (Csag.Blueprint.Infrastructure) registers the intents, the service-account sessions and three authentication schemes: `BlueprintAuthenticationSchemes.ServiceAccountToken`, which validates service-account tokens; `Bearer`, which forwards each request to the handler of its token kind (`BlueprintBearerOptions.AddTokenKind` adds the application's own kinds); and `SessionOrBearer`, which forwards a request carrying a bearer token to `Bearer` and every other request to the session cookie. The registration needs no signing key, so it runs in OpenAPI generation mode too; a configured key is checked at startup and a missing key fails the first issuance or validation. `Csag.Blueprint.Web`'s `AddBlueprintDefaultValidatedOptions` fills `BlueprintServiceAccountOptions` from `Blueprint:Security:Jwt` and `Blueprint:Security:ServiceAccountLockout`; the settings themselves are unchanged.
  
  **New:** `SetClientSecret(this BlueprintServiceAccount, string)` sets a known secret, for data seeds and test fixtures.
  
  **Behaviour:** Issuance verifies every secret with the same key derivation, unknown clients included. A wrong secret counts towards the lockout in one statement, so concurrent attempts all count; while locked, an account is refused whatever secret it is given, and further wrong secrets do not count. A correct secret clears the count in one statement that matches only while the account is not locked and still stores that secret; a secret a rotation replaced in the meantime is refused as `InvalidCredentials`, whatever the account's state, and leaves the count as it is. `AccountInactive` is answered only to the correct secret; a wrong secret for a deactivated account is `InvalidCredentials` and counts. Every time — issuance, expiry, lockout — comes from the injected `TimeProvider`.
  
  **Behaviour:** The service-account scheme pins HS256, validates issuer, audience and lifetime with no clock skew against the injected `TimeProvider`, signs and validates over the signing key's UTF-8 bytes, does not map inbound claims, and answers a refused token with a bare `WWW-Authenticate: Bearer`. Every request resolves the token's session and builds the principal from the account's current client id, name, tenant, roles and permissions; a token whose subject does not own its session is refused. Tokens issued before the upgrade keep working when the configured key is ASCII.
  
  **Behaviour:** Secrets are hashed in ASP.NET Core Identity's `PasswordHasher` format with fixed parameters; hashes written by a default `PasswordHasher` keep verifying. Generated secrets are 256 random bits, base64url-encoded.
  
  **Behaviour change:** Each request is authenticated by exactly one scheme. With `CookieAuthMode` and `JwtAuthMode` both `OptOut`, `UseFastEndpointsWithConventions` gives authenticated endpoints the one `SessionOrBearer` scheme instead of the cookie and `Bearer` schemes side by side. An endpoint that declares its own `AuthSchemes()` keeps exactly those, without the default added.
  
  **Behaviour change:** `UseBlueprintMiddleware` refuses a request that carries both the session cookie and a bearer token with a 400 ProblemDetails carrying the correlation id, before authentication runs (`SingleCredentialMiddleware`).
  
  **Behaviour change:** `ExpiredSessionCleanupService` deletes expired `BlueprintServiceAccountSessions` rows in the same pass as the user session rows.
  
  **Behaviour change:** `CurrentActorMiddleware` stamps a service account with its raw `sub` claim only.
  
  **Breaking:** `IServiceAccountSessionManager` and `ServiceAccountSessionValidation` are removed from Csag.Blueprint.Application; the package's session manager is internal and registered by `AddBlueprintServiceAccountAuthentication`, not by `AddBlueprintSessionInfrastructure`. Use the intents above.
  
  **Breaking:** `IdentityClaimTypes.ServiceAccountSessionId` is removed; use `ServiceAccountClaimTypes.SessionId`.
  
  **Breaking:** The package registers the `Bearer` scheme; an application that registers its own `Bearer` scheme fails at startup.
  
  Csag.Blueprint.Infrastructure references `Microsoft.AspNetCore.Authentication.JwtBearer`. No EF model change: no migration is needed.
  
  Consumer migration (`csag-blueprint-web`):
  
  - `Extensions/ServiceCollectionExtensions/ApplicationServicesExtensions.cs`: replace `.AddServiceAccountPasswordHasher()` with `.AddBlueprintServiceAccountAuthentication<ApplicationDbContext>()`, unconditionally (it serves generation mode too), and delete `builder.Services.AddJwtAuthentication(jwtSettings)` from `AddRuntimeServices`. The runtime signing-key presence check there may stay, so a host without a key fails at startup rather than on its first token.
  - Delete `Extensions/ServiceCollectionExtensions/JwtExtensions.cs`: the hasher registration, the bearer registration and its validation parameters, and the token-validated handler with its `ClaimTypes.Sid` fallback.
  - Delete any app-side check that refuses requests carrying both a session cookie and a bearer token; `UseBlueprintMiddleware` does it.
  - Keep `CookieAuthMode` and `JwtAuthMode` `OptOut` in `Program.cs`. The MFA endpoints that declare `AuthSchemes(IdentityConstants.ApplicationScheme, IdentityConstants.TwoFactorUserIdScheme)` keep exactly those two.
  - Map the endpoints onto the intents, each keeping its route, rate limit, OpenAPI text and validation:
    - `Auth/Token/TokenEndpoint`: the body becomes `IssueTokenAsync(req.ClientId, req.ClientSecret)`; `Issued` maps to 200 with `{ accessToken, tokenType, expiresIn }` from `AccessToken`, `TokenType` and `ExpiresIn`, `AccountInactive` to 403, `InvalidCredentials` to 401. Delete the dummy hash, the lockout helpers, the session tracking, the hash re-read and the `JwtBearer.CreateToken` call.
    - `ServiceAccounts/Create`: keep the validator and the tenant check; map the request to a `BlueprintServiceAccount` without client id or hash, then `CreateCredentialsAsync(serviceAccount)` and set `response.ClientSecret` from its result. Delete `GenerateClientId`, `GenerateClientSecret` and the client-id uniqueness check.
    - `ServiceAccounts/RotateSecret`: `RotateSecretAsync(req.Id)`; `null` maps to 404. Delete the hashing, both revocation passes and the secret generator.
    - `ServiceAccounts/Update`: after the commit, when the account was deactivated, `AccountDeactivatedAsync(serviceAccount.Id)`.
    - `ServiceAccounts/Delete`: after the commit, `AccountDeletedAsync(serviceAccount.Id)`.
  - Replace `IdentityClaimTypes.ServiceAccountSessionId` and the `"sub"`, `"name"`, `"type"`, `"ServiceAccount"` literals with `ServiceAccountClaimTypes`.
  - `Infrastructure.DataSeeding/Seeds/ServiceAccountSeed.cs`: set the test secret with `account.SetClientSecret(TestClientSecret)` and drop the `IPasswordHasher<BlueprintServiceAccount>` dependency; delete the `IPasswordHasher<BlueprintServiceAccount>` registrations in `Cli.DataSeeding/Startup.cs` and the integration test fixture.
  - Drop the `FastEndpoints.Security` package reference when nothing else uses it.
  - Optionally register `IServiceAccountClaimsEnricher`s for per-request claims, and `ISessionRevocationParticipant`s that handle `SessionSubjectKind.ServiceAccount`.
  - Tests: the package now covers issuance, lockout (including concurrent attempts), rotation, revocation and bearer validation; keep one HTTP test per behaviour the application relies on, such as the token endpoint's status mapping and its rate limit.

- [#56](https://github.com/neolution-ch/Csag.Blueprint/pull/56) [`11189d5`](https://github.com/neolution-ch/Csag.Blueprint/commit/11189d5d69415a20dc9f2cc787656f61ae3d903e) Thanks [@neotrow](https://github.com/neotrow)! - Own the cookie session lifecycle in the packages; applications state intents through `ISessionLifecycle`
  
  Applications wired the session cookie by hand (cookie options, 401/403 handlers, a sign-in event that inserted the tracking row, security-stamp suppression) and drove revocation and refresh through low-level `ISessionManager` calls, each call site choosing its own ordering and cancellation. The packages now own that whole lifecycle; the application registers it with two calls and reports what happened through seven intents.
  
  **New:** `ISessionLifecycle` (Csag.Blueprint.Application), registered by `AddBlueprintSessionInfrastructure`:
  
  | Intent | Effect |
  | --- | --- |
  | `CredentialsChangedAsync(accountId)` | Ends the account's sessions except the caller's own, when the caller's session belongs to that account; without one, ends all of them. For password change and reset, and a second factor enabled or disabled. |
  | `AccessRevokedAsync(accountId)` / `AccessRevokedAsync(accountId, tenantId)` | Ends the account's sessions, everywhere or in one tenant. |
  | `ClaimsChangedAsync(accountId)` / `ClaimsChangedAsync(accountId, tenantId)` | Rebuilds the cached claims of the account's sessions, all of them or one tenant's. |
  | `TenantRemovedAsync(tenantId)` | Ends every session scoped to the tenant. |
  | `SwitchTenantAsync(tenantId)` | Checks membership and moves the caller's session to the tenant; returns `SessionTenantSwitchOutcome` (`Switched`, `NotAMember`, `NoActiveSession`, `SessionExpired`). |
  | `ListMySessionsAsync()` | Lists the caller's account's sessions with `ActiveSessionInfo.IsCurrent`; never exposes a session key. |
  | `RevokeMySessionAsync(sessionId)` | Ends one of the caller's account's sessions and returns `true`; returns `false` without ending anything or calling a participant when the caller's account has no session with that id (unknown, already ended, or another account's). Ending the caller's own session signs the caller out; when it could not be ended, the caller stays signed in and the intent can be retried. |
  
  No intent takes a `CancellationToken`: once called it runs to completion, so call it after the change it reports is committed. Failures throw; the revoking intents run every step and then throw one `AggregateException` carrying each failure. Every intent is safe to retry: a session whose cached ticket or tracking row could not be removed stays tracked, so the retry ends it and calls the participants again. A retried `RevokeMySessionAsync` whose session already ended (only a participant failed) returns `false` and calls no participant again.
  
  **New hooks:**
  
  - `ISessionRevocationParticipant`: every revoking intent calls all registered participants with a `SessionRevocation` (reason, `SessionSubject` of kind user or service account, tenant scope, single session id), so the application's own credentials end alongside the sessions. A failing participant does not stop the others.
  - `ISessionEligibility`: answers "may this account hold a session?". Asked at every sign-in (a "no" makes the sign-in throw before any session exists) and at every sliding renewal (a "no" ends the session and clears the cookie). Without a registration every account may hold a session.
  - `AddBlueprintCookieSessions(Action<CookieBuilder>)`: turns the Identity application cookie into the session cookie. The callback shapes the cookie (name, `SameSite`, secure policy); the package then applies its fixed behaviour: HTTP-only, the ticket store, the lifetime from `SessionExpirationHours` with sliding expiration, a persistent cookie, 401/403 instead of redirects, and no Identity security-stamp validation. Cookie event handlers the application assigns keep running before the package's; a scheme that sets `EventsType` or overrides those events fails when its options are built.
  - `AddBlueprintSessionInfrastructure` takes an optional `Action<BlueprintSessionOptions>`: `ClientIpHeader` (the edge-stamped client address header) and `ExpiredSessionCleanup` (`Enabled`, `Interval`).
  
  **Behaviour change:** The ticket store tracks every session it stores: it writes the ticket, then creates the tracking row with the account, tenant, expiry, user agent and client address of the signing-in request. A sign-in that cannot record its session fails and leaves no ticket. Renewal brings the row in line with the ticket — expiry and tenant. A sign-in on a request that still carries a live session cookie reuses that cookie's session key; the row is then attributed to the signing-in account, with its sign-in time, user agent and address, so revoking that account ends the session and revoking the previous account does not.
  
  **Behaviour change:** The client address recorded for a session follows the rule the package's rate limiting uses (`ClientAddressHttpContextExtensions.TryGetClientAddress`, which `RateLimiterExtensions.TryGetClientPartitionKey` now calls): the configured `ClientIpHeader` when present and parseable, otherwise the connection's remote address.
  
  **Behaviour change:** The session lifetime comes from `Blueprint:Security:SessionExpirationHours` alone: `AddBlueprintDefaultValidatedOptions` sets `BlueprintSessionOptions.Lifetime` from it, the cookie's `ExpireTimeSpan` follows, and a ticket that reaches the store without an expiry gets it too. Sign-in code no longer sets `ExpiresUtc` or `IsPersistent`. Startup fails when the lifetime is shorter than one second.
  
  **Behaviour change:** A hosted job deletes the tracking rows of expired sessions, by default once an hour. Each pass deletes in batches by the existing `ExpiresAt` index, so every replica can run it without coordination. Switch it off with `ExpiredSessionCleanup.Enabled = false`.
  
  **Behaviour change:** Revoking intents keep removing the remaining cached tickets when one removal fails, keep the tracking row of a session whose ticket could not be removed, and still call the participants. A sign-out removes the cached ticket before it deletes the tracking row, and once more after it, so a sign-out whose ticket removal fails leaves the session tracked. A claims refresh that races a revocation removes the tickets it rewrote for sessions whose rows are gone. A claims refresh or tenant switch leaves alone a ticket that by then authenticates another account. A sliding renewal on a request that switched the caller's tenant or changed its own account's claims keeps that change.
  
  **Breaking:** `ISessionManager` is removed with all its methods, and `ActiveSessionInfo.SessionKey` with it; the package's `SessionManager<TUser, TContext>` is internal. Use the intents above.
  
  **Breaking:** `IActiveSessionTracker.ExtendAsync` is replaced by `RenewAsync(SessionTrackingEntry)`, and `TrackAsync(SessionTrackingEntry)` is added. `ActiveSessionTracker<TContext>` takes a `TimeProvider`; `DistributedCacheTicketStore` takes `IOptions<BlueprintSessionOptions>` and a `TimeProvider`, and refuses a ticket without an account identifier. Both are registered with `TryAdd` under their concrete types too, so an application can wrap them.
  
  **Breaking:** `ITenantManager<TUser, TTenant>.IsMemberAsync` moves to the new base interface `ITenantMembershipChecker`, which `AddBlueprintTenantManager` also registers. Callers are unaffected.
  
  No EF model change: no migration is needed.
  
  Consumer migration (`csag-blueprint-web`):
  
  - `Infrastructure/Session/ServiceCollectionExtensions.cs`: replace the body of `AddDistributedSessionAuthentication` with `AddBlueprintSessionInfrastructure<ApplicationUser, ApplicationDbContext>(o => o.ClientIpHeader = <RateLimitingSettings:ClientIpHeader>)` and `AddBlueprintCookieSessions(cookie => { cookie.SecurePolicy = securitySettings.CookieSecurePolicy; cookie.SameSite = SameSiteMode.Lax; })`, keeping the `IRolePermissionResolver` and `PermissionClaimsTransformation` registrations. Delete the `ConfigureApplicationCookie` block (name, `HttpOnly`, `ExpireTimeSpan`, `SlidingExpiration`, the redirect handlers, `OnSignedIn`), `OnSignedInAsync`, `ExtractTenantIdFromClaims`, the security-stamp `PostConfigure`, and the `sessionLifetime` parameter.
  - `LoginCompletionService.SignInUserAsync`: stop setting `ExpiresUtc` (and `IsPersistent`/`AllowRefresh`).
  - Replace the session calls, each after its commit and without a `CancellationToken`:
    - `ChangePasswordEndpoint`, MFA `EnableAuthenticatorEndpoint` and `DisableEndpoint`: the `GetCurrentSessionKeyAsync` + `RevokeOtherUserSessionsAsync`/`RevokeUserSessionsAsync` block becomes `CredentialsChangedAsync(user.Id)`.
    - `ResetPasswordEndpoint`: `CredentialsChangedAsync(user.Id)`.
    - `DisableAccountEndpoint`, `UpdateAccountEndpoint` (login change): `AccessRevokedAsync(id)`.
    - `DeleteUserEndpoint`, `UpdateAccountEndpoint` (membership removals), `RevokeAllSessionsEndpoint`: `AccessRevokedAsync(id, tenantId)`. The intent returns no count, so `RevokeAllSessionsResponse.SessionsRevoked` goes or is computed by the endpoint.
    - `UpdateUserEndpoint`, `SwitchLanguageEndpoint`, `UpdateAccountEndpoint` (other changes): `ClaimsChangedAsync(id)` or `ClaimsChangedAsync(id, tenantId)`.
    - `DeleteTenantEndpoint`: `TenantRemovedAsync(id)`.
    - `SwitchTenantEndpoint`: the membership check, session lookup, ticket-store retrieve/renew and rollback become `SwitchTenantAsync(req.TenantId)`; map `NotAMember` to its 400 and `NoActiveSession`/`SessionExpired` to its 401.
    - `ListMySessionsEndpoint`: `ListMySessionsAsync()`, using `IsCurrent`.
    - `RevokeMySessionEndpoint`: the `ActiveSessions` ownership lookup and `RevokeSessionAsync` become `RevokeMySessionAsync(req.SessionId)`; map `false` to its 404 and `true` to its 204, and drop the `ApplicationDbContext` dependency.
  - Optionally register an `ISessionEligibility` (for example: a disabled or locked-out account may not hold a session) and `ISessionRevocationParticipant`s for the application's own credentials.
  - Tests: the package now covers what `SessionManagerTests`, `SessionLifetimeConfigurationTests` and `SwitchTenantSessionTargetingTests` checked; keep one HTTP test per behaviour the application relies on.

- [#60](https://github.com/neolution-ch/Csag.Blueprint/pull/60) [`4654e33`](https://github.com/neolution-ch/Csag.Blueprint/commit/4654e333330f260111ca0fdd3e06656af4afab14) Thanks [@neotrow](https://github.com/neotrow)! - Serve table view allowed values with human-readable, localizable labels
  
  Enum columns sent their raw member names (`CreditCard`, `FourSeater`) as the only text a frontend had for its filter options, and there was no way to translate them. Each allowed value now carries a label next to the value that filters match on.
  
  **Breaking:** `TableViewColumnMetadata.AllowedValues` is now `IReadOnlyList<TableViewAllowedValue>?` instead of `IEnumerable<string>?`. On the wire each entry is `{ "value": "CreditCard", "label": "Credit card" }` rather than a bare string. Filtering is unchanged: `Enum` and `In` filters still match on `value`.
  
  **New:** `TableViewAllowedValue` (Csag.Blueprint.Application), an immutable record with `Value`, `Label`, and two members that are never serialized: `LabelKey`, a translation key resolved at request time like `DisplayNameKey`, and `IsLabelKeyOptional`, which marks a key whose missing translation is expected.
  
  **Behaviour change:** Enum columns derive one allowed value per member: the member name as `Value`, the humanized member name as `Label` (`CreditCard` → "Credit card", `SMSCode` → "SMS code", `IBAN` → "IBAN", `Top10Items` → "Top 10 items"), and `Enums.{EnumTypeName}.{MemberName}` as an optional `LabelKey`. An application translates a label by adding that key to its translation catalog (for example a nested `Enums.PaymentMethod` class in `TranslationDefaults`); a member without a translation keeps the humanized label, and nothing is logged. Keys use the enum's simple type name, so two enums with the same name share keys.
  
  **New:** `TableViewColumnDefinition` gains `WithAllowedValues(IEnumerable<TableViewAllowedValue>)` for full control over values, labels and keys, and `WithValueLabelKeyPrefix(string prefix)`, which sets every current allowed value's key to `{prefix}.{Value}`. Keys set either way are expected to exist: a missing one is logged as a warning and the definition's label is served, as for display names. `WithValueLabelKeyPrefix` throws `InvalidOperationException` on a column without allowed values. `WithAllowedValues(IEnumerable<string>)` and `Filterable(operator, allowedValues)` keep taking plain strings, served with the string itself as the label and no key; `WithAllowedValues(IEnumerable<string>)` now rejects `null`.
  
  **Behaviour change:** `StringLocalizerTableViewMetadataLocalizer` resolves allowed-value label keys along with display names and descriptions. A column whose labels change is returned as a copy with a new allowed-values list; the definition's list and values are never modified.
  
  **Behaviour change:** `TableViewExcelExporter` writes a text or enum cell whose value matches one of the column's allowed values as that value's label, so exported enum columns show the same (localized) text as the table.
  
  Consumer migration: frontends read `allowedValues[i].value` for filter input and `allowedValues[i].label` for display, and regenerate any API client types. Server code that read `AllowedValues` as strings selects `.Value`. To translate enum labels, add `Enums.{EnumType}.{Member}` keys to the translation catalog, or point a column at existing keys with `WithValueLabelKeyPrefix`.

### Patch Changes

- [#56](https://github.com/neolution-ch/Csag.Blueprint/pull/56) [`11189d5`](https://github.com/neolution-ch/Csag.Blueprint/commit/11189d5d69415a20dc9f2cc787656f61ae3d903e) Thanks [@neotrow](https://github.com/neotrow)! - Reject control characters in the return address of a failed OpenID Connect round trip
  
  With `OAuth.FrontendBaseUrl` set, a failed provider round trip redirects to the challenge's `AuthenticationProperties.RedirectUri` when it is a local path. That check now uses `RedirectHttpResult.IsLocalUrl` (still requiring a leading `/`), so a return address carrying a control character such as CR or LF is treated as non-local and the user is sent to `FrontendBaseUrl` with `?error=external_auth_failed` instead.

## 0.4.0

### Minor Changes

- [#45](https://github.com/neolution-ch/Csag.Blueprint/pull/45) [`d61777b`](https://github.com/neolution-ch/Csag.Blueprint/commit/d61777b86ed9c8e917e1a69cb291699c4cdbb891) Thanks [@neotrow](https://github.com/neotrow)! - Route OpenID Connect callbacks through the frontend origin when `OAuth.FrontendBaseUrl` is set
  
  Behind the SPA's `/api/` proxy the API only sees the proxy's upstream host, so the OpenID Connect handler built its `redirect_uri` from that: on Cloud Run, the API's internal `run.app` address. Found on a deployed blueprint app, where Google refused the authorize request with `redirect_uri_mismatch`. Registering that address would not have helped: staging's API ingress is internal, and the challenge's correlation and nonce cookies live on the frontend host the browser used, so no callback on another host could validate.
  
  **Behaviour change:** With `OAuth.FrontendBaseUrl` set, every provider is now told to return to that origin plus the scheme's callback path (set in `OnRedirectToIdentityProvider` after any existing handler has run, so nothing undoes it; the handler reads the value back for the code exchange, so the authorize and token requests send the same one). The frontend origin forwards `/api/` to the API, so the callback and its cookies reach the handler. Register `<frontend origin><CallbackPath>` with each provider, e.g. `https://app.example.com/api/auth/signin-google`. Nothing is read from forwarded headers.
  
  **Breaking:** With `OAuth.FrontendBaseUrl` set, `OAuthSettingsValidator` rejects an enabled provider whose effective `CallbackPath` is not under `/api/`, naming the provider. Such a path lands on the SPA, not the API. The check is on the path as a proxy would route it: empty, `.` or `..` segments, percent-encoding and backslashes are rejected, so neither `/api/../signin-google` nor `/api/%2e%2e%2fsignin-google` passes. The same applies to a query or fragment, which the handler's match against the request path would never see. Move it under `/api/` and re-register it with the provider.
  
  **Breaking:** The default `CallbackPath` is now `/api/auth/signin-oidc/{scheme}` instead of `/signin-oidc/{scheme}`, so a provider relying on the default satisfies the rule above. Providers that set `CallbackPath` explicitly are unaffected; one relying on the default must re-register its redirect URI.
  
  **Behaviour change:** With `OAuth.FrontendBaseUrl` set, a failed provider round trip (the user cancels at the provider, a missing or expired correlation cookie) no longer throws `AuthenticationFailureException` into a 500. The failure is logged as a warning, the external cookie is cleared so an earlier attempt's identity cannot be judged in its place, and the user is redirected to the challenge's `AuthenticationProperties.RedirectUri` when it is a local path (the application's external callback, which answers a missing external login with its usual error redirect), otherwise to `FrontendBaseUrl` with `?error=external_auth_failed`. Both handlers are installed in a per-scheme post-configure step, so they wrap whatever the provider profile and any application `Configure<OpenIdConnectOptions>` put on the events, in either registration order: those handlers run first, and an `OnRemoteFailure` handler that handles the failure itself is left to do so. Some configurations would bypass both: a scheme that sets `EventsType` (its events come from DI), or whose events object overrides `RedirectToIdentityProvider` or `RemoteFailure` (the handler calls those methods, not the delegates). An application `Configure` could also move `OpenIdConnectOptions.CallbackPath` out of `/api/` after validation. With `FrontendBaseUrl` set, each of these now fails when the scheme's options are built, naming the provider.
  
  **Behaviour change:** The Entra profile installs its `OnTokenValidated` claim normalization in a per-scheme post-configure step (new `IOidcProviderProfile.PostConfigure`, a default no-op, so existing implementations keep compiling) and composes it with the handler already there, instead of replacing `OpenIdConnectEvents` during configuration. The normalization is what the external callback's email-trust gate relies on: it drops any `email_verified` that arrived in the token and stamps a trustworthy one. An application `Configure<OpenIdConnectOptions>` on an Entra scheme could previously discard it (registered before `AddBlueprintServices`, its events were replaced) or replace it (registered after), letting a token-supplied `email_verified` through. Now it runs in either order, first, so the application's handler sees the trusted claims. An Entra scheme whose events would skip it (one that sets `EventsType`, or whose events object overrides `TokenValidated`) now fails when the scheme's options are built, naming the provider, whether or not `FrontendBaseUrl` is set.
  
  New `OidcCallbackPaths` resolves each scheme's effective callback path (registration and validation both use it), exposes the proxied prefix, and checks a path against it (`IsUnderProxiedPrefix`).
  
  **Breaking:** `OAuthSettingsValidator` rejects an `OAuth.FrontendBaseUrl` without a host or carrying user-info, a query or a fragment. The redirect URI is built from its origin, which would have sent any user-info to the provider, and redirects append a path to it, which would have landed after a query or fragment.
  
  `OAuthSettings.FrontendBaseUrl` and `OAuthHelpers.BuildPostAuthRedirect` no longer describe external sign-in as completing on the API origin.
  
  Consumer migration: `csag-blueprint-web` carries the same behaviour as `FrontendRoutedOidcCallbackExtensions` (plus its own startup check). Delete that class, its registration and its tests when upgrading, and point `docs/security/EXTERNAL_OIDC.md` (the *Routing Through the Frontend Origin* section and the `CallbackPath` row, whose default and failure mode change) and the default-path comment in `PackageOAuthSettingsValidatorTests` at the package. Its explicit `/api/auth/signin-google` and `/api/auth/signin-microsoft` callback paths already satisfy the new rule.

### Patch Changes

- [#48](https://github.com/neolution-ch/Csag.Blueprint/pull/48) [`1e4037d`](https://github.com/neolution-ch/Csag.Blueprint/commit/1e4037d1733ed52f70b7851f136c561ee5e48674) Thanks [@dependabot](https://github.com/apps/dependabot)! - Bump the nuget-ecosystem group with 18 updates
  
  | Package | From | To | Bump |
  |---------|------|----|------|
  | Audit.EntityFramework.Core | 32.3.1 | 33.0.0 | 🔴 major |
  | Audit.NET | 32.3.1 | 33.0.0 | 🔴 major |
  | Audit.NET.SqlServer | 32.3.1 | 33.0.0 | 🔴 major |
  | Microsoft.AspNetCore.Authentication.OpenIdConnect | 10.0.11 | 10.0.12 | 🟢 patch |
  | Microsoft.AspNetCore.DataProtection.EntityFrameworkCore | 10.0.11 | 10.0.12 | 🟢 patch |
  | Microsoft.AspNetCore.Identity.EntityFrameworkCore | 10.0.11 | 10.0.12 | 🟢 patch |
  | Microsoft.Data.SqlClient | 7.0.2 | 7.0.3 | 🟢 patch |
  | Microsoft.EntityFrameworkCore | 10.0.11 | 10.0.12 | 🟢 patch |
  | Microsoft.EntityFrameworkCore.InMemory | 10.0.11 | 10.0.12 | 🟢 patch |
  | Microsoft.EntityFrameworkCore.SqlServer | 10.0.11 | 10.0.12 | 🟢 patch |
  | Microsoft.Extensions.Caching.SqlServer | 10.0.11 | 10.0.12 | 🟢 patch |
  | Microsoft.Extensions.Caching.StackExchangeRedis | 10.0.11 | 10.0.12 | 🟢 patch |
  | Microsoft.Extensions.TimeProvider.Testing | 10.9.0 | 10.10.0 | 🟡 minor |
  | Microsoft.NET.Test.Sdk | 18.7.0 | 18.10.1 | 🟡 minor |
  | NLog.Web.AspNetCore | 6.2.0 | 6.2.1 | 🟢 patch |
  | Testcontainers.MsSql | 4.14.0 | 4.15.0 | 🟡 minor |
  | xunit.runner.visualstudio | 3.1.5 | 4.0.0 | 🔴 major |
  | xunit.v3.mtp-off | 4.0.0 | 4.0.1 | 🟢 patch |

## 0.3.0

### Minor Changes

- [#40](https://github.com/neolution-ch/Csag.Blueprint/pull/40) [`3892572`](https://github.com/neolution-ch/Csag.Blueprint/commit/389257242903cedf502f7ea2f4c622f67a3f9d3b) Thanks [@neotrow](https://github.com/neotrow)! - Add rate-limiting primitives for hosts wiring up `AddRateLimiter`:
  
  - `RateLimiterExtensions.TryGetClientPartitionKey` resolves the key identifying a caller, preferring an
    edge-stamped header and falling back to `Connection.RemoteIpAddress`. It reports failure rather than
    inventing a key, so a host can route an unidentifiable caller to `RateLimitPartition.GetNoLimiter`
    instead of collapsing every such caller into one shared bucket. The key is normalized: an IPv4-mapped
    IPv6 address collapses to IPv4, and a native IPv6 address is truncated to its `/64` prefix
    (`2001:db8:85a3:8d3::/64`), because a caller varying the source address inside one routed /64 would
    otherwise get a bucket of their own on each of 2^64 addresses.
  - `RateLimiterExtensions.UseBlueprintRejectionResponse` shapes the rejection: `429 Too Many Requests`
    (the framework default is `503 Service Unavailable`, which an upstream load balancer reads as a
    backend fault), an RFC 9457 ProblemDetails body carrying the correlation ID, and a `Retry-After`
    header when the limiter reports one. The delay is serialized as a `long`, and a lease reporting a
    negative delay writes no header at all: RFC 9110 `delay-seconds` is unsigned, and `0` would tell a
    client to retry immediately against the limiter that just rejected it. `TokenBucketRateLimiter` reaches
    both edges with ordinary options — it derives the value from an unchecked `ReplenishmentPeriod.Ticks`
    multiply, which exceeds `Int32` seconds well before it overflows `Int64` and goes negative.
  
  The `UseBlueprintSecurityHeaders` forwarded-headers documentation is corrected: `RemoteIpAddress` is the
  nearest hop, not the caller. Behind an edge that appends its own `X-Forwarded-For` entry — a Google
  external load balancer sends `<client>,<balancer>` — the rightmost entry that `ForwardLimit 1` reads is
  the balancer, and behind a further reverse proxy it is that proxy's egress address, one constant shared
  by every caller. Hosts partitioning a rate limiter, or recording a caller's address, must resolve the
  client from an edge-stamped header. Behavior is unchanged.
  
  That method's remarks now also state the deployment requirement it has always carried: it registers
  `ForwardedHeadersMiddleware` with `KnownProxies` and `KnownIPNetworks` empty, which turns off the
  known-proxy check, so the app must be reachable only through an edge that rewrites or appends
  `X-Forwarded-For` and `X-Forwarded-Proto`. A caller that can connect directly otherwise supplies both
  itself, and a forged `X-Forwarded-Proto: https` satisfies the HTTPS redirection and HSTS middleware.

- [#37](https://github.com/neolution-ch/Csag.Blueprint/pull/37) [`05103b1`](https://github.com/neolution-ch/Csag.Blueprint/commit/05103b1f33f6c17ef5e8745d11fef3c2acdf23a9) Thanks [@neotrow](https://github.com/neotrow)! - Add reference-style, revocable service-account sessions
  
  `IServiceAccountSessionManager` (registered by `AddBlueprintSessionInfrastructure`) tracks a server-side `BlueprintServiceAccountSession` per issued service-account JWT and resolves the account's current tenant, roles, and permissions on every request, so revocation, secret rotation, and deactivation take effect immediately. Adds the `IdentityClaimTypes.ServiceAccountSessionId` (`sid`) claim type, the `CacheId.ServiceAccountSession` cache namespace, and an audit exclusion for the new tracking table.
  
  This changes the EF model: `BlueprintDbContext` now maps the `BlueprintServiceAccountSessions` table. Consuming applications need their own EF Core migration for the new table.
  
  `ValidateSessionAsync` takes a `string?`. A token carrying no `sid` claim yields `null` from `FindFirstValue`, and the method is documented to report a missing key as "no session" rather than raise, so the signature no longer forces callers to suppress nullable analysis or add a guard the method already performs.
  
  `RevokeSessionAsync` removes the marker under the key the tracking row stores, not only the key it was called with. The cache compares the key it is handed, while the row predicate becomes SQL string equality, which folds case under a case-insensitive column collation and ignores trailing spaces under every SQL Server collation. A spelling that matched the row but not the marker previously deleted the row and left the marker authorizing the revoked session on the fast path, unreachable by any later revoke because revocation enumerates rows.
  
  A cache that refuses to compose a key no longer surfaces as an exception from the read paths. The byte budget the manager enforces is measured against the cache's default key options, so an application configuring an environment prefix or a schema version has a lower effective ceiling, and the abstraction exposes no way to read either setting back. Such a key can address no stored entry — the same composition refused the write — so `ValidateSessionAsync` reports "no session" and `RevokeSessionAsync` continues to its row delete, instead of turning a malformed `sid` into an error in the authentication pipeline.
  
  Issuance treats everything after the tracking row is committed as an uncancellable obligation. The opportunistic reap of expired rows no longer decides whether a session is issued; a failed marker write removes the marker before the row, because a write that throws may still have been accepted by the backend; and the confirmation that the row survived issuance runs to completion rather than abandoning a live marker on a cancelled request.

- [#39](https://github.com/neolution-ch/Csag.Blueprint/pull/39) [`2accfef`](https://github.com/neolution-ch/Csag.Blueprint/commit/2accfef631d67e42fd048e6dc3429b7216c6b8aa) Thanks [@neotrow](https://github.com/neotrow)! - Read all blueprint timestamps through an injected `TimeProvider`
  
  Every blueprint type that stamped or compared a time read `DateTimeOffset.UtcNow` inline, so any
  consumer behaviour that depends on the clock — audit stamps, session expiry, session cleanup, tenant
  membership join times, table view preference timestamps — could only be tested by sleeping. The
  clock is now a constructor dependency:
  
  - `AuditableTimestampInterceptor` takes a `TimeProvider`.
  - `SessionManager<TUser, TContext>` takes a `TimeProvider`. `GetUserSessionsAsync` and
    `CleanupExpiredSessionsAsync` read it once per call and compare against that instant rather than
    re-reading the clock inside the EF predicate.
  - `TenantManager<TUser, TTenant, TContext>` takes a `TimeProvider`.
  - `BlueprintTableViewPreferencesService<TContext, TUser>` takes a `TimeProvider`.
  - The `CreatedAt` column on `BlueprintAuditLogs` is stamped from the `TimeProvider` resolved out of
    the application's services, falling back to `TimeProvider.System` when `ConfigureBlueprintAuditLogging`
    is called without any of the registrations below, so audit logging stays wirable on its own.
  
  `AddBlueprintServices`, `AddBlueprintTenancyRuntime`, `AddBlueprintSessionInfrastructure` and
  `AddBlueprintTableViewPreferences` each `TryAddSingleton(TimeProvider.System)`, so the default needs
  no wiring and a `FakeTimeProvider` registered before any of them wins. The `TryAdd` matters for
  consumers that use `Csag.Blueprint.Infrastructure` without the Web package — a seeding console app,
  for example — which never call `AddBlueprintServices`.
  
  **Breaking for consumers who construct these types themselves.** Every type listed above gained a
  required `TimeProvider` constructor parameter, so `SessionManager<TUser, TContext>`,
  `TenantManager<TUser, TTenant, TContext>` and `BlueprintTableViewPreferencesService<TContext, TUser>`
  no longer compile against their previous constructors either. Applications that resolve them from the
  container need no change, because the registrations above supply the clock.
  
  `AuditableTimestampInterceptor` is the one that usually needs hand-wiring: it no longer has a
  parameterless constructor, and `AddBlueprintTenancyRuntime` now registers it as a singleton alongside
  `TenantSaveInterceptor`. Resolve it from the container when wiring the pooled context factory:
  
  ```csharp
  services.AddPooledDbContextFactory<ApplicationDbContext>((sp, options) =>
  {
      var tenantInterceptor = sp.GetRequiredService<TenantSaveInterceptor>();
      var timestampInterceptor = sp.GetRequiredService<AuditableTimestampInterceptor>();
      options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
          .AddInterceptors(new AuditSaveChangesInterceptor(), timestampInterceptor, tenantInterceptor);
  });
  ```
  
  The singleton lifetime is unchanged and still safe across pooled `DbContext` instances: the
  interceptor holds only the ambient `CurrentActorContext` and a singleton `TimeProvider`, neither of
  which is scoped state.
  
  No schema change, so consumers need no migration.

## 0.2.0

### Minor Changes

- [#31](https://github.com/neolution-ch/Csag.Blueprint/pull/31) [`8bd90b6`](https://github.com/neolution-ch/Csag.Blueprint/commit/8bd90b60fdc4d43dcc6b6bf79c7b289cfc0f1bbf) Thanks [@neoscie](https://github.com/neoscie)! - Narrow HTTP request auditing to denied requests only, and register it automatically
  
  **Breaking change.** `HttpAuditMiddleware` no longer records an event for every HTTP request. It
  now records one event for a request whose final status code is 401 or 403 by default. GCP and
  Application Insights already capture general request data. So a request outside the audited set
  writes no event. The audit log now keeps only the EF Core events and the events for an audited HTTP
  request.
  
  An event keeps `EventType` (method and path), `StatusCode`, `UserId`, `TenantId`, `UserEmail`,
  `UserDisplayName`, `CorrelationId`, `UserAgent`, and the new `IpAddress`. Every event drops
  `HttpMethod`, `Url`, `DurationMs`, and `UserType`.
  
  The audited status codes are configurable through `HttpAuditOptions.AuditedStatusCodes`, 401 and 403
  by default. Register `services.Configure<HttpAuditOptions>(o => ...)` to audit a different set.
  
  **`app.UseBlueprintMiddleware()` now registers `HttpAuditMiddleware` itself, first, so that it always
  wraps authentication and authorization, and also the exception handler and status code pages.** This
  lets it audit a status code the exception handler itself produces, for example a 500 added to
  `AuditedStatusCodes`. An app must remove its own `app.UseMiddleware<HttpAuditMiddleware>()` call.
  Keeping it registers the middleware twice, which records two events per audited request.
  
  `ConfigureBlueprintAuditLogging` now configures both audit features, the EF Core events and the HTTP
  request events, from this one call. Both are on by default. Its configure callback can set
  `BlueprintAuditOptions.HttpAudit.Enabled = false` to turn HTTP request auditing off.

- [#27](https://github.com/neolution-ch/Csag.Blueprint/pull/27) [`92310d6`](https://github.com/neolution-ch/Csag.Blueprint/commit/92310d656e62d5006c5792b0899224d71e5986fa) Thanks [@neotrow](https://github.com/neotrow)! - Web, Application, and Testing fixes:
  
  - `SecuritySettingsValidator` and `LocalizationOptionsValidator` report proper validation errors instead of throwing `NullReferenceException` when `CorsPolicies` / `SupportedLanguages` are null; `LocalizationOptions.TranslationCacheL1ExpirationMinutes` is now validated (must be greater than 0).
  - `AddConfiguredCors` fails fast at wiring time with a clear `InvalidOperationException` for a wildcard origin mixed with explicit origins, and for the wildcard-plus-`AllowCredentials` combination — both previously surfaced late or not at all.
  - `TenantMiddleware` clears any pre-existing ambient tenant before invoking downstream when the resolver yields no tenant, so stale ambient state never flows into request handling.
  - `JwtSettingsValidator` no longer requires `SigningKey` to be present (generation-mode startup has no key; presence is enforced by the host at runtime as documented) — a key that *is* provided must still be at least 32 characters, measured after trimming, so a whitespace-only or whitespace-padded value cannot pass as key material.
  - TableView filters: numeric ranges support negative bounds (`"-5-10"` parses as -5..10), undefined enum values are rejected instead of silently matching nothing, `Equals` works on boolean columns, and `Filterable()` no longer wipes the auto-derived enum `allowedValues` from column metadata when called without an explicit list.
  - `MigrationBuilderExtensions.SeedTranslation(s)` normalizes language codes to canonical lowercase so seeded rows always match translation lookups.
  - `MsSqlTestContainerOrchestrator` no longer contacts the Docker daemon at construction time (the container is built in `StartAsync`), and the missing-`Initial Catalog` error no longer embeds the connection string (which contains the SA password). `ShouldHaveStatusCodeAsync` accepts an optional `CancellationToken` — binary-breaking for assemblies compiled against the previous version; recompile against this one.

### Patch Changes

- [#38](https://github.com/neolution-ch/Csag.Blueprint/pull/38) [`f913fee`](https://github.com/neolution-ch/Csag.Blueprint/commit/f913feef2951bf26564b5286225e29590f5efc77) Thanks [@neotrow](https://github.com/neotrow)! - Make the OpenAPI Problem Details unification independent of endpoint compile order
  
  Two CLR types reach the OpenAPI document under the same schema name:
  `Microsoft.AspNetCore.Mvc.ProblemDetails`, which `ProblemDetailsOperationProcessor` attaches to every
  operation, and FastEndpoints' own `ProblemDetails`, used for validation failures. NSwag gives one of
  them the bare name and suffixes the other `ProblemDetails2`. Which one wins depends on the order the
  schema generator first encounters them, which follows endpoint discovery order and therefore compile
  order.
  
  `UnifiedProblemDetailsDocumentProcessor` assumed a fixed winner. It removed `ProblemDetails2` after
  rewriting references, but the rewrite only walked Paths → Operations → Responses → Content. A
  reference reachable any other way survived and pointed at a definition that no longer existed, so
  `OpenApiDocument.ToJson()` threw *"Could not find the JSON path of a referenced schema"*.
  
  Because the trigger is compile order, this surfaced in consuming apps as a build that broke when an
  endpoint folder was renamed — the build-time spec export failed with no obvious connection to the
  rename.
  
  The processor now redirects alias references with a `JsonReferenceVisitorBase` walk over the whole
  document, so request bodies, parameters, nested properties, array items and composition keywords are
  covered too, and it folds every `ProblemDetails<N>` alias rather than only `ProblemDetails2`. The
  generated document is unchanged for consumers that were already working.

- [#34](https://github.com/neolution-ch/Csag.Blueprint/pull/34) [`338208d`](https://github.com/neolution-ch/Csag.Blueprint/commit/338208d4cb833eadfb2aae7fd0bb48447ad17241) Thanks [@dependabot](https://github.com/apps/dependabot)! - Bump the nuget-ecosystem group with 3 updates
  
  | Package | From | To | Bump |
  |---------|------|----|------|
  | FastEndpoints | 8.2.0 | 8.3.0 | 🟡 minor |
  | FastEndpoints.Swagger | 8.2.0 | 8.3.0 | 🟡 minor |
  | FastEndpoints.Testing | 8.2.0 | 8.3.0 | 🟡 minor |

## 0.1.3

### Patch Changes

- [#23](https://github.com/neolution-ch/Csag.Blueprint/pull/23) [`e44bd77`](https://github.com/neolution-ch/Csag.Blueprint/commit/e44bd77c56acd2e391c77ee09540ef292ae7260b) Thanks [@LarsMarty](https://github.com/LarsMarty)! - Add a TenantId column to audit log entries
  
  Consuming applications need their own EF Core migration to add the nullable TenantId column.

- [#22](https://github.com/neolution-ch/Csag.Blueprint/pull/22) [`4cdb315`](https://github.com/neolution-ch/Csag.Blueprint/commit/4cdb315d90d7085db77400b7defac4ea6c08adf4) Thanks [@neotrow](https://github.com/neotrow)! - Update all dependencies to their latest versions and regenerate the lock files
  so transitive dependencies are refreshed as well.
  
  **Consuming these packages now requires the .NET SDK 10.0.4xx feature band
  (10.0.400 or newer).** `Csag.Blueprint.SourceGenerators` is built against Roslyn
  5.9.0, which ships only in that band, and the compiler refuses to load an
  analyzer referencing a Roslyn newer than the one running the build. On an older
  SDK the translation-key generator is skipped with a `CS9057` warning and the
  generated types go missing, which surfaces as `CS0103`/`CS0246` errors rather
  than as an obvious SDK problem. IDEs run their own Roslyn for design-time
  generation, so Visual Studio and Rider need to be new enough too. See the SDK
  requirement table in the README.
  
  `Microsoft.ApplicationInsights` stays on the 2.x branch.
  
  `Csag.Blueprint.Web` no longer pins `Microsoft.Data.SqlClient` below the
  centrally managed version and now resolves 7.0.2 in line with the other
  packages, which also brings its `Microsoft.Data.SqlClient.Extensions.Abstractions`
  and `.Internal.Logging` dependencies up from 1.0.0 to 7.0.2.

## 0.1.2

### Patch Changes

- [#20](https://github.com/neolution-ch/Csag.Blueprint/pull/20) [`453255b`](https://github.com/neolution-ch/Csag.Blueprint/commit/453255bf2f5aa0c1cf0aebf0750a19b9dce4f5ba) Thanks [@neoscie](https://github.com/neoscie)! - Add the email address and the display name of the user to audit events

  Audit events now contain `UserEmail` and `UserDisplayName` with `UserId`. The package reads these
  values from the claims on the request when it writes the event. One helper reads the claims for the
  Entity Framework path and for the HTTP path. Therefore an application can show the name of the user
  without a query on the user table.

  A service account has no email address. Therefore its email value is null, and its display name is
  the account name from the token.

  The package writes the two new values to the `JsonData` column, at `$.UserEmail` and
  `$.UserDisplayName`. This release does not change the schema. An application does not need a
  migration.

## 0.1.1

### Patch Changes

- [#15](https://github.com/neolution-ch/Csag.Blueprint/pull/15) [`53adf9c`](https://github.com/neolution-ch/Csag.Blueprint/commit/53adf9c6f519a6306c25bda3b68b6848a7db9496) Thanks [@neotrow](https://github.com/neotrow)! - Update to the latest blueprint packages from csag-blueprint-web

## 0.1.0

### Minor Changes

- [`428bb6f`](https://github.com/neolution-ch/Csag.Blueprint/commit/428bb6fc58a912f5f0d53e0a64799e12c90a8ad4) Thanks [@neotrow](https://github.com/neotrow)! - initial release
