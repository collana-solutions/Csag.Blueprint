namespace Csag.Blueprint.Infrastructure.Tenancy;

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Csag.Blueprint.Application.Abstractions.Services;
using Csag.Blueprint.Domain.Time;
using Microsoft.Extensions.Logging;

/// <summary>
/// The package's <see cref="ITenantTimeZoneProvider"/>: it resolves the zone id that <see cref="ITenantTimeZoneStore"/>
/// reads for a tenant, and keeps each zone for the rest of the request.
/// </summary>
/// <remarks>
/// <para>
/// A tenant that stores no zone is in UTC. A stored zone that this host cannot resolve is in UTC too: the host's
/// time zone data lacks it, and every request of the tenant still works. The error is logged once per tenant and
/// zone in the process, and at debug level after that, so a host without time zone data does not log on every
/// request.
/// </para>
/// <para>
/// Scoped, because it reads the current tenant of the request and the store usually reads the database. The cache
/// is not thread-safe: a request uses it from one thread at a time, as it uses its database context.
/// </para>
/// </remarks>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Instantiated by dependency injection.")]
internal sealed class TenantTimeZoneProvider : ITenantTimeZoneProvider
{
    private const int MaxLoggedUnresolvableZones = 100;

    private static readonly ConcurrentDictionary<(Guid TenantId, string TimeZoneId), bool> LoggedUnresolvableZones = new();

    private readonly ITenantService tenantService;
    private readonly ITenantTimeZoneStore store;
    private readonly ILogger<TenantTimeZoneProvider> logger;
    private readonly Dictionary<Guid, TimeZoneInfo> resolved = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantTimeZoneProvider"/> class.
    /// </summary>
    /// <param name="tenantService">The current tenant of the request.</param>
    /// <param name="store">Reads the zone id that a tenant stores.</param>
    /// <param name="logger">The logger.</param>
    public TenantTimeZoneProvider(ITenantService tenantService, ITenantTimeZoneStore store, ILogger<TenantTimeZoneProvider> logger)
    {
        this.tenantService = tenantService ?? throw new ArgumentNullException(nameof(tenantService));
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public ValueTask<TimeZoneInfo> GetTimeZoneAsync(CancellationToken cancellationToken = default)
        => this.tenantService.CurrentTenantId is { } tenantId
            ? this.GetTimeZoneAsync(tenantId, cancellationToken)
            : ValueTask.FromResult(TimeZoneInfo.Utc);

    /// <inheritdoc/>
    public async ValueTask<TimeZoneInfo> GetTimeZoneAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (this.resolved.TryGetValue(tenantId, out var zone))
        {
            return zone;
        }

        var timeZoneId = await this.store.FindTimeZoneIdAsync(tenantId, cancellationToken);
        zone = string.IsNullOrWhiteSpace(timeZoneId) ? TimeZoneInfo.Utc : this.Resolve(tenantId, timeZoneId);

        this.resolved[tenantId] = zone;
        return zone;
    }

    private TimeZoneInfo Resolve(Guid tenantId, string timeZoneId)
    {
        if (TimeZones.TryFindIanaTimeZone(timeZoneId, out var zone))
        {
            return zone;
        }

        // The count check and the add are not atomic, so concurrent first requests can log a few zones more than the
        // limit; the set stays bounded.
        if (LoggedUnresolvableZones.Count < MaxLoggedUnresolvableZones && LoggedUnresolvableZones.TryAdd((tenantId, timeZoneId), true))
        {
            this.logger.LogError(
                "Tenant {TenantId} has the time zone '{TimeZoneId}', which this host cannot resolve; the tenant is in UTC.",
                tenantId,
                timeZoneId);
        }
        else
        {
            this.logger.LogDebug(
                "Tenant {TenantId} has the unresolvable time zone '{TimeZoneId}'; the tenant is in UTC.",
                tenantId,
                timeZoneId);
        }

        return TimeZoneInfo.Utc;
    }
}
